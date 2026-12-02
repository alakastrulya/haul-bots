using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace HaulBots.Networking
{
    /// <summary>Touch-capable lobby UI. Gameplay subscribes to Lobby.MatchStarted.</summary>
    public sealed class LobbyBootstrap : MonoBehaviour
    {
        public static LobbyService Lobby { get; private set; }
        static readonly Color Ink = Hex("121622"), Panel = Hex("202838"), Muted = Hex("94A4BB"), Mint = Hex("79E2CA"), Gold = Hex("F8C971"), White = Hex("F1F5FA");
        RectTransform root;
        Font font;
        bool dirty = true, joinPage, internet;
        bool Portrait => Screen.height > Screen.width;
        string playerName = "", address = "", code = "", notice = "";
        int lastWidth, lastHeight;
        Rect lastSafe;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { Lobby = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindFirstObjectByType<LobbyBootstrap>() != null) return;
            var go = new GameObject("Haul Bots Lobby");
            DontDestroyOnLoad(go);
            go.AddComponent<LobbyBootstrap>();
        }
        void Awake()
        {
            Application.runInBackground = true;
            LobbyText.Load();
            internet = PlayerPrefs.GetInt("HaulBots.Internet", 0) == 1;
            Lobby = new LobbyService();
            Lobby.Changed += Changed;
            playerName = PlayerPrefs.GetString("HaulBots.PlayerName", "Бот-01");
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            gameObject.AddComponent<GraphicRaycaster>();
            // Screen pixels -> a centered design fitted inside the device safe area.
            var bg = Box(transform, "Backdrop", 0, 0, 1, 1, Ink);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
            root = Rect(transform, "Lobby UI", 0, 0, 1400, 850);
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.pivot = new Vector2(.5f, .5f);
            var events = FindFirstObjectByType<EventSystem>();
            if (events == null)
            {
                var eventObject = new GameObject("Lobby EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventObject.transform.SetParent(transform, false);
            }
            else if (events.GetComponent<InputSystemUIInputModule>() == null)
            {
                foreach (var old in events.GetComponents<BaseInputModule>()) old.enabled = false;
                events.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }
        void Changed() { dirty = true; }
        void OnEnable()
        {
            if (Lobby == null) { Lobby = new LobbyService(); Lobby.Changed += Changed; dirty = true; }
        }
        void Update() { Lobby?.Tick(); }
        void LateUpdate()
        {
            if (root == null || Lobby == null) return;
            if (lastWidth != Screen.width || lastHeight != Screen.height || lastSafe != Screen.safeArea)
            {
                lastWidth = Screen.width; lastHeight = Screen.height; lastSafe = Screen.safeArea;
                root.sizeDelta = Portrait ? new Vector2(900, 1200) : new Vector2(1400, 850);
                root.localScale = Vector3.one * Mathf.Min(lastSafe.width / (Portrait ? 940f : 1440f), lastSafe.height / (Portrait ? 1240f : 890f));
                dirty = true;
                root.anchoredPosition = lastSafe.center - new Vector2(Screen.width, Screen.height) * .5f;
            }
            if (dirty) { dirty = false; Draw(); }
        }
        void OnDisable() { if (Lobby != null) { Lobby.Changed -= Changed; Lobby.Dispose(); Lobby = null; } }
        void SaveName()
        {
            playerName = playerName.Trim();
            if (playerName.Length == 0) playerName = "Бот-01";
            PlayerPrefs.SetString("HaulBots.PlayerName", playerName);
        }
        void Draw()
        {
            foreach (Transform child in root) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            Label(root, "STAR STUDIO  /  CO-OP EXTRACTION", 20, 10, 800, 25, 18, Muted);
            Label(root, "HAUL BOTS", 20, 38, 750, 78, 64, White, true);
            Label(root, T("Собери команду. Забери ценности. Вернись целым."), 24, 122, 950, 40, 23, Muted);
            string[] languages = { "RU", "EN", "ҚАЗ" };
            for (int i = 0; i < languages.Length; i++)
            {
                var language = (LobbyLanguage)i;
                Button(root, "Language" + i, languages[i], (Portrait ? 614 : 1094) + i * 92, 48, 84, 56,
                    LobbyText.Language == language ? Mint : Muted, () => { LobbyText.Set(language); dirty = true; });
            }
            var left = Frame(root, "Crew bay", 20, 185, Portrait ? 856 : 480, Portrait ? 300 : 610);
            if (Portrait)
            {
                Hangar(left, 24, 22);
                Label(left, T("ТВОЙ БОТ"), 480, 24, 350, 30, 20, Mint, true);
                Label(left, T("Большая\nдобыча ждёт."), 480, 64, 350, 94, 34, White, true);
                Label(left, T("Позывной"), 480, 173, 350, 30, 20, Muted);
                if (Lobby.IsConnected || Lobby.IsConnecting) Label(left, playerName, 480, 214, 350, 62, 27, Mint, true);
                else Field(left, "PlayerName", playerName, T("Позывной"), 480, 214, 350, 62, 20, v => playerName = v);
            }
            else
            {
                Label(left, T("01   /   ГРУЗОВОЙ ОТСЕК"), 26, 20, 430, 35, 20, Mint, true);
                Hangar(left);
                Label(left, T("Маленькие боты.\nБольшая добыча."), 28, 355, 420, 92, 36, White, true);
                Label(left, T("Твой позывной"), 28, 466, 420, 30, 20, Muted);
                if (Lobby.IsConnected || Lobby.IsConnecting) Label(left, playerName, 28, 507, 420, 65, 28, Mint, true);
                else Field(left, "PlayerName", playerName, T("Позывной"), 28, 506, 424, 66, 20, v => playerName = v);
            }
            var content = Frame(root, "Lobby panel", Portrait ? 20 : 524, Portrait ? 510 : 185, 856, 610);
            if (Lobby.IsConnected) Room(content);
            else if (joinPage) Join(content);
            else Home(content);
            string status = !string.IsNullOrEmpty(Lobby.Error) ? Lobby.Error : Lobby.IsConnecting ? T(Lobby.IsHost ? "Создаём комнату…" : "Подключаемся…") : T(notice);
            Label(root, status, 24, Portrait ? 1130 : 801, Portrait ? 850 : 1350, 65, 21, string.IsNullOrEmpty(Lobby.Error) ? Mint : Gold);
        }
        void Home(RectTransform p)
        {
            Label(p, T("02   /   НАЧАЛО СМЕНЫ"), 32, 24, 790, 32, 20, Muted, true);
            Label(p, T("Работа лучше в команде"), 32, 77, 790, 65, 42, White, true);
            Label(p, T("Открой отсек для друзей или присоединись к их экипажу."), 32, 151, 790, 52, 23, Muted);
            var a = Frame(p, "Create card", 32, 225, 380, 246);
            Label(a, T("01  /  КАПИТАН"), 22, 16, 336, 30, 19, Mint, true);
            Label(a, T("Твоя команда"), 22, 65, 336, 47, 30, White, true);
            Label(a, T("Пригласи до трёх друзей"), 22, 120, 336, 36, 21, Muted);
            Button(a, "CreateRoom", T(Lobby.IsConnecting ? "Отмена" : "Создать комнату"), 18, 170, 344, 60, Mint, () => { SaveName(); notice = ""; if (Lobby.IsConnecting) Lobby.Close(); else if (internet) Lobby.HostInternet(playerName); else Lobby.Host(playerName); });
            var b = Frame(p, "Join card", 440, 225, 384, 246);
            Label(b, T("02  /  ЭКИПАЖ"), 22, 16, 340, 30, 19, Gold, true);
            Label(b, T("Тебя уже ждут"), 22, 65, 340, 47, 30, White, true);
            Label(b, T("Подключись к друзьям"), 22, 120, 340, 36, 21, Muted);
            var joinButton = Button(b, "OpenJoin", T("Ввести код"), 18, 170, 348, 60, Gold, () => { joinPage = true; notice = ""; dirty = true; });
            joinButton.interactable = !Lobby.IsConnecting;
            var lan = Button(p, "ModeLAN", T("ЛОКАЛЬНАЯ СЕТЬ"), 32, 490, 380, 52, internet ? Muted : Mint, () => SetMode(false));
            var online = Button(p, "ModeOnline", T("ИНТЕРНЕТ"), 440, 490, 384, 52, internet ? Mint : Muted, () => SetMode(true));
            lan.interactable = online.interactable = !Lobby.IsConnecting;
            Label(p, T(internet ? "Играй с друзьями из любой сети по коду комнаты." : "Подключите устройства к одной сети Wi-Fi."), 32, 548, 790, 50, 22, Muted);
        }
        void SetMode(bool value)
        {
            internet = value; code = ""; notice = "";
            Lobby.Close(); PlayerPrefs.SetInt("HaulBots.Internet", value ? 1 : 0); dirty = true;
        }
        void Join(RectTransform p)
        {
            Label(p, T("02   /   ПОДКЛЮЧЕНИЕ"), 32, 24, 790, 32, 20, Muted, true);
            Label(p, T("Найди свой экипаж"), 32, 77, 790, 65, 42, White, true);
            Label(p, T(internet ? "Попроси у капитана код интернет-комнаты." : "Попроси у капитана IP и код из его лобби."), 32, 150, 790, 40, 23, Muted);
            if (!internet)
            {
                Label(p, T("IP капитана"), 32, 216, 790, 30, 21, Muted);
                Field(p, "HostAddress", address, T("Например, 192.168.1.10"), 32, 256, 790, 72, 64, v => address = v);
            }
            Label(p, T("Код комнаты"), 32, internet ? 236 : 346, 790, 30, 21, Muted);
            Field(p, "RoomCode", code, T(internet ? "Буквы и цифры" : "6 цифр"), 32, internet ? 280 : 386, 790, 72, internet ? 12 : 6, v => code = v, !internet);
            Button(p, "Back", Lobby.IsConnecting ? T("Отмена") : T("Назад"), 32, 500, 234, 76, Muted, () => { Lobby.Close(); joinPage = false; dirty = true; });
            var connect = Button(p, "JoinRoom", Lobby.IsConnecting ? T("Подключаемся…") : T("Войти в комнату"), 290, 500, 532, 76, Mint, () => { SaveName(); notice = ""; if (internet) Lobby.JoinInternet(code, playerName); else Lobby.Join(address, code, playerName); });
            connect.interactable = !Lobby.IsConnecting;
        }
        void Room(RectTransform p)
        {
            Label(p, Lobby.Started ? T("02   /   ЭКИПАЖ СОБРАН") : T("02   /   КОМНАТА ЭКИПАЖА"), 32, 24, 790, 32, 20, Mint, true);
            Label(p, T("КОД  ") + Lobby.RoomCode, 32, 72, 520, 62, 42, White, true);
            Button(p, "CopyCode", T("Копировать"), 590, 72, 232, 60, Gold, () => { GUIUtility.systemCopyBuffer = Lobby.RoomCode; notice = "Код скопирован"; dirty = true; });
            Label(p, Lobby.IsInternet ? T("Подключение через интернет") : Lobby.IsHost ? "IP: " + LocalAddress() + T("   •   одна сеть Wi-Fi") : T("На связи с капитаном"), 32, 142, 790, 35, 21, Muted);
            for (int i = 0; i < 4; i++)
            {
                var row = Frame(p, "Crew slot " + i, 32, 198 + i * 62, 790, 54);
                bool occupied = i < Lobby.Players.Count;
                Label(row, "0" + (i + 1), 16, 4, 60, 44, 22, occupied ? Mint : Muted, true);
                Label(row, occupied ? Lobby.Players[i].Name : T("Ожидаем бота…"), 82, 4, 450, 44, 24, occupied ? White : Muted);
                Label(row, occupied ? (Lobby.Players[i].Ready ? T("ГОТОВ") : T("НЕ ГОТОВ")) : "—", 560, 4, 210, 44, 19, occupied && Lobby.Players[i].Ready ? Mint : Muted, true);
            }
            Label(p, Lobby.Started ? T("Экипаж готов. Игровая сцена ещё в разработке.") : Lobby.CanStart ? T("Все готовы. Капитан может начать смену.") : T("Для старта нужны 2–4 готовых игрока."), 32, 452, 790, 37, 21, Gold);
            Button(p, "LeaveRoom", T("Выйти"), 32, 508, 180, 68, Muted, () => { Lobby.Close(); notice = "Ты вышла из комнаты"; });
            var ready = Button(p, "ToggleReady", Lobby.LocalReady ? T("Не готов") : T("Я готов!"), 228, 508, 260, 68, Mint, () => Lobby.SetReady(!Lobby.LocalReady));
            ready.interactable = !Lobby.Started;
            var start = Button(p, "StartMatch", Lobby.Started ? T("Собрались!") : T("Начать смену"), 504, 508, 318, 68, Gold, () => Lobby.StartMatch());
            start.interactable = Lobby.CanStart;
        }
        void Hangar(RectTransform p, float x = 24, float y = 76)
        {
            var art = Box(p, "Hangar", x, y, 432, 255, Hex("141B29"));
            for (int i = 0; i < 6; i++) Box(art, "Wall rib", 15 + i * 80, 0, 3, 240, Hex("2B3548"));
            Box(art, "Floor", 0, 210, 432, 45, Hex("354051"));
            for (int i = 0; i < 11; i++) Box(art, "Hazard marking", i * 39, 242, 22, 8, Gold);
            Box(art, "Crate", 316, 152, 84, 60, Hex("6B5961"));
            Box(art, "Crate stripe", 350, 152, 12, 60, Gold);
            Robot(art, 56, 74, Mint, .85f);
            Robot(art, 179, 49, Gold, 1.05f);
            Label(art, "BAY 01", 13, 8, 180, 28, 17, Muted, true);
        }
        void Robot(Transform p, float x, float y, Color color, float scale)
        {
            var r = Rect(p, "Haul bot", x, y, 116, 162); r.localScale = Vector3.one * scale;
            Box(r, "Antenna", 55, 0, 7, 23, Muted); Box(r, "Signal", 49, 0, 19, 10, Mint);
            Box(r, "Shell shadow", 5, 26, 108, 76, Ink); Box(r, "Shell", 0, 19, 108, 76, color);
            Box(r, "Visor", 12, 35, 84, 37, Ink);
            Box(r, "Left eye", 27, 45, 13, 16, White); Box(r, "Right eye", 68, 45, 13, 16, White);
            Box(r, "Torso", 19, 101, 70, 36, color); Box(r, "Badge", 43, 108, 22, 12, Ink);
            Box(r, "Arm L", 0, 105, 13, 32, Muted); Box(r, "Arm R", 96, 105, 13, 32, Muted);
            Box(r, "Wheel L", 18, 140, 25, 23, Ink); Box(r, "Wheel R", 65, 140, 25, 23, Ink);
        }
        RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
        }
        RectTransform Box(Transform p, string name, float x, float y, float w, float h, Color c)
        {
            var r = Rect(p, name, x, y, w, h); var image = r.gameObject.AddComponent<Image>(); image.color = c; image.raycastTarget = false; return r;
        }
        RectTransform Frame(Transform p, string name, float x, float y, float w, float h)
        {
            var r = Box(p, name, x, y, w, h, Panel);
            var border = r.gameObject.AddComponent<Outline>(); border.effectColor = Hex("465266"); border.effectDistance = new Vector2(2, -2); return r;
        }
        Text Label(Transform p, string value, float x, float y, float w, float h, int size, Color color, bool bold = false)
        {
            var t = Rect(p, value, x, y, w, h).gameObject.AddComponent<Text>(); t.font = font; t.text = value; t.fontSize = size; t.color = color;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(16, size - 6); t.resizeTextMaxSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; t.alignment = TextAnchor.MiddleLeft; t.raycastTarget = false; return t;
        }
        Button Button(Transform p, string name, string title, float x, float y, float w, float h, Color color, UnityEngine.Events.UnityAction action)
        {
            Box(p, name + " Shadow", x, y + 5, w, h, Ink);
            var r = Box(p, name, x, y, w, h, color); var image = r.GetComponent<Image>(); image.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = image;
            var colors = b.colors; colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f); colors.pressedColor = new Color(.65f, .8f, .8f); colors.disabledColor = new Color(.33f, .38f, .43f); b.colors = colors;
            var text = Label(r, title, 8, 0, w - 16, h, 24, Ink, true); text.alignment = TextAnchor.MiddleCenter;
            b.onClick.AddListener(action); return b;
        }
        void Field(Transform p, string name, string value, string placeholder, float x, float y, float w, float h, int limit, UnityEngine.Events.UnityAction<string> change, bool digits = false)
        {
            var r = Box(p, name, x, y, w, h, Ink); r.GetComponent<Image>().raycastTarget = true;
            var input = r.gameObject.AddComponent<InputField>(); input.targetGraphic = r.GetComponent<Image>();
            var t = Label(r, "", 18, 0, w - 36, h, 27, White); t.supportRichText = false;
            var ph = Label(r, placeholder, 18, 0, w - 36, h, 25, Muted);
            input.textComponent = t; input.placeholder = ph; input.characterLimit = limit;
            input.contentType = digits ? InputField.ContentType.IntegerNumber : InputField.ContentType.Standard;
            input.text = value; input.interactable = !Lobby.IsConnecting; input.onValueChanged.AddListener(change);
        }
        static string T(string key) => LobbyText.Get(key);
        static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var c); return c; }
        static string LocalAddress()
        {
            try { foreach (var ip in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName())) if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(ip)) return ip.ToString(); }
            catch (System.Exception) { }
            return T("посмотри в настройках Wi-Fi");
        }
    }
}
