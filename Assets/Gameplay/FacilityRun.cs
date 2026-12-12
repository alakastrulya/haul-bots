using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HaulBots.Gameplay
{
    public sealed class FacilityRun : MonoBehaviour
    {
        private const string MenuScene = "SampleScene";
        private GameObject mobileControls;
        private bool loadingScene;
        private float timeScaleBeforePause;
        private struct Noise
        {
            public int Id;
            public Vector2 Position;
            public float Radius;
            public float ExpiresAt;
        }

        [System.Serializable]
        private struct EnemyArt
        {
            public EnemyKind kind;
            public EnemyStats stats;
            public Texture2D sheet;
            public float pixelsPerUnit;
            [Range(0, 230)] public int minimumAlpha;
            [Min(0)] public int frameInset;
            public FacilityEnemyAnimation.Strip[] strips;
        }

        [SerializeField] private int seed = 4218;
        [SerializeField] private bool randomizeSeed;
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GameObject controlsPrefab;
        [SerializeField] private GameObject[] lootPrefabs;
        [SerializeField] private Sprite cargoCrate;
        [SerializeField] private Material roomLightMaterial;
        [SerializeField] private Sprite wallPanel;
        [SerializeField] private EnemyArt[] enemies;
        [SerializeField] private FacilityDifficulty difficulty;
        private bool ownsDifficulty;

        private readonly List<CrewHealth> crew = new List<CrewHealth>();
        // Who monsters can attack: the local crew plus, in an online shift on the captain's phone,
        // hidden stand-ins for teammates (CoopShift forwards the damage they take to the real phone).
        private readonly List<CrewHealth> targets = new List<CrewHealth>();
        private readonly List<Sprite> enemySprites = new List<Sprite>();
        private readonly List<Texture2D> enemyTextures = new List<Texture2D>();
        private readonly List<Noise> noises = new List<Noise>();
        private readonly List<RaycastHit2D> shotHits = new List<RaycastHit2D>();
        private readonly List<RaycastHit2D> obstacleHits = new List<RaycastHit2D>();
        private readonly HashSet<Collider2D> wallColliders = new HashSet<Collider2D>();
        private readonly HashSet<Collider2D> pitColliders = new HashSet<Collider2D>();
        private readonly List<GrabbableItem> looseLoot = new List<GrabbableItem>();
        private readonly List<FacilityEnemy> enemiesInRun = new List<FacilityEnemy>();
        private FacilityCart cart;
        private int lastNoiseId;
        private CrewHealth localPlayer;
        private Camera roomCamera;
        private FacilityRooms rooms;
        private FacilityEconomy economy;
        private CrewHealth viewedPlayer;
        private int floor;
        private static bool retryingFloor;
        private FacilityHud hud;
        private FacilityDecor decor;
        private Light2D workLight;
        private Sprite square;
        private Sprite circle;
        private Texture2D circleTexture;
        private ContactFilter2D wallFilter;
        private ContactFilter2D travelFilter;
        private int namedWallLayer = -1;
        private int namedPitLayer = -1;
        private int activeSeed;
        private bool playedDefeat;
        private readonly WaitForFixedUpdate physicsStep = new WaitForFixedUpdate();

        public FacilityLayout Layout { get; private set; }
        public IReadOnlyList<CrewHealth> Crew => crew;
        internal IReadOnlyList<CrewHealth> Targets => targets;
        internal IReadOnlyList<FacilityEnemy> Enemies => enemiesInRun;
        internal FacilityEconomy Economy => economy;
        internal int Floor => floor;
        public int BestFloorReached => economy?.BestFloor ?? 0;
        public long BestRunMoney => economy?.BestMoney ?? 0;
        internal CrewHealth ViewedPlayer => viewedPlayer;
        internal bool CanJoin => crew.Count == 1 && LocalPartnerAllowed;

        // The local second robot is driven with I/J/K/L on a keyboard. On a phone it could not move, and in an
        // online room the crew is made of real players, so it is neither offered nor restored there.
        private static bool LocalPartnerAllowed => Keyboard.current != null && Touchscreen.current == null &&
                                                   !HaulBots.Networking.CoopShift.IsOnlineShift;
        internal bool InTruck => viewedPlayer != null && viewedPlayer.IsAlive && rooms.TruckArea.Contains(viewedPlayer.Position);
        internal bool Lost => localPlayer != null && FirstSurvivor() == null && !HaulBots.Networking.CoopShift.AnyTeammateAlive;
        internal bool CanExtract => !IsPaused && InTruck && economy.QuotaMet && AllSurvivorsInTruck();
        internal bool IsPaused { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRetry() => retryingFloor = false;

        internal FacilitySound Sound { get; private set; }
        internal Vector2? ListenerPosition => viewedPlayer != null ? viewedPlayer.Position : null;

        internal FloorSurface SurfaceAt(Vector2 position) => rooms.SurfaceAt(position);

        internal float EnemySoundGain(Vector2 position)
        {
            if (ListenerPosition is not Vector2 listener)
                return 0f;
            float gain = Mathf.Clamp01(1f - Vector2.Distance(listener, position) / 11f);
            return gain > 0f && !IsClear(listener, position) ? gain * .35f : gain;
        }

        public void PlayLootBroken(Vector2 position) => Sound?.PlayLootBreak(position);

        public void PlayLootDeposited(bool completedQuota) => Sound?.PlayDeposit(completedQuota);

        public void PlayShiftEnded(bool succeeded) => Sound?.PlayShiftEnd(succeeded);

        private void Start()
        {
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            Sound = gameObject.AddComponent<FacilitySound>();
            namedWallLayer = LayerMask.NameToLayer("FacilityWalls");
            namedPitLayer = LayerMask.NameToLayer("FacilityPits");
            int wallLayer = Mathf.Max(0, namedWallLayer);
            int pitLayer = Mathf.Max(0, namedPitLayer);
            wallFilter.SetLayerMask(1 << wallLayer);
            travelFilter.SetLayerMask((1 << wallLayer) | (1 << pitLayer));
            travelFilter.useTriggers = true;
            if (difficulty == null)
            {
                difficulty = ScriptableObject.CreateInstance<FacilityDifficulty>();
                ownsDifficulty = true;
            }

            economy = new FacilityEconomy(retryingFloor);
            retryingFloor = false;
            floor = economy.Level;
            // The lobby provides the captain's floor and seed once per parallel shift.
            var lobby = HaulBots.Networking.LobbyBootstrap.Lobby;
            if (lobby != null && lobby.TryTakeSharedFloor(out int sharedSeed, out int sharedLevel))
            {
                floor = sharedLevel;
                activeSeed = sharedSeed;
            }
            else
            {
                int candidateSeed = randomizeSeed ? System.Environment.TickCount : difficulty.FloorSeed(seed, floor);
                activeSeed = economy.CheckpointFloor(candidateSeed);
            }
            Layout = difficulty.LoadLayout(floor, activeSeed);
            Texture2D white = Texture2D.whiteTexture;
            square = Sprite.Create(white, new Rect(0, 0, white.width, white.height), Vector2.one / 2, white.width);
            CreateCircle();
            decor = new FacilityDecor();
            rooms = new FacilityRooms(this, square, decor, cargoCrate, wallPanel, roomLightMaterial, wallLayer, pitLayer);

            Vector2 spawn = FacilityLayout.World(FacilityLayout.RoomCenter(0, 0));
            localPlayer = SpawnCrew(spawn, false);
            viewedPlayer = localPlayer;
            if (economy.HasLocalPartner && LocalPartnerAllowed)
                SpawnCrew(spawn + Vector2.left * 1.4f, true);
            mobileControls = Instantiate(controlsPrefab);
            MobileControls controls = mobileControls.GetComponentInChildren<MobileControls>();
            controls.Bind(localPlayer.Controller, localPlayer.Grab);
            roomCamera = Camera.main;
            var lightObject = new GameObject("Crew work light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.position = spawn;
            workLight = lightObject.AddComponent<Light2D>();
            workLight.lightType = Light2D.LightType.Point;
            workLight.color = new Color32(255, 224, 160, 255);
            workLight.intensity = 0.95f;
            workLight.pointLightInnerAngle = 30f;
            workLight.pointLightOuterAngle = 65f;

            CreateCart(spawn + new Vector2(4.5f, -1.3f));
            // Remote crew in parallel shifts are visual ghosts. Heavy loot requires two local carriers.
            Populate(allowHeavyLoot: crew.Count > 1 && !HaulBots.Networking.CoopShift.IsOnlineShift);
            HaulBots.Networking.CoopShift.Begin(this, cart.Item, looseLoot, ApplyRemoteDeposit);
            int available = 0;
            foreach (GrabbableItem item in looseLoot)
                available += item.SalePrice;
            economy.SetQuota(available, difficulty.QuotaShare(floor));
            hud = new FacilityHud(this, activeSeed);
            hud.Visit(Vector2Int.zero);
            if (roomCamera != null)
                rooms.ShowRoom(roomCamera, Vector2Int.zero, FacilityHud.ViewArea());
            hud.Refresh(rooms.RoomName, localPlayer);
            Physics2D.SyncTransforms();
        }

        private CrewHealth SpawnCrew(Vector2 position, bool partner)
        {
            var staging = new GameObject("Crew setup");
            staging.SetActive(false);
            GameObject player = Instantiate(playerPrefab, position, Quaternion.identity, staging.transform);
            player.name = partner ? "Crew 2" : "Crew 1";
            if (partner)
            {
                player.GetComponent<PlayerController>().ConfigureLocalKeyboard(Key.I, Key.K, Key.J, Key.L);
                player.GetComponent<PlayerGrab>().ConfigureLocalKeyboard(Key.U, Key.O, Key.P);
            }
            CrewHealth member = player.AddComponent<CrewHealth>();
            player.transform.SetParent(transform, true);
            Destroy(staging);
            crew.Add(member);
            targets.Add(member);
            member.Downed += RecordDefeat;
            if (economy.HasHull)
                member.ApplyReinforcedHull();
            if (economy.HasMotor)
                member.Controller.MotorMultiplier = 1.15f;
            return member;
        }

        // Online shift, captain's phone: an invisible, non-solid stand-in for a teammate so monsters can
        // chase and hit them. It is moved by CoopShift and is not part of the local crew.
        internal CrewHealth SpawnRemoteCrew(Vector2 position)
        {
            var staging = new GameObject("Remote crew setup");
            staging.SetActive(false);
            GameObject player = Instantiate(playerPrefab, position, Quaternion.identity, staging.transform);
            player.name = "Remote crew";
            // No input, visuals or item highlights of its own: the teammate is drawn as a ghost already.
            foreach (MonoBehaviour behaviour in player.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            foreach (Renderer renderer in player.GetComponentsInChildren<Renderer>(true))
                renderer.forceRenderingOff = true;
            foreach (Collider2D collider in player.GetComponentsInChildren<Collider2D>(true))
                collider.isTrigger = true;
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();
            if (body != null)
                body.bodyType = RigidbodyType2D.Kinematic;
            CrewHealth member = player.AddComponent<CrewHealth>();
            player.transform.SetParent(transform, true);
            Destroy(staging);
            targets.Add(member);
            return member;
        }

        internal void RemoveRemoteCrew(CrewHealth member)
        {
            targets.Remove(member);
            if (member != null)
                Destroy(member.gameObject);
        }

        private void Populate(bool allowHeavyLoot)
        {
            var random = new System.Random(activeSeed);
            var rooms = new List<Vector2Int>();
            for (int x = 0; x < Layout.RoomColumns; x++)
            for (int y = 0; y < Layout.RoomRows; y++)
            {
                if (x != 0 || y != 0)
                    rooms.Add(FacilityLayout.RoomCenter(x, y));
            }

            for (int i = rooms.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (rooms[i], rooms[other]) = (rooms[other], rooms[i]);
            }

            int enemyCount = difficulty.EnemyCount(floor, rooms.Count);
            var unlockedEnemies = new List<EnemyKind>();
            difficulty.GetUnlockedEnemies(floor, unlockedEnemies);
            var animations = new Dictionary<EnemyKind, FacilityEnemyAnimation>();
            for (int i = 0; i < enemyCount && unlockedEnemies.Count > 0; i++)
            {
                Vector2 center = FacilityLayout.World(rooms[i]);
                EnemyKind kind = unlockedEnemies[i % unlockedEnemies.Count];
                int artIndex = System.Array.FindIndex(enemies, art => art.kind == kind);
                if (artIndex < 0)
                    continue;
                EnemyArt art = enemies[artIndex];
                if (art.stats == null)
                {
                    Debug.LogError($"Assign an Enemy Stats asset for {kind} in the Facility scene.", this);
                    continue;
                }

                var enemy = new GameObject(art.kind.ToString());
                enemy.transform.SetParent(transform, false);
                enemy.transform.position = center + Vector2.left * 1.5f;
                if (!animations.TryGetValue(kind, out FacilityEnemyAnimation animation))
                {
                    Texture2D sheet = PrepareEnemySheet(art);
                    animation = new FacilityEnemyAnimation(sheet, art.pixelsPerUnit, art.frameInset,
                        art.strips, enemySprites);
                    animations.Add(kind, animation);
                }
                FacilityEnemy spawned = enemy.AddComponent<FacilityEnemy>();
                spawned.Initialize(this, art.kind, animation, center + Vector2.right * 1.5f, art.stats, difficulty, floor);
                enemiesInRun.Add(spawned);
            }

            var availableLoot = new List<GameObject>();
            GameObject startingLootPrefab = null;
            foreach (GameObject prefab in lootPrefabs)
            {
                if (prefab == null || !prefab.TryGetComponent(out GrabbableItem item) ||
                    (!allowHeavyLoot && item.Category == GrabbableItem.WeightCategory.Heavy))
                    continue;

                availableLoot.Add(prefab);
                if (startingLootPrefab == null)
                    startingLootPrefab = prefab;
            }
            if (availableLoot.Count == 0)
            {
                Debug.LogError("Assign at least one loot prefab suitable for this shift.", this);
                return;
            }
            for (int i = availableLoot.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (availableLoot[i], availableLoot[other]) = (availableLoot[other], availableLoot[i]);
            }
            for (int i = 0; i < rooms.Count; i++)
            {
                Vector2 position = FacilityLayout.World(rooms[i]) + Vector2.up * 3f;
                SpawnLoot(availableLoot[i % availableLoot.Count], position);
            }

            // Put a spare item near the entrance for testing the Stealer.
            Vector2 startingLoot = localPlayer.Position + Vector2.right * 2f;
            SpawnLoot(startingLootPrefab, startingLoot);
        }

        private void SpawnLoot(GameObject prefab, Vector2 position)
        {
            GameObject loot = Instantiate(prefab, position, Quaternion.identity, transform);
            RegisterLoot(loot.GetComponent<GrabbableItem>());
        }

        private void RegisterLoot(GrabbableItem item)
        {
            looseLoot.Add(item);
            item.gameObject.AddComponent<FacilityLootNoise>().Initialize(this, item);
            Physics2D.IgnoreCollision(cart.Item.GetComponent<BoxCollider2D>(), item.GetComponent<BoxCollider2D>());
        }

        private GrabbableItem CreateCargo(string name, Vector2 position, int price, Vector2 collisionSize,
            Vector2 collisionOffset, bool isCart = false)
        {
            var cargo = new GameObject(name);
            cargo.SetActive(false);
            cargo.transform.SetParent(transform, false);
            cargo.transform.position = position;
            cargo.AddComponent<Rigidbody2D>().gravityScale = 0f;
            var item = cargo.AddComponent<GrabbableItem>();
            BoxCollider2D collider = cargo.GetComponent<BoxCollider2D>();
            collider.size = collisionSize;
            collider.offset = collisionOffset;
            BoxCollider2D handle = null;
            if (isCart)
            {
                handle = cargo.AddComponent<BoxCollider2D>();
                handle.size = new Vector2(1.16f, 0.3f);
                handle.offset = new Vector2(0f, -1.21f);
                handle.isTrigger = true;
            }
            item.ConfigureFacilityCargo(price, handle);
            cargo.SetActive(true);
            return item;
        }

        private void CreateCart(Vector2 position)
        {
            GrabbableItem item = CreateCargo("Cargo cart", position, 0, new Vector2(1.95f, 2.04f),
                Vector2.zero, true);
            cart = new FacilityCart(item);
            Color frame = new Color32(163, 124, 64, 255);
            Color tray = new Color32(45, 58, 71, 255);
            Draw(item.transform, "Cart frame", square, Vector2.zero, new Vector2(2.34f, 2.18f), frame, 0);
            Draw(item.transform, "Cart tray", square, Vector2.zero, new Vector2(2.14f, 1.98f), tray, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                Draw(item.transform, "Cart wheel", square, new Vector2(side * 1.23f, 0.55f),
                    new Vector2(0.22f, 0.45f), tray, 0);
                Draw(item.transform, "Cart wheel", square, new Vector2(side * 1.23f, -0.55f),
                    new Vector2(0.22f, 0.45f), tray, 0);
            }
            Draw(item.transform, "Cart handle", square, new Vector2(0f, -1.21f),
                new Vector2(1.1f, 0.16f), frame, 0);
        }

        internal void SpawnSoul(Vector2 position)
        {
            if (economy == null || economy.Extracted)
                return;

            var soul = CreateCargo("Monster soul", position, 750, Vector2.one * 0.48f, Vector2.zero);
            Draw(soul.transform, "Soul halo", circle, Vector2.zero, Vector2.one * 0.85f,
                new Color32(101, 153, 255, 107), 2);
            Draw(soul.transform, "Soul crystal", square, Vector2.zero, Vector2.one * 0.36f,
                new Color32(161, 231, 255, 255), 3).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            RegisterLoot(soul);
            HaulBots.Networking.CoopShift.RegisterSoul(soul);
            Sound.PlaySoul(position);
        }

        private Texture2D PrepareEnemySheet(EnemyArt art)
        {
            if (art.minimumAlpha == 0)
                return art.sheet;

            // Some source sheets have a translucent reference backdrop baked into the art.
            Color32[] pixels = art.sheet.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
                pixels[i].a = (byte)Mathf.Clamp((pixels[i].a - art.minimumAlpha) * 10, 0, 255);

            var sheet = new Texture2D(art.sheet.width, art.sheet.height, TextureFormat.RGBA32, false)
            {
                name = art.sheet.name,
                filterMode = art.sheet.filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            sheet.SetPixels32(pixels);
            sheet.Apply(false, true);
            enemyTextures.Add(sheet);
            return sheet;
        }

        private void LateUpdate()
        {
            if (localPlayer == null)
                return;

            if (!viewedPlayer.IsAlive)
                viewedPlayer = FirstSurvivor() ?? viewedPlayer;

            workLight.enabled = viewedPlayer.IsAlive;
            // Online shift: a downed robot watches a teammate who is still playing.
            Vector2 viewPosition = viewedPlayer.IsAlive ? viewedPlayer.Position
                : HaulBots.Networking.CoopShift.SpectatePosition ?? viewedPlayer.Position;
            Vector2Int room = Layout.RoomAt(viewPosition);
            hud.Visit(room);
            GrabbableItem held = viewedPlayer.Grab.HeldItem;
            Sound.SetHauling(!IsPaused && !economy.Extracted && viewedPlayer.IsAlive && held != null &&
                held.Category == GrabbableItem.WeightCategory.Heavy &&
                viewedPlayer.Controller.ActualMovementDirection.sqrMagnitude > 0f);

            if (roomCamera != null)
                rooms.ShowRoom(roomCamera, room, FacilityHud.ViewArea());
            hud.Refresh(rooms.RoomName, localPlayer);

            if (!viewedPlayer.IsAlive)
                return;
            Vector2 lightDirection = viewedPlayer.Facing;
            Vector2 lightOrigin = (Vector2)viewedPlayer.transform.position + lightDirection * 0.35f;
            const float beamLength = 6.4f;
            RaycastHit2D obstacle = FindObstacle(lightOrigin, lightDirection, beamLength, 0f, false);
            float length = obstacle.collider == null ? beamLength : Mathf.Max(0.01f, obstacle.distance);
            // URP's spot light points along its local up axis.
            workLight.transform.SetPositionAndRotation(lightOrigin,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(lightDirection.y, lightDirection.x) * Mathf.Rad2Deg - 90f));
            workLight.pointLightInnerRadius = length * 0.2f;
            workLight.pointLightOuterRadius = length;
        }

        private void FixedUpdate()
        {
            if (economy == null || economy.Extracted || Lost)
                return;

            foreach (CrewHealth member in crew)
                if (member.IsAlive && Layout.TryGetPitExit(member.Position, out Vector2 rim))
                    member.FallIntoPit(rim);
            if (RecoverCargoFromPit(cart.Item))
                cart.ResetMotion();
            cart.CarryLooseLoot(this, looseLoot);

            bool wasMet = economy.QuotaMet;
            bool deposited = false;
            for (int i = looseLoot.Count - 1; i >= 0; i--)
            {
                GrabbableItem item = looseLoot[i];
                if (item == null || !item.isActiveAndEnabled || item.IsHeld || !item.Body.simulated)
                    continue;

                RecoverCargoFromPit(item);
                if (!rooms.CollectionArea.Contains(item.Body.position))
                    continue;

                looseLoot.RemoveAt(i);
                item.gameObject.SetActive(false);
                economy.Deposit(item.SalePrice);
                HaulBots.Networking.CoopShift.ReportDeposit(item);
                deposited = true;
            }

            bool justMet = !wasMet && economy.QuotaMet;
            if (deposited)
                PlayLootDeposited(justMet);

            if (justMet)
            {
                rooms.MarkCargoSecured();
                RecoverCrew();
            }
        }

        // A teammate banked an item on their phone (item is null for value-only deposits such as souls).
        internal void ApplyRemoteDeposit(GrabbableItem item, int value)
        {
            if (economy == null || economy.Extracted || Lost)
                return;
            if (item != null)
            {
                if (!looseLoot.Remove(item))
                    return;
                item.gameObject.SetActive(false);
            }
            bool wasMet = economy.QuotaMet;
            economy.Deposit(value);
            bool justMet = !wasMet && economy.QuotaMet;
            PlayLootDeposited(justMet);
            if (justMet)
            {
                rooms.MarkCargoSecured();
                RecoverCrew();
            }
        }

        private bool RecoverCargoFromPit(GrabbableItem item)
        {
            if (!Layout.TryGetPitExit(item.Body.position, out Vector2 rim))
                return false;

            Sound.PlayLootFall(item.Body.position);
            foreach (CrewHealth member in crew)
                if (member.Grab.HeldItem == item)
                    member.Grab.ReleaseHeldItem();
            item.Body.linearVelocity = Vector2.zero;
            item.Body.position = rim;
            item.transform.position = rim;
            ReportNoise(rim, 4f);
            return true;
        }

        private void Update()
        {
            if (Lost && !playedDefeat)
            {
                playedDefeat = true;
                PlayShiftEnded(false);
                RecordDefeat();
            }

            Keyboard keyboard = Keyboard.current;
            if (localPlayer == null || keyboard == null || economy.Extracted || Lost || loadingScene)
                return;

            // The Input System maps Android Back to Escape.
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                TogglePause();
                return;
            }
            if (IsPaused)
                return;

            if (keyboard.tabKey.wasPressedThisFrame && crew.Count > 1)
            {
                CrewHealth other = viewedPlayer == crew[0] ? crew[1] : crew[0];
                if (other.IsAlive)
                    viewedPlayer = other;
            }
            if (keyboard.fKey.wasPressedThisFrame && CanExtract)
            {
                Extract();
                return;
            }

            if (keyboard.gKey.wasPressedThisFrame)
                FireBlaster(crew[0]);
            if (keyboard.bKey.wasPressedThisFrame)
                UseSpeedBoost(crew[0]);
            if (crew.Count < 2)
                return;
            if (keyboard.hKey.wasPressedThisFrame)
                FireBlaster(crew[1]);
            if (keyboard.nKey.wasPressedThisFrame)
                UseSpeedBoost(crew[1]);
        }

        internal void FireBlaster(CrewHealth player)
        {
            if (IsPaused || !player.IsAlive || Time.time < player.NextBlasterShot || !economy.UseRound())
                return;

            player.NextBlasterShot = Time.time + 0.35f;
            Sound.PlayBlaster(player.Position);
            ReportNoise(player.Position, 7f);
            StartCoroutine(TravelShot(null, player.Position, player.Facing, true));
            HaulBots.Networking.CoopShift.ReportCrewShot(player.Position, player.Facing);
        }

        internal void UseSpeedBoost(CrewHealth player)
        {
            if (!IsPaused && player.IsAlive && economy.UseBoost())
            {
                player.Controller.ActivateSpeedBoost();
                Sound.PlayBoost(player.Position);
            }
        }

        internal void JoinCrew()
        {
            if (IsPaused || !InTruck || !CanJoin || economy.Extracted)
                return;

            SpawnCrew(TruckSpawn(1), true);
            economy.AddLocalPartner();
            Sound.PlayCrewJoined();
        }

        internal void Extract()
        {
            if (!CanExtract)
                return;

            FinishExtraction();
            HaulBots.Networking.CoopShift.ReportExtract();
        }

        // Online shift: a teammate extracted, so this phone's crew leaves with them (downed robots too).
        internal void ExtractWithCrew()
        {
            if (economy == null || economy.Extracted || !economy.QuotaMet)
                return;

            ReleasePause();
            FinishExtraction();
        }

        private void FinishExtraction()
        {
            long previousRecord = economy.BestMoney;
            if (!economy.Extract())
                return;

            Sound.PlayShiftEnd(true, economy.BestMoney > previousRecord);

            RecoverCrew();
            foreach (CrewHealth member in crew)
            {
                member.Controller.enabled = false;
                member.Grab.enabled = false;
                member.enabled = false;
            }
            mobileControls.SetActive(false);
        }

        internal void RestartOrContinue() => LoadOutcomeScene(gameObject.scene.name, Lost);

        internal void ReturnToMenu() => LoadOutcomeScene(MenuScene, false, allowPaused: true);

        internal void TogglePause()
        {
            if (loadingScene || economy == null || economy.Extracted || Lost)
                return;

            if (IsPaused)
                ReleasePause();
            else
            {
                timeScaleBeforePause = Time.timeScale;
                IsPaused = true;
                // Online room: the menu opens but the world keeps running, otherwise the captain's pause
                // would freeze every teammate's monsters.
                Time.timeScale = HaulBots.Networking.CoopShift.IsOnlineShift ? timeScaleBeforePause : 0f;
            }

            mobileControls.SetActive(!IsPaused);
            hud.Refresh(rooms.RoomName, localPlayer);
        }

        private void ReleasePause()
        {
            if (!IsPaused)
                return;

            IsPaused = false;
            Time.timeScale = timeScaleBeforePause;
        }

        private void LoadOutcomeScene(string sceneName, bool retry, bool allowPaused = false)
        {
            if (loadingScene || economy == null || (!Lost && !economy.Extracted && !(allowPaused && IsPaused)))
                return;

            loadingScene = true;
            retryingFloor = retry;
            ReleasePause();
            SceneManager.LoadScene(sceneName);
        }

        private void RecordDefeat()
        {
            if (Lost)
            {
                economy.MarkLost();
                mobileControls.SetActive(false);
            }
        }

        private CrewHealth FirstSurvivor()
        {
            foreach (CrewHealth member in crew)
                if (member != null && member.IsAlive)
                    return member;
            return null;
        }

        private bool AllSurvivorsInTruck()
        {
            foreach (CrewHealth member in crew)
                if (member.IsAlive && !rooms.TruckArea.Contains(member.Position))
                    return false;
            return true;
        }

        private void RecoverCrew()
        {
            if (FirstSurvivor() == null && !HaulBots.Networking.CoopShift.AnyTeammateAlive)
                return;
            for (int i = 0; i < crew.Count; i++)
                crew[i].ReviveAt(TruckSpawn(i));
        }

        private static Vector2 TruckSpawn(int index) =>
            FacilityLayout.World(FacilityLayout.RoomCenter(0, 0)) + Vector2.left * (index * 1.4f);

        public SpriteRenderer Draw(Transform parent, string name, Sprite sprite, Vector2 position,
            Vector2 size, Color color, int order)
        {
            var entity = new GameObject(name);
            entity.transform.SetParent(parent, false);
            entity.transform.localPosition = position;
            Vector3 sourceSize = sprite.bounds.size;
            entity.transform.localScale = new Vector3(size.x / sourceSize.x, size.y / sourceSize.y, 1f);
            SpriteRenderer renderer = entity.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.color = color;
            return renderer;
        }

        private void CreateCircle()
        {
            const int resolution = 32;
            circleTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
            var pixels = new Color[resolution * resolution];
            for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                Vector2 offset = new Vector2(x + 0.5f, y + 0.5f) - Vector2.one * (resolution / 2f);
                pixels[y * resolution + x] = offset.magnitude < resolution / 2f ? Color.white : Color.clear;
            }

            circleTexture.SetPixels(pixels);
            circleTexture.Apply();
            circle = Sprite.Create(circleTexture, new Rect(0, 0, resolution, resolution),
                Vector2.one / 2f, resolution);
        }

        private void OnDestroy()
        {
            ReleasePause();
            hud?.Dispose();
            if (ownsDifficulty)
                Destroy(difficulty);
            foreach (Sprite sprite in enemySprites)
                Destroy(sprite);
            foreach (Texture2D texture in enemyTextures)
                Destroy(texture);
            decor?.Dispose();
            Destroy(square);
            Destroy(circle);
            Destroy(circleTexture);
        }

        public bool IsClear(Vector2 from, Vector2 to, float radius = 0f)
            => IsClear(from, to, radius, false);

        internal bool CanTravel(Vector2 from, Vector2 to, float radius)
            => IsClear(from, to, radius, true);

        internal void RegisterObstacle(Collider2D collider, bool pit)
        {
            (pit ? pitColliders : wallColliders).Add(collider);
        }

        private bool IsWall(Collider2D collider) =>
            collider.gameObject.layer == namedWallLayer || wallColliders.Contains(collider);

        private bool IsPit(Collider2D collider) =>
            collider.gameObject.layer == namedPitLayer || pitColliders.Contains(collider);

        private bool IsClear(Vector2 from, Vector2 to, float radius, bool includePits)
        {
            Vector2 offset = to - from;
            float distance = offset.magnitude;
            if (distance <= 0.0001f)
                return true;

            return FindObstacle(from, offset / distance, distance, radius, includePits).collider == null;
        }

        private RaycastHit2D FindObstacle(Vector2 origin, Vector2 direction, float distance, float radius, bool includePits)
        {
            ContactFilter2D filter = includePits ? travelFilter : wallFilter;
            if (radius > 0f)
                Physics2D.CircleCast(origin, radius, direction, filter, obstacleHits, distance);
            else
                Physics2D.Raycast(origin, direction, filter, obstacleHits, distance);

            foreach (RaycastHit2D hit in obstacleHits)
                if (IsWall(hit.collider) || (includePits && IsPit(hit.collider)))
                    return hit;

            return default;
        }

        internal void ReportNoise(Vector2 position, float radius)
        {
            // Online room: a teammate's noise also reaches the captain's monsters.
            HaulBots.Networking.CoopShift.ShareNoise(position, radius);
            noises.RemoveAll(noise => noise.ExpiresAt < Time.time);
            noises.Add(new Noise
            {
                Id = ++lastNoiseId,
                Position = position,
                Radius = radius,
                ExpiresAt = Time.time + 1.25f
            });
        }

        internal bool TryHear(Vector2 listener, ref int heardThrough, out Vector2 position)
        {
            float strongest = 0f;
            position = default;
            foreach (Noise noise in noises)
            {
                if (noise.Id <= heardThrough || noise.ExpiresAt < Time.time)
                    continue;

                float radius = IsClear(listener, noise.Position) ? noise.Radius : noise.Radius * 0.4f;
                float strength = 1f - Vector2.Distance(listener, noise.Position) / radius;
                if (strength <= strongest)
                    continue;

                strongest = strength;
                position = noise.Position;
            }

            heardThrough = lastNoiseId;
            return strongest > 0f;
        }

        internal void Fire(FacilityEnemy shooter, Vector2 origin, Vector2 direction)
        {
            Sound.PlayOldManShot(origin);
            HaulBots.Networking.CoopShift.ReportEnemyShot(shooter, origin, direction);
            StartCoroutine(TravelShot(shooter, origin, direction, false));
        }

        private IEnumerator TravelShot(FacilityEnemy shooter, Vector2 position, Vector2 direction, bool crewShot)
        {
            SpriteRenderer shot = Draw(transform, "Shot", circle, position, Vector2.one * 0.18f,
                crewShot ? new Color(0.5f, 0.93f, 1f) : new Color(1f, 0.78f, 0.35f), 8);
            var filter = new ContactFilter2D { useTriggers = true };
            EnemyStats stats = crewShot ? null : shooter.Stats;
            float speed = crewShot ? 13f : stats.projectileSpeed;
            float lifetime = crewShot ? 0.65f : stats.projectileLifetime;
            float radius = crewShot ? 0.09f : stats.projectileRadius;
            int damage = crewShot ? 30 : stats.damage;
            for (float elapsed = 0; elapsed < lifetime; elapsed += Time.fixedDeltaTime)
            {
                float distance = speed * Time.fixedDeltaTime;
                Physics2D.CircleCast(position, radius, direction, filter, shotHits, distance);
                if (TryHitShotTarget(shooter, crewShot, damage))
                    break;

                position += direction * distance;
                shot.transform.position = position;
                yield return physicsStep;
            }

            Destroy(shot.gameObject);
        }

        private bool TryHitShotTarget(FacilityEnemy shooter, bool crewShot, int damage)
        {
            // CircleCast returns contacts from nearest to farthest.
            foreach (RaycastHit2D hit in shotHits)
            {
                Collider2D collider = hit.collider;
                if (IsWall(collider))
                    return true;

                if (collider.TryGetComponent(out FacilityEnemy enemy) && enemy != shooter)
                {
                    enemy.TakeShot(damage);
                    return true;
                }

                CrewHealth player = collider.GetComponentInParent<CrewHealth>();
                if (player != null && !crewShot)
                {
                    player.Damage(damage);
                    return true;
                }

                if (!collider.isTrigger && collider.GetComponentInParent<GrabbableItem>() != null)
                    return true;
            }

            return false;
        }

        internal void Explode(FacilityEnemy source, Vector2 position, FacilityEnemyAnimation.Clip animation)
        {
            EnemyStats stats = source.Stats;
            float radius = stats.blastRadius;
            Sound.PlayExplosion(position);
            ReportNoise(position, stats.blastNoiseRadius);
            SpriteRenderer blast = Draw(transform, "Blast", circle, position, Vector2.one * (radius * 2f),
                new Color(1f, 0.35f, 0.15f, 0.55f), 8);
            Destroy(blast.gameObject, 0.24f);
            StartCoroutine(AnimateExplosion(position, animation));
            foreach (CrewHealth player in targets)
            {
                if (player != null && player.IsAlive && Vector2.Distance(position, player.Position) <= radius &&
                    IsClear(position, player.Position))
                    player.Damage(stats.damage);
            }
            foreach (FacilityEnemy enemy in enemiesInRun)
            {
                if (enemy == null || enemy == source || !enemy.isActiveAndEnabled)
                    continue;

                Vector2 target = enemy.transform.position;
                if (Vector2.Distance(position, target) <= radius && IsClear(position, target))
                    enemy.TakeShot(stats.damage);
            }
        }

        private IEnumerator AnimateExplosion(Vector2 position, FacilityEnemyAnimation.Clip animation)
        {
            Sprite first = animation.FrameAt(0f);
            SpriteRenderer effect = Draw(transform, "Banger explosion", first, position,
                first.bounds.size, Color.white, 9);
            float startedAt = Time.time;
            while (Time.time - startedAt < animation.Duration)
            {
                effect.sprite = animation.FrameAt(Time.time - startedAt);
                yield return null;
            }

            Destroy(effect.gameObject);
        }

        public static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 segment = end - start;
            if (segment.sqrMagnitude <= Mathf.Epsilon)
                return Vector2.Distance(point, start);

            float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
            return Vector2.Distance(point, start + t * segment);
        }
    }
}
