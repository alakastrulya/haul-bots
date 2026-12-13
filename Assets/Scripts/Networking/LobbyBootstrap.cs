using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace HaulBots.Networking
{
    /// <summary>Touch-capable lobby UI. Gameplay subscribes to Lobby.MatchStarted.</summary>
    public sealed partial class LobbyBootstrap : MonoBehaviour
    {
        public static LobbyService Lobby { get; private set; }
        const string ShiftScene = "FacilityTest";
        const string MenuScene = "SampleScene";
        int roomShiftLoads;
        static Color Panel => GamePreferences.HighContrast ? Hex("111725") : Hex("202838");
        static Color Muted => GamePreferences.HighContrast ? Hex("CED8E8") : Hex("94A4BB");
        static readonly Color Ink = Hex("121622"), Mint = Hex("79E2CA"), Gold = Hex("F8C971"), White = Hex("F1F5FA");
        RectTransform root;
        Canvas canvasScale;
        Font font;
        bool dirty = true, joinPage, inShift;
        bool confirmSoloReset;
        bool Portrait => Screen.height > Screen.width;
        string playerName = "", code = "", notice = "";
        int lastWidth, lastHeight;
        Rect lastSafe;
        readonly ShiftAds.MenuBanner banner = new ShiftAds.MenuBanner();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { Lobby = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            // A solo shift destroys the lobby, so it has to come back every time the menu scene loads,
            // not only when the app starts ("Back to menu" from the pause, victory or defeat screen).
            SceneManager.sceneLoaded -= CreateOnMenu;
            SceneManager.sceneLoaded += CreateOnMenu;
            CreateIfMenu(SceneManager.GetActiveScene());
        }
        static void CreateOnMenu(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) CreateIfMenu(scene);
        }
        static void CreateIfMenu(Scene scene)
        {
            if (scene.path != "Assets/Scenes/SampleScene.unity") return;
            if (FindFirstObjectByType<LobbyBootstrap>() != null) return; // a room lobby that survived the shift
            var go = new GameObject("Haul Bots Lobby");
            DontDestroyOnLoad(go);
            go.AddComponent<LobbyBootstrap>();
        }
        void Awake()
        {
            Application.runInBackground = true;
            LandscapeOnly();
            LobbyText.Load();
            GamePreferences.Load();
            CreateUiAudio();
            Lobby = new LobbyService();
            Lobby.Changed += Changed;
            Lobby.MatchStarted += OnMatchStarted;
            playerName = PlayerPrefs.GetString("HaulBots.PlayerName", "");
            if (playerName == "Bot-01" || playerName == "Бот-01") playerName = ""; // old default name
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvasScale = canvas;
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
        void Changed() { if (!settingsOpen) dirty = true; }
        void OnEnable()
        {
            if (Lobby == null) { LobbyText.Load(); GamePreferences.Load(); Lobby = new LobbyService(); Lobby.Changed += Changed; Lobby.MatchStarted += OnMatchStarted; dirty = true; }
        }
        void Update()
        {
            Lobby?.Tick(); GamePreferences.Tick();
            if (inShift) return;
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (confirmSoloReset) { confirmSoloReset = false; dirty = true; }
                else if (confirmReset) { confirmReset = false; dirty = true; }
                else SetSettingsOpen(!settingsOpen);
            }
        }
        void OnApplicationPause(bool paused) { if (paused) GamePreferences.Save(); }
        void OnApplicationQuit() { GamePreferences.Save(); }
        void OnDestroy()
        {
            SceneManager.sceneLoaded -= LeaveShift;
            GamePreferences.Changed -= ApplyMenuVolume;
        }

        void LateUpdate()
        {
            if (inShift || root == null || Lobby == null) return;
            Rect safe = Screen.safeArea;
            float inset = banner.Update(!settingsOpen && !joinPage && !Lobby.IsConnected && !Lobby.IsConnecting && !Lobby.Started);
            safe.yMin += inset;
            if (lastWidth != Screen.width || lastHeight != Screen.height || lastSafe != safe)
            {
                lastWidth = Screen.width; lastHeight = Screen.height; lastSafe = safe;
                root.sizeDelta = Portrait ? new Vector2(900, 1200) : new Vector2(1400, 850);
                // Scale through the canvas, not the transform: text is then rasterised at its final size
                // and stays sharp on high-density phones (a stretched small font looks blurry).
                float uiScale = Mathf.Min(lastSafe.width / (Portrait ? 940f : 1440f), lastSafe.height / (Portrait ? 1240f : 890f));
                canvasScale.scaleFactor = Mathf.Max(.01f, uiScale);
                root.localScale = Vector3.one;
                dirty = true;
                root.anchoredPosition = (lastSafe.center - new Vector2(Screen.width, Screen.height) * .5f) / canvasScale.scaleFactor;
            }
            if (dirty) { dirty = false; Draw(); }
        }
        void OnDisable() { banner.Dispose(); GamePreferences.Save(); if (Lobby != null) { Lobby.Changed -= Changed; Lobby.MatchStarted -= OnMatchStarted; Lobby.Dispose(); Lobby = null; } }
        // The host sends START to every peer, then every device loads the shift scene.
        // Gameplay is not synchronised yet: after the lobby each device runs its own shift.
        void OnMatchStarted() { StartCoroutine(LoadShift(1f)); }
        System.Collections.IEnumerator LoadShift(float delay)
        {
            // Give START time to reach the crew before loading the shift.
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            banner.Dispose();
            menuAudio.Stop();
            if (Lobby.Started)
            {
                inShift = true;
                GetComponent<Canvas>().enabled = false;
                GetComponent<GraphicRaycaster>().enabled = false;
                var lobbyEvents = GetComponentInChildren<EventSystem>();
                if (lobbyEvents != null) lobbyEvents.gameObject.SetActive(false);
                roomShiftLoads = 0;
                SceneManager.sceneLoaded += LeaveShift;
                SceneManager.sceneLoaded += AddParallelCrew;
                SceneManager.sceneLoaded += BackToRoomInsteadOfReplay;
            }
            else
            {
                Destroy(gameObject);
            }
            ShiftLoadingScreen.Show(ShiftScene, T("Загружаем смену…"));
        }
        // Parallel shift: ghosts of the other crew members and a live scoreboard on the shared floor.
        static void AddParallelCrew(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != ShiftScene) return;
            SceneManager.sceneLoaded -= AddParallelCrew;
            new GameObject("Parallel shift crew").AddComponent<ParallelShiftCrew>();
        }
        // In a room, "Retry floor" and "Start next floor" would start a separate solo floor on each phone.
        // The shared shift is over at that point, so the crew goes back to the room instead.
        void BackToRoomInsteadOfReplay(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || scene.name != ShiftScene) return;
            if (++roomShiftLoads < 2) return;
            SceneManager.sceneLoaded -= BackToRoomInsteadOfReplay;
            foreach (var rootObject in scene.GetRootGameObjects()) rootObject.SetActive(false);
            ShiftLoadingScreen.Show(MenuScene, T("Возвращаемся в комнату…"));
        }
        void LeaveShift(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || scene.name == ShiftScene) return;
            SceneManager.sceneLoaded -= LeaveShift;
            SceneManager.sceneLoaded -= BackToRoomInsteadOfReplay;
            SceneManager.sceneLoaded -= AddParallelCrew;
            // Keep the room: the crew can ready up again and the captain can start another shift.
            Lobby.ReturnToRoom();
            inShift = false;
            LandscapeOnly();
            dirty = true;
            menuAudio.Play();
            GetComponent<Canvas>().enabled = true;
            GetComponent<GraphicRaycaster>().enabled = true;
            var lobbyEvents = GetComponentInChildren<EventSystem>(true);
            if (lobbyEvents != null && FindFirstObjectByType<EventSystem>() == null)
                lobbyEvents.gameObject.SetActive(true);
        }

        // The whole game is landscape: the lobby, like the shift, turns only between the two landscape sides.
        static void LandscapeOnly()
        {
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }
        void SaveName()
        {
            playerName = playerName.Trim();
            if (playerName.Length == 0)
                playerName = T("Бот");
            PlayerPrefs.SetString("HaulBots.PlayerName", playerName);
        }
        void Draw()
        {
            foreach (Transform child in root) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            Label(root, T("STAR STUDIO  /  CO-OP EXTRACTION"), 20, 10, 800, 25, 18, Muted);
            Label(root, "HAUL BOTS", 20, 38, 750, 78, 64, White, true);
            Label(root, T("Собери команду. Забери ценности. Вернись целым."), 24, 122, 950, 40, 23, Muted);
            Button(root, "OpenSettings", T("Настройки"), Portrait ? 626 : 1106, 48, 270, 60, Muted, () => SetSettingsOpen(true));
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
            if (settingsOpen) DrawSettings();
            if (confirmSoloReset) DrawSoloResetConfirmation();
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
            Button(a, "CreateRoom", T(Lobby.IsConnecting ? "Отмена" : "Создать комнату"), 18, 170, 344, 60, Mint, () => { SaveName(); notice = ""; if (Lobby.IsConnecting) Lobby.Close(); else Lobby.HostInternet(playerName); });
            var b = Frame(p, "Join card", 440, 225, 384, 246);
            Label(b, T("02  /  ЭКИПАЖ"), 22, 16, 340, 30, 19, Gold, true);
            Label(b, T("Тебя уже ждут"), 22, 65, 340, 47, 30, White, true);
            Label(b, T("Подключись к друзьям"), 22, 120, 340, 36, 21, Muted);
            var joinButton = Button(b, "OpenJoin", T("Ввести код"), 18, 170, 348, 60, Gold, () => { joinPage = true; notice = ""; dirty = true; });
            joinButton.interactable = !Lobby.IsConnecting;
            var solo = Button(p, "SoloShift", T("Одиночная смена"), 32, 490, 462, 66, Gold, () => StartCoroutine(LoadShift(0f)));
            solo.interactable = !Lobby.IsConnecting;
            var reset = Button(p, "ResetSoloCampaign", T("Сбросить одиночный прогресс"), 510, 490, 314, 66, Muted,
                () => { confirmSoloReset = true; dirty = true; });
            reset.interactable = !Lobby.IsConnecting;
        }
        void DrawSoloResetConfirmation()
        {
            Vector2 size = root.sizeDelta;
            var blocker = Box(root, "Solo reset backdrop", 0, 0, size.x, size.y, new Color(0, 0, 0, .88f));
            blocker.GetComponent<Image>().raycastTarget = true;
            var panel = Frame(blocker, "Solo reset confirmation", (size.x - 720) * .5f, (size.y - 310) * .5f, 720, 310);
            Label(panel, T("Сбросить одиночный прогресс"), 30, 24, 660, 58, 32, White, true);
            Label(panel, T("Следующая одиночная смена начнётся с первого этажа. Деньги и улучшения сбросятся, рекорды сохранятся."),
                30, 98, 660, 95, 23, White);
            Button(panel, "CancelSoloReset", T("Отмена"), 30, 220, 320, 62, Muted,
                () => { confirmSoloReset = false; dirty = true; });
            Button(panel, "ConfirmSoloReset", T("Сбросить"), 370, 220, 320, 62, Gold, () =>
            {
                if (!Lobby.IsConnected && !Lobby.IsConnecting && !Lobby.Started)
                    HaulBots.Gameplay.FacilityEconomy.ResetSoloCampaign();
                confirmSoloReset = false;
                dirty = true;
            });
        }
        void Join(RectTransform p)
        {
            Label(p, T("02   /   ПОДКЛЮЧЕНИЕ"), 32, 24, 790, 32, 20, Muted, true);
            Label(p, T("Найди свой экипаж"), 32, 77, 790, 65, 42, White, true);
            Label(p, T("Попроси у капитана код интернет-комнаты."), 32, 150, 790, 40, 23, Muted);
            Label(p, T("Код комнаты"), 32, 236, 790, 30, 21, Muted);
            Field(p, "RoomCode", code, T("Буквы и цифры"), 32, 280, 790, 72, 12, v => code = v, false);
            Button(p, "Back", Lobby.IsConnecting ? T("Отмена") : T("Назад"), 32, 500, 234, 76, Muted, () => { Lobby.Close(); joinPage = false; dirty = true; });
            var connect = Button(p, "JoinRoom", Lobby.IsConnecting ? T("Подключаемся…") : T("Войти в комнату"), 290, 500, 532, 76, Mint, () => { SaveName(); notice = ""; Lobby.JoinInternet(code, playerName); });
            connect.interactable = !Lobby.IsConnecting;
        }
        void Room(RectTransform p)
        {
            Label(p, Lobby.Started ? T("02   /   ЭКИПАЖ СОБРАН") : T("02   /   КОМНАТА ЭКИПАЖА"), 32, 24, 790, 32, 20, Mint, true);
            Label(p, T("КОД  ") + Lobby.RoomCode, 32, 72, 520, 62, 42, White, true);
            Button(p, "CopyCode", T("Копировать"), 590, 72, 232, 60, Gold, () => { GUIUtility.systemCopyBuffer = Lobby.RoomCode; notice = "Код скопирован"; dirty = true; });
            Label(p, Lobby.IsInternet ? T("Подключение через интернет") : Lobby.IsHost ? "IP: " + LocalAddress() + T("   •   одна сеть Wi-Fi") : T("На связи с капитаном"), 32, 142, 790, 35, 21, Muted);
            for (int i = 0; i < LobbyService.MaxPlayers; i++)
            {
                var row = Frame(p, "Crew slot " + i, 32, 198 + i * 62, 790, 54);
                bool occupied = i < Lobby.Players.Count;
                if (occupied) Robot(row, 8, 2, 50, i);
                else Label(row, "0" + (i + 1), 16, 4, 60, 44, 22, Muted, true);
                Label(row, occupied ? Lobby.Players[i].Name : T("Ожидаем бота…"), 82, 4, 450, 44, 24, occupied ? White : Muted);
                Label(row, occupied ? (Lobby.Players[i].Ready ? T("ГОТОВ") : T("НЕ ГОТОВ")) : "—", 560, 4, 210, 44, 19, occupied && Lobby.Players[i].Ready ? Mint : Muted, true);
            }
            Label(p, Lobby.Started ? T("Экипаж готов. Загружаем смену…") : Lobby.CanStart ? T("Все готовы. Капитан может начать смену.") : T("Для старта нужны 2–4 готовых игрока."), 32, 452, 790, 37, 21, Gold);
            Button(p, "LeaveRoom", T("Выйти"), 32, 508, 180, 68, Muted, () => { Lobby.Close(); notice = "Вы вышли из комнаты"; });
            var ready = Button(p, "ToggleReady", Lobby.LocalReady ? T("Не готов") : T("Я готов!"), 228, 508, 260, 68, Mint, () => Lobby.SetReady(!Lobby.LocalReady));
            ready.interactable = !Lobby.Started;
            var start = Button(p, "StartMatch", Lobby.Started ? T("Собрались!") : T("Начать смену"), 504, 508, 318, 68, Gold, () => Lobby.StartMatch());
            start.interactable = Lobby.CanStart;
        }
        // The lobby scene is built from the same sprites the shift uses: room art from
        // Resources/Art/FacilityProps and the animated crew from Resources/Crew/Round.
        static System.Collections.Generic.Dictionary<string, Sprite> roomArt;
        void Hangar(RectTransform p, float x = 24, float y = 76)
        {
            var art = Box(p, "Crew bay scene", x, y, 432, 255, Ink);
            art.gameObject.AddComponent<RectMask2D>();
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 12; col++)
                    RoomSprite(art, "FacilityBrick", col * 36, row * 36, 36, 36);
            Box(art, "Wall lip", 0, 70, 432, 4, Hex("737390"));
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 7; col++)
                    RoomSprite(art, "FacilityFloor", col * 64, 74 + row * 64, 64, 64);
            RoomSprite(art, "FacilityRug", 141, 132, 150, 117);
            RoomSprite(art, "IndustrialShelf", 10, 4, 88, 96);
            RoomSprite(art, "Locker", 104, 4, 48, 96);
            RoomSprite(art, "Generator", 340, 30, 77, 71);
            Robot(art, 40, 118, 112, 0, CrewSpriteAnimator.Action.Walk);
            Robot(art, 136, 92, 112, 1);
            Robot(art, 214, 120, 112, 2, CrewSpriteAnimator.Action.Carry);
            Robot(art, 290, 96, 112, 3);
            RoomSprite(art, "Toolbox", 262, 200, 44, 30);
            RoomSprite(art, "ShippingBoxes", 356, 180, 66, 58);
            Label(art, "BAY 01", 12, 224, 180, 26, 17, Muted, true);
        }
        void RoomSprite(Transform parent, string name, float x, float y, float w, float h)
        {
            if (roomArt == null)
            {
                roomArt = new System.Collections.Generic.Dictionary<string, Sprite>();
                foreach (var sprite in Resources.LoadAll<Sprite>("Art/FacilityProps")) roomArt[sprite.name] = sprite;
            }
            if (!roomArt.TryGetValue(name, out var found)) return;
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = found;
            image.raycastTarget = false;
        }
        void Robot(Transform parent, float x, float y, float size, int slot, CrewSpriteAnimator.Action action = CrewSpriteAnimator.Action.Idle)
        {
            var bot = Rect(parent, "Haul bot", x, y, size, size).gameObject;
            var portrait = bot.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            var animator = bot.AddComponent<CrewSpriteAnimator>();
            animator.SetSlot(slot);
            animator.Play(action);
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
            var border = r.gameObject.AddComponent<Outline>(); border.effectColor = GamePreferences.HighContrast ? Muted : Hex("465266"); border.effectDistance = new Vector2(2, -2); return r;
        }
        Text Label(Transform p, string value, float x, float y, float w, float h, int size, Color color, bool bold = false)
        {
            size = Mathf.RoundToInt(size * GamePreferences.TextScale);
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
            b.onClick.AddListener(() => { PlayUiClick(); action(); }); return b;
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
