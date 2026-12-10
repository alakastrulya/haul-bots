using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    public sealed class FacilityRun : MonoBehaviour
    {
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
        [SerializeField] private EnemyArt[] enemies;
        [SerializeField, Min(0.1f)] private float skullChaseSpeed = 2.4f;

        private readonly List<CrewHealth> crew = new List<CrewHealth>();
        private readonly List<Sprite> enemySprites = new List<Sprite>();
        private readonly List<Texture2D> enemyTextures = new List<Texture2D>();
        private readonly List<Noise> noises = new List<Noise>();
        private readonly List<RaycastHit2D> shotHits = new List<RaycastHit2D>();
        private int lastNoiseId;
        private CrewHealth localPlayer;
        private Camera followCamera;
        private Sprite square;
        private Sprite circle;
        private Texture2D circleTexture;
        private int walls;
        private int activeSeed;
        private readonly WaitForFixedUpdate physicsStep = new WaitForFixedUpdate();

        public FacilityLayout Layout { get; private set; }
        public IReadOnlyList<CrewHealth> Crew => crew;

        private void Start()
        {
            int wallLayer = LayerMask.NameToLayer("FacilityWalls");
            if (wallLayer < 0)
            {
                Debug.LogError("The FacilityWalls layer is required for facility collisions.", this);
                enabled = false;
                return;
            }

            walls = 1 << wallLayer;
            activeSeed = randomizeSeed ? System.Environment.TickCount : seed;
            Layout = new FacilityLayout(activeSeed);
            Texture2D white = Texture2D.whiteTexture;
            square = Sprite.Create(white, new Rect(0, 0, white.width, white.height), Vector2.one / 2, white.width);
            CreateCircle();
            BuildGeometry(wallLayer);

            Vector2 spawn = FacilityLayout.World(FacilityLayout.RoomCenter(0, 0));
            GameObject player = Instantiate(playerPrefab, spawn, Quaternion.identity, transform);
            localPlayer = player.AddComponent<CrewHealth>();
            crew.Add(localPlayer);
            MobileControls controls = Instantiate(controlsPrefab).GetComponentInChildren<MobileControls>();
            controls.Bind(localPlayer.Controller, localPlayer.Grab);
            followCamera = Camera.main;

            Populate();
            Physics2D.SyncTransforms();
        }

        private void BuildGeometry(int wallLayer)
        {
            float cellSize = FacilityLayout.CellSize;
            Vector2 size = new Vector2(FacilityLayout.Width, FacilityLayout.Height) * cellSize;
            Vector2 center = (size - Vector2.one * cellSize) / 2f;
            Draw(transform, "Floor", square, center, size, new Color(0.12f, 0.16f, 0.21f), -3);

            for (int y = 0; y < FacilityLayout.Height; y++)
            {
                int x = 0;
                while (x < FacilityLayout.Width)
                {
                    if (Layout.IsOpen(new Vector2Int(x, y)))
                    {
                        x++;
                        continue;
                    }

                    int start = x++;
                    while (x < FacilityLayout.Width && !Layout.IsOpen(new Vector2Int(x, y)))
                        x++;

                    Vector2 midpoint = new Vector2((start + x - 1) * 0.5f, y) * cellSize;
                    Vector2 wallSize = new Vector2(x - start, 1f) * cellSize;
                    SpriteRenderer wall = Draw(transform, "Wall", square, midpoint, wallSize,
                        new Color(0.29f, 0.37f, 0.45f), 0);
                    wall.gameObject.layer = wallLayer;
                    wall.gameObject.AddComponent<BoxCollider2D>().size = square.bounds.size;
                }
            }

            Draw(transform, "Crew spawn", circle, FacilityLayout.World(FacilityLayout.RoomCenter(0, 0)),
                Vector2.one * 2.3f, new Color(0.13f, 0.34f, 0.4f), -2);
        }

        private void Populate()
        {
            var random = new System.Random(activeSeed);
            var rooms = new List<Vector2Int>();
            for (int x = 0; x < FacilityLayout.RoomColumns; x++)
            for (int y = 0; y < FacilityLayout.RoomRows; y++)
            {
                if (x != 0 || y != 0)
                    rooms.Add(FacilityLayout.RoomCenter(x, y));
            }

            for (int i = rooms.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (rooms[i], rooms[other]) = (rooms[other], rooms[i]);
            }

            for (int i = 0; i < enemies.Length && i < rooms.Count; i++)
            {
                Vector2 center = FacilityLayout.World(rooms[i]);
                EnemyArt art = enemies[i];
                var enemy = new GameObject(art.kind.ToString());
                enemy.transform.SetParent(transform, false);
                enemy.transform.position = center + Vector2.left * 1.5f;
                Texture2D sheet = PrepareEnemySheet(art);
                var animation = new FacilityEnemyAnimation(sheet, art.pixelsPerUnit, art.frameInset,
                    art.strips, enemySprites);
                enemy.AddComponent<FacilityEnemy>().Initialize(this, art.kind, animation,
                    center + Vector2.right * 1.5f, skullChaseSpeed);
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                Vector2 position = FacilityLayout.World(rooms[i]) + Vector2.up * 1.5f;
                SpawnLoot(lootPrefabs[i % lootPrefabs.Length], position);
            }

            // Put a spare item near the entrance for testing the Stealer.
            Vector2 startingLoot = localPlayer.Position + Vector2.right * 2f;
            SpawnLoot(lootPrefabs[0], startingLoot);
        }

        private void SpawnLoot(GameObject prefab, Vector2 position)
        {
            GameObject loot = Instantiate(prefab, position, Quaternion.identity, transform);
            loot.AddComponent<FacilityLootNoise>().Initialize(this, loot.GetComponent<GrabbableItem>());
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
            if (followCamera != null && localPlayer != null)
                followCamera.transform.position = new Vector3(localPlayer.transform.position.x,
                    localPlayer.transform.position.y, -10f);
        }

        private void OnGUI()
        {
            if (localPlayer == null)
                return;

            GUI.Box(new Rect(12, 12, 185, 48), GUIContent.none);
            GUI.Label(new Rect(22, 16, 170, 20), $"Hull {localPlayer.Health} / {localPlayer.MaxHealth}");
            GUI.Label(new Rect(22, 35, 170, 20), $"Seed {activeSeed}");
        }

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
            foreach (Sprite sprite in enemySprites)
                Destroy(sprite);
            foreach (Texture2D texture in enemyTextures)
                Destroy(texture);
            Destroy(square);
            Destroy(circle);
            Destroy(circleTexture);
        }

        public bool IsClear(Vector2 from, Vector2 to, float radius = 0f)
        {
            Vector2 offset = to - from;
            float distance = offset.magnitude;
            if (distance <= 0.0001f)
                return true;

            return radius > 0f
                ? Physics2D.CircleCast(from, radius, offset / distance, distance, walls).collider == null
                : Physics2D.Raycast(from, offset / distance, distance, walls).collider == null;
        }

        internal void ReportNoise(Vector2 position, float radius)
        {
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

        internal void Fire(FacilityEnemy shooter, Vector2 origin, Vector2 direction) =>
            StartCoroutine(TravelShot(shooter, origin, direction));

        private IEnumerator TravelShot(FacilityEnemy shooter, Vector2 position, Vector2 direction)
        {
            SpriteRenderer shot = Draw(transform, "Shot", circle, position, Vector2.one * 0.18f,
                new Color(1f, 0.78f, 0.35f), 8);
            var filter = new ContactFilter2D { useTriggers = true };
            for (float elapsed = 0; elapsed < 0.65f; elapsed += Time.fixedDeltaTime)
            {
                float distance = 13f * Time.fixedDeltaTime;
                Physics2D.CircleCast(position, 0.09f, direction, filter, shotHits, distance);
                if (TryHitShotTarget(shooter))
                    break;

                position += direction * distance;
                shot.transform.position = position;
                yield return physicsStep;
            }

            Destroy(shot.gameObject);
        }

        private bool TryHitShotTarget(FacilityEnemy shooter)
        {
            // CircleCast returns contacts from nearest to farthest.
            foreach (RaycastHit2D hit in shotHits)
            {
                Collider2D collider = hit.collider;
                if ((walls & (1 << collider.gameObject.layer)) != 0)
                    return true;

                if (collider.TryGetComponent(out FacilityEnemy enemy) && enemy != shooter)
                {
                    enemy.TakeShot(30);
                    return true;
                }

                CrewHealth player = collider.GetComponentInParent<CrewHealth>();
                if (player != null)
                {
                    player.Damage(30);
                    return true;
                }

                if (!collider.isTrigger && collider.GetComponentInParent<GrabbableItem>() != null)
                    return true;
            }

            return false;
        }

        internal void Explode(Vector2 position, FacilityEnemyAnimation.Clip animation)
        {
            const float radius = 2.5f;
            ReportNoise(position, 9f);
            SpriteRenderer blast = Draw(transform, "Blast", circle, position, Vector2.one * (radius * 2f),
                new Color(1f, 0.35f, 0.15f, 0.55f), 8);
            Destroy(blast.gameObject, 0.24f);
            StartCoroutine(AnimateExplosion(position, animation));
            foreach (CrewHealth player in crew)
            {
                if (player != null && Vector2.Distance(position, player.Position) <= radius &&
                    IsClear(position, player.Position))
                    player.Damage(100);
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
