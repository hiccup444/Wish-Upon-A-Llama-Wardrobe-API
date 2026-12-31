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
        internal string FolderName { get { return Path.GetFileName(Path.GetDirectoryName(path)); } }
        readonly int width, height, frameWidth, frameHeight;
        readonly long size, modified;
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
            var file = CheckFile();
            size = file.Length;
            modified = file.LastWriteTimeUtc.Ticks;
            var header = new byte[33];
            using (var reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64)))
            {
                if (reader.Read(header, 0, header.Length) != header.Length) throw new EndOfStreamException(path);
            }
            CheckSize(header);
        }

        FileInfo CheckFile()
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length < 57 || file.Length > Wardrobe.maxPng ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Missing or invalid PNG: " + path);
            return file;
        }

        static int ReadInt(byte[] bytes, int i)
        {
            return bytes[i] << 24 | bytes[i + 1] << 16 | bytes[i + 2] << 8 | bytes[i + 3];
        }

        void CheckSize(byte[] bytes)
        {
            if (bytes.Length < 33 || ReadInt(bytes, 0) != unchecked((int)0x89504e47) ||
                ReadInt(bytes, 4) != 0x0d0a1a0a || ReadInt(bytes, 8) != 13 ||
                ReadInt(bytes, 12) != 0x49484452 || ReadInt(bytes, 16) != width || ReadInt(bytes, 20) != height)
                throw new InvalidDataException(Path.GetFileName(path) + " should be a " + width + "x" + height + " PNG.");
        }

        internal void CheckDate()
        {
            var file = CheckFile();
            if (file.Length != size || file.LastWriteTimeUtc.Ticks != modified)
                throw new IOException("Artwork changed. Reload the pack: " + path);
        }

        internal Texture2D Decode(bool readable)
        {
            CheckDate();
            var bytes = File.ReadAllBytes(path);
            CheckSize(bytes);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(bytes, !readable) || texture.width != width || texture.height != height)
                    throw new InvalidDataException("Couldn't read " + path);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.hideFlags = HideFlags.HideAndDontSave;
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        internal Rect Bounds(Color32[] pixels, int cell = 0)
        {
            int left = frameWidth, right = -1, low = frameHeight, high = -1;
            int columns = width / frameWidth;
            int start = cell % columns * frameWidth;
            int bottom = height - (1 + cell / columns) * frameHeight;
            for (int y = 0; y < frameHeight; y++)
                for (int x = 0; x < frameWidth; x++)
                {
                    if (pixels[(bottom + y) * width + start + x].a == 0) continue;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    low = Math.Min(low, y);
                    high = Math.Max(high, y);
                }
            return new Rect(start + left, bottom + low, right - left + 1, high - low + 1);
        }

        // Keep the trimmed front. Two shops can use different boxes and offsets.
        internal bool HasCrop { get { return crop != null; } }

        // A shared PNG can have different cell maps for two items.
        static List<int> ShopCells(Trait item)
        {
            var cells = new List<int>();
            if (item == null) { cells.Add(0); return cells; }
            var seen = new HashSet<int>();
            foreach (var pose in AnimalPoses.For(item.species))
            {
                int first = item.Cell(pose[4]);
                if (first < 0 || !seen.Add(first)) continue;
                for (int i = first; i < item.rows * item.columns; i += item.Cells)
                    cells.Add(i);
            }
            return cells;
        }

        internal Color32[] Crop(out int w, Trait item = null)
        {
            if (crop == null)
            {
                var cells = ShopCells(item);
                var id = item == null ? path : path + "|" + width + "|" + string.Join(",", cells);
                var cache = LocalCache.Icon(id, size, modified, frameWidth, frameHeight);
                crop = cache.ReadIcon(frameWidth, frameHeight, out cropWidth);
                if (crop == null)
                {
                    var texture = Decode(true);
                    try
                    {
                        var pixels = texture.GetPixels32();
                        var rect = new Rect();
                        foreach (int i in cells)
                        {
                            rect = Bounds(pixels, i);
                            if (rect.width > 0) break;
                        }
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
