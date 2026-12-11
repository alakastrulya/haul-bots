using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityHud
    {
        private const float CardWidth = 194f;
        private const float CardHeight = 226f;

        private static readonly Color Ink = new Color32(16, 19, 31, 255);
        private static readonly Color Border = new Color32(64, 70, 93, 255);
        private static readonly Color Muted = new Color32(155, 166, 181, 255);
        private static readonly Color Paper = new Color32(233, 231, 222, 255);
        private static readonly Color Gold = new Color32(240, 194, 101, 255);
        private static readonly Color Green = new Color32(119, 211, 162, 255);
        private static readonly Color Red = new Color32(244, 131, 136, 255);
        private static readonly Color Violet = new Color32(98, 71, 152, 255);
        private static readonly Color Explored = new Color32(44, 51, 79, 255);

        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down
        };

        private readonly bool[,] visited;
        private readonly FacilityLayout layout;
        private GUIStyle label;
        private Vector2Int current;
        private bool shopOpen;

        internal FacilityHud(FacilityLayout layout)
        {
            this.layout = layout;
            visited = new bool[layout.RoomColumns, layout.RoomRows];
        }

        internal void Visit(Vector2Int room)
        {
            current = room;
            visited[room.x, room.y] = true;
        }

        internal bool IsVisited(Vector2Int room) => visited[room.x, room.y];

        internal static Rect ViewArea() => GetPlacement(out _, out _, out _);

        private static Rect GetPlacement(out Vector2 cargo, out Vector2 map, out float scale)
        {
            Rect safe = Screen.safeArea;
            float screenWidth = Mathf.Max(1, Screen.width);
            float screenHeight = Mathf.Max(1, Screen.height);
            float top = screenHeight - safe.yMax;
            bool sideCards = safe.width >= 560f && safe.width / Mathf.Max(1f, safe.height) >= 1.35f;
            scale = sideCards
                ? Mathf.Clamp(safe.width / 1060f, 0.72f, 1.28f)
                : Mathf.Clamp((safe.width - 27f) / (2f * CardWidth), 0.38f, 1.05f);
            float margin = 9f;
            float width = CardWidth * scale;
            cargo = new Vector2(safe.xMin + margin, top + margin);
            map = new Vector2(safe.xMax - width - margin, top + margin);
            Rect view = sideCards
                ? Rect.MinMaxRect(cargo.x + width + margin, top, map.x - margin, top + safe.height)
                : Rect.MinMaxRect(safe.xMin, top + CardHeight * scale + 2f * margin, safe.xMax, top + safe.height);
            return new Rect(view.x / screenWidth, view.y / screenHeight,
                Mathf.Max(0.25f, view.width / screenWidth), Mathf.Max(0.25f, view.height / screenHeight));
        }

        internal void Draw(FacilityRun run, string roomName, CrewHealth player, int seed)
        {
            label ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset(0, 0, 0, 0) };
            Matrix4x4 saved = GUI.matrix;
            Color savedColor = GUI.color;
            if (run.Economy.Extracted)
            {
                if (shopOpen)
                    DrawShop(run);
                else
                    DrawVictory(run);
            }
            else if (run.Lost)
                DrawDefeat(run);
            else
            {
                GetPlacement(out Vector2 cargo, out Vector2 map, out float scale);
                GUI.matrix = saved * Matrix4x4.TRS(cargo, Quaternion.identity, Vector3.one * scale);
                DrawCargo(run, player);
                GUI.matrix = saved * Matrix4x4.TRS(map, Quaternion.identity, Vector3.one * scale);
                DrawMap(roomName, seed, run.Floor, run.Crew.Count > 1);
            }
            GUI.matrix = saved;
            GUI.color = savedColor;
        }

        private void DrawCargo(FacilityRun run, CrewHealth player)
        {
            FacilityEconomy economy = run.Economy;
            Card("SHIFT QUOTA", Gold);
            Text(new Rect(13, 29, 169, 28), $"${economy.Banked:N0} / ${economy.Quota:N0}", 20, Gold, true);
            Meter(new Rect(14, 62, 166, 6), economy.Banked / (float)Mathf.Max(1, economy.Quota), Gold);
            string cargoStatus = economy.QuotaMet ? (run.CanExtract ? "Ready to extract" :
                "Bring surviving crew to truck") : "Drop valuables on the truck pad";
            Text(new Rect(14, 73, 169, 17), cargoStatus, 11, Paper);
            if (player.Grab.HeldItem is GrabbableItem held)
                Text(new Rect(14, 92, 169, 17), held.IsCargoCart ? "Cart  ·  Drop loot on the tray" :
                    $"Carrying  ${held.SalePrice:N0}", 11, Gold);
            else
                Text(new Rect(14, 92, 169, 17), $"Wallet  ${economy.Credits:N0}", 11, Green);
            Fill(new Rect(14, 113, 166, 1), Border);
            Text(new Rect(14, 120, 94, 17), player.IsAlive ? "P1 HULL" : "P1 DOWN", 11, Muted, true);
            Text(new Rect(106, 118, 73, 20), $"{player.Health} / {player.MaxHealth}", 13, Green, true, TextAnchor.MiddleRight);
            Meter(new Rect(14, 141, 166, 5), player.Health / (float)Mathf.Max(1, player.MaxHealth), Green);
            if (run.Crew.Count > 1)
                Text(new Rect(14, 149, 165, 16), run.Crew[1].IsAlive ?
                    $"P2 hull {run.Crew[1].Health}   ·   Tab view" :
                    economy.QuotaMet ? "P2 down   ·   Return to truck" : "P2 down   ·   Reach quota", 10, Muted);
            else if (!Application.isMobilePlatform)
                Text(new Rect(14, 149, 165, 16), "E  Grab / Drop   Q / R  Rotate", 10, Muted);

            if (run.InTruck && !economy.Extracted && !run.Lost)
            {
                if (run.CanJoin && Button(new Rect(14, 169, 74, 24), "Add player"))
                    run.JoinCrew();
                if (Button(new Rect(94, 169, 86, 24), "Extract [F]", run.CanExtract))
                    run.Extract();
            }

            CrewHealth viewed = run.ViewedPlayer;
            if (!economy.Extracted && !run.Lost && (economy.BoostPacked || economy.BlasterPacked))
            {
                bool partner = viewed != player;
                float boost = viewed.Controller.SpeedBoostRemaining;
                string boostLabel = boost > 0f ? $"Boost {Mathf.CeilToInt(boost)}s" : $"Boost [{(partner ? "N" : "B")}]";
                if (Button(new Rect(14, 198, 76, 21), boostLabel, economy.BoostAvailable && viewed.IsAlive))
                    run.UseSpeedBoost(viewed);
                string fireLabel = $"Fire [{(partner ? "H" : "G")}]  {economy.Ammo}";
                if (Button(new Rect(94, 198, 86, 21), fireLabel, economy.Ammo > 0 && viewed.IsAlive))
                    run.FireBlaster(viewed);
            }
        }

        private void DrawMap(string roomName, int seed, int floor, bool localPartner)
        {
            Card($"FACILITY MAP   /   FLOOR {floor}", Green);
            Text(new Rect(14, 29, 166, 19), roomName, 13, Paper, true);
            Fill(new Rect(13, 53, 168, 92), new Color32(11, 14, 24, 255));

            for (int x = 0; x < layout.RoomColumns; x++)
            for (int y = 0; y < layout.RoomRows; y++)
            {
                var room = new Vector2Int(x, y);
                if (!IsVisited(room))
                    continue;

                Vector2 point = MapPoint(room);
                foreach (Vector2Int direction in Directions)
                {
                    if (!layout.HasDoor(room, direction))
                        continue;

                    Vector2Int neighbor = room + direction;
                    Vector2 end = MapPoint(neighbor);
                    if (!IsVisited(neighbor))
                        end = Vector2.Lerp(point, end, 0.5f);
                    Vector2 minimum = Vector2.Min(point, end);
                    Vector2 span = Vector2.Max(point, end) - minimum;
                    Fill(new Rect(minimum.x - 1f, minimum.y - 1f, span.x + 2f, span.y + 2f), Border);
                }
            }

            for (int x = 0; x < layout.RoomColumns; x++)
            for (int y = 0; y < layout.RoomRows; y++)
            {
                var room = new Vector2Int(x, y);
                if (!IsVisited(room))
                    continue;

                Vector2 point = MapPoint(room);
                float markerWidth = Mathf.Min(10f, 134f / (layout.RoomColumns - 1) * 0.36f);
                float markerHeight = Mathf.Min(8f, 64f / (layout.RoomRows - 1) * 0.4f);
                bool isCurrent = room == current;
                Color edge = isCurrent ? Gold : room == Vector2Int.zero ? Green : Border;
                Fill(new Rect(point.x - markerWidth, point.y - markerHeight, markerWidth * 2f, markerHeight * 2f), edge);
                Fill(new Rect(point.x - markerWidth + 1f, point.y - markerHeight + 1f, markerWidth * 2f - 2f, markerHeight * 2f - 2f), isCurrent ? Violet : Explored);
                if (room == Vector2Int.zero)
                    Fill(new Rect(point.x - 3f, point.y - 2f, 6f, 4f), Green);
                else if (isCurrent)
                    Fill(new Rect(point.x - 2f, point.y - 2f, 4f, 4f), Gold);
            }

            Fill(new Rect(14, 156, 5, 5), Gold);
            Text(new Rect(23, 149, 34, 18), "You", 10, Muted);
            Fill(new Rect(59, 156, 5, 5), Green);
            Text(new Rect(68, 149, 55, 18), "Truck", 10, Muted);
            Text(new Rect(117, 149, 63, 18), $"#{seed}", 10, Muted, false, TextAnchor.MiddleRight);
            if (localPartner)
                Text(new Rect(14, 174, 166, 31), "P2  IJKL move  U grab  O / P rotate", 10, Muted);
        }

        private void DrawShop(FacilityRun run)
        {
            Rect panel = Overlay(344, 259);
            FacilityEconomy economy = run.Economy;
            Text(new Rect(panel.x + 14, panel.y + 8, 315, 28), $"Floor {run.Floor} clear  /  Supply shop", 18, Gold, true);
            Text(new Rect(panel.x + 14, panel.y + 39, 315, 20),
                $"Payout  ${economy.Banked:N0}      Wallet  ${economy.Credits:N0}", 13, Green);
            if (ShopRow(panel, 68, "Speed boost   +35% for 10s", FacilityEconomy.BoostPrice, economy.BoostPacked, economy.Credits))
                economy.BuyBoost();
            if (ShopRow(panel, 102, "Crew blaster   6 shared shots", FacilityEconomy.BlasterPrice, economy.BlasterPacked, economy.Credits))
                economy.BuyBlaster();
            if (ShopRow(panel, 136, "Reinforced hull   +25 max hull", FacilityEconomy.HullPrice, economy.HasHull, economy.Credits))
                economy.BuyHull();
            if (ShopRow(panel, 170, "Motor upgrade   +15% speed", FacilityEconomy.MotorPrice, economy.HasMotor, economy.Credits))
                economy.BuyMotor();
            if (Button(new Rect(panel.x + 14, panel.y + 218, 207, 27), "Start next floor"))
                run.RestartOrContinue();
            if (Button(new Rect(panel.x + 230, panel.y + 218, 100, 27), "В меню"))
                run.ReturnToMenu();
        }

        private bool ShopRow(Rect panel, int y, string title, int price, bool owned, int credits)
        {
            Text(new Rect(panel.x + 14, panel.y + y, 216, 27), title, 12, Paper);
            return Button(new Rect(panel.x + 240, panel.y + y, 90, 27),
                owned ? "Purchased" : $"${price:N0}", !owned && credits >= price);
        }

        private void DrawVictory(FacilityRun run)
        {
            Rect panel = Outcome("Победа", $"Этаж {run.Floor} пройден",
                $"Добыча  ${run.Economy.Banked:N0}  /  Квота  ${run.Economy.Quota:N0}", Green);
            if (Button(new Rect(16, panel.height - 49, 176, 33), "В магазин"))
                shopOpen = true;
            if (Button(new Rect(202, panel.height - 49, 102, 33), "В меню"))
                run.ReturnToMenu();
        }

        private void DrawDefeat(FacilityRun run)
        {
            Rect panel = Outcome("Поражение", $"Экипаж погиб на этаже {run.Floor}",
                $"Лучший этаж  {run.Economy.BestFloor}  /  Рекорд  ${run.Economy.BestMoney:N0}", Red);
            if (Button(new Rect(16, panel.height - 49, 176, 33), "Повторить этаж"))
                run.RestartOrContinue();
            if (Button(new Rect(202, panel.height - 49, 102, 33), "В меню"))
                run.ReturnToMenu();
        }

        private Rect Outcome(string title, string subtitle, string details, Color accent)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color32(6, 8, 14, 217));
            Rect panel = Overlay(320, 166);
            Fill(new Rect(1, 1, panel.width - 2, 3), accent);
            Text(new Rect(16, 15, 288, 34), title, 25, accent, true);
            Text(new Rect(16, 53, 288, 24), subtitle, 15, Paper, true);
            Text(new Rect(16, 81, 288, 20), details, 12, Muted);
            return panel;
        }

        private static Rect Overlay(int width, int height)
        {
            Rect safe = Screen.safeArea;
            float scale = Mathf.Clamp(Mathf.Min((safe.width - 12f) / width, (safe.height - 12f) / height), 0.1f, 1f);
            Vector2 center = new Vector2(safe.center.x, Screen.height - safe.center.y);
            Vector2 origin = center - new Vector2(width, height) * (scale / 2f);
            GUI.matrix *= Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one * scale);
            Rect panel = new Rect(0, 0, width, height);
            Fill(panel, Border);
            Fill(new Rect(panel.x + 1, panel.y + 1, width - 2, height - 2), Ink);
            return panel;
        }

        private static bool Button(Rect position, string title, bool enabled = true)
        {
            GUI.color = Color.white;
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            bool pressed = GUI.Button(position, title);
            GUI.enabled = previous;
            return pressed;
        }

        private Vector2 MapPoint(Vector2Int room) => new Vector2(
            30f + 134f * room.x / (layout.RoomColumns - 1),
            131f - 64f * room.y / (layout.RoomRows - 1));

        private void Card(string title, Color accent)
        {
            Fill(new Rect(2, 3, CardWidth, CardHeight), new Color32(7, 9, 15, 255));
            Fill(new Rect(0, 0, CardWidth, CardHeight), Border);
            Fill(new Rect(1, 1, CardWidth - 2, CardHeight - 2), Ink);
            Fill(new Rect(1, 1, CardWidth - 2, 2), accent);
            Text(new Rect(13, 9, 167, 17), title, 11, Muted, true);
        }

        private static void Meter(Rect position, float fraction, Color color)
        {
            Fill(position, Border);
            position.width *= Mathf.Clamp01(fraction);
            Fill(position, color);
        }

        private void Text(Rect position, string text, int size, Color color,
            bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            GUI.color = Color.white;
            label.fontSize = size;
            label.normal.textColor = color;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            GUI.Label(position, text, label);
        }

        private static void Fill(Rect position, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(position, Texture2D.whiteTexture);
        }
    }
}
