using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HaulBots.Gameplay;
using UnityEngine;

namespace HaulBots.Networking
{
    /// <summary>
    /// Shared loot for an online shift. Every phone builds the same floor from the captain's seed, so the
    /// cart and the loot are spawned in the same order everywhere and an item's index is its network id
    /// (0 = cart, 1.. = loot in spawn order). This component keeps those items in step:
    ///  - G/R register and release carriers. The lowest carrier id reports the shared pose.
    ///    Other phones keep the collider available for a second grab.
    ///  - a free item that moves on a phone (pushed by a robot, carried in the cart, sliding, stolen) is
    ///    reported by that phone; a phone that is following another phone's reports stays quiet (no echo);
    ///  - a deposit is announced (D), and every phone banks it once: the crew shares one bank and quota.
    /// Monsters: the captain's phone runs the monster AI (host authority). Teammates exist there as hidden
    /// stand-ins (FacilityRun.SpawnRemoteCrew), so monsters chase and hit them; the damage a stand-in takes
    /// is sent to the real phone (H). Other phones turn their monster AI off and show the captain's
    /// positions and poses (E), shots (F) and deaths (K); their blaster hits are sent to the captain (T).
    /// Message formats (payload of LobbyService.SendShift):
    ///   G|id   R|id|x|y|rot|vx|vy   D|id|value (id -1: value only, e.g. a monster soul)   I|id,x,y,rot;...
    ///   E|i,x,y,pose,flip;...   K|i|x|y   F|i|x|y|dx|dy   T|i|damage   H|player|damage
    ///   C|action (shared wallet/gear/ammo)   V|player (extract)   N|x|y|radius (noise for the captain's monsters)
    ///   B|x|y|dx|dy (crew blaster shot, picture only)   S|id|x|y (monster soul = new shared item)
    ///   X|id|player (the captain's Stealer took the item from that teammate)
    /// </summary>
    public sealed class CoopShift : MonoBehaviour
    {
        const float SendInterval = .125f;   // positions: 8 per second, like the crew status
        const float Smoothing = 14f;        // how fast a remote-carried item catches up with reports
        const float MovedEnough = .03f;     // smaller moves are physics settling, not worth a message
        const float FollowQuiet = .4f;      // after another phone's report, stay quiet about that item this long

        sealed class Net
        {
            public GrabbableItem Item;
            public readonly Dictionary<int, Rigidbody2D> Carriers = new Dictionary<int, Rigidbody2D>();
            public int Owner = -1;
            public bool UpdatingCarriers;
            public bool HeldHere;
            public bool Banked;
            public Vector2 Target;
            public float TargetRotation;
            public Vector2 SentPosition;
            public float SentRotation;
            public float LastRemoteAt = -10f;   // last time another phone reported this item
        }

        const float EnemyInterval = .1f;    // monster snapshots: 10 per second

        sealed class Monster
        {
            public FacilityEnemy Enemy;
            public Vector2 Target;
            public Vector2 LastSeen;
            public int Pose;
            public bool Flip;
            public bool HasTarget;
            public bool Gone;
        }

        sealed class StandIn
        {
            public CrewHealth Body;
            public int LastHealth;
            public Vector2 Reported, Heading;
            public float MovedAt = -10f;
        }

        static CoopShift active;
        readonly List<Monster> monsters = new List<Monster>();
        readonly Dictionary<int, StandIn> standIns = new Dictionary<int, StandIn>();
        readonly StringBuilder enemyBatch = new StringBuilder();
        float nextEnemySend;
        bool extractSent;
        Sprite dot;
        Texture2D dotTexture;

        readonly List<Net> items = new List<Net>();
        readonly Dictionary<GrabbableItem, Net> byItem = new Dictionary<GrabbableItem, Net>();
        readonly List<(GrabbableItem item, Action grabbed, Action dropped)> subscriptions =
            new List<(GrabbableItem, Action, Action)>();
        readonly StringBuilder batch = new StringBuilder();
        LobbyService lobby;
        FacilityRun run;
        Action<GrabbableItem, int> applyRemoteDeposit;
        float nextSend;

        /// <summary>True during an online shift once the floor is shared.</summary>
        public static bool IsActive => active != null;

        /// <summary>
        /// True while this phone is in an online room shift. FacilityRun uses it before spawning, so that
        /// every phone spawns the same loot list (heavy loot depends on local crew size, which can differ).
        /// </summary>
        public static bool IsOnlineShift
        {
            // Stays true for the rest of the shift even if the connection drops, so an online wallet is never
            // written into the solo campaign.
            get { var lobby = LobbyBootstrap.Lobby; return lobby != null && lobby.Started; }
        }

        /// <summary>Identifies the current room, so the online wallet and gear reset in a new room.</summary>
        public static string RoomKey => LobbyBootstrap.Lobby != null ? LobbyBootstrap.Lobby.RoomCode : "";

        /// <summary>
        /// Called once by FacilityRun after the cart and the loot are spawned. Does nothing offline.
        /// applyRemoteDeposit(item, value) must bank a teammate's deposit locally (item may be null).
        /// </summary>
        public static void Begin(FacilityRun run, GrabbableItem cart, IList<GrabbableItem> loot,
            Action<GrabbableItem, int> applyRemoteDeposit)
        {
            var lobby = LobbyBootstrap.Lobby;
            if (lobby == null || !lobby.Started || !lobby.IsConnected || run == null) return;
            var go = new GameObject("Haul Bots co-op loot");
            go.transform.SetParent(run.transform, false);
            var shift = go.AddComponent<CoopShift>();
            shift.Setup(lobby, run, cart, loot, applyRemoteDeposit);
        }

        /// <summary>Called by FacilityRun right after this phone banked an item.</summary>
        public static void ReportDeposit(GrabbableItem item)
        {
            if (active == null || item == null) return;
            if (active.byItem.TryGetValue(item, out Net net))
            {
                if (net.Banked) return;
                net.Banked = true;
                active.ClearCarriers(net);
                active.lobby.SendShift("D|" + active.items.IndexOf(net) + "|" + item.SalePrice, true);
            }
            else active.lobby.SendShift("D|-1|" + item.SalePrice, true);
        }

        void Setup(LobbyService lobby, FacilityRun run, GrabbableItem cart, IList<GrabbableItem> loot,
            Action<GrabbableItem, int> applyRemoteDeposit)
        {
            this.lobby = lobby;
            this.run = run;
            this.applyRemoteDeposit = applyRemoteDeposit;
            Add(cart);
            foreach (GrabbableItem item in loot) Add(item);
            foreach (FacilityEnemy enemy in run.Enemies)
                monsters.Add(new Monster { Enemy = enemy, LastSeen = enemy != null ? (Vector2)enemy.transform.position : Vector2.zero });
            lobby.ShiftMessage += OnMessage;
            active = this;
        }

        void Add(GrabbableItem item)
        {
            var net = new Net { Item = item };
            items.Add(net);
            if (item == null) return;
            byItem[item] = net;
            net.SentPosition = item.Body.position;
            net.SentRotation = item.Body.rotation;
            Action grabbed = () => OnLocalGrab(net);
            Action dropped = () => OnLocalDrop(net);
            item.Grabbed += grabbed;
            item.Dropped += dropped;
            subscriptions.Add((item, grabbed, dropped));
        }

        const float TeammateTimeout = 5f;   // no status for this long: the teammate no longer counts as alive

        /// <summary>
        /// Online shift: true while another crew member is still playing (connected, not down or extracted).
        /// FacilityRun uses it so a downed robot spectates instead of losing the floor, and is revived with
        /// the crew when the shared quota is met. A teammate who already extracted still counts, because their
        /// extraction (V) takes this phone along and must not lose the race with their status update.
        /// </summary>
        public static bool AnyTeammateAlive => active != null && active.FirstPlayingTeammate(out _, out _, true);

        /// <summary>Where a downed robot looks: the first teammate who is still playing (null if none).</summary>
        public static Vector2? SpectatePosition =>
            active != null && active.FirstPlayingTeammate(out _, out Vector2 position) ? position : (Vector2?)null;

        /// <summary>Name of the teammate a downed robot is watching, or null.</summary>
        public static string SpectatedName =>
            active != null && active.FirstPlayingTeammate(out string name, out _) ? name : null;

        static bool applyingEconomy;
        int pendingSoulId = -1;

        /// <summary>Called by FacilityRun.ReportNoise. A teammate's noise is sent to the captain's monsters.</summary>
        public static void ShareNoise(Vector2 position, float radius)
        {
            if (active == null || active.lobby.IsHost || active.applyingNoise) return;
            active.lobby.SendShift("N|" + N(position.x) + "|" + N(position.y) + "|" + N(radius), true);
        }
        bool applyingNoise;

        /// <summary>Called by FacilityRun.FireBlaster so the crew sees the shot (damage stays on the shooter's phone / captain).</summary>
        public static void ReportCrewShot(Vector2 origin, Vector2 direction)
        {
            if (active == null) return;
            active.lobby.SendShift("B|" + N(origin.x) + "|" + N(origin.y) + "|" + N(direction.x) + "|" + N(direction.y), true);
        }

        /// <summary>
        /// Called by FacilityRun.SpawnSoul. Souls appear on the captain's phone (monsters die there); the captain
        /// gives the soul the next item id and the other phones spawn it with the same id, so it can be shared.
        /// </summary>
        internal static void RegisterSoul(GrabbableItem soul)
        {
            if (active == null || soul == null) return;
            if (active.lobby.IsHost)
            {
                int id = active.items.Count;
                active.Add(soul);
                Vector2 p = soul.Body.position;
                active.lobby.SendShift("S|" + id + "|" + N(p.x) + "|" + N(p.y), true);
            }
            else if (active.pendingSoulId >= 0)
            {
                while (active.items.Count < active.pendingSoulId) active.items.Add(new Net());
                if (active.items.Count == active.pendingSoulId) active.Add(soul);
            }
        }

        /// <summary>Captain's phone: the item a teammate (shown by its stand-in) is carrying, or null.</summary>
        internal static GrabbableItem HeldItemOf(CrewHealth player)
        {
            if (active == null || !active.lobby.IsHost || player == null) return null;
            foreach (var pair in active.standIns)
            {
                if (pair.Value.Body != player) continue;
                foreach (Net net in active.items)
                    if (net.Item != null && !net.Banked && net.Item.HolderCount == 1 &&
                        net.Carriers.ContainsKey(pair.Key)) return net.Item;
            }
            return null;
        }

        /// <summary>Captain's phone: the Stealer takes an item from a teammate. Returns false for local crew.</summary>
        internal static bool TakeFromTeammate(CrewHealth player, GrabbableItem item)
        {
            if (item == null || HeldItemOf(player) != item || !active.byItem.TryGetValue(item, out Net net)) return false;
            int victim = -1;
            foreach (var pair in active.standIns)
                if (pair.Value.Body == player) victim = pair.Key;
            active.Stolen(net, victim);
            net.LastRemoteAt = -10f;
            active.lobby.SendShift("X|" + active.items.IndexOf(net) + "|" + victim, true);
            return true;
        }

        /// <summary>
        /// Called by FacilityEconomy after a purchase or after using a blaster round / the speed boost.
        /// In an online room the crew shares one wallet, one gear set and one ammo pool, so every phone
        /// repeats the same action ("hull", "motor", "boost", "blaster", "use-boost", "use-round").
        /// </summary>
        public static void ReportEconomy(string action)
        {
            if (active == null || applyingEconomy) return;
            active.lobby.SendShift("C|" + action, true);
        }

        void ApplyEconomy(string action)
        {
            FacilityEconomy economy = run.Economy;
            if (economy == null) return;
            applyingEconomy = true;
            try
            {
                switch (action)
                {
                    case "hull": economy.BuyHull(); break;
                    case "motor": economy.BuyMotor(); break;
                    case "boost": economy.BuyBoost(); break;
                    case "blaster": economy.BuyBlaster(); break;
                    case "use-boost": economy.UseBoost(); break;
                    case "use-round": economy.UseRound(); break;
                }
            }
            finally { applyingEconomy = false; }
        }

        /// <summary>Called by FacilityRun.Extract: one robot extracting takes the whole crew home.</summary>
        public static void ReportExtract()
        {
            if (active == null || active.extractSent) return;
            active.extractSent = true;
            active.lobby.SendShift("V|" + active.lobby.LocalId, true);
        }

        bool FirstPlayingTeammate(out string name, out Vector2 position, bool countExtracted = false)
        {
            foreach (var player in lobby.Players)
            {
                if (player.Id == lobby.LocalId || !lobby.Crew.TryGetValue(player.Id, out CrewStatus status) ||
                    !(status.State == CrewState.Playing || (countExtracted && status.State == CrewState.Extracted)) ||
                    Time.unscaledTime - status.ReceivedAt > TeammateTimeout)
                    continue;
                name = player.Name;
                position = status.Position;
                return true;
            }
            name = null;
            position = default;
            return false;
        }

        /// <summary>Non-captain phones in an online shift: monster AI is off, monsters follow the captain.</summary>
        internal static bool IsEnemyPuppet => active != null && !active.lobby.IsHost;

        /// <summary>Called by FacilityEnemy.TakeShot. On a non-captain phone the hit goes to the captain.</summary>
        internal static bool ForwardEnemyShot(FacilityEnemy enemy, int damage)
        {
            if (!IsEnemyPuppet) return false;
            int index = active.monsters.FindIndex(m => m.Enemy == enemy);
            if (index >= 0) active.lobby.SendShift("T|" + index + "|" + damage, true);
            return true;
        }

        /// <summary>Called by FacilityRun.Fire on the captain's phone so the others see the shot.</summary>
        internal static void ReportEnemyShot(FacilityEnemy shooter, Vector2 origin, Vector2 direction)
        {
            if (active == null || !active.lobby.IsHost) return;
            int index = active.monsters.FindIndex(m => m.Enemy == shooter);
            if (index < 0) return;
            active.lobby.SendShift("F|" + index + "|" + N(origin.x) + "|" + N(origin.y) + "|" +
                N(direction.x) + "|" + N(direction.y), true);
        }

        void OnDestroy()
        {
            if (lobby != null && !lobby.IsHost)
                foreach (Monster monster in monsters)
                    if (monster.Enemy != null) monster.Enemy.ClearNetworkPose();
            foreach (Net net in items) ClearCarriers(net);
            if (dot != null) Destroy(dot);
            if (dotTexture != null) Destroy(dotTexture);
            if (active == this) active = null;
            if (lobby != null) lobby.ShiftMessage -= OnMessage;
            foreach (var (item, grabbed, dropped) in subscriptions)
            {
                if (item == null) continue;
                item.Grabbed -= grabbed;
                item.Dropped -= dropped;
            }
        }

        void OnLocalGrab(Net net)
        {
            if (net.UpdatingCarriers || net.HeldHere || net.Banked) return;
            net.HeldHere = true;
            ChooseOwner(net);
            lobby.SendShift("G|" + items.IndexOf(net), true);
        }

        void OnLocalDrop(Net net)
        {
            if (net.UpdatingCarriers || !net.HeldHere || net.Banked || net.Item.HolderCount > net.Carriers.Count) return;
            net.HeldHere = false;
            ChooseOwner(net);
            Rigidbody2D body = net.Item.Body;
            net.SentPosition = body.position;
            net.SentRotation = body.rotation;
            lobby.SendShift("R|" + items.IndexOf(net) + "|" + N(body.position.x) + "|" + N(body.position.y) + "|" +
                N(body.rotation) + "|" + N(body.linearVelocity.x) + "|" + N(body.linearVelocity.y), true);
        }

        void OnMessage(int sender, string payload)
        {
            string[] parts = payload.Split('|');
            if (parts.Length < 2) return;
            switch (parts[0])
            {
                case "G": if (TryNet(parts[1], out Net grabbed)) RemoteGrab(sender, grabbed); break;
                case "R":
                    if (parts.Length == 7 && TryNet(parts[1], out Net dropped) && TryF(parts[2], out float x) &&
                        TryF(parts[3], out float y) && TryF(parts[4], out float rot) &&
                        TryF(parts[5], out float vx) && TryF(parts[6], out float vy))
                        RemoteDrop(sender, dropped, new Vector2(x, y), rot, new Vector2(vx, vy));
                    break;
                case "D":
                    if (parts.Length == 3 && int.TryParse(parts[1], out int id) && int.TryParse(parts[2], out int value))
                        RemoteDeposit(id, value);
                    break;
                case "I": ReadPositions(sender, payload.Substring(2)); break;
                case "E": if (!lobby.IsHost) ReadMonsters(payload.Substring(2)); break;
                case "K":
                    if (!lobby.IsHost && parts.Length == 4 && TryMonster(parts[1], out Monster dead) &&
                        TryF(parts[2], out float kx) && TryF(parts[3], out float ky))
                        MonsterGone(dead, new Vector2(kx, ky));
                    break;
                case "F":
                    if (!lobby.IsHost && parts.Length == 6 && TryMonster(parts[1], out Monster shooter) &&
                        TryF(parts[2], out float fx) && TryF(parts[3], out float fy) &&
                        TryF(parts[4], out float dx) && TryF(parts[5], out float dy))
                        StartCoroutine(ShowShot(shooter.Enemy, new Vector2(fx, fy), new Vector2(dx, dy)));
                    break;
                case "T":
                    if (lobby.IsHost && parts.Length == 3 && TryMonster(parts[1], out Monster hit) &&
                        int.TryParse(parts[2], out int shot) && hit.Enemy != null)
                        hit.Enemy.TakeShot(shot);
                    break;
                case "C": ApplyEconomy(parts[1]); break;
                case "N":
                    if (lobby.IsHost && parts.Length == 4 && TryF(parts[1], out float nx) && TryF(parts[2], out float ny) &&
                        TryF(parts[3], out float nr))
                    {
                        applyingNoise = true;
                        try { run.ReportNoise(new Vector2(nx, ny), nr); }
                        finally { applyingNoise = false; }
                    }
                    break;
                case "B":
                    if (parts.Length == 5 && TryF(parts[1], out float bx) && TryF(parts[2], out float by) &&
                        TryF(parts[3], out float bdx) && TryF(parts[4], out float bdy))
                        StartCoroutine(ShowCrewShot(new Vector2(bx, by), new Vector2(bdx, bdy)));
                    break;
                case "S":
                    if (!lobby.IsHost && parts.Length == 4 && int.TryParse(parts[1], out int soulId) &&
                        TryF(parts[2], out float sx) && TryF(parts[3], out float sy) && soulId >= items.Count)
                    {
                        pendingSoulId = soulId;
                        try { run.SpawnSoul(new Vector2(sx, sy)); }
                        finally { pendingSoulId = -1; }
                    }
                    break;
                case "X":
                    if (parts.Length == 3 && TryNet(parts[1], out Net stolen) && int.TryParse(parts[2], out int robbed))
                        Stolen(stolen, robbed);
                    break;
                case "V":
                    // A teammate extracted: leave with them. Don't announce it again.
                    extractSent = true;
                    run.ExtractWithCrew();
                    break;
                case "H":
                    if (parts.Length == 3 && int.TryParse(parts[1], out int victim) && victim == lobby.LocalId &&
                        int.TryParse(parts[2], out int damage) && run.Crew.Count > 0 && run.Crew[0] != null)
                        run.Crew[0].Damage(damage);
                    break;
            }
        }

        // ---- Monsters --------------------------------------------------------------------------------

        bool TryMonster(string text, out Monster monster)
        {
            monster = null;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) ||
                index < 0 || index >= monsters.Count) return false;
            monster = monsters[index];
            return !monster.Gone && monster.Enemy != null;
        }

        void ReadMonsters(string data)
        {
            foreach (string entry in data.Split(';'))
            {
                string[] f = entry.Split(',');
                if (f.Length != 5 || !TryMonster(f[0], out Monster monster) || !TryF(f[1], out float x) ||
                    !TryF(f[2], out float y) || !int.TryParse(f[3], out int pose)) continue;
                monster.Target = new Vector2(x, y);
                monster.Pose = pose;
                monster.Flip = f[4] == "1";
                monster.HasTarget = true;
            }
        }

        void MonsterGone(Monster monster, Vector2 position)
        {
            monster.Gone = true;
            FacilityEnemy enemy = monster.Enemy;
            if (enemy == null) return;
            if (enemy.Kind == EnemyKind.Banger)
            {
                run.Sound.PlayExplosion(position);
                float radius = enemy.Stats.blastRadius;
                SpriteRenderer blast = run.Draw(run.transform, "Blast", Dot(), position, Vector2.one * (radius * 2f),
                    new Color(1f, 0.35f, 0.15f, 0.55f), 8);
                Destroy(blast.gameObject, 0.24f);
            }
            else run.Sound.PlayEnemyDeath(enemy.Kind, position);
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }

        // The captain's Stealer took this item: the carrier lets go, everyone follows the captain's reports.
        void Stolen(Net net, int victim)
        {
            if (net.Banked || net.Item == null) return;
            if (victim == lobby.LocalId && net.HeldHere)
            {
                net.HeldHere = false;   // so the drop below is not announced as a normal drop
                foreach (CrewHealth member in run.Crew)
                    if (member != null && member.Grab.HeldItem == net.Item) member.Grab.ReleaseHeldItem();
            }
            ClearCarriers(net);
            net.LastRemoteAt = Time.unscaledTime;
        }

        System.Collections.IEnumerator ShowCrewShot(Vector2 position, Vector2 direction)
        {
            run.Sound.PlayBlaster(position);
            SpriteRenderer shot = run.Draw(run.transform, "Crew shot", Dot(), position, Vector2.one * 0.18f,
                new Color(0.5f, 0.93f, 1f), 8);
            for (float elapsed = 0f; elapsed < .65f; elapsed += Time.deltaTime)
            {
                Vector2 next = position + direction * (13f * Time.deltaTime);
                if (!run.IsClear(position, next)) break;
                position = next;
                shot.transform.position = position;
                yield return null;
            }
            Destroy(shot.gameObject);
        }

        // Shots on other phones are only a picture: the damage is decided on the captain's phone.
        System.Collections.IEnumerator ShowShot(FacilityEnemy shooter, Vector2 position, Vector2 direction)
        {
            run.Sound.PlayOldManShot(position);
            float speed = shooter != null ? shooter.Stats.projectileSpeed : 8f;
            float lifetime = shooter != null ? shooter.Stats.projectileLifetime : 1f;
            SpriteRenderer shot = run.Draw(run.transform, "Shot", Dot(), position, Vector2.one * 0.18f,
                new Color(1f, 0.78f, 0.35f), 8);
            for (float elapsed = 0f; elapsed < lifetime; elapsed += Time.deltaTime)
            {
                Vector2 next = position + direction * (speed * Time.deltaTime);
                if (!run.IsClear(position, next)) break;
                position = next;
                shot.transform.position = position;
                yield return null;
            }
            Destroy(shot.gameObject);
        }

        Sprite Dot()
        {
            if (dot != null) return dot;
            const int size = 32;
            dotTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude < size / 2f
                    ? Color.white : Color.clear;
            dotTexture.SetPixels(pixels);
            dotTexture.Apply();
            dot = Sprite.Create(dotTexture, new Rect(0, 0, size, size), Vector2.one / 2f, size);
            return dot;
        }

        void UpdatePuppets(float blend)
        {
            foreach (Monster monster in monsters)
            {
                if (monster.Gone || !monster.HasTarget || monster.Enemy == null) continue;
                Vector2 current = monster.Enemy.transform.position;
                monster.Enemy.ApplyNetworkPose(Vector2.Lerp(current, monster.Target, blend),
                    (EnemyPose)monster.Pose, monster.Flip);
            }
        }

        void UpdateCaptain(float blend)
        {
            // Stand-ins for teammates: follow their reported position, mirror downed/alive, forward damage.
            foreach (var player in lobby.Players)
            {
                if (player.Id == lobby.LocalId || !lobby.Crew.TryGetValue(player.Id, out CrewStatus status)) continue;
                if (!standIns.TryGetValue(player.Id, out StandIn standIn))
                {
                    if (status.State != CrewState.Playing) continue;
                    CrewHealth body = run.SpawnRemoteCrew(status.Position);
                    if (body == null) continue;
                    standIn = new StandIn { Body = body, LastHealth = body.Health, Reported = status.Position };
                    standIns[player.Id] = standIn;
                }
                CrewHealth stand = standIn.Body;
                if (stand == null) { standIns.Remove(player.Id); break; }
                if (status.State != CrewState.Playing)
                {
                    standIn.Reported = status.Position;
                    standIn.MovedAt = -10f;
                    if (stand.gameObject.activeSelf) stand.gameObject.SetActive(false);
                    continue;
                }
                if (stand.Health < standIn.LastHealth)
                    lobby.SendShift("H|" + player.Id + "|" + (standIn.LastHealth - stand.Health), true);
                standIn.LastHealth = stand.Health;
                if (!stand.IsAlive)
                {
                    stand.ReviveAt(status.Position);
                    standIn.LastHealth = stand.Health;
                }
                else if (!stand.gameObject.activeSelf)
                    stand.gameObject.SetActive(true);

                Vector2 step = status.Position - standIn.Reported;
                if (step.sqrMagnitude > .0004f)
                {
                    standIn.Heading = step.normalized;
                    standIn.Reported = status.Position;
                    standIn.MovedAt = Time.unscaledTime;
                }
                stand.Controller.SetNetworkMovement(Time.unscaledTime - standIn.MovedAt < .3f
                    ? standIn.Heading : Vector2.zero);
                Rigidbody2D rb = stand.GetComponent<Rigidbody2D>();
                Vector2 next = Vector2.Lerp(stand.Position, status.Position, blend);
                if (rb != null) rb.position = next;
                stand.transform.position = next;
            }
            foreach (int id in new List<int>(standIns.Keys))
                if (!lobby.Players.Exists(p => p.Id == id))
                {
                    run.RemoveRemoteCrew(standIns[id].Body);
                    standIns.Remove(id);
                }

            if (Time.unscaledTime < nextEnemySend) return;
            nextEnemySend = Time.unscaledTime + EnemyInterval;
            // Stand-ins stay invisible even if a player script made a renderer at runtime.
            foreach (StandIn standIn in standIns.Values)
                if (standIn.Body != null)
                    foreach (Renderer renderer in standIn.Body.GetComponentsInChildren<Renderer>(true))
                        renderer.forceRenderingOff = true;
            enemyBatch.Clear();
            for (int i = 0; i < monsters.Count; i++)
            {
                Monster monster = monsters[i];
                if (monster.Gone) continue;
                FacilityEnemy enemy = monster.Enemy;
                if (enemy == null || !enemy.gameObject.activeInHierarchy)
                {
                    monster.Gone = true;
                    lobby.SendShift("K|" + i + "|" + N(monster.LastSeen.x) + "|" + N(monster.LastSeen.y), true);
                    continue;
                }
                Vector2 position = enemy.transform.position;
                monster.LastSeen = position;
                enemyBatch.Append(enemyBatch.Length == 0 ? "E|" : ";").Append(i).Append(',').Append(N(position.x))
                    .Append(',').Append(N(position.y)).Append(',').Append((int)enemy.NetworkPose).Append(',')
                    .Append(enemy.NetworkFlip ? '1' : '0');
            }
            if (enemyBatch.Length > 0) lobby.SendShift(enemyBatch.ToString(), false);
        }

        void ChooseOwner(Net net)
        {
            int owner = net.HeldHere ? lobby.LocalId : -1;
            foreach (int id in net.Carriers.Keys)
                if (owner < 0 || id < owner) owner = id;
            if (net.Owner == owner) return;
            net.Owner = owner;
            Rigidbody2D body = net.Item.Body;
            net.Target = body.position;
            net.TargetRotation = body.rotation;
            if (owner < 0) return;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.bodyType = owner == lobby.LocalId ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        }

        void RemoveCarrier(Net net, int id)
        {
            if (net.Item != null && net.HeldHere && net.Item.HolderCount == net.Carriers.Count)
                OnLocalDrop(net);
            Rigidbody2D proxy = net.Carriers[id];
            net.Carriers.Remove(id);
            net.UpdatingCarriers = true;
            try
            {
                if (net.Item != null && proxy != null) net.Item.Release(proxy);
            }
            finally
            {
                net.UpdatingCarriers = false;
                if (proxy != null) Destroy(proxy.gameObject);
            }
            if (net.Item != null) ChooseOwner(net);
        }

        void ClearCarriers(Net net)
        {
            if (net.Carriers.Count == 0) return;
            foreach (int id in new List<int>(net.Carriers.Keys)) RemoveCarrier(net, id);
        }

        void RemoteGrab(int sender, Net net)
        {
            if (net.Banked || net.Item == null || sender == lobby.LocalId || net.Carriers.ContainsKey(sender)) return;
            // Resolve simultaneous grabs beyond the two slots identically on every phone.
            if (net.Item.HolderCount >= 2)
            {
                int highest = net.HeldHere ? lobby.LocalId : -1;
                foreach (int id in net.Carriers.Keys) highest = Math.Max(highest, id);
                if (sender >= highest) return;
                if (highest == lobby.LocalId)
                {
                    foreach (CrewHealth member in run.Crew)
                        if (member != null && member.Grab.HeldItem == net.Item) member.Grab.ReleaseHeldItem();
                }
                else RemoveCarrier(net, highest);
            }

            // No collider or controller. TryGrab includes this body in the normal carry forces.
            var proxy = new GameObject("Remote carrier").AddComponent<Rigidbody2D>();
            proxy.bodyType = RigidbodyType2D.Kinematic;
            proxy.position = lobby.Crew.TryGetValue(sender, out CrewStatus status)
                ? status.Position : net.Item.Body.position;
            net.UpdatingCarriers = true;
            try
            {
                if (!net.Item.TryGrab(proxy)) { Destroy(proxy.gameObject); return; }
                net.Carriers.Add(sender, proxy);
            }
            finally { net.UpdatingCarriers = false; }
            ChooseOwner(net);
        }

        void RemoteDrop(int sender, Net net, Vector2 position, float rotation, Vector2 velocity)
        {
            if (net.Banked || net.Item == null || !net.Carriers.ContainsKey(sender)) return;
            bool wasOwner = net.Owner == sender;
            RemoveCarrier(net, sender);
            if (!wasOwner) return;
            net.Target = position;
            net.TargetRotation = rotation;
            Follow(net, position, rotation);
            net.Item.Body.linearVelocity = velocity;
            net.LastRemoteAt = Time.unscaledTime;
        }

        void RemoteDeposit(int id, int value)
        {
            if (id < 0) { applyRemoteDeposit?.Invoke(null, value); return; }
            if (id >= items.Count) return;
            Net net = items[id];
            if (net.Banked || net.Item == null) return;
            net.Banked = true;
            ClearCarriers(net);
            applyRemoteDeposit?.Invoke(net.Item, net.Item.SalePrice);
        }

        void ReadPositions(int sender, string data)
        {
            foreach (string entry in data.Split(';'))
            {
                string[] f = entry.Split(',');
                if (f.Length != 4 || !TryNet(f[0], out Net net) || net.Banked || (net.HeldHere && net.Owner == lobby.LocalId) || net.Item == null ||
                    !TryF(f[1], out float x) || !TryF(f[2], out float y) || !TryF(f[3], out float rot))
                    continue;
                var position = new Vector2(x, y);
                if (net.Carriers.Count > 0 && net.Owner == sender)
                {
                    net.Target = position;
                    net.TargetRotation = rot;
                }
                else if (net.Carriers.Count == 0 && net.Item.Body.simulated)
                {
                    if (Vector2.Distance(net.Item.Body.position, position) > MovedEnough ||
                        Mathf.Abs(Mathf.DeltaAngle(net.Item.Body.rotation, rot)) > 2f)
                        Follow(net, position, rot);
                    net.LastRemoteAt = Time.unscaledTime;
                }
            }
        }

        void Update()
        {
            if (lobby == null || !lobby.Started) { Destroy(gameObject); return; }
            if (!lobby.IsConnected)
            {
                // The room is gone (e.g. the captain left): finish the shift alone. Items a teammate was
                // carrying drop where they were, and with this component gone the monsters run local AI again.
                foreach (Net net in items) ClearCarriers(net);
                Destroy(gameObject);
                return;
            }
            float blend = 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
            if (lobby.IsHost) UpdateCaptain(blend);
            else UpdatePuppets(blend);
            foreach (Net net in items)
            {
                if (net.Item == null || net.Banked) continue;
                if (net.Carriers.Count == 0) continue;
                // Dropped fires only on the last release. Detect a local release while a proxy remains.
                if (net.HeldHere && net.Item.HolderCount == net.Carriers.Count) OnLocalDrop(net);
                int left = -1;
                foreach (var carrier in net.Carriers)
                {
                    if (!lobby.Players.Exists(p => p.Id == carrier.Key)) left = carrier.Key;
                    else if (lobby.Crew.TryGetValue(carrier.Key, out CrewStatus status))
                        carrier.Value.position = status.Position;
                }
                if (left >= 0) RemoveCarrier(net, left);
                if (net.Owner >= 0 && net.Owner != lobby.LocalId)
                {
                    Rigidbody2D body = net.Item.Body;
                    body.linearVelocity = Vector2.zero;
                    body.angularVelocity = 0f;
                    Place(net.Item, Vector2.Lerp(body.position, net.Target, blend),
                        Mathf.LerpAngle(body.rotation, net.TargetRotation, blend));
                }
            }

            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + SendInterval;
            batch.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                Net net = items[i];
                if (net.Item == null || net.Banked || !net.Item.isActiveAndEnabled || (net.Owner >= 0 && net.Owner != lobby.LocalId))
                    continue;
                // Another phone is moving this item right now: follow it instead of reporting it back.
                if (!net.HeldHere && Time.unscaledTime - net.LastRemoteAt < FollowQuiet)
                    continue;
                Rigidbody2D body = net.Item.Body;
                bool moved = Vector2.Distance(body.position, net.SentPosition) > MovedEnough ||
                             Mathf.Abs(Mathf.DeltaAngle(body.rotation, net.SentRotation)) > 1f;
                if (!net.HeldHere && !moved) continue;
                net.SentPosition = body.position;
                net.SentRotation = body.rotation;
                if (batch.Length > 900) break;   // stays inside one unreliable packet
                batch.Append(batch.Length == 0 ? "I|" : ";").Append(i).Append(',').Append(N(body.position.x))
                    .Append(',').Append(N(body.position.y)).Append(',').Append(N(body.rotation));
            }
            if (batch.Length > 0) lobby.SendShift(batch.ToString(), false);
        }

        // Moves an item to a reported pose and remembers it as already known, so it is not reported back.
        static void Follow(Net net, Vector2 position, float rotation)
        {
            Place(net.Item, position, rotation);
            net.SentPosition = position;
            net.SentRotation = rotation;
            net.LastRemoteAt = Time.unscaledTime;
        }

        static void Place(GrabbableItem item, Vector2 position, float rotation)
        {
            Rigidbody2D body = item.Body;
            body.position = position;
            body.rotation = rotation;
            item.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
        }

        bool TryNet(string text, out Net net)
        {
            net = null;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) ||
                id < 0 || id >= items.Count) return false;
            net = items[id];
            return net.Item != null;
        }

        static bool TryF(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        static string N(float value) => value.ToString("F2", CultureInfo.InvariantCulture);
    }

    // Temporary bridge for PlayerModule versions without SetNetworkMovement.
    // C# prefers the instance method as soon as PlayerController provides it.
    internal static class StandInMovement
    {
        static readonly Action<PlayerController, Vector2> SetDirection =
            (Action<PlayerController, Vector2>)Delegate.CreateDelegate(typeof(Action<PlayerController, Vector2>),
                typeof(PlayerController).GetProperty(nameof(PlayerController.ActualMovementDirection)).GetSetMethod(true));

        internal static void SetNetworkMovement(this PlayerController controller, Vector2 direction)
            => SetDirection(controller, direction);
    }
}
