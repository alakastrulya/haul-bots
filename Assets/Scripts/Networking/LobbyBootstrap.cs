using UnityEngine;

namespace HaulBots.Networking
{
    // Temporary UI so the lobby can be tried in the existing SampleScene.
    public sealed class LobbyBootstrap : MonoBehaviour
    {
        public static LobbyService Lobby { get; private set; }
        string playerName = "Игрок";
        string address = "127.0.0.1";
        string code = "";
        string localAddress = "";
        bool ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindFirstObjectByType<LobbyBootstrap>() != null) return;
            var host = new GameObject("Haul Bots Lobby");
            DontDestroyOnLoad(host);
            host.AddComponent<LobbyBootstrap>();
        }

        void Awake()
        {
            Lobby = new LobbyService();
            localAddress = GetLocalAddress();
        }

        void Update() { Lobby?.Tick(); }
        void OnDestroy() { Lobby?.Dispose(); Lobby = null; }

        void OnGUI()
        {
            var width = Mathf.Min(Screen.width - 24, 440);
            GUILayout.BeginArea(new Rect(12, 12, width, Screen.height - 24), GUI.skin.box);
            GUILayout.Label("HAUL BOTS | Сетевое лобби");
            if (!Lobby.IsConnected)
            {
                GUILayout.Label("Имя");
                playerName = GUILayout.TextField(playerName, 20);
                if (GUILayout.Button("Создать комнату")) { Lobby.Host(playerName); ready = true; }
                GUILayout.Label("IP хоста");
                address = GUILayout.TextField(address);
                GUILayout.Label("Код комнаты (6 цифр)");
                code = GUILayout.TextField(code, 6);
                if (GUILayout.Button("Присоединиться")) Lobby.Join(address, code, playerName);
                if (!string.IsNullOrEmpty(Lobby.Error)) GUILayout.Label(Lobby.Error);
            }
            else
            {
                GUILayout.Label("Код: " + Lobby.RoomCode);
                if (Lobby.IsHost) GUILayout.Label("IP в локальной сети: " + localAddress + " | порт " + LobbyService.Port);
                GUILayout.Label("Игроки (" + Lobby.Players.Count + "/4):");
                foreach (var player in Lobby.Players)
                    GUILayout.Label(player.Name + (player.Ready ? "  ✓ готов" : "  ожидает"));
                if (!Lobby.Started)
                {
                    if (GUILayout.Button(ready ? "Отменить готовность" : "Готов")) { ready = !ready; Lobby.SetReady(ready); }
                    if (Lobby.IsHost)
                    {
                        GUI.enabled = Lobby.CanStart;
                        if (GUILayout.Button("Начать игру")) Lobby.StartMatch();
                        GUI.enabled = true;
                        if (!Lobby.CanStart) GUILayout.Label("Нужно 2–4 готовых игрока");
                    }
                }
                else GUILayout.Label("Матч начат. Сцена игры будет подключена командой.");
                if (GUILayout.Button("Выйти из комнаты")) { Lobby.Close(); ready = false; }
            }
            GUILayout.EndArea();
        }

        static string GetLocalAddress()
        {
            try
            {
                foreach (var ip in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(ip)) return ip.ToString();
            }
            catch (System.Exception) { }
            return "неизвестен";
        }
    }
}
