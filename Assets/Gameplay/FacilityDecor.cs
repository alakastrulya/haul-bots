using System;
using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityDecor : IDisposable
    {
        private readonly List<Sprite> sprites = new List<Sprite>();

        internal Sprite Floor { get; }
        internal Sprite Brick { get; }
        internal Sprite Rack { get; }
        internal Sprite Rug { get; }
        internal Sprite Dock { get; }
        internal Sprite Truck { get; }
        internal Sprite Beam { get; }

        internal FacilityDecor()
        {
            Floor = Paint("Checker tiles", 32, 32, (x, y) =>
            {
                int row = y % 16;
                int column = x % 16;
                int tone = (x / 16 + y / 16) % 2 == 0 ? 0 : 8;
                if (row == 0 || column == 0)
                    tone -= 3;
                return new Color32((byte)(17 + tone), (byte)(23 + tone), (byte)(37 + tone), 255);
            });

            Brick = Paint("Masonry blocks", 32, 32, (x, y) =>
            {
                int mortar = (x + (y / 8 % 2) * 8) % 16;
                if (y < 2 || y % 8 == 1 || mortar == 0)
                    return new Color32(30, 32, 47, 255);
                int shade = y == 31 ? 27 : (y % 8 == 0 ? 12 : 0) + ((x / 8 + y / 8) % 3) * 4;
                return new Color32((byte)(61 + shade), (byte)(62 + shade), (byte)(82 + shade), 255);
            });

            Rack = Paint("Stores shelving", 24, 32, (x, y) =>
            {
                if (x < 1 || x >= 23 || y < 1 || y >= 31)
                    return Color.clear;
                if (x < 3 || x >= 21 || y % 8 < 2 || y >= 29)
                    return new Color32(111, 77, 56, 255);
                if ((x + y / 8 * 4) % 9 < 5 && y % 8 < 7)
                    return new Color32(70, 95, 103, 255);
                return new Color32(40, 32, 44, 255);
            });

            Rug = Paint("Woven floor runner", 32, 24, (x, y) =>
            {
                int edge = Mathf.Min(x, 31 - x, y, 23 - y);
                if (edge == 0)
                    return new Color32(34, 23, 43, 255);
                if (edge == 2 || edge == 4)
                    return new Color32(119, 66, 73, 255);
                int grain = (x + y) % 4 == 0 ? 8 : 0;
                return new Color32((byte)(76 + grain), 40, 56, 255);
            });

            Dock = Paint("Cargo dock ramp", 48, 18, (x, y) =>
            {
                if (y < 3 || y > 14)
                    return x > 2 && x < 45 ? new Color32(103, 113, 123, 255) : Color.clear;
                if (x < 6 || x > 41)
                    return ((x + y) / 3) % 2 == 0 ? new Color32(196, 137, 51, 255) : new Color32(37, 42, 54, 255);
                if (y % 4 == 0)
                    return new Color32(44, 51, 67, 255);
                return new Color32(79, 90, 106, 255);
            });

            Truck = Paint("Extraction truck", 80, 32, (x, y) =>
            {
                bool wheel = (x >= 11 && x <= 21 || x >= 61 && x <= 71) && y >= 2 && y <= 10;
                if (wheel)
                    return y >= 5 && y <= 7 && (x >= 15 && x <= 17 || x >= 65 && x <= 67)
                        ? new Color32(93, 103, 123, 255) : new Color32(12, 16, 23, 255);
                if (y >= 6 && y <= 10 && x >= 5 && x <= 75)
                    return new Color32(47, 59, 74, 255);
                if (x >= 56 && x <= 75 && y >= 11 && y <= (x < 68 ? 26 : 21))
                {
                    if (y >= 17 && x <= 69)
                        return new Color32(75, 142, 158, 255);
                    return x >= 73 && y <= 14 ? new Color32(243, 199, 99, 255) : new Color32(135, 97, 53, 255);
                }
                if (x < 4 || x > 54 || y < 11 || y > 28)
                    return Color.clear;
                if (x < 7 || x > 51 || y < 13 || y > 25)
                    return new Color32(105, 120, 129, 255);
                if (y == 16)
                    return new Color32(202, 153, 74, 255);
                return x % 8 == 0 ? new Color32(58, 72, 83, 255) : new Color32(74, 92, 101, 255);
            });

            Beam = Paint("Work light beam", 64, 32, (x, y) =>
            {
                float distance = x / 63f;
                float edge = Mathf.Abs(y / 31f * 2f - 1f);
                float width = Mathf.Lerp(0.07f, 1f, distance);
                float opacity = Mathf.Clamp01((width - edge) * 9f) * Mathf.Pow(1f - distance, 1.3f);
                return new Color32(255, 223, 147, (byte)(opacity * 68f));
            }, new Vector2(0f, 0.5f), FilterMode.Bilinear);
        }

        private Sprite Paint(string name, int width, int height, Func<int, int, Color> pixel,
            Vector2? pivot = null, FilterMode filter = FilterMode.Point)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = pixel(x, y);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height),
                pivot ?? Vector2.one * 0.5f, width, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprites.Add(sprite);
            return sprite;
        }

        public void Dispose()
        {
            foreach (Sprite sprite in sprites)
            {
                UnityEngine.Object.Destroy(sprite.texture);
                UnityEngine.Object.Destroy(sprite);
            }
        }
    }
}
