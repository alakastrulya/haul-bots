using System;
using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityDecor : IDisposable
    {
        internal const int PixelsPerUnit = 64;

        private readonly List<Sprite> sprites = new List<Sprite>();

        internal Sprite Dock { get; }
        internal Sprite Truck { get; }

        internal FacilityDecor()
        {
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
        }

        private Sprite Paint(string name, int width, int height, Func<int, int, Color> pixel)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = pixel(x, y);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height),
                Vector2.one * 0.5f, PixelsPerUnit, 0, SpriteMeshType.FullRect);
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
