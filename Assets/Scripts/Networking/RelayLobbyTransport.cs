using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using Unity.Services.Relay;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay.Models;

namespace HaulBots.Networking
{
    /// <summary>Reliable, encrypted lobby messages over Unity Relay. Driven on Unity's main thread.</summary>
    internal sealed class RelayLobbyTransport : IDisposable
    {
        public event Action Bound;
        public event Action<int> Connected;
        public event Action<int, string> Received;
        public event Action<int> Disconnected;
        public event Action Failed;
        static Task servicesReady;
        NetworkDriver driver;
        NetworkPipeline pipeline;
        readonly Dictionary<int, NetworkConnection> connections = new Dictionary<int, NetworkConnection>();
        readonly Dictionary<int, DateTime> closing = new Dictionary<int, DateTime>();
        readonly bool host;
        bool bound;
        int nextId;

        public static Task Authenticate(bool renew = false)
        {
            if (servicesReady == null || servicesReady.IsCompleted)
                servicesReady = InitializeServices(renew);
            return servicesReady;
        }
        static async Task InitializeServices(bool renew)
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            var auth = AuthenticationService.Instance;
            if (renew || !auth.IsAuthorized)
            {
                if (auth.IsSignedIn) auth.SignOut();
                await auth.SignInAnonymouslyAsync();
            }
        }
        public static async Task<T> Request<T>(Func<Task<T>> request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            try { return await request(); }
            catch (RelayServiceException e) when (e.Reason == RelayExceptionReason.Unauthorized)
            {
                token.ThrowIfCancellationRequested();
                await Authenticate(true);
                token.ThrowIfCancellationRequested();
                return await request();
            }
        }
        public RelayLobbyTransport(RelayServerData data, bool isHost)
        {
            host = isHost;
            var settings = new NetworkSettings(Allocator.Temp);
            try
            {
                settings.WithRelayParameters(ref data);
                driver = NetworkDriver.Create(settings);
            }
            finally { settings.Dispose(); }
            try
            {
                pipeline = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
                if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new InvalidOperationException("Relay bind failed");
                if (host)
                {
                    if (driver.Listen() != 0) throw new InvalidOperationException("Relay listen failed");
                }
                else connections.Add(++nextId, driver.Connect(data.Endpoint));
            }
            catch { driver.Dispose(); throw; }
        }
        public void Tick()
        {
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();
            var status = driver.GetRelayConnectionStatus();
            if (status == RelayConnectionStatus.AllocationInvalid) { Failed?.Invoke(); return; }
            if (!bound && status == RelayConnectionStatus.Established) { bound = true; Bound?.Invoke(); }
            if (host)
            {
                NetworkConnection accepted;
                while ((accepted = driver.Accept()) != default)
                {
                    int id = ++nextId;
                    connections.Add(id, accepted);
                    Connected?.Invoke(id);
                }
            }
            foreach (var pair in new List<KeyValuePair<int, NetworkConnection>>(connections))
            {
                Unity.Collections.DataStreamReader reader;
                NetworkEvent.Type type;
                while ((type = driver.PopEventForConnection(pair.Value, out reader)) != NetworkEvent.Type.Empty)
                {
                    if (type == NetworkEvent.Type.Connect) Connected?.Invoke(pair.Key);
                    else if (type == NetworkEvent.Type.Data)
                    {
                        if (reader.Length > 1024) { Close(pair.Key); continue; }
                        using (var bytes = new NativeArray<byte>(reader.Length, Allocator.Temp))
                        {
                            reader.ReadBytes(bytes);
                            Received?.Invoke(pair.Key, Encoding.UTF8.GetString(bytes.ToArray()));
                        }
                    }
                    else if (type == NetworkEvent.Type.Disconnect)
                    {
                        connections.Remove(pair.Key); closing.Remove(pair.Key); Disconnected?.Invoke(pair.Key); break;
                    }
                }
                if (closing.TryGetValue(pair.Key, out var deadline) && DateTime.UtcNow >= deadline)
                {
                    driver.Disconnect(pair.Value); connections.Remove(pair.Key); closing.Remove(pair.Key);
                    Disconnected?.Invoke(pair.Key);
                }
            }
        }
        public void Send(int id, string text)
        {
            if (!driver.IsCreated || !connections.TryGetValue(id, out var connection)) return;
            byte[] data = Encoding.UTF8.GetBytes(text);
            if (data.Length > 1024) throw new InvalidOperationException("Lobby message too large");
            if (driver.BeginSend(pipeline, connection, out var writer, data.Length) != 0)
                throw new InvalidOperationException("Relay send failed");
            using (var bytes = new NativeArray<byte>(data, Allocator.Temp)) writer.WriteBytes(bytes);
            if (driver.EndSend(writer) < 0) throw new InvalidOperationException("Relay send failed");
        }
        // Frequent crew positions: no delivery guarantee and no error when the send queue is full.
        public void SendUnreliable(int id, string text)
        {
            if (!driver.IsCreated || !connections.TryGetValue(id, out var connection)) return;
            byte[] data = Encoding.UTF8.GetBytes(text);
            if (data.Length > 1024) return;
            if (driver.BeginSend(NetworkPipeline.Null, connection, out var writer, data.Length) != 0) return;
            using (var bytes = new NativeArray<byte>(data, Allocator.Temp)) writer.WriteBytes(bytes);
            driver.EndSend(writer);
        }
        // Give reliable rejection messages time to reach the guest before disconnecting.
        public void Close(int id) { if (connections.ContainsKey(id) && !closing.ContainsKey(id)) closing[id] = DateTime.UtcNow.AddMilliseconds(500); }
        public void Dispose()
        {
            if (driver.IsCreated) driver.Dispose();
            connections.Clear(); closing.Clear();
        }
    }
}
