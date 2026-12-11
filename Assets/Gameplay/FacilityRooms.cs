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
        private static readonly Color Gold = new Color(0.9f, 0.66f, 0.24f);
        private static readonly Color Darkness = new Color(0.022f, 0.027f, 0.045f);

        private readonly FacilityRun run;
        private readonly List<Rect> rugs = new List<Rect>();
        private readonly List<Rect> metal = new List<Rect>();
        private readonly Sprite square;
        private readonly SpriteRenderer[] masks = new SpriteRenderer[4];
        private SpriteRenderer bayOutline;
        private TextMesh bayLabel;
        private bool cargoSecured;
        private Vector2Int room;
        private float previousAspect;
        private Rect previousView;

        public Rect CollectionArea { get; }
        public Rect TruckArea { get; }
        public string RoomName => LobbyText.Get(room == Vector2Int.zero ? RoomNames[0] :
            RoomNames[1 + (room.y * run.Layout.RoomColumns + room.x - 1) % (RoomNames.Length - 1)]);

        public FacilityRooms(FacilityRun run, Sprite square, FacilityDecor decor, Sprite crate, Sprite panel,
            int wallLayer, int pitLayer)
        {
            this.run = run;
            this.square = square;
            float cellSize = FacilityLayout.CellSize;
            float roomSize = FacilityLayout.RoomSize;
            for (int y = 0; y < run.Layout.RoomRows; y++)
            for (int x = 0; x < run.Layout.RoomColumns; x++)
            {
                Vector2 center = FacilityLayout.World(FacilityLayout.RoomCenter(x, y));
                Tiled("Checkerboard floor", decor.Floor, center, Vector2.one * roomSize, cellSize * 2f,
                    FloorColors[(x + 3 * y) % FloorColors.Length], -4);
                if (x != 0 || y != 0)
                {
                    int side = (x + y) % 2 == 0 ? 1 : -1;
                    Vector2 rugCenter = center + new Vector2(4.1f * side, -4.1f);
                    Vector2 rugSize = new Vector2(3f, 2.25f);
                    rugs.Add(new Rect(rugCenter - rugSize * .5f, rugSize));
                    Draw("Woven runner", decor.Rug, rugCenter, rugSize, FloorColors[(x + y) % FloorColors.Length], -3);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 fixture = center + new Vector2(side * roomSize * 0.36f, roomSize / 2f);
                    Draw("Wall fixture", panel, fixture, new Vector2(1.2f, 0.86f), Color.white, 2);
                }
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
                        Draw("Crate shadow", square, center + new Vector2(0.12f, -0.12f),
                            Vector2.one * cellSize, new Color(0.02f, 0.025f, 0.04f, 0.7f), -2);
                        Sprite prop = (x + y) % 3 == 0 ? decor.Rack : crate;
                        SpriteRenderer obstacle = Draw("Room furnishing", prop, center, Vector2.one * cellSize,
                            Color.white, 0);
                        AddSolid(obstacle, wallLayer, Vector2.one * cellSize);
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
                    SpriteRenderer masonry = Tiled("Brickwork", decor.Brick, midpoint, size, cellSize, Color.white, 0);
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
                masks[i] = Draw("Room darkness", square, Vector2.zero, Vector2.one, Darkness, 200);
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

            room = nextRoom;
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
            Vector2 seam = vertical ? new Vector2(0.18f, FacilityLayout.CellSize) :
                new Vector2(FacilityLayout.CellSize, 0.18f);
            Vector2 position = FacilityLayout.World(cell);
            Draw("Doorway plate", square, position, Vector2.one * FacilityLayout.CellSize,
                new Color(0.15f, 0.19f, 0.24f), -3);
            Draw("Doorway marker", square, position, seam, Gold, -2);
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
            Color color, int order) => run.Draw(run.transform, name, sprite, position, size, color, order);

        private SpriteRenderer Tiled(string name, Sprite sprite, Vector2 position, Vector2 size, float tileSize,
            Color color, int order)
        {
            SpriteRenderer renderer = Draw(name, sprite, position, Vector2.one * tileSize, color, order);
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.size = new Vector2(size.x / renderer.transform.localScale.x,
                size.y / renderer.transform.localScale.y);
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
