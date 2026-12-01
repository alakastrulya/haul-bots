using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace HaulBots.Networking
{
    // Prototype direct-connect lobby. All public events are raised by Tick on Unity's main thread.
    public sealed class LobbyService : IDisposable
    {
        public const int Port = 27777;
        public const int MaxPlayers = 4;
        public event Action Changed;
        public event Action MatchStarted;

        public string RoomCode { get; private set; } = "";
        public string Error { get; private set; } = "";
        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }
        public bool IsConnecting { get; private set; }
        public bool LocalReady => Players.Exists(p => p.Id == localId && p.Ready);
        DateTime connectDeadline;
        public bool Started { get; private set; }
        public readonly List<LobbyPlayer> Players = new List<LobbyPlayer>();

        readonly Queue<Action> mainThread = new Queue<Action>();
        readonly List<Peer> peers = new List<Peer>();
        TcpListener listener;
        Peer server;
        CancellationTokenSource cancellation;
        string localName;
        int nextId;
        int localId;

        public void Tick()
        {
            if (IsConnecting && DateTime.UtcNow > connectDeadline)
            {
                CloseTransport(); Error = "Хост не ответил. Проверь IP и сеть Wi-Fi."; Changed?.Invoke();
            }
            while (true)
            {
                Action action;
                lock (mainThread)
                {
                    if (mainThread.Count == 0) break;
                    action = mainThread.Dequeue();
                }
                action();
            }
        }

        void Post(Action action)
        {
            lock (mainThread) mainThread.Enqueue(action);
        }

        public void Host(string playerName)
        {
            Close();
            localName = Clean(playerName);
            RoomCode = UnityEngine.Random.Range(100000, 999999).ToString();
            try
            {
                listener = new TcpListener(IPAddress.Any, Port);
                listener.Start(MaxPlayers);
                cancellation = new CancellationTokenSource();
                IsHost = IsConnected = true;
                localId = ++nextId;
                Players.Add(new LobbyPlayer(localId, localName, true));
                Changed?.Invoke();
                AcceptLoop(cancellation.Token);
            }
            catch (Exception e) { Error = "Не удалось открыть порт: " + e.Message; CloseTransport(); Changed?.Invoke(); }
        }

        public void Join(string address, string code, string playerName)
        {
            Close();
            localName = Clean(playerName);
            code = (code ?? "").Trim();
            if (code.Length != 6 || !int.TryParse(code, out _)) { Error = "Код комнаты должен содержать 6 цифр"; Changed?.Invoke(); return; }
            if (string.IsNullOrWhiteSpace(address)) { Error = "Введите IP адрес хоста"; Changed?.Invoke(); return; }
            cancellation = new CancellationTokenSource();
            RoomCode = code;
            IsConnecting = true;
            connectDeadline = DateTime.UtcNow.AddSeconds(10);
            Changed?.Invoke();
            var token = cancellation.Token;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var client = new TcpClient();
                    var result = client.BeginConnect(address.Trim(), Port, null, null);
                    if (!result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(6))) { client.Close(); throw new TimeoutException("Время подключения истекло"); }
                    client.EndConnect(result);
                    if (token.IsCancellationRequested) { client.Close(); return; }
                    var peer = new Peer(client);
                    Post(() => { if (token.IsCancellationRequested) { peer.Close(); return; } server = peer; Send(peer, "HELLO|" + code + "|" + localName); ReadLoop(peer, token); });
                }
                catch (Exception e) { Post(() => { if (!token.IsCancellationRequested) { CloseTransport(); Error = "Подключение: " + e.Message; Changed?.Invoke(); } }); }
            });
        }

        async void AcceptLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync();
                    if (token.IsCancellationRequested) { client.Close(); break; }
                    var peer = new Peer(client);
                    Post(() =>
                    {
                        if (token.IsCancellationRequested) { peer.Close(); return; }
                        peers.Add(peer);
                        ReadLoop(peer, token);
                    });
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception e) { if (!token.IsCancellationRequested) Post(() => { Error = e.Message; Changed?.Invoke(); }); }
            }
        }

        async void ReadLoop(Peer peer, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var line = await peer.Reader.ReadLineAsync();
                    if (line == null) break;
                    Post(() => { if (!token.IsCancellationRequested) Receive(peer, line); });
                }
            }
            catch (Exception) { /* A closed socket is handled as a disconnect below. */ }
            Post(() => { if (!token.IsCancellationRequested) Disconnect(peer); });
        }

        void Receive(Peer peer, string line)
        {
            var parts = line.Split('|');
            if (IsHost)
            {
                if (parts[0] == "HELLO" && parts.Length == 3 && peer.Id == 0)
                {
                    if (parts[1] != RoomCode || Players.Count >= MaxPlayers || Started)
                    {
                        Send(peer, "REJECT|" + (parts[1] != RoomCode ? "Неверный код комнаты" : "Комната недоступна"));
                        peer.Close(); return;
                    }
                    peer.Id = ++nextId;
                    Players.Add(new LobbyPlayer(peer.Id, Clean(parts[2]), false));
                    Send(peer, "WELCOME|" + peer.Id);
                    BroadcastState();
                }
                else if (parts[0] == "READY" && peer.Id != 0 && parts.Length == 2)
                {
                    var player = Players.Find(p => p.Id == peer.Id);
                    if (player != null) { player.Ready = parts[1] == "1"; BroadcastState(); }
                }
            }
            else
            {
                if (parts[0] == "WELCOME" && parts.Length == 2 && int.TryParse(parts[1], out var id)) { localId = id; IsConnecting = false; IsConnected = true; Error = ""; Changed?.Invoke(); }
                else if (parts[0] == "REJECT" && parts.Length == 2) { Error = parts[1]; CloseTransport(); Changed?.Invoke(); }
                else if (parts[0] == "STATE" && parts.Length >= 2)
                {
                    Players.Clear();
                    for (int i = 1; i < parts.Length; i++)
                    {
                        var fields = parts[i].Split(',');
                        if (fields.Length == 3 && int.TryParse(fields[0], out var playerId))
                            Players.Add(new LobbyPlayer(playerId, Decode(fields[1]), fields[2] == "1"));
                    }
                    Changed?.Invoke();
                }
                else if (parts[0] == "START") { Started = true; MatchStarted?.Invoke(); Changed?.Invoke(); }
            }
        }

        public void SetReady(bool ready)
        {
            if (!IsConnected || Started) return;
            if (IsHost) { Players[0].Ready = ready; BroadcastState(); }
            else if (server != null) Send(server, "READY|" + (ready ? "1" : "0"));
        }

        public bool CanStart
        {
            get { return IsHost && !Started && Players.Count >= 2 && Players.TrueForAll(p => p.Ready); }
        }

        public void StartMatch()
        {
            if (!CanStart) return;
            Started = true;
            foreach (var peer in peers) if (peer.Id != 0) Send(peer, "START");
            MatchStarted?.Invoke(); Changed?.Invoke();
        }

        void BroadcastState()
        {
            var data = new StringBuilder("STATE");
            foreach (var player in Players) data.Append('|').Append(player.Id).Append(',').Append(Encode(player.Name)).Append(',').Append(player.Ready ? '1' : '0');
            foreach (var peer in peers) if (peer.Id != 0) Send(peer, data.ToString());
            Changed?.Invoke();
        }

        void Disconnect(Peer peer)
        {
            peer.Close();
            if (IsHost)
            {
                peers.Remove(peer);
                if (peer.Id != 0) { Players.RemoveAll(p => p.Id == peer.Id); BroadcastState(); }
            }
            else if (peer == server) { CloseTransport(); Error = "Соединение с хостом потеряно"; Changed?.Invoke(); }
        }

        static void Send(Peer peer, string message)
        {
            try { lock (peer.Writer) { peer.Writer.WriteLine(message); peer.Writer.Flush(); } }
            catch (Exception) { peer.Close(); }
        }

        static string Clean(string value)
        {
            value = (value ?? "").Trim().Replace("|", "").Replace("\n", "").Replace("\r", "");
            return value.Length == 0 ? "Игрок" : value.Substring(0, Math.Min(value.Length, 20));
        }
        static string Encode(string value) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(value)); }
        static string Decode(string value) { try { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); } catch { return "Игрок"; } }

        public void Close()
        {
            CloseTransport(); Players.Clear(); RoomCode = Error = ""; Started = false; IsHost = false; nextId = localId = 0; Changed?.Invoke();
        }
        void CloseTransport()
        {
            cancellation?.Cancel(); listener?.Stop(); listener = null;
            server?.Close(); server = null;
            foreach (var peer in peers) peer.Close();
            peers.Clear(); IsConnected = false; IsConnecting = false;
        }
        public void Dispose() { Close(); }

        public sealed class LobbyPlayer
        {
            public readonly int Id;
            public readonly string Name;
            public bool Ready;
            public LobbyPlayer(int id, string name, bool ready) { Id = id; Name = name; Ready = ready; }
        }

        sealed class Peer
        {
            public int Id;
            public readonly StreamReader Reader;
            public readonly StreamWriter Writer;
            readonly TcpClient client;
            public Peer(TcpClient client)
            {
                this.client = client;
                client.NoDelay = true;
                var stream = client.GetStream();
                Reader = new StreamReader(stream, Encoding.UTF8);
                Writer = new StreamWriter(stream, new UTF8Encoding(false));
            }
            public void Close() { client.Close(); }
        }
    }
}
