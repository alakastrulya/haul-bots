using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

namespace HaulBots.Networking
{
    public enum CrewPingKind { ComeHere, Danger, NeedHelp }
    public enum CrewState { Playing, Extracted, Down }

    /// <summary>What one crew member last reported during a parallel shift.</summary>
    public sealed class CrewStatus
    {
        public Vector2 Position;
        public int Banked;
        public CrewState State;
        public float ReceivedAt;
    }

    // Prototype direct-connect lobby. All public events are raised by Tick on Unity's main thread.
    public sealed class LobbyService : IDisposable
    {
        public const int Port = 27777;
        public const int MaxPlayers = 4;
        // Parallel shift: every phone builds the same floor from the captain's seed.
        public const int RaceFloor = 3;
        // Bumped whenever shift messages change: phones with different builds are refused at the door
        // instead of desyncing in the middle of a shift.
        public const string Protocol = "hb-coop-3";
        const float CrewBroadcastInterval = .125f;
        public event Action Changed;
        public event Action MatchStarted;
        public event Action<string, CrewPingKind> CrewPingReceived;
        /// <summary>Shared-loot traffic during a shift: (sender player id, payload). Raised on the main thread.</summary>
        public event Action<int, string> ShiftMessage;
        readonly Dictionary<int, float> lastCrewPing = new Dictionary<int, float>();
        float nextCrewPing;

        public string RoomCode { get; private set; } = "";
        string error = "";
        public string Error { get => LobbyText.Get(error); private set => error = value; }
        public string LastErrorDetail { get; private set; } = "";
        public bool IsInternet { get; private set; }
        RelayLobbyTransport relay;
        readonly Dictionary<int, Peer> relayPeers = new Dictionary<int, Peer>();
        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }
        public bool IsConnecting { get; private set; }
        public bool LocalReady => Players.Exists(p => p.Id == localId && p.Ready);
        DateTime connectDeadline;
        public bool Started { get; private set; }
        public readonly List<LobbyPlayer> Players = new List<LobbyPlayer>();
        /// <summary>Latest status of every crew member in the parallel shift, by player id.</summary>
        public readonly Dictionary<int, CrewStatus> Crew = new Dictionary<int, CrewStatus>();
        public int LocalId => localId;
        int sharedSeed, sharedFloor;
        float nextCrewBroadcast;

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
            relay?.Tick();
            if (IsHost && Started && Crew.Count > 0 && Time.unscaledTime >= nextCrewBroadcast)
            {
                nextCrewBroadcast = Time.unscaledTime + CrewBroadcastInterval;
                BroadcastCrew();
            }
            if (IsConnecting && DateTime.UtcNow > connectDeadline)
            {
                CloseTransport(); Error = IsInternet ? "Время подключения истекло. Попробуй ещё раз." : "Хост не ответил. Проверь IP и сеть Wi-Fi."; Changed?.Invoke();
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
            catch (Exception e) { LastErrorDetail = e.Message; Error = "Не удалось создать комнату. Попробуй ещё раз."; CloseTransport(); Changed?.Invoke(); }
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
                    Post(() => { if (token.IsCancellationRequested) { peer.Close(); return; } server = peer; Send(peer, "HELLO|" + code + "|" + localName + "|" + Protocol); ReadLoop(peer, token); });
                }
                catch (Exception e) { Post(() => { if (!token.IsCancellationRequested) { CloseTransport(); LastErrorDetail = e.Message; Error = "Подключение не удалось. Проверь адрес и сеть."; Changed?.Invoke(); } }); }
            });
        }

        public void HostInternet(string playerName) => ConnectInternet(true, "", playerName);
        public void JoinInternet(string code, string playerName) => ConnectInternet(false, code, playerName);

        async void ConnectInternet(bool host, string code, string playerName)
        {
            Close();
            IsInternet = true;
            code = (code ?? "").Trim().ToUpperInvariant();
            if (!host && (code.Length < 4 || code.Length > 12 || !Array.TrueForAll(code.ToCharArray(), c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9')))
            { Error = "Введите код интернет-комнаты"; Changed?.Invoke(); return; }
            localName = Clean(playerName);
            cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            IsHost = host; IsConnecting = true;
            connectDeadline = DateTime.UtcNow.AddSeconds(35);
            Changed?.Invoke();
            try
            {
                await RelayLobbyTransport.Authenticate();
                if (token.IsCancellationRequested) return;
                Unity.Networking.Transport.Relay.RelayServerData data;
                if (host)
                {
                    var allocation = await RelayLobbyTransport.Request(() => RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1), token);
                    if (token.IsCancellationRequested) return;
                    var allocatedCode = await RelayLobbyTransport.Request(() => RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId), token);
                    if (token.IsCancellationRequested) return;
                    RoomCode = allocatedCode;
                    data = allocation.ToRelayServerData("dtls");
                }
                else
                {
                    var allocation = await RelayLobbyTransport.Request(() => RelayService.Instance.JoinAllocationAsync(code), token);
                    if (token.IsCancellationRequested) return;
                    RoomCode = code;
                    data = allocation.ToRelayServerData("dtls");
                }
                var transport = new RelayLobbyTransport(data, host);
                relay = transport;
                transport.Bound += () => Post(() =>
                {
                    if (token.IsCancellationRequested || !host) return;
                    localId = ++nextId;
                    Players.Add(new LobbyPlayer(localId, localName, true));
                    IsConnecting = false; IsConnected = true; Changed?.Invoke();
                });
                transport.Connected += id => Post(() =>
                {
                    if (token.IsCancellationRequested) return;
                    var peer = new Peer(message => transport.Send(id, message), message => transport.SendUnreliable(id, message), () => transport.Close(id));
                    relayPeers[id] = peer;
                    if (host) peers.Add(peer);
                    else { server = peer; Send(peer, "HELLO|" + RoomCode + "|" + localName + "|" + Protocol); }
                });
                transport.Received += (id, message) => Post(() =>
                {
                    if (!token.IsCancellationRequested && relayPeers.TryGetValue(id, out var peer)) Receive(peer, message);
                });
                transport.Disconnected += id => Post(() =>
                {
                    if (!token.IsCancellationRequested && relayPeers.TryGetValue(id, out var peer))
                    { relayPeers.Remove(id); Disconnect(peer); }
                });
                transport.Failed += () => Post(() =>
                {
                    if (token.IsCancellationRequested) return;
                    CloseTransport(); Error = "Соединение с хостом потеряно"; Changed?.Invoke();
                });
            }
            catch (Exception e)
            {
                if (token.IsCancellationRequested) return;
                LastErrorDetail = e.ToString();
                CloseTransport();
                var reason = e is RelayServiceException relayError ? relayError.Reason : RelayExceptionReason.Unknown;
                Error = reason == RelayExceptionReason.JoinCodeNotFound || reason == RelayExceptionReason.EntityNotFound || reason == RelayExceptionReason.AllocationNotFound
                    ? "Интернет-комната не найдена. Проверь код."
                    : reason == RelayExceptionReason.InactiveProject || reason == RelayExceptionReason.Forbidden
                        ? "Настрой Relay в Unity Services для этого проекта."
                        : "Интернет-сервис недоступен. Проверь соединение и попробуй снова.";
                Changed?.Invoke();
            }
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
                catch (Exception e) { if (!token.IsCancellationRequested) Post(() => { LastErrorDetail = e.Message; Error = "Подключение не удалось. Проверь адрес и сеть."; Changed?.Invoke(); }); }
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
            if (Started && TryReceiveShift(peer, line)) return;
            var parts = line.Split('|');
            if (IsHost)
            {
                if (parts[0] == "HELLO" && peer.Id == 0 && (parts.Length != 4 || parts[3] != Protocol))
                {
                    Send(peer, "REJECT|version");
                    peer.Close(); return;
                }
                if (parts[0] == "HELLO" && parts.Length == 4 && peer.Id == 0)
                {
                    if (parts[1] != RoomCode || Players.Count >= MaxPlayers || Started)
                    {
                        Send(peer, "REJECT|" + (parts[1] != RoomCode ? "bad_code" : "unavailable"));
                        peer.Close(); return;
                    }
                    peer.Id = ++nextId;
                    Players.Add(new LobbyPlayer(peer.Id, Clean(parts[2]), false));
                    Send(peer, "WELCOME|" + peer.Id);
                    BroadcastState();
                }
                else if (parts[0] == "CREW_PING" && parts.Length == 2 && Started && peer.Id != 0 &&
                    TryReadPingKind(parts[1], out CrewPingKind requestedKind))
                {
                    RelayCrewPing(peer.Id, requestedKind);
                }
                else if (parts[0] == "P" && parts.Length == 5 && Started && peer.Id != 0 &&
                    TryReadStatus(parts[1], parts[2], parts[3], parts[4], out var status))
                {
                    StoreCrew(peer.Id, status);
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
                else if (parts[0] == "REJECT" && parts.Length == 2) { Error = parts[1] == "bad_code" ? "Неверный код комнаты" : parts[1] == "version" ? "У игроков разные версии игры — установите одну сборку" : "Комната недоступна"; CloseTransport(); Changed?.Invoke(); }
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
                else if (parts[0] == "CREW_PING" && parts.Length == 3 && Started &&
                    int.TryParse(parts[1], out int senderId) && TryReadPingKind(parts[2], out CrewPingKind receivedKind))
                {
                    ReceiveCrewPing(senderId, receivedKind);
                }
                else if (parts[0] == "PS" && parts.Length >= 2 && Started)
                {
                    for (int i = 1; i < parts.Length; i++)
                    {
                        var fields = parts[i].Split(',');
                        if (fields.Length == 5 && int.TryParse(fields[0], out int crewId) &&
                            TryReadStatus(fields[1], fields[2], fields[3], fields[4], out var crewStatus))
                            StoreCrew(crewId, crewStatus);
                    }
                }
                else if (parts[0] == "START" && !Started)
                {
                    if (parts.Length == 3 && int.TryParse(parts[1], out int seed) && int.TryParse(parts[2], out int floor))
                    { sharedSeed = seed; sharedFloor = floor; }
                    Started = true; MatchStarted?.Invoke(); Changed?.Invoke();
                }
            }
        }

        public bool SendCrewPing(CrewPingKind kind)
        {
            if (!Started || !IsConnected || !Enum.IsDefined(typeof(CrewPingKind), kind) || Time.unscaledTime < nextCrewPing)
                return false;

            nextCrewPing = Time.unscaledTime + 1.5f;
            if (IsHost)
                RelayCrewPing(localId, kind);
            else if (server != null)
                Send(server, "CREW_PING|" + (int)kind);
            else
                return false;

            return true;
        }

        static bool TryReadPingKind(string text, out CrewPingKind kind)
        {
            bool parsed = int.TryParse(text, out int value);
            kind = (CrewPingKind)value;
            return parsed && Enum.IsDefined(typeof(CrewPingKind), kind);
        }

        void RelayCrewPing(int senderId, CrewPingKind kind)
        {
            if (!Players.Exists(player => player.Id == senderId))
                return;

            float now = Time.unscaledTime;
            if (lastCrewPing.TryGetValue(senderId, out float previous) && now - previous < 1.25f)
                return;

            lastCrewPing[senderId] = now;
            foreach (var recipient in peers)
                if (recipient.Id != 0 && recipient.Id != senderId)
                    Send(recipient, "CREW_PING|" + senderId + "|" + (int)kind);

            if (senderId != localId)
                ReceiveCrewPing(senderId, kind);
        }

        void ReceiveCrewPing(int senderId, CrewPingKind kind)
        {
            var sender = Players.Find(player => player.Id == senderId);
            if (sender != null && senderId != localId)
                CrewPingReceived?.Invoke(sender.Name, kind);
        }

        /// <summary>
        /// Gives the shift scene the captain's seed and floor once, so every phone builds the same floor.
        /// Later floors of the same session use the player's own campaign again.
        /// </summary>
        public bool TryTakeSharedFloor(out int seed, out int floor)
        {
            seed = sharedSeed; floor = sharedFloor;
            if (!Started || sharedSeed == 0) return false;
            sharedSeed = 0;
            return true;
        }

        /// <summary>
        /// Sends shared-shift data (loot grabs, drops, deposits, item positions) to everyone else in the room.
        /// Reliable messages must arrive (events); unreliable ones are positions that the next update replaces.
        /// The captain relays: client -> "SR|payload" / "SF|payload", captain -> others "SR|sender|payload".
        /// </summary>
        public void SendShift(string payload, bool reliable)
        {
            if (!Started || !IsConnected || string.IsNullOrEmpty(payload) || payload.IndexOf('\n') >= 0) return;
            string kind = reliable ? "SR" : "SF";
            if (IsHost) RelayShift(localId, kind, payload, null);
            else if (server != null)
            {
                if (reliable) Send(server, kind + "|" + payload);
                else SendFast(server, kind + "|" + payload);
            }
        }

        bool TryReceiveShift(Peer peer, string line)
        {
            if (line.Length < 3 || line[0] != 'S' || (line[1] != 'R' && line[1] != 'F') || line[2] != '|') return false;
            string kind = line.Substring(0, 2);
            if (IsHost)
            {
                if (peer.Id == 0) return true;
                RelayShift(peer.Id, kind, line.Substring(3), peer);
                return true;
            }
            int bar = line.IndexOf('|', 3);
            if (bar > 3 && int.TryParse(line.Substring(3, bar - 3), out int sender) && sender != localId)
                ShiftMessage?.Invoke(sender, line.Substring(bar + 1));
            return true;
        }

        void RelayShift(int sender, string kind, string payload, Peer from)
        {
            string message = kind + "|" + sender + "|" + payload;
            foreach (var recipient in peers)
            {
                if (recipient.Id == 0 || recipient == from) continue;
                if (kind == "SR") Send(recipient, message);
                else SendFast(recipient, message);
            }
            if (sender != localId) ShiftMessage?.Invoke(sender, payload);
        }

        /// <summary>Reports this phone's robot to the crew. Call a few times per second during the shift.</summary>
        public void SendCrewStatus(Vector2 position, int banked, CrewState state)
        {
            if (!Started || !IsConnected) return;
            var status = new CrewStatus { Position = position, Banked = banked, State = state };
            if (IsHost) StoreCrew(localId, status);
            else if (server != null)
                SendFast(server, "P|" + Number(position.x) + "|" + Number(position.y) + "|" + banked + "|" + (int)state);
        }

        void StoreCrew(int id, CrewStatus status)
        {
            if (!Players.Exists(player => player.Id == id)) return;
            status.ReceivedAt = Time.unscaledTime;
            Crew[id] = status;
        }

        // Positions change many times a second, so they go unreliable: a lost update is replaced by the next one.
        void BroadcastCrew()
        {
            var data = new StringBuilder("PS");
            foreach (var pair in Crew)
                data.Append('|').Append(pair.Key).Append(',').Append(Number(pair.Value.Position.x)).Append(',')
                    .Append(Number(pair.Value.Position.y)).Append(',').Append(pair.Value.Banked).Append(',').Append((int)pair.Value.State);
            string message = data.ToString();
            foreach (var peer in peers) if (peer.Id != 0) SendFast(peer, message);
        }

        static string Number(float value) => value.ToString("F2", CultureInfo.InvariantCulture);

        static bool TryReadStatus(string x, string y, string banked, string state, out CrewStatus status)
        {
            status = null;
            if (!float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out float px) ||
                !float.TryParse(y, NumberStyles.Float, CultureInfo.InvariantCulture, out float py) ||
                !int.TryParse(banked, out int money) || !int.TryParse(state, out int crewState) ||
                !Enum.IsDefined(typeof(CrewState), crewState) || float.IsNaN(px) || float.IsNaN(py))
                return false;
            status = new CrewStatus { Position = new Vector2(px, py), Banked = money, State = (CrewState)crewState };
            return true;
        }

        /// <summary>
        /// Ends this phone's part of the parallel shift and keeps the room open, so the crew can ready up
        /// and the captain can start another shift. Every phone calls it when it comes back to the menu.
        /// </summary>
        public void ReturnToRoom()
        {
            if (!Started) return;
            Started = false;
            sharedSeed = sharedFloor = 0;
            Crew.Clear();
            nextCrewBroadcast = 0f;
            if (IsHost)
            {
                foreach (var player in Players) player.Ready = false;
                BroadcastState();
            }
            else
            {
                var me = Players.Find(player => player.Id == localId);
                if (me != null) me.Ready = false;
                if (server != null) Send(server, "READY|0");
                Changed?.Invoke();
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
            sharedSeed = UnityEngine.Random.Range(1, int.MaxValue);
            sharedFloor = RaceFloor;
            foreach (var peer in peers) if (peer.Id != 0) Send(peer, "START|" + sharedSeed + "|" + sharedFloor);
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
                if (peer.Id != 0) { Players.RemoveAll(p => p.Id == peer.Id); Crew.Remove(peer.Id); BroadcastState(); }
            }
            else if (peer == server) { CloseTransport(); Error = "Соединение с хостом потеряно"; Changed?.Invoke(); }
        }

        static void Send(Peer peer, string message)
        {
            try { peer.Send(message); }
            catch (Exception) { peer.Close(); }
        }
        // A failed fast send only drops that update; it never closes the connection.
        static void SendFast(Peer peer, string message)
        {
            try { peer.SendFast(message); }
            catch (Exception) { }
        }

        static string Clean(string value)
        {
            value = (value ?? "").Trim().Replace("|", "").Replace("\n", "").Replace("\r", "");
            return value.Length == 0 ? "Player" : value.Substring(0, Math.Min(value.Length, 20));
        }
        static string Encode(string value) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(value)); }
        static string Decode(string value) { try { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); } catch { return "Player"; } }

        public void Close()
        {
            lastCrewPing.Clear();
            nextCrewPing = 0f;
            Crew.Clear(); sharedSeed = sharedFloor = 0; nextCrewBroadcast = 0f;
            CloseTransport(); Players.Clear(); RoomCode = Error = LastErrorDetail = ""; IsInternet = false; Started = false; IsHost = false; nextId = localId = 0; Changed?.Invoke();
        }
        void CloseTransport()
        {
            cancellation?.Cancel(); cancellation?.Dispose(); cancellation = null; listener?.Stop(); listener = null;
            server?.Close(); server = null;
            foreach (var peer in peers) peer.Close();
            peers.Clear(); relay?.Dispose(); relay = null; relayPeers.Clear(); IsConnected = false; IsConnecting = false;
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
            readonly Action<string> relaySend;
            readonly Action<string> relaySendFast;
            readonly Action relayClose;
            public Peer(Action<string> send, Action<string> sendFast, Action close) { relaySend = send; relaySendFast = sendFast; relayClose = close; }
            public void Send(string message)
            {
                if (relaySend != null) { relaySend(message); return; }
                lock (Writer) { Writer.WriteLine(message); Writer.Flush(); }
            }
            public void SendFast(string message)
            {
                if (relaySendFast != null) relaySendFast(message);
                else Send(message);
            }
            public Peer(TcpClient client)
            {
                this.client = client;
                client.NoDelay = true;
                var stream = client.GetStream();
                Reader = new StreamReader(stream, Encoding.UTF8);
                Writer = new StreamWriter(stream, new UTF8Encoding(false));
            }
            public void Close() { if (relayClose != null) relayClose(); else client.Close(); }
        }
    }
}
