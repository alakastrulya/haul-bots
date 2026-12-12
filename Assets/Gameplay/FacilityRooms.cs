using System.Collections.Generic;
using HaulBots.Networking;
using UnityEngine;

namespace HaulBots.Gameplay
{
    internal enum FloorSurface { Tile, Metal, Rug }

    internal sealed class FacilityRooms
    {
        private static readonly Color[] FloorColors =
        {
            new Color(0.86f, 0.98f, 1f), new Color(1f, 0.9f, 0.78f),
            new Color(0.85f, 0.88f, 1f), new Color(0.81f, 1f, 0.90f)
        };
        private static readonly string[] RoomNames =
        {
            "Extraction Truck", "Maintenance", "Stores", "Relay Room",
            "Workshop", "Archive", "Pump Room", "Machine Shop",
            "Dispatch", "Cold Storage", "Switchgear", "Receiving"
        };
        private static readonly string[][] RoomFurniture =
        {
            new[] { "Bookcase", "MarbleBust", "Cabinet", "Plant", "Portrait", "Trunks" },
            new[] { "Workbench", "Locker", "Toolbox", "WireSpool", "ElectricalPanel", "ShippingBoxes" },
            new[] { "Desk", "GrandfatherClock", "Chair", "Globe", "Portrait", "Bench" },
            new[] { "IndustrialShelf", "Generator", "VentCanister", "FilingCabinet", "Pipes", "ShippingBoxes" },
            new[] { "Armchair", "Armor", "StoneUrn", "Plant", "Portrait", "Trunks" }
        };

        // Corresponds to RoomNames. Rooms sharing a purpose reuse matching furniture.
        private static readonly int[] RoomThemes = { 1, 1, 3, 1, 1, 0, 3, 3, 2, 3, 1, 4 };

        private static readonly Color DoorTrim = new Color32(111, 119, 141, 255);
        private static readonly Color DoorShadow = new Color32(32, 36, 48, 255);
        private static Dictionary<string, Sprite> propSprites;
        private static readonly Color Gold = new Color(0.9f, 0.66f, 0.24f);
        private static readonly Color Darkness = new Color(0.022f, 0.027f, 0.045f);

        private readonly FacilityRun run;
        private readonly List<Rect> rugs = new List<Rect>();
        private readonly List<Rect> metal = new List<Rect>();
        private readonly Sprite square;
        private readonly Material roomLightMaterial;
        private readonly SpriteRenderer[] masks = new SpriteRenderer[4];
        private readonly Dictionary<Vector2Int, List<SpriteRenderer>> roomDetails = new Dictionary<Vector2Int, List<SpriteRenderer>>();
        private SpriteRenderer bayOutline;
        private TextMesh bayLabel;
        private bool cargoSecured;
        private Vector2Int room;
        private float previousAspect;
        private Rect previousView;

        public Rect CollectionArea { get; }
        public Rect TruckArea { get; }
        public string RoomName => LobbyText.Get(RoomNames[RoomIndex(room.x, room.y)]);

        public FacilityRooms(FacilityRun run, Sprite square, FacilityDecor decor, Sprite crate, Sprite panel, Material roomLightMaterial,
            int wallLayer, int pitLayer)
        {
            this.run = run;
            this.square = square;
            this.roomLightMaterial = roomLightMaterial;
            if (propSprites == null)
            {
                propSprites = new Dictionary<string, Sprite>();
                foreach (Sprite sprite in Resources.LoadAll<Sprite>("Art/FacilityProps"))
                    propSprites.Add(sprite.name, sprite);
            }

            Sprite floorTile = propSprites["FacilityFloor"];
            Sprite wallTile = propSprites["FacilityBrick"];
            Sprite rug = propSprites["FacilityRug"];
            float cellSize = FacilityLayout.CellSize;
            float roomSize = FacilityLayout.RoomSize;
            for (int y = 0; y < run.Layout.RoomRows; y++)
            for (int x = 0; x < run.Layout.RoomColumns; x++)
            {
                Vector2 center = FacilityLayout.World(FacilityLayout.RoomCenter(x, y));
                Tiled("Checkerboard floor", floorTile, center, Vector2.one * roomSize,
                    FloorColors[(x + 3 * y) % FloorColors.Length], -4);
                DrawFloorEdge(center, roomSize);
                if (x != 0 || y != 0)
                {
                    int side = RugSide(x, y);
                    Vector2 rugCenter = center + new Vector2(3.55f * side, -4.35f);
                    Vector2 rugSize = rug.bounds.size;
                    rugs.Add(new Rect(rugCenter - rugSize * .5f, rugSize));
                    Draw("Woven runner", rug, rugCenter, rugSize, FloorColors[(x + y) % FloorColors.Length], -3);
                }
                var key = new Vector2Int(x, y);
                roomDetails.Add(key, new List<SpriteRenderer>());
                DecorateRoom(key, center, panel);
            }

            for (int y = 0; y < run.Layout.Height; y++)
            {
                int x = 0;
                while (x < run.Layout.Width)
                {
                    var cell = new Vector2Int(x, y);
                    if (run.Layout.HasPit(cell))
                    {
                        Vector2 center = FacilityLayout.World(cell);
                        Draw("Pit rim", square, center, new Vector2(1.48f, 1.48f),
                            new Color32(95, 82, 67, 255), -2);
                        SpriteRenderer pit = Draw("Open pit", square, center, new Vector2(1.24f, 1.24f),
                            new Color32(6, 9, 15, 255), -1);
                        Draw("Pit shadow", square, center + Vector2.up * 0.48f, new Vector2(1.24f, 0.28f),
                            new Color32(26, 30, 44, 255), 0);
                        AddSolid(pit, pitLayer, Vector2.one * 1.24f, true);
                        x++;
                        continue;
                    }
                    if (run.Layout.IsOpen(cell))
                    {
                        if (x % FacilityLayout.RoomStride == 0 || y % FacilityLayout.RoomStride == 0)
                            DrawThreshold(cell);
                        x++;
                        continue;
                    }

                    if (run.Layout.HasCrate(cell))
                    {
                        Vector2 center = FacilityLayout.World(cell);
                        int roomX = x / FacilityLayout.RoomStride;
                        int roomY = y / FacilityLayout.RoomStride;
                        int side = x % FacilityLayout.RoomStride < FacilityLayout.RoomStride / 2 ? 0 : 1;
                        string propName = PropsForRoom(roomX, roomY)[side];

                        if (propSprites.TryGetValue(propName, out Sprite sprite))
                        {
                            DrawFurniture(new Vector2Int(roomX, roomY), propName, sprite, center, 1);
                            SpriteRenderer colliderHost = Draw("Furniture footprint", square, center,
                                Vector2.one * cellSize, Color.clear, 0);
                            colliderHost.enabled = false;
                            AddSolid(colliderHost, wallLayer, Vector2.one * cellSize);
                        }
                        else
                        {
                            SpriteRenderer obstacle = Draw("Room furnishing", crate, center,
                                Vector2.one * cellSize, Color.white, 0);
                            AddSolid(obstacle, wallLayer, Vector2.one * cellSize);
                        }
                        x++;
                        continue;
                    }

                    int start = x++;
                    while (x < run.Layout.Width)
                    {
                        var next = new Vector2Int(x, y);
                        if (run.Layout.IsOpen(next) || run.Layout.HasCrate(next) || run.Layout.HasPit(next))
                            break;
                        x++;
                    }

                    Vector2 midpoint = new Vector2((start + x - 1) * 0.5f, y) * cellSize;
                    Vector2 size = new Vector2(x - start, 1f) * cellSize;
                    SpriteRenderer masonry = Tiled("Brickwork", wallTile, midpoint, size, Color.white, 0);
                    AddSolid(masonry, wallLayer, size);
                    Draw("Wall lip", square, midpoint + Vector2.up * (cellSize * 0.46f),
                        new Vector2(size.x, 0.075f), new Color(0.45f, 0.45f, 0.56f), 1);
                }
            }

            Vector2 bayCenter = FacilityLayout.World(FacilityLayout.RoomCenter(0, 0)) + Vector2.down * 4.5f;
            Vector2 baySize = new Vector2(6f, 3f);
            CollectionArea = new Rect(bayCenter - baySize / 2f, baySize);
            Vector2 truckCenter = FacilityLayout.World(FacilityLayout.RoomCenter(0, 0));
            TruckArea = new Rect(truckCenter - Vector2.one * 6.75f, Vector2.one * 13.5f);
            Draw("Truck wall trim", square, truckCenter + Vector2.up * 5.8f,
                new Vector2(11f, 0.28f), new Color(0.29f, 0.44f, 0.47f), -2);
            DrawMetal("Truck deck", decor.Dock, truckCenter + Vector2.up * 3.6f, new Vector2(7.2f, 2f), -2);
            Draw("Parked extraction truck", decor.Truck, truckCenter + Vector2.up * 4f,
                new Vector2(6.8f, 2.72f), Color.white, -1);
            BuildCollectionBay(bayCenter, baySize);
            DrawMetal("Dock ramp", decor.Dock, bayCenter - Vector2.up * 1.7f, new Vector2(5.1f, .85f), 0);

            for (int i = 0; i < masks.Length; i++)
                masks[i] = run.Draw(run.transform, "Room darkness", square, Vector2.zero, Vector2.one, Darkness, 200);
        }

        private void DecorateRoom(Vector2Int key, Vector2 center, Sprite fallback)
        {
            string[] props = PropsForRoom(key.x, key.y);
            bool truck = key == Vector2Int.zero;
            int rugSide = RugSide(key.x, key.y);
            Vector2 wallPosition = center + new Vector2(3.15f, 7.12f);
            string wallName = truck ? "ElectricalPanel" : props[4];
            SpriteRenderer wallDetail;
            if (propSprites.TryGetValue(wallName, out Sprite wallSprite))
                wallDetail = Draw(wallName, wallSprite, wallPosition, wallSprite.bounds.size, Color.white, 2);
            else
                wallDetail = Draw("Wall fixture", fallback, wallPosition, new Vector2(1.2f, .86f), Color.white, 2);
            RegisterRoomDetail(key, wallDetail);

            if (truck)
            {
                PlaceAccent(key, "ShippingBoxes", center + new Vector2(-5.2f, 4.6f));
                PlaceAccent(key, "Toolbox", center + new Vector2(-5.6f, 3.1f));
                return;
            }

            // Place secondary props beside the large furniture on the upper wall.
            PlaceAccent(key, props[2], center + new Vector2(-5.95f, 4.6f));
            PlaceAccent(key, props[3], center + new Vector2(5.95f, 4.6f));
            PlaceAccent(key, props[5], center + new Vector2(5.75f * rugSide, -5.55f));
        }

        private int RugSide(int x, int y)
        {
            int side = ((x + y) & 1) == 0 ? 1 : -1;
            Vector2Int center = FacilityLayout.RoomCenter(x, y);
            return run.Layout.HasPit(center + new Vector2Int(3 * side, -2)) ? -side : side;
        }

        private int RoomIndex(int x, int y)
        {
            int index = y * run.Layout.RoomColumns + x;
            return index == 0 ? 0 : 1 + (index - 1) % (RoomNames.Length - 1);
        }

        private string[] PropsForRoom(int x, int y) => RoomFurniture[RoomThemes[RoomIndex(x, y)]];

        private void DrawFloorEdge(Vector2 center, float size)
        {
            var shade = new Color(.028f, .036f, .052f, .55f);
            float edge = size * .5f - .72f;
            float width = size - 1.4f;
            for (int side = -1; side <= 1; side += 2)
            {
                Draw("Wall base shadow", square, center + Vector2.up * (side * edge),
                    new Vector2(width, .32f), shade, -3);
                Draw("Wall base shadow", square, center + Vector2.right * (side * edge),
                    new Vector2(.32f, width), shade, -3);
            }
        }

        private void PlaceAccent(Vector2Int key, string name, Vector2 position)
        {
            if (propSprites.TryGetValue(name, out Sprite sprite))
                DrawFurniture(key, name, sprite, position, -1);
        }

        private void DrawFurniture(Vector2Int key, string name, Sprite sprite, Vector2 position, int order)
        {
            Vector2 size = sprite.bounds.size;
            Vector2 foot = position + Vector2.down * (size.y * .30f);
            var shadow = Draw("Furniture contact shadow", square, foot + new Vector2(.09f, -.07f),
                new Vector2(size.x * .85f, size.y * .32f), new Color(.025f, .021f, .029f, .4f), -2);
            RegisterRoomDetail(key, shadow);
            RegisterRoomDetail(key, Draw(name, sprite, position, size, Color.white, order));
        }

        private void RegisterRoomDetail(Vector2Int key, SpriteRenderer detail)
        {
            detail.enabled = key == room;
            roomDetails[key].Add(detail);
        }

        internal FloorSurface SurfaceAt(Vector2 position)
        {
            foreach (Rect area in metal)
                if (area.Contains(position))
                    return FloorSurface.Metal;

            foreach (Rect area in rugs)
                if (area.Contains(position))
                    return FloorSurface.Rug;

            return FloorSurface.Tile;
        }

        private void DrawMetal(string name, Sprite sprite, Vector2 center, Vector2 size, int order)
        {
            metal.Add(new Rect(center - size * .5f, size));
            Draw(name, sprite, center, size, Color.white, order);
        }

        public void ShowRoom(Camera camera, Vector2Int nextRoom, Rect view)
        {
            RefreshBayLabel();
            float aspect = Mathf.Max(0.1f, camera.aspect);
            if (nextRoom == room && view == previousView && Mathf.Approximately(aspect, previousAspect))
                return;

            if (nextRoom != room)
            {
                foreach (SpriteRenderer detail in roomDetails[room])
                    detail.enabled = false;
                room = nextRoom;
                foreach (SpriteRenderer detail in roomDetails[room])
                    detail.enabled = true;
            }
            previousAspect = aspect;
            previousView = view;
            Vector2 center = FacilityLayout.World(FacilityLayout.RoomCenter(room.x, room.y));
            float halfRoom = FacilityLayout.RoomSize / 2f + FacilityLayout.CellSize / 2f;
            camera.backgroundColor = Darkness;
            float padded = halfRoom + 0.45f;
            camera.orthographicSize = Mathf.Max(padded / view.height, padded / (aspect * view.width));
            Vector2 viewOffset = view.center - Vector2.one * 0.5f;
            Vector2 cameraOffset = new Vector2(-viewOffset.x * aspect, viewOffset.y) * 2f * camera.orthographicSize;
            Vector2 cameraCenter = center + cameraOffset;
            camera.transform.position = new Vector3(cameraCenter.x, cameraCenter.y, -10f);

            // These four panels cover everything past the active room's walls without affecting physics.
            float outer = Mathf.Max(camera.orthographicSize + Mathf.Abs(cameraOffset.y),
                camera.orthographicSize * aspect + Mathf.Abs(cameraOffset.x)) + 2f;
            float strip = outer - halfRoom;
            float offset = halfRoom + strip / 2f;
            PlaceMask(masks[0], center + Vector2.left * offset, new Vector2(strip, 2f * outer));
            PlaceMask(masks[1], center + Vector2.right * offset, new Vector2(strip, 2f * outer));
            PlaceMask(masks[2], center + Vector2.up * offset, new Vector2(2f * halfRoom, strip));
            PlaceMask(masks[3], center + Vector2.down * offset, new Vector2(2f * halfRoom, strip));
        }

        private void DrawThreshold(Vector2Int cell)
        {
            bool vertical = cell.x % FacilityLayout.RoomStride == 0;
            int across = vertical ? cell.y : cell.x;
            if (across % FacilityLayout.RoomStride != FacilityLayout.RoomStride / 2)
                return;

            Vector2 position = FacilityLayout.World(cell);
            Vector2 opening = vertical ? Vector2.up : Vector2.right;
            const float width = FacilityLayout.CellSize * 3f;
            Vector2 strip = vertical ? new Vector2(1.5f, width) : new Vector2(width, 1.5f);
            Draw("Recessed doorway", square, position, strip, DoorShadow, -2);
            Draw("Door threshold", square, position, vertical ? new Vector2(.52f, width) : new Vector2(width, .52f),
                new Color32(56, 62, 77, 255), -2);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 jamb = position + opening * (side * (width * .5f + .12f));
                Draw("Stone door jamb", square, jamb,
                    vertical ? new Vector2(1.5f, .30f) : new Vector2(.30f, 1.5f), DoorTrim, 1);
                Draw("Door trim edge", square, jamb - opening * (side * .10f),
                    vertical ? new Vector2(1.5f, .08f) : new Vector2(.08f, 1.5f),
                    new Color32(144, 150, 167, 255), 2);
            }
        }

        private void BuildCollectionBay(Vector2 center, Vector2 size)
        {
            bayOutline = Draw("Collection outline", square, center, size, Gold, -2);
            Draw("Collection platform", square, center, size - Vector2.one * 0.2f,
                new Color(0.13f, 0.24f, 0.24f), -1);
            for (int i = 0; i < 12; i++)
            {
                Vector2 offset = new Vector2(-size.x / 2f + 0.25f + i * 0.5f, -size.y / 2f + 0.22f);
                SpriteRenderer stripe = Draw("Hazard stripe", square, center + offset,
                    new Vector2(0.24f, 0.12f), Gold, 0);
                stripe.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
            }

            var label = new GameObject("Collection bay label");
            label.transform.SetParent(run.transform, false);
            label.transform.localPosition = center;
            bayLabel = label.AddComponent<TextMesh>();
            bayLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = bayLabel.font.material;
            RefreshBayLabel();
            bayLabel.anchor = TextAnchor.MiddleCenter;
            bayLabel.fontSize = 48;
            bayLabel.characterSize = 0.14f;
            bayLabel.color = Gold;
            label.GetComponent<MeshRenderer>().sortingOrder = 1;
        }

        public void MarkCargoSecured()
        {
            Color green = new Color(0.48f, 0.89f, 0.58f);
            bayOutline.color = green;
            bayLabel.color = green;
            cargoSecured = true;
            RefreshBayLabel();
        }

        private void RefreshBayLabel()
        {
            string text = LobbyText.Get(cargoSecured ? "QUOTA MET" : "LOOT DROP-OFF");
            if (bayLabel.text != text)
                bayLabel.text = text;
        }

        private SpriteRenderer Draw(string name, Sprite sprite, Vector2 position, Vector2 size,
            Color color, int order)
        {
            SpriteRenderer renderer = run.Draw(run.transform, name, sprite, position, size, color, order);
            if (roomLightMaterial != null)
                renderer.sharedMaterial = roomLightMaterial;
            return renderer;
        }

        private SpriteRenderer Tiled(string name, Sprite sprite, Vector2 position, Vector2 size, Color color, int order)
        {
            SpriteRenderer renderer = Draw(name, sprite, position, sprite.bounds.size, color, order);
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.size = size;
            return renderer;
        }

        private void AddSolid(SpriteRenderer renderer, int layer, Vector2 size, bool pit = false)
        {
            renderer.gameObject.layer = layer;
            var collider = renderer.gameObject.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(
                size.x / renderer.transform.localScale.x, size.y / renderer.transform.localScale.y);
            collider.isTrigger = pit;
            run.RegisterObstacle(collider, pit);
        }

        private void PlaceMask(SpriteRenderer mask, Vector2 position, Vector2 size)
        {
            mask.transform.localPosition = position;
            mask.transform.localScale = new Vector3(size.x / square.bounds.size.x, size.y / square.bounds.size.y, 1f);
        }
    }
}
