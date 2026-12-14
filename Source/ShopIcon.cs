using System;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal static class JewelryBox
    {
        internal static readonly string[] styles = { "Ring", "Bracelet", "Earrings", "Necklace" };

        // top row first
        static readonly string[] rows = {
            "................",
            "....rrrrrrrr....",
            "...rppppppppr...",
            "...rddddddddr...",
            "...rddddddddr...",
            "...rddddddddr...",
            "...sbbbbbbbbs...",
            "...pvvvvvvvvp...",
            "...rvvvvvvvvr...",
            "...rvvvvvvvvr...",
            "...rvvvvvvvvr...",
            "...srrrllrrrs...",
            "...smmmggmmms...",
            "....ssssssss....",
            "................",
            "................"
        };

        static readonly Color32[] colors = {
            new Color32(0,0,0,0), new Color32(191,55,82,255), new Color32(245,132,139,255),
            new Color32(35,29,53,255), new Color32(122,30,50,255), new Color32(75,63,89,255),
            new Color32(44,38,66,255), new Color32(255,223,148,255), new Color32(159,40,63,255),
            new Color32(215,145,86,255)
        };

        internal static Color32[] Draw(int size, string style)
        {
            // keep the clasp centered
            int inset = style == "Ring" ? 2 : style == "Bracelet" ? 1 : 0;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = rows[15 - (2 * y + 1) * 8 / size];
                for (int x = 0; x < size; x++)
                {
                    int column = (2 * x + 1) * 8 / size;
                    if (column < 7) column = Math.Max(0, column - inset);
                    if (column > 8) column = Math.Min(15, column + inset);
                    pixels[y * size + x] = colors[".rpdsbvlmg".IndexOf(row[column])];
                }
            }
            return pixels;
        }
    }

    // icon offsets use a 32x32 grid
    internal struct Thumbnail
    {
        internal int size, repeat, x, y, limitX, limitY;

        internal Thumbnail(int w, int h, float scale, int dx, int dy)
        {
            int edge = Math.Max(w, h);
            repeat = Math.Max(1, Mathf.CeilToInt(32f * scale / edge));
            size = Mathf.CeilToInt(edge * repeat / scale);
            int gapX = size - w * repeat, gapY = size - h * repeat;
            limitX = gapX * 16 / size;
            limitY = gapY * 16 / size;
            dx = Mathf.Clamp(dx, -limitX, limitX);
            dy = Mathf.Clamp(dy, -limitY, limitY);
            x = Mathf.Clamp(Mathf.RoundToInt(gapX * .5f + dx * size / 32f), 0, gapX);
            y = Mathf.Clamp(Mathf.RoundToInt(gapY * .5f + dy * size / 32f), 0, gapY);
        }
    }

    internal static class ShopIcon
    {
        internal static Sprite Draw(string key, Cosmetic item, Color32[] pixels, int width)
        {
            int height = pixels.Length / width;
            var tile = new Thumbnail(width, height, item.iconScale, item.iconOffset.x, item.iconOffset.y);
            int size = tile.size;
            var square = item.jewelryBox != null ? JewelryBox.Draw(size, item.jewelryBox) : new Color32[size * size];
            for (int y = 0; y < height * tile.repeat; y++)
            {
                int row = y / tile.repeat * width;
                int dest = (tile.y + y) * size + tile.x;
                for (int x = 0; x < width * tile.repeat; x++)
                {
                    var pixel = pixels[row + x / tile.repeat];
                    if (pixel.a == 0) continue;
                    var under = square[dest + x];
                    if (under.a != 0 && pixel.a < 255)
                    {
                        float alpha = pixel.a / 255f;
                        pixel.a = 255;
                        pixel = Color32.Lerp(under, pixel, alpha);
                    }
                    square[dest + x] = pixel;
                }
            }
            var source = new Texture2D(size, size, TextureFormat.RGBA32, false);
            source.hideFlags = HideFlags.HideAndDontSave;
            source.filterMode = FilterMode.Point;
            source.wrapMode = TextureWrapMode.Clamp;
            source.SetPixels32(square);
            source.Apply(false, true);
            source.name = key + "/shop";
            var icon = Sprite.Create(source, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 16, 0, SpriteMeshType.FullRect);
            icon.hideFlags = HideFlags.HideAndDontSave;
            return icon;
        }

    }
}
