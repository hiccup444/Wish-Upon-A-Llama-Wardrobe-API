using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    internal sealed partial class Piece
    {
        internal readonly string key;
        internal readonly BodyPart part;
        internal readonly int emptyCells;
        internal readonly int firstBlank = -1;
        internal readonly Sprite[] frames;
        internal readonly int slot;
        internal readonly bool dye;
        internal readonly Cosmetic definition;
        internal ClothingItem stock;
        internal Sprite icon;

        internal readonly SheetFile sheet;
        internal int users, visible;
        internal bool failed, unavailable;
        internal readonly Slot category;
        internal readonly ArtworkLayers art;

        internal Sprite Front()
        {
            if (failed) return null;
            if (!frames[0])
            {
                if (art != null)
                    try { art.Load(); }
                    catch (Exception ex) { Failed(ex); art.Release(); return null; }
                TexturePool.Load(this);
                if (!frames[0] && art != null) art.Release();
            }
            return frames[0];
        }

        internal void WarmIcon()
        {
            if (failed || sheet.HasCrop) return;
            int width;
            try { sheet.Crop(out width, clothing); }
            catch (Exception ex) { Failed(ex); }
        }

        internal Sprite ShopIcon()
        {
            if (icon || failed) return icon;
            try
            {
                int width;
                var pixels = sheet.Crop(out width, clothing);
                icon = Sniccup.Wardrobe.ShopIcon.Draw(key, definition, pixels, width);
            }
            catch (Exception ex) { Failed(ex); }
            return icon;
        }

        internal void Failed(Exception ex)
        {
            if (!failed) Plugin.Warn(key + ": " + ex.Message);
            failed = true;
        }

        internal static readonly string[] facing = { "down", "up", "right", "left" };
        internal static int Direction(int i)
        {
            return i < 28 ? i / 7 : i < 40 ? (i - 28) / 3 : (i - 40) / 2;
        }

        internal static readonly string[] poses = { "idle", "walk", "sit", "attack" };
        internal static readonly string[] numbers = new string[48];
        static Piece()
        {
            for (int i = 0; i < 48; i++) numbers[i] = i.ToString();
        }

        internal static Vector2 Shift(Cosmetic item, int slot, int direction, int cell = -1)
        {
            var offset = new Vector2(item.x, item.y);
            if (slot == 0 || slot == 3) offset.y += 32 - item.height;
            Offset view;
            if (item.views != null && item.views.TryGetValue(facing[direction], out view))
                offset += new Vector2(view.x, view.y);
            if (cell >= 0 && item.layout == "animated")
            {
                int pose = cell >= 40 ? 3 : cell >= 28 ? 2 : cell % 7 < 3 ? 0 : 1;
                if (item.poses != null && item.poses.TryGetValue(poses[pose], out view))
                    offset += new Vector2(view.x, view.y);
                if (item.frames != null && item.frames.TryGetValue(numbers[cell], out view))
                    offset += new Vector2(view.x, view.y);
            }
            return offset;
        }

        // portraits only need the front frame
        internal bool Prepare()
        {
            if (failed) return false;
            if (frames[1]) return true;
            var front = Front();
            if (!front) return false;
            BuildFrames(front.texture, 1, frames.Length);
            return true;
        }

        internal void BuildFrames(Texture2D texture, int start, int end, Sprite[] output = null)
        {
            var item = definition;
            int w = item.width, h = item.height;
            int cols = texture.width / w, rows = texture.height / h;
            for (int i = start; i < end; i++)
            {
                var delta = Shift(item, slot, frames.Length == 4 ? i : Direction(i), i);
                var pivot = new Vector2(.5f - delta.x / w, (3.2f - delta.y) / h);
                int cell = rows == 1 ? 0 : i;
                var rect = new Rect(cell % cols * w, (rows - 1 - cell / cols) * h, w, h);
                var sprite = Sprite.Create(texture, rect, pivot, 16, 0, SpriteMeshType.FullRect);
                sprite.name = key + "_" + i;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                (output ?? frames)[i] = sprite;
            }
        }

        internal void Dispose()
        {
            if (icon && icon.texture != frames[0].texture) UnityEngine.Object.Destroy(icon.texture);
            UnityEngine.Object.Destroy(frames[0].texture);
            foreach (var sprite in frames) if (sprite) UnityEngine.Object.Destroy(sprite);
            if (icon) UnityEngine.Object.Destroy(icon);
            UnityEngine.Object.Destroy(part);
        }

        readonly string title;
        readonly Dictionary<string, string> names;
        internal string Name
        {
            get {
                string label;
                return names != null && names.TryGetValue(Loc.CurrentLocale.ToCsvColumn(), out label) ? label : title;
            }
        }

        internal Piece(string key, int index, Cosmetic item, string path, bool preview)
        {
            Rules.Validate(item, preview);
            TownWardrobe.Check(item.npcs);
            this.key = key;
            definition = item;
            slot = index;
            title = item.name;
            names = item.names == null ? null : new Dictionary<string, string>(item.names, StringComparer.OrdinalIgnoreCase);
            dye = item.dyeable;
            int w = item.width, h = item.height;
            int cols = item.layout == "animated" ? 8 : 1;
            int rows = item.layout == "animated" ? 6 : item.layout == "directions" ? 4 : item.layout == "static" ? 1 : 0;
            if (rows == 0 || w < 1 || w > 64 || h < 1 || h > 64 || item.x < -32 || item.x > 32 || item.y < -32 || item.y > 32)
                throw new InvalidDataException("Check layout, frame size and offsets for " + key);
            if (string.IsNullOrWhiteSpace(item.texture) || Path.GetFileName(item.texture) != item.texture ||
                item.texture.IndexOf(':') >= 0 || !item.texture.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Use a PNG beside the manifest.");
            if (item.views != null)
                foreach (var view in item.views)
                    if (Array.IndexOf(facing, view.Key) < 0 || view.Value == null ||
                        view.Value.x < -32 || view.Value.x > 32 || view.Value.y < -32 || view.Value.y > 32)
                        throw new InvalidDataException("Check the offset for " + view.Key);
            frames = new Sprite[Math.Max(4, rows * cols)];
            category = (Slot)(item.slot == null ? index : 4 + Array.IndexOf(Rules.extras, item.slot));
            sheet = SheetFile.Open(path, item, cols, rows, preview);
            if (item.cycle != null) item.cycle.Check(item);
            if (item.layers != null) art = new ArtworkLayers(this, path, cols, rows, preview);
            if (preview)
            {
                var texture = sheet.Decode(true);
                try
                {
                    var pixels = texture.GetPixels32();
                    for (int cell = 0; cell < rows * cols; cell++)
                    {
                        int origin = (rows - 1 - cell / cols) * h * texture.width + cell % cols * w;
                        bool blank = true;
                        for (int y = 0; y < h && blank; y++)
                            for (int x = 0; x < w; x++)
                                if (pixels[origin + y * texture.width + x].a != 0) { blank = false; break; }
                        if (!blank) continue;
                        if (firstBlank < 0) firstBlank = cell;
                        emptyCells++;
                    }
                    BuildFrames(texture, 0, 1);
                    texture.Apply(false, true);
                    var crop = sheet.Bounds(pixels);
                    if (crop.width > 0)
                    {
                        icon = Sprite.Create(texture, crop, new Vector2(.5f, .5f), 16, 0, SpriteMeshType.FullRect);
                        icon.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                catch
                {
                    UnityEngine.Object.Destroy(texture);
                    throw;
                }
            }
            part = ScriptableObject.CreateInstance<BodyPart>();
            part.hideFlags = HideFlags.HideAndDontSave;
            part.name = key;
            part.bodyPartSprite = frames[0];
            part.sortTop = item.sortTop;
        }
    }
}
