using HaulBots.Networking;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityHud
    {
        private const float CardWidth = 194f;
        private const float CargoHeight = 278f;
        private const float MapBodyHeight = 257f;
        private const float MapHeight = MapBodyHeight + FacilityCrewPing.PanelHeight;
        private const float ModalScreenShare = 0.86f;
        private static bool HasTouch => Touchscreen.current != null;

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

        private readonly FacilityRun run;
        private readonly FacilityLayout layout;
        private readonly GameObject root;
        private readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        private readonly RectTransform cargo;
        private readonly RectTransform map;
        private readonly RectTransform shop;
        private readonly RectTransform outcome;
        private readonly RectTransform pause;
        private readonly RectTransform modalFrame;
        private readonly GameObject modal;
        private readonly RectTransform quotaMeter;
        private readonly RectTransform hullMeter;
        private readonly Text quota;
        private readonly Text status;
        private readonly Text carrying;
        private readonly Text hullTitle;
        private readonly Text hull;
        private readonly Text partnerStatus;
        private readonly Text roomName;
        private readonly Text partnerControls;
        private readonly Text shopBalance;
        private readonly Text outcomeTitle;
        private readonly Text outcomeSubtitle;
        private readonly Text outcomeDetails;
        private readonly Image outcomeAccent;
        private readonly (Button button, Text label) join;
        private readonly (Button button, Text label) extract;
        private readonly (Button button, Text label) boost;
        private readonly (Button button, Text label) fire;
        private readonly Text ammoCount;
        private readonly (Button button, Text label) outcomeAction;
        private readonly (Button button, Text label, int price, Func<bool> owned)[] purchases;
        private readonly (RectTransform doors, Image edge, Image center, Image dot)[,] markers;
        private Vector2Int current = new Vector2Int(-1, -1);
        private bool shopOpen;
        private readonly ShiftAds.Offer offer = new ShiftAds.Offer();
        private readonly (Button button, Text label) doublePayout;
        private readonly Button outcomeMenu;
        private readonly RectTransform outcomeFill;
        private bool CanOffer => ShiftAds.Supported && !CoopShift.IsOnlineShift && run.Crew.Count == 1;
        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;
        private bool lastTouchLayout;
        private float lastDpi;

        private readonly FacilitySound sound;

        internal FacilityHud(FacilityRun run, int seed)
        {
            sound = run.Sound;
            this.run = run;
            layout = run.Layout;
            root = new GameObject("Facility HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, run.gameObject.scene);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            // Text is rasterised at fontSize x canvas scale; a transform scale only stretches it afterwards.
            // So the HUD scales through the canvas and Place divides by the same factor: sharp text on phones.
            uiScale = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) / 360f);
            canvas.scaleFactor = uiScale;
            var canvasRect = (RectTransform)root.transform;

            cargo = Card(canvasRect, LobbyText.Get("SHIFT QUOTA"), Gold, CargoHeight);
            quota = Label(cargo, new Rect(13, 29, 169, 31), "", 25, Gold, true);
            quotaMeter = Meter(cargo, new Rect(14, 62, 166, 7), Gold);
            status = Label(cargo, new Rect(14, 71, 169, 22), "", 14, Paper);
            carrying = Label(cargo, new Rect(14, 93, 169, 20), "", 14, Gold);
            Box(cargo, new Rect(14, 113, 166, 1), Border);
            hullTitle = Label(cargo, new Rect(14, 117, 94, 23), "", 14, Paper, true);
            hull = Label(cargo, new Rect(106, 117, 73, 23), "", 16, Green, true, TextAnchor.MiddleRight);
            hullMeter = Meter(cargo, new Rect(14, 141, 166, 5), Green);
            partnerStatus = Label(cargo, new Rect(14, 148, 165, 22), "", 12, Paper);
            join = MakeButton(cargo, new Rect(14, 172, 71, 44), LobbyText.Get("Add player"), run.JoinCrew);
            extract = MakeButton(cargo, new Rect(91, 172, 89, 44), LobbyText.Get("Extract"), run.Extract);
            boost = MakeButton(cargo, new Rect(14, 222, 90, 44), LobbyText.Get("Boost"), () => run.UseSpeedBoost(run.ViewedPlayer));
            fire = MakeButton(cargo, new Rect(110, 222, 70, 44), LobbyText.Get("Fire"), () => run.FireBlaster(run.ViewedPlayer));
            fire.button.gameObject.name = "Blaster fire";
            ammoCount = Label(cargo, new Rect(106, 222, 78, 44), "", 14, Paper, true, TextAnchor.MiddleCenter);
            ammoCount.gameObject.SetActive(false);

            map = Card(canvasRect, LobbyText.Format("FACILITY MAP / FLOOR {0}", run.Floor), Green, MapHeight);
            roomName = Label(map, new Rect(14, 27, 166, 24), "", 17, Paper, true);
            Box(map, new Rect(13, 53, 168, 92), new Color32(11, 14, 24, 255));
            markers = new (RectTransform, Image, Image, Image)[layout.RoomColumns, layout.RoomRows];
            BuildMap();
            Box(map, new Rect(14, 156, 5, 5), Gold);
            Label(map, new Rect(23, 146, 34, 23), LobbyText.Get("You"), 13, Paper);
            Box(map, new Rect(59, 156, 5, 5), Green);
            Label(map, new Rect(68, 146, 49, 23), LobbyText.Get("Truck"), 13, Paper);
            Label(map, new Rect(118, 146, 62, 23), $"#{seed}", 12, Muted, false, TextAnchor.MiddleRight);
            MakeButton(map, new Rect(14, 173, 166, 44), LobbyText.Get("Pause"), run.TogglePause);
            partnerControls = Label(map, new Rect(14, 219, 166, 30), LobbyText.Get("P2  IJKL move  U grab  O / P rotate"), 12, Paper);
            Box(map, new Rect(14, MapBodyHeight - 5, 166, 1), Border);
            RectTransform pings = Element(map, "Crew pings", new Rect(8, MapBodyHeight, CardWidth - 16, FacilityCrewPing.PanelHeight));
            pings.gameObject.AddComponent<FacilityCrewPing>().Initialize(pings, sound);

            var scrim = Box(canvasRect, default, new Color32(6, 8, 14, 217));
            scrim.gameObject.name = "Outcome overlay";
            scrim.rectTransform.anchorMin = Vector2.zero;
            scrim.rectTransform.anchorMax = Vector2.one;
            scrim.rectTransform.offsetMin = Vector2.zero;
            scrim.rectTransform.offsetMax = Vector2.zero;
            scrim.raycastTarget = true;
            modal = scrim.gameObject;
            modalFrame = Box(canvasRect, default, Ink).rectTransform;
            modalFrame.gameObject.name = "Mobile dialog background";

            FacilityEconomy economy = run.Economy;
            shop = Panel(canvasRect, "Supply shop", 344, 259);
            Label(shop, new Rect(14, 8, 315, 28), LobbyText.Format("Floor {0} clear / Supply shop", run.Floor), 18, Gold, true);
            shopBalance = Label(shop, new Rect(14, 39, 315, 20), "", 13, Green);
            purchases = new[]
            {
                ShopRow(68, LobbyText.Get("Speed boost   +35% for 10s"), FacilityEconomy.BoostPrice, () => economy.BoostPacked, () => economy.BuyBoost()),
                ShopRow(102, LobbyText.Get("Crew blaster   6 shared shots"), FacilityEconomy.BlasterPrice, () => economy.BlasterPacked, () => economy.BuyBlaster()),
                ShopRow(136, LobbyText.Get("Reinforced hull   +25 max hull"), FacilityEconomy.HullPrice, () => economy.HasHull, () => economy.BuyHull()),
                ShopRow(170, LobbyText.Get("Motor upgrade   +15% speed"), FacilityEconomy.MotorPrice, () => economy.HasMotor, () => economy.BuyMotor())
            };
            MakeButton(shop, new Rect(14, 218, 207, 27), LobbyText.Get("Start next floor"), run.RestartOrContinue);
            MakeButton(shop, new Rect(230, 218, 100, 27), LobbyText.Get("В меню"), run.ReturnToMenu);

            outcome = Box(canvasRect, new Rect(0, 0, 320, 166), Border).rectTransform;
            outcome.gameObject.name = "Floor result";
            outcomeFill = Box(outcome, new Rect(1, 1, 318, 164), Ink).rectTransform;
            outcomeAccent = Box(outcome, new Rect(1, 1, 318, 3), Green);
            outcomeTitle = Label(outcome, new Rect(16, 15, 288, 34), "", 25, Green, true);
            outcomeSubtitle = Label(outcome, new Rect(16, 53, 288, 24), "", 15, Paper, true);
            outcomeDetails = Label(outcome, new Rect(16, 81, 288, 20), "", 12, Muted);
            outcomeAction = MakeButton(outcome, new Rect(16, 117, 176, 33), "", () =>
            {
                if (offer.Showing) return;
                if (economy.Extracted)
                {
                    offer.Dispose();
                    shopOpen = true;
                }
                else
                    run.RestartOrContinue();
            });
            outcomeMenu = MakeButton(outcome, new Rect(202, 117, 102, 33), LobbyText.Get("В меню"), run.ReturnToMenu).button;
            doublePayout = MakeButton(outcome, new Rect(16, 158, 288, 33), "", () =>
            {
                if (!CanOffer || shopOpen || !economy.Extracted || economy.BonusPaid) return;
                offer.Show(() =>
                {
                    if (run != null && CanOffer && !shopOpen && economy.TryPayAdBonus())
                        shopOpen = true;
                });
            });
            doublePayout.button.gameObject.name = "Optional floor bonus";
            doublePayout.label.color = Gold;
            doublePayout.button.gameObject.SetActive(false);

            pause = Panel(canvasRect, "Pause", 320, 146);
            Label(pause, new Rect(16, 14, 288, 35), LobbyText.Get("Pause"), 25, Gold, true, TextAnchor.MiddleCenter);
            MakeButton(pause, new Rect(16, 72, 176, 44), LobbyText.Get("Resume"), run.TogglePause);
            MakeButton(pause, new Rect(202, 72, 102, 44), LobbyText.Get("В меню"), run.ReturnToMenu);

            modal.SetActive(false);
            modalFrame.gameObject.SetActive(false);
            pause.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
            outcome.gameObject.SetActive(false);
        }

        internal void Dispose()
        {
            offer.Dispose();
            UnityEngine.Object.Destroy(root);
        }

        internal void Refresh(string room, CrewHealth player)
        {
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            Rect safe = Screen.safeArea;
            bool touchLayout = HasTouch || Application.isMobilePlatform;
            float dpi = Screen.dpi;
            bool showOffer = run.Economy.Extracted && CanOffer && !shopOpen;
            float height = showOffer ? 207 : 166;
            bool resized = outcome.sizeDelta.y != height;
            if (resized)
            {
                outcome.sizeDelta = new Vector2(320, height);
                outcomeFill.sizeDelta = new Vector2(318, height - 2);
            }
            if (resized || screenSize != lastScreenSize || safe != lastSafeArea || touchLayout != lastTouchLayout || dpi != lastDpi)
            {
                lastScreenSize = screenSize;
                lastSafeArea = safe;
                lastTouchLayout = touchLayout;
                lastDpi = dpi;
                GetPlacement(out Vector2 cargoPosition, out Vector2 mapPosition, out float scale);
                Place(cargo, cargoPosition, scale);
                Place(map, mapPosition, scale);
                Vector2 dialogSize = safe.size * ModalScreenShare;
                Vector2 dialogCenter = new Vector2(safe.center.x, Screen.height - safe.center.y);
                modalFrame.sizeDelta = dialogSize;
                Place(modalFrame, dialogCenter - dialogSize / 2f, 1f);
                CenterPanel(shop, safe, touchLayout);
                CenterPanel(outcome, safe, touchLayout);
                CenterPanel(pause, safe, touchLayout);
            }

            FacilityEconomy economy = run.Economy;
            bool won = economy.Extracted;
            bool ended = won || run.Lost;
            bool paused = run.IsPaused;
            cargo.gameObject.SetActive(!ended && !paused);
            map.gameObject.SetActive(!ended && !paused);
            modal.SetActive(ended || paused);
            modalFrame.gameObject.SetActive(touchLayout && (ended || paused));
            pause.gameObject.SetActive(paused);
            shop.gameObject.SetActive(won && shopOpen);
            outcome.gameObject.SetActive(ended && !shopOpen);
            if (won && shopOpen)
            {
                shopBalance.text = LobbyText.Format("Payout ${0:N0}    Wallet ${1:N0}", economy.Payout, economy.Credits);
                foreach (var purchase in purchases)
                {
                    bool owned = purchase.owned();
                    purchase.label.text = owned ? LobbyText.Get("Purchased") : $"${purchase.price:N0}";
                    purchase.button.interactable = !owned && economy.Credits >= purchase.price;
                }
            }
            else if (ended)
            {
                doublePayout.button.gameObject.SetActive(showOffer);
                if (showOffer)
                {
                    offer.Prepare();
                    doublePayout.button.interactable = offer.Available;
                    doublePayout.label.text = offer.Available
                        ? LobbyText.Format("Watch ad: 2x payout (+${0:N0})", economy.Banked)
                        : LobbyText.Get(offer.Failed ? "Ad unavailable" : offer.Showing ? "Watching ad" : "Loading ad");
                    outcomeAction.button.interactable = outcomeMenu.interactable = !offer.Showing;
                }
                outcomeAccent.color = outcomeTitle.color = won ? Green : Red;
                outcomeTitle.text = won ? LobbyText.Get("Победа") : LobbyText.Get("Поражение");
                outcomeSubtitle.text = won ? LobbyText.Format("Floor {0} cleared", run.Floor) : LobbyText.Format("Crew lost on floor {0}", run.Floor);
                outcomeDetails.text = won ? LobbyText.Format("Loot ${0:N0} / Quota ${1:N0}", economy.Banked, economy.Quota) :
                    LobbyText.Format("Best floor {0} / Record ${1:N0}", economy.BestFloor, economy.BestMoney);
                outcomeAction.label.text = won ? LobbyText.Get("В магазин") : LobbyText.Get("Повторить этаж");
            }
            else if (!paused)
                RefreshGameplay(room, player);
        }

        private void RefreshGameplay(string room, CrewHealth player)
        {
            FacilityEconomy economy = run.Economy;
            quota.text = $"${economy.Banked:N0} / ${economy.Quota:N0}";
            quotaMeter.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                166f * Mathf.Clamp01(economy.Banked / (float)Mathf.Max(1, economy.Quota)));
            status.text = economy.QuotaMet ? (run.CanExtract ? LobbyText.Get("Ready to extract") :
                LobbyText.Get("Bring surviving crew to truck")) : LobbyText.Get("Drop valuables on the truck pad");
            GrabbableItem held = player.Grab.HeldItem;
            carrying.color = held != null ? Gold : Green;
            carrying.text = held == null ? LobbyText.Format("Wallet ${0:N0}", economy.Credits) :
                held.IsCargoCart ? LobbyText.Get("Cart  ·  Drop loot on the tray") : LobbyText.Format("Carrying ${0:N0}", held.SalePrice);
            hullTitle.text = player.IsAlive ? LobbyText.Get("P1 HULL") : LobbyText.Get("P1 DOWN");
            hull.text = $"{player.Health} / {player.MaxHealth}";
            hullMeter.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                166f * Mathf.Clamp01(player.Health / (float)Mathf.Max(1, player.MaxHealth)));
            bool hasPartner = run.Crew.Count > 1;
            bool showKeys = !HasTouch && !Application.isMobilePlatform;
            partnerStatus.text = hasPartner ? (run.Crew[1].IsAlive ?
                LobbyText.Format(showKeys ? "P2 hull {0} · Tab view" : "P2 hull {0}", run.Crew[1].Health) :
                economy.QuotaMet ? LobbyText.Get("P2 down   ·   Return to truck") : LobbyText.Get("P2 down   ·   Reach quota")) :
                showKeys ? LobbyText.Get("E  Grab / Drop   Q / R  Rotate") : "";
            roomName.text = room;
            partnerControls.gameObject.SetActive(hasPartner && showKeys);

            bool inTruck = run.InTruck;
            join.button.gameObject.SetActive(inTruck && run.CanJoin);
            extract.button.gameObject.SetActive(current == Vector2Int.zero);
            extract.button.interactable = inTruck && run.CanExtract;
            extract.label.text = LobbyText.Get(showKeys ? "Extract [F]" : "Extract");

            CrewHealth viewed = run.ViewedPlayer;
            bool partnerViewed = viewed != player;
            bool hasGear = economy.BoostPacked || economy.BlasterPacked;
            boost.button.gameObject.SetActive(hasGear);
            fire.button.gameObject.SetActive(economy.BlasterPacked);
            ammoCount.gameObject.SetActive(!showKeys && economy.BlasterPacked);
            boost.button.interactable = economy.BoostAvailable && viewed.IsAlive;
            fire.button.interactable = economy.Ammo > 0 && viewed.IsAlive;
            float boostRemaining = viewed.Controller.SpeedBoostRemaining;
            boost.label.text = boostRemaining > 0f ? LobbyText.Format("Boost {0}s", Mathf.CeilToInt(boostRemaining)) :
                showKeys ? LobbyText.Format("Boost [{0}]", partnerViewed ? "N" : "B") : LobbyText.Get("Boost");
            if (showKeys)
                fire.label.text = LobbyText.Format("Fire [{0}] {1}", partnerViewed ? "H" : "G", economy.Ammo);
            else
                ammoCount.text = LobbyText.Format("Ammo {0}", economy.Ammo);
        }

        internal void Visit(Vector2Int room)
        {
            if (room == current)
                return;
            Vector2Int previous = current;
            current = room;
            if (previous.x >= 0)
                RevealMarker(previous);
            RevealMarker(room);
        }

        private void RevealMarker(Vector2Int room)
        {
            var marker = markers[room.x, room.y];
            bool truck = room == Vector2Int.zero;
            bool here = room == current;
            marker.doors.gameObject.SetActive(true);
            marker.edge.gameObject.SetActive(true);
            marker.edge.color = here ? Gold : truck ? Green : Border;
            marker.center.color = here ? Violet : Explored;
            marker.dot.gameObject.SetActive(truck || here);
            marker.dot.color = truck ? Green : Gold;
        }

        private void BuildMap()
        {
            RectTransform connections = Element(map, "Doorways", default);
            RectTransform rooms = Element(map, "Visited rooms", default);
            float halfWidth = Mathf.Min(10f, 134f / (layout.RoomColumns - 1) * 0.36f);
            float halfHeight = Mathf.Min(8f, 64f / (layout.RoomRows - 1) * 0.4f);
            for (int x = 0; x < layout.RoomColumns; x++)
            for (int y = 0; y < layout.RoomRows; y++)
            {
                var room = new Vector2Int(x, y);
                Vector2 point = MapPoint(room);
                RectTransform doors = Element(connections, $"Doors {x},{y}", default);
                foreach (Vector2Int direction in Directions)
                {
                    if (!layout.HasDoor(room, direction))
                        continue;
                    Vector2 end = Vector2.Lerp(point, MapPoint(room + direction), 0.5f);
                    Vector2 minimum = Vector2.Min(point, end);
                    Vector2 span = Vector2.Max(point, end) - minimum;
                    Box(doors, new Rect(minimum.x - 1f, minimum.y - 1f, span.x + 2f, span.y + 2f), Border);
                }
                Image edge = Box(rooms, new Rect(point.x - halfWidth, point.y - halfHeight, halfWidth * 2f, halfHeight * 2f), Border);
                edge.gameObject.name = $"Room {x},{y}";
                Image center = Box(edge.rectTransform, new Rect(1, 1, halfWidth * 2f - 2f, halfHeight * 2f - 2f), Explored);
                float dotWidth = room == Vector2Int.zero ? 6f : 4f;
                Image dot = Box(edge.rectTransform, new Rect(halfWidth - dotWidth / 2f, halfHeight - 2f, dotWidth, 4f), Gold);
                markers[x, y] = (doors, edge, center, dot);
                doors.gameObject.SetActive(false);
                edge.gameObject.SetActive(false);
            }
        }

        private Vector2 MapPoint(Vector2Int room) => new Vector2(
            30f + 134f * room.x / (layout.RoomColumns - 1),
            131f - 64f * room.y / (layout.RoomRows - 1));

        internal static Rect ViewArea() => GetPlacement(out _, out _, out _);

        private static Rect GetPlacement(out Vector2 cargo, out Vector2 map, out float scale)
        {
            Rect safe = Screen.safeArea;
            float width = Mathf.Max(1, Screen.width);
            float height = Mathf.Max(1, Screen.height);
            float top = height - safe.yMax;
            bool sideCards = safe.width >= 560f && safe.width / Mathf.Max(1f, safe.height) >= 1.35f;
            bool touchLayout = HasTouch || Application.isMobilePlatform;
            float dpi = Screen.dpi;
            float desiredScale = safe.width / (sideCards ? 780f : 430f);
            if (touchLayout && dpi > 0f)
                desiredScale = Mathf.Max(desiredScale, dpi / 160f);
            float margin = 9f * Mathf.Clamp(desiredScale, 1f, 3f);
            float widthLimit = (safe.width * (sideCards ? 0.58f : 1f) - 4f * margin) / (2f * CardWidth);
            float heightLimit = (safe.height * (sideCards ? 0.72f : 0.48f) - 2f * margin) / MapHeight;
            scale = Mathf.Max(0.1f, Mathf.Min(desiredScale, Mathf.Min(widthLimit, heightLimit)));
            float cardWidth = CardWidth * scale;
            cargo = new Vector2(safe.xMin + margin, top + margin);
            map = new Vector2(safe.xMax - cardWidth - margin, top + margin);
            Rect view = sideCards
                ? Rect.MinMaxRect(cargo.x + cardWidth + margin, top, map.x - margin, top + safe.height)
                : Rect.MinMaxRect(safe.xMin, top + MapHeight * scale + 2f * margin, safe.xMax, top + safe.height);
            return new Rect(view.x / width, view.y / height,
                Mathf.Max(0.25f, view.width / width), Mathf.Max(0.25f, view.height / height));
        }

        private static void CenterPanel(RectTransform panel, Rect safe, bool touchLayout)
        {
            Vector2 size = panel.sizeDelta;
            Vector2 available = touchLayout ? safe.size * ModalScreenShare : safe.size - Vector2.one * 12f;
            float fit = Mathf.Min(available.x / size.x, available.y / size.y);
            float scale = Mathf.Max(0.1f, touchLayout ? fit : Mathf.Min(1f, fit));
            panel.GetComponent<Image>().color = touchLayout ? Ink : Border;
            Vector2 center = new Vector2(safe.center.x, Screen.height - safe.center.y);
            Place(panel, center - size * (scale / 2f), scale);
        }

        private static float uiScale = 1f;

        // topLeft and scale are in screen pixels; the canvas already multiplies by uiScale.
        private static void Place(RectTransform element, Vector2 topLeft, float scale)
        {
            element.anchoredPosition = new Vector2(topLeft.x, -topLeft.y) / uiScale;
            element.localScale = Vector3.one * (scale / uiScale);
        }

        private RectTransform Card(RectTransform parent, string heading, Color accent, float height)
        {
            RectTransform panel = Panel(parent, heading, CardWidth, height);
            Box(panel, new Rect(1, 1, CardWidth - 2, 2), accent);
            Label(panel, new Rect(13, 6, 167, 23), heading, 15, Paper, true);
            return panel;
        }

        private static RectTransform Panel(RectTransform parent, string name, float width, float height)
        {
            Image frame = Box(parent, new Rect(0, 0, width, height), Border);
            frame.gameObject.name = name;
            Box(frame.rectTransform, new Rect(1, 1, width - 2, height - 2), Ink);
            return frame.rectTransform;
        }

        private (Button button, Text label, int price, Func<bool> owned) ShopRow(int y, string title,
            int price, Func<bool> owned, Func<bool> buy)
        {
            Label(shop, new Rect(14, y, 216, 27), title, 12, Paper);
            var control = MakeButton(shop, new Rect(240, y, 90, 27), $"${price:N0}", () =>
            {
                if (buy()) sound.PlayPurchase();
            });
            control.button.gameObject.name = title;
            return (control.button, control.label, price, owned);
        }

        private (Button button, Text label) MakeButton(RectTransform parent, Rect rect, string title, Action click)
        {
            Image background = Box(parent, rect, Color.white);
            background.gameObject.name = string.IsNullOrEmpty(title) ? "Outcome action" : title;
            background.raycastTarget = true;
            var button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color32(49, 55, 76, 255);
            colors.highlightedColor = new Color32(83, 91, 120, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(74, 59, 113, 255);
            colors.disabledColor = new Color32(29, 34, 49, 255);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                sound.PlayUiClick();
                click();
            });
            Text caption = Label(background.rectTransform, new Rect(2, 0, rect.width - 4, rect.height),
                title, rect.height >= 27f ? 14 : 11, Paper, true, TextAnchor.MiddleCenter);
            return (button, caption);
        }

        private Text Label(RectTransform parent, Rect rect, string value, int size, Color color,
            bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var label = Element(parent, "Label", rect).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(9, size);
            label.resizeTextMaxSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Meter(RectTransform parent, Rect rect, Color color)
        {
            Image track = Box(parent, rect, Border);
            return Box(track.rectTransform, new Rect(0, 0, rect.width, rect.height), color).rectTransform;
        }

        private static Image Box(RectTransform parent, Rect rect, Color color)
        {
            var image = Element(parent, "Panel", rect).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Element(RectTransform parent, string name, Rect rect)
        {
            var element = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            element.SetParent(parent, false);
            element.anchorMin = element.anchorMax = element.pivot = new Vector2(0f, 1f);
            element.anchoredPosition = new Vector2(rect.x, -rect.y);
            element.sizeDelta = rect.size;
            return element;
        }
    }
}
