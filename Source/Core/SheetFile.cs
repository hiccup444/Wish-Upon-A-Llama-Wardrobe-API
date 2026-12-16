using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed class SheetFile
    {
        static readonly Dictionary<string, SheetFile> scanned =
            new Dictionary<string, SheetFile>(StringComparer.OrdinalIgnoreCase);
        readonly string path;
        readonly int width, height, frameWidth, frameHeight;
        readonly PngFile png;
        Color32[] crop;
        int cropWidth;

        internal static SheetFile Open(string path, Cosmetic item, int cols, int rows, bool preview)
        {
            path = Path.GetFullPath(path);
            SheetFile sheet;
            if (!preview && scanned.TryGetValue(path, out sheet) && sheet.frameWidth == item.width &&
                sheet.frameHeight == item.height && sheet.width == item.width * cols && sheet.height == item.height * rows)
                return sheet;

            sheet = new SheetFile(path, item.width, item.height, cols, rows);
            if (!preview) scanned[path] = sheet;
            return sheet;
        }

        internal static void FinishScan() { scanned.Clear(); }

        SheetFile(string path, int w, int h, int cols, int rows)
        {
            this.path = path;
            frameWidth = w;
            frameHeight = h;
            width = w * cols;
            height = h * rows;
            png = new PngFile(path, Wardrobe.maxPng);
            if (png.width != width || png.height != height)
                throw new InvalidDataException(Path.GetFileName(path) + " should be a " + width + "x" + height + " PNG.");
        }

        internal void CheckDate() { png.CheckDate(); }
        internal Texture2D Decode(bool readable) { return png.Decode(readable); }

        internal Rect Bounds(Color32[] pixels)
        {
            int left = frameWidth, right = -1, low = frameHeight, high = -1;
            int bottom = height - frameHeight;
            for (int y = 0; y < frameHeight; y++)
                for (int x = 0; x < frameWidth; x++)
                {
                    if (pixels[(bottom + y) * width + x].a == 0) continue;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    low = Math.Min(low, y);
                    high = Math.Max(high, y);
                }
            return new Rect(left, bottom + low, right - left + 1, high - low + 1);
        }

        // Keep the trimmed front. Two shops can use different boxes and offsets.
        internal bool HasCrop { get { return crop != null; } }

        internal Color32[] Crop(out int w)
        {
            if (crop == null)
            {
                var cache = LocalCache.Icon(path, png.size, png.modified, frameWidth, frameHeight);
                crop = cache.ReadIcon(frameWidth, frameHeight, out cropWidth);
                if (crop == null)
                {
                    var texture = Decode(true);
                    try
                    {
                        var pixels = texture.GetPixels32();
                        var rect = Bounds(pixels);
                        if (rect.width <= 0) throw new InvalidDataException("The shop frame is blank: " + path);
                        cropWidth = (int)rect.width;
                        crop = new Color32[cropWidth * (int)rect.height];
                        for (int y = 0; y < rect.height; y++)
                            Array.Copy(pixels, ((int)rect.y + y) * width + (int)rect.x, crop, y * cropWidth, cropWidth);
                    }
                    finally { UnityEngine.Object.Destroy(texture); }
                    cache.SaveIcon(crop, cropWidth);
                }
            }
            w = cropWidth;
            return crop;
        }
    }
}
