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
        [SerializeField] private Sprite cargoCrate;
        [SerializeField] private Sprite wallPanel;
        [SerializeField] private EnemyArt[] enemies;
        [SerializeField, Min(0.1f)] private float skullChaseSpeed = 2.4f;

        private readonly List<CrewHealth> crew = new List<CrewHealth>();
        private readonly List<Sprite> enemySprites = new List<Sprite>();
        private readonly List<Texture2D> enemyTextures = new List<Texture2D>();
        private readonly List<Noise> noises = new List<Noise>();
        private readonly List<RaycastHit2D> shotHits = new List<RaycastHit2D>();
        private readonly List<RaycastHit2D> obstacleHits = new List<RaycastHit2D>();
        private readonly HashSet<Collider2D> wallColliders = new HashSet<Collider2D>();
        private readonly HashSet<Collider2D> pitColliders = new HashSet<Collider2D>();
        private readonly List<GrabbableItem> looseLoot = new List<GrabbableItem>();
        private readonly List<FacilityEnemy> enemiesInRun = new List<FacilityEnemy>();
        private int lastNoiseId;
        private CrewHealth localPlayer;
        private Camera roomCamera;
        private FacilityRooms rooms;
        private FacilityDecor decor;
        private SpriteRenderer workLight;
        private Sprite square;
        private Sprite circle;
        private Texture2D circleTexture;
        private ContactFilter2D wallFilter;
        private ContactFilter2D travelFilter;
        private int namedWallLayer = -1;
        private int namedPitLayer = -1;
        private int activeSeed;
        private readonly WaitForFixedUpdate physicsStep = new WaitForFixedUpdate();

        public FacilityLayout Layout { get; private set; }
        public IReadOnlyList<CrewHealth> Crew => crew;
        private void Start()
        {
            namedWallLayer = LayerMask.NameToLayer("FacilityWalls");
            namedPitLayer = LayerMask.NameToLayer("FacilityPits");
            int wallLayer = Mathf.Max(0, namedWallLayer);
            int pitLayer = Mathf.Max(0, namedPitLayer);
            wallFilter.SetLayerMask(1 << wallLayer);
            travelFilter.SetLayerMask((1 << wallLayer) | (1 << pitLayer));
            travelFilter.useTriggers = true;
            activeSeed = randomizeSeed ? System.Environment.TickCount : seed;
            Layout = new FacilityLayout(activeSeed);
            Texture2D white = Texture2D.whiteTexture;
            square = Sprite.Create(white, new Rect(0, 0, white.width, white.height), Vector2.one / 2, white.width);
            CreateCircle();
            decor = new FacilityDecor();
            rooms = new FacilityRooms(this, square, decor, cargoCrate, wallPanel, wallLayer, pitLayer);

            Vector2 spawn = FacilityLayout.World(FacilityLayout.RoomCenter(0, 0));
            GameObject player = Instantiate(playerPrefab, spawn, Quaternion.identity, transform);
            localPlayer = player.AddComponent<CrewHealth>();
            crew.Add(localPlayer);
            MobileControls controls = Instantiate(controlsPrefab).GetComponentInChildren<MobileControls>();
            controls.Bind(localPlayer.Controller, localPlayer.Grab);
            roomCamera = Camera.main;
            workLight = Draw(transform, "Crew work light", decor.Beam, spawn,
                new Vector2(6.4f, 4.1f), Color.white, -1);

            Populate();
            if (roomCamera != null)
                rooms.ShowRoom(roomCamera, Vector2Int.zero);
            Physics2D.SyncTransforms();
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
                FacilityEnemy spawned = enemy.AddComponent<FacilityEnemy>();
                spawned.Initialize(this, art.kind, animation, center + Vector2.right * 1.5f, skullChaseSpeed);
                enemiesInRun.Add(spawned);
            }

            var availableLoot = new List<GameObject>(lootPrefabs);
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
            SpawnLoot(lootPrefabs[0], startingLoot);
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

            if (roomCamera != null)
                rooms.ShowRoom(roomCamera, FacilityLayout.RoomAt(localPlayer.Position));

            Vector2 lightDirection = localPlayer.Facing;
            Vector2 lightOrigin = (Vector2)localPlayer.transform.position + lightDirection * 0.35f;
            const float beamLength = 6.4f;
            RaycastHit2D obstacle = FindObstacle(lightOrigin, lightDirection, beamLength, 0f, false);
            float length = obstacle.collider == null ? beamLength : Mathf.Max(0.01f, obstacle.distance);
            workLight.transform.SetPositionAndRotation(lightOrigin,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(lightDirection.y, lightDirection.x) * Mathf.Rad2Deg));
            Vector3 scale = workLight.transform.localScale;
            scale.x = length / decor.Beam.bounds.size.x;
            workLight.transform.localScale = scale;
        }

        private void FixedUpdate()
        {
            if (localPlayer == null)
                return;

            if (Layout.TryGetPitExit(localPlayer.Position, out Vector2 playerRim))
                localPlayer.FallIntoPit(playerRim);

            foreach (GrabbableItem item in looseLoot)
            {
                if (item == null || !item.isActiveAndEnabled || item.IsHeld || !item.Body.simulated ||
                    !Layout.TryGetPitExit(item.Body.position, out Vector2 rim))
                    continue;

                item.Body.linearVelocity = Vector2.zero;
                item.Body.position = rim;
                item.transform.position = rim;
                ReportNoise(rim, 4f);
            }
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
                if (IsWall(collider))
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

        internal void Explode(FacilityEnemy source, Vector2 position, FacilityEnemyAnimation.Clip animation)
        {
            const float radius = 2.5f;
            ReportNoise(position, 9f);
            SpriteRenderer blast = Draw(transform, "Blast", circle, position, Vector2.one * (radius * 2f),
                new Color(1f, 0.35f, 0.15f, 0.55f), 8);
            Destroy(blast.gameObject, 0.24f);
            StartCoroutine(AnimateExplosion(position, animation));
            foreach (CrewHealth player in crew)
            {
                if (player != null && player.isActiveAndEnabled && Vector2.Distance(position, player.Position) <= radius &&
                    IsClear(position, player.Position))
                    player.Damage(100);
            }
            foreach (FacilityEnemy enemy in enemiesInRun)
            {
                if (enemy == null || enemy == source || !enemy.isActiveAndEnabled)
                    continue;

                Vector2 target = enemy.transform.position;
                if (Vector2.Distance(position, target) <= radius && IsClear(position, target))
                    enemy.TakeShot(100);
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
