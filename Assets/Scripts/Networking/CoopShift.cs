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
    ///  - a grab is announced (G), and on the other phones the item is taken out of physics and follows
    ///    the carrier's reported position, so you see what a teammate is hauling;
    ///  - a drop is announced with the resting pose and velocity (R), and physics resumes everywhere;
    ///  - whoever last touched a free item keeps reporting it while it still moves (pushed cart, slide);
    ///  - a deposit is announced (D), and every phone banks it once: the crew shares one bank and quota.
    /// Monsters are still simulated by each phone separately.
    /// Message formats (payload of LobbyService.SendShift):
    ///   G|id   R|id|x|y|rot|vx|vy   D|id|value (id -1: value only, e.g. a monster soul)   I|id,x,y,rot;...
    /// </summary>
    public sealed class CoopShift : MonoBehaviour
    {
        const float SendInterval = .125f;   // positions: 8 per second, like the crew status
        const float Smoothing = 14f;        // how fast a remote-carried item catches up with reports
        const float FreeCorrection = .2f;   // a free item further than this from its owner's report is moved
        const float MovedEnough = .015f;

        sealed class Net
        {
            public GrabbableItem Item;
            public int RemoteHolder = -1;   // player id carrying it on another phone, -1 = nobody
            public int Owner = -1;          // player id that last touched it and reports its motion
            public bool HeldHere;
            public bool Banked;
            public Vector2 Target;
            public float TargetRotation;
            public Vector2 SentPosition;
            public float SentRotation;
        }

        static CoopShift active;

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
            get { var lobby = LobbyBootstrap.Lobby; return lobby != null && lobby.Started && lobby.IsConnected; }
        }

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

        void OnDestroy()
        {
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
            if (net.HeldHere) return;
            net.HeldHere = true;
            net.Owner = lobby.LocalId;
            lobby.SendShift("G|" + items.IndexOf(net), true);
        }

        void OnLocalDrop(Net net)
        {
            if (!net.HeldHere || net.Item.IsHeld) return;
            net.HeldHere = false;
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
            }
        }

        void RemoteGrab(int sender, Net net)
        {
            if (net.Banked || net.Item == null) return;
            if (net.HeldHere)
            {
                // Both grabbed at the same moment: the lower player id keeps it, the other lets go.
                if (lobby.LocalId < sender) return;
                foreach (CrewHealth member in run.Crew)
                    if (member != null && member.Grab.HeldItem == net.Item) member.Grab.ReleaseHeldItem();
                net.HeldHere = false;
            }
            net.RemoteHolder = sender;
            net.Owner = sender;
            Rigidbody2D body = net.Item.Body;
            net.Target = body.position;
            net.TargetRotation = body.rotation;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            // Out of physics: it can't be grabbed, deposited or pushed here while a teammate carries it.
            body.simulated = false;
        }

        void RemoteDrop(int sender, Net net, Vector2 position, float rotation, Vector2 velocity)
        {
            if (net.Banked || net.Item == null || net.RemoteHolder != sender) return;
            net.RemoteHolder = -1;
            net.Owner = sender;
            Place(net.Item, position, rotation);
            Rigidbody2D body = net.Item.Body;
            body.simulated = true;
            body.linearVelocity = velocity;
        }

        void RemoteDeposit(int id, int value)
        {
            if (id < 0) { applyRemoteDeposit?.Invoke(null, value); return; }
            if (id >= items.Count) return;
            Net net = items[id];
            if (net.Banked || net.Item == null) return;
            net.Banked = true;
            net.RemoteHolder = -1;
            net.Item.Body.simulated = true;
            applyRemoteDeposit?.Invoke(net.Item, net.Item.SalePrice);
        }

        void ReadPositions(int sender, string data)
        {
            foreach (string entry in data.Split(';'))
            {
                string[] f = entry.Split(',');
                if (f.Length != 4 || !TryNet(f[0], out Net net) || net.Banked || net.HeldHere || net.Item == null ||
                    !TryF(f[1], out float x) || !TryF(f[2], out float y) || !TryF(f[3], out float rot))
                    continue;
                var position = new Vector2(x, y);
                if (net.RemoteHolder == sender)
                {
                    net.Target = position;
                    net.TargetRotation = rot;
                }
                else if (net.RemoteHolder < 0 && net.Owner == sender && net.Item.Body.simulated &&
                         Vector2.Distance(net.Item.Body.position, position) > FreeCorrection)
                {
                    Place(net.Item, position, rot);
                }
            }
        }

        void Update()
        {
            if (lobby == null || !lobby.Started) { Destroy(gameObject); return; }
            float blend = 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
            foreach (Net net in items)
            {
                if (net.Item == null || net.Banked) continue;
                if (net.RemoteHolder >= 0)
                {
                    if (!lobby.Players.Exists(p => p.Id == net.RemoteHolder))
                    {
                        // The carrier left the room: the item drops where it was last seen.
                        net.RemoteHolder = -1;
                        net.Owner = -1;
                        net.Item.Body.simulated = true;
                        continue;
                    }
                    Rigidbody2D body = net.Item.Body;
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
                if (net.Item == null || net.Banked || !net.Item.isActiveAndEnabled || net.Owner != lobby.LocalId ||
                    net.RemoteHolder >= 0)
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
}
