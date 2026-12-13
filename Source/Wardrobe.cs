using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using WishUponALlama.Localization;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("WardrobeAPIEditor")]

namespace Sniccup.Wardrobe
{
    public sealed class Pack
    {
        public string id, name, author, version;
        public Cosmetic[] cosmetics;
    }

    public sealed class Offset
    {
        public int x, y;
    }

    public sealed class Unlock
    {
        public string[] seasons;
        public int year, day, adoptions, earned, hearts, characterId = -1;
        public string status;
        public bool value;
    }

    public sealed class Cosmetic
    {
        public string id, name, type, texture;
        public string layout = "directions";
        public int width = 16, height = 32, x, y;
        public Dictionary<string, Offset> views;
        public bool dyeable, sortTop;
        public string shop, description, slot;
        public int price;
        public string jewelryBox;
        public float iconScale = .35f;
        public Offset iconOffset = new Offset();
        public Unlock unlock;
        public Dictionary<string, Offset> poses, frames;
        public Dictionary<string, string> names;
    }

    public static class Wardrobe
    {
        public const string Guid = "sniccup.llama.wardrobe";
        internal static readonly Dictionary<string, Piece> pieces = new Dictionary<string, Piece>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<Sprite, Piece> previews = new Dictionary<Sprite, Piece>();
        internal static readonly List<Piece> rewards = new List<Piece>();
        internal static readonly Dictionary<string, List<Piece>> stores = new Dictionary<string, List<Piece>>();
        static readonly Regex valid = new Regex(@"\A[a-z0-9][a-z0-9._-]{0,63}\z");
        public static int Count { get { return pieces.Count; } }

        internal const int maxPng = 2 * 1024 * 1024;
        internal const int maxManifest = 256 * 1024;

        // JObject drops comments on save
        sealed class ManifestReader : JsonTextReader
        {
            internal ManifestReader(string text) : base(new StringReader(text))
            {
                DateParseHandling = DateParseHandling.None;
                MaxDepth = 8;
            }

            public override bool Read()
            {
                if (!base.Read()) return false;
                if (TokenType == JsonToken.Comment)
                    throw new InvalidDataException("Remove the JSON comment on line " + LineNumber + ".");
                return true;
            }
        }

        static void CheckFields(JObject row, System.Type type)
        {
            foreach (var field in row.Properties())
            {
                var member = type.GetField(field.Name);
                if (member == null) throw new InvalidDataException("Unknown field " + field.Path + ". Check the spelling and case.");
                if (member.FieldType == typeof(int) && field.Value.Type != JTokenType.Integer)
                    throw new InvalidDataException("Use a whole number at " + field.Path);
                if (member.FieldType == typeof(float) && field.Value.Type != JTokenType.Float && field.Value.Type != JTokenType.Integer)
                    throw new InvalidDataException("Expected a number at " + field.Path);
                if (member.FieldType == typeof(bool) && field.Value.Type != JTokenType.Boolean)
                    throw new InvalidDataException("Use true or false at " + field.Path);
                if (member.FieldType == typeof(string) && field.Value.Type != JTokenType.String)
                    throw new InvalidDataException("Expected text at " + field.Path);
            }
        }

        internal static JObject Parse(string text)
        {
            JObject document;
            using (var reader = new ManifestReader(text))
            {
                document = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new InvalidDataException("Unexpected text after the pack.");
            }
            CheckFields(document, typeof(Pack));
            var packId = document["id"];
            CheckPackId(packId != null && packId.Type == JTokenType.String ? (string)packId : null);
            var items = document["cosmetics"] as JArray;
            if (items == null || items.Count == 0) throw new InvalidDataException("This file needs a cosmetics array.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var token in items)
            {
                var row = token as JObject;
                if (row == null) throw new InvalidDataException("Expected an object at " + token.Path);
                var id = row["id"];
                if (id != null && id.Type == JTokenType.String && !ids.Add((string)id))
                    throw new InvalidDataException("Duplicate cosmetic id: " + id);
            }
            return document;
        }

        internal static string Entry(JToken row)
        {
            var id = row["id"];
            if (id != null && id.Type == JTokenType.String && valid.IsMatch((string)id)) return (string)id;
            return row.Path;
        }

        internal static Cosmetic ReadItem(JToken token)
        {
            var row = (JObject)token;
            var box = row["jewelryBox"];
            if (box != null && box.Type == JTokenType.Boolean)
            {
                row = (JObject)row.DeepClone();
                if ((bool)box) row["jewelryBox"] = "Earrings";
                else row.Remove("jewelryBox");
            }
            CheckFields(row, typeof(Cosmetic));
            if (row["jewelryBox"] != null && Array.IndexOf(JewelryBox.styles, (string)row["jewelryBox"]) < 0)
                throw new InvalidDataException("Use Ring, Bracelet, Earrings or Necklace for jewelryBox.");
            if (row["id"] == null || row["id"].Type != JTokenType.String)
                throw new InvalidDataException("Expected an id string at " + row.Path);
            if (row["iconOffset"] is JObject) CheckFields((JObject)row["iconOffset"], typeof(Offset));
            if (row["unlock"] is JObject) CheckFields((JObject)row["unlock"], typeof(Unlock));
            foreach (var field in new[] { "views", "poses", "frames" })
            {
                var offsets = row[field] as JObject;
                if (offsets == null) continue;
                foreach (var view in offsets.Properties())
                    if (view.Value is JObject) CheckFields((JObject)view.Value, typeof(Offset));
            }
            return row.ToObject<Cosmetic>(JsonSerializer.Create(new JsonSerializerSettings {
                TypeNameHandling = TypeNameHandling.None,
                MetadataPropertyHandling = MetadataPropertyHandling.Ignore
            }));
        }

        static void CheckPackId(string id)
        {
            if (!valid.IsMatch(id ?? "") || id.EndsWith(".", StringComparison.Ordinal))
                throw new InvalidDataException("Use a lowercase pack ID. Start with a letter or digit and leave off any final dot.");
        }

        internal static Piece Create(string packId, Cosmetic item, string folder, bool preview = false)
        {
            CheckPackId(packId);
            if (item == null || !valid.IsMatch(item.id ?? ""))
                throw new ArgumentException("Use lowercase IDs with letters, digits, dots, underscores or hyphens.");
            string key = "wardrobe:" + packId + "/" + item.id;
            if (string.IsNullOrWhiteSpace(item.name) || item.name.Length > 64 || item.name.Contains("<"))
                throw new ArgumentException("Check the display name for " + key);
            if (item.names != null)
                foreach (string name in item.names.Values)
                    if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Contains("<"))
                        throw new ArgumentException("Check the translations for " + key);
            int slot = Array.IndexOf(Plugin.slots, item.type);
            if (slot < 0) throw new ArgumentException("Unknown slot: " + item.type);
            if (string.IsNullOrEmpty(item.texture) || Path.GetFileName(item.texture) != item.texture ||
                !item.texture.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Put the PNG beside manifest.json.");
            return new Piece(key, slot, item, Path.Combine(folder, item.texture), preview);
        }

        public static bool Register(string packId, Cosmetic item, string folder, out string error)
        {
            try { return Add(packId, item, folder, true, out error); }
            finally { Piece.FinishScan(); }
        }

        static bool Add(string packId, Cosmetic item, string folder, bool copy, out string error)
        {
            error = null;
            try
            {
                if (item == null) throw new ArgumentNullException("item");
                string key = "wardrobe:" + packId + "/" + item.id;
                if (pieces.ContainsKey(key)) throw new ArgumentException("Duplicate ID " + key);
                // the caller may reuse the definition
                if (copy)
                {
                    var serializer = new JsonSerializer();
                    item = JObject.FromObject(item, serializer).ToObject<Cosmetic>(serializer);
                }
                var piece = Create(packId, item, folder);
                pieces.Add(key, piece);
                if (item.shop != null)
                {
                    List<Piece> stock;
                    if (!stores.TryGetValue(item.shop, out stock))
                        stores.Add(item.shop, stock = new List<Piece>());
                    stock.Add(piece);
                }
                else if (item.unlock != null) rewards.Add(piece);
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        internal static void Scan()
        {
            string root = Path.Combine(Paths.PluginPath, "WardrobePacks");
            Directory.CreateDirectory(root);
            var folders = Directory.GetDirectories(root);
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            foreach (string folder in folders)
            {
                var file = new FileInfo(Path.Combine(folder, "manifest.json"));
                if (!file.Exists) continue;
                try
                {
                    if (file.Length > maxManifest || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("Use a local manifest.json up to 256 KiB.");
                    var pack = Parse(File.ReadAllText(file.FullName));
                    foreach (var row in pack["cosmetics"])
                    {
                        Cosmetic item;
                        try { item = ReadItem(row); }
                        catch (Exception ex) { Plugin.Warn(file.Directory.Name + "/" + Entry(row) + ": " + ex.Message); continue; }
                        string error;
                        if (!Add((string)pack["id"], item, folder, false, out error)) Plugin.Warn(file.Directory.Name + "/" + Entry(row) + ": " + error);
                    }
                }
                catch (Exception ex) { Plugin.Warn(file.Directory.Name + ": " + ex.Message); }
            }
        }
    }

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

    internal sealed class Piece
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
        readonly byte[] png;
        readonly Color32[] pixels;
        readonly int iconWidth;
        internal int users, visible;
        internal static readonly List<Piece> loaded = new List<Piece>();
        static Texture2D scratch;
        // only during pack discovery. Editor previews always read the PNG.
        static readonly Dictionary<string, Piece> scanned = new Dictionary<string, Piece>(StringComparer.OrdinalIgnoreCase);

        internal static void FinishScan()
        {
            if (scratch) UnityEngine.Object.Destroy(scratch);
            scratch = null;
            scanned.Clear();
        }

        internal Sprite Front()
        {
            if (frames[0]) return frames[0];
            var texture = Decode(png, false);
            BuildFrames(texture, 0, 1);
            part.bodyPartSprite = frames[0];
            Wardrobe.previews.Add(frames[0], this);
            loaded.Add(this);
            return frames[0];
        }

        internal void Unload()
        {
            Wardrobe.previews.Remove(frames[0]);
            part.bodyPartSprite = null;
            UnityEngine.Object.Destroy(frames[0].texture);
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i]) UnityEngine.Object.Destroy(frames[i]);
                frames[i] = null;
            }
        }

        internal void ReleaseIcon()
        {
            if (!icon) return;
            if (stock) stock.sprites.down = null;
            UnityEngine.Object.Destroy(icon.texture);
            UnityEngine.Object.Destroy(icon);
            icon = null;
        }

        internal Sprite ShopIcon()
        {
            if (icon) return icon;
            var item = definition;
            int width = iconWidth, height = pixels.Length / width;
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
            icon = Sprite.Create(source, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 16, 0, SpriteMeshType.FullRect);
            icon.hideFlags = HideFlags.HideAndDontSave;
            return icon;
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
        internal void Prepare()
        {
            if (frames[1]) return;
            BuildFrames(Front().texture, 1, frames.Length);
        }

        void BuildFrames(Texture2D texture, int start, int end)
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
                frames[i] = sprite;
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

        static int ReadInt(byte[] data, int at)
        {
            return data[at] << 24 | data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3];
        }

        Texture2D Decode(byte[] bytes, bool readable, Texture2D reuse = null)
        {
            var texture = reuse ? reuse : new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(bytes, !readable))
            {
                if (!reuse) UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException("Couldn't read " + definition.texture);
            }
            texture.name = key;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        internal Piece(string key, int index, Cosmetic item, string path, bool preview)
        {
            Rules.Validate(item, preview);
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
            Piece previous;
            if (!preview && scanned.TryGetValue(path, out previous) && previous.definition.width == w &&
                previous.definition.height == h && previous.definition.layout == item.layout &&
                (item.shop == null || previous.pixels != null))
            {
                png = previous.png;
                pixels = previous.pixels;
                iconWidth = previous.iconWidth;
            }
            else
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length > Wardrobe.maxPng || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Missing or invalid PNG: " + item.texture);
                var bytes = File.ReadAllBytes(path);
                if (bytes.Length < 33 || ReadInt(bytes, 0) != unchecked((int)0x89504e47) || ReadInt(bytes, 4) != 0x0d0a1a0a ||
                    ReadInt(bytes, 16) != w * cols || ReadInt(bytes, 20) != h * rows)
                    throw new InvalidDataException(item.texture + " should be " + (w * cols) + "x" + (h * rows));
                // keep the PNG bytes to avoid disk reads on equip
                if (!preview) png = bytes;
                var texture = preview ? Decode(bytes, true) : (scratch = Decode(bytes, true, scratch));
                if (preview) BuildFrames(texture, 0, 1);
                if (item.shop != null || preview)
                {
                    // trim the icon padding
                    var pixels = texture.GetPixels32();
                    if (preview)
                    {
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
                    }
                    int x0 = w, y0 = h, x1 = -1, y1 = -1;
                    int bottom = texture.height - h;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            if (pixels[(bottom + y) * texture.width + x].a == 0) continue;
                            x0 = Math.Min(x0, x);
                            x1 = Math.Max(x1, x);
                            y0 = Math.Min(y0, y);
                            y1 = Math.Max(y1, y);
                        }
                    if (!preview)
                    {
                        if (x1 < x0) throw new InvalidDataException("The first frame is blank. Add artwork for the shop.");
                        iconWidth = x1 - x0 + 1;
                        this.pixels = new Color32[iconWidth * (y1 - y0 + 1)];
                        for (int y = y0; y <= y1; y++)
                            Array.Copy(pixels, (bottom + y) * texture.width + x0, this.pixels, (y - y0) * iconWidth, iconWidth);
                    }
                    else
                    {
                        texture.Apply(false, true);
                        if (x1 >= x0)
                        {
                            var crop = new Rect(x0, bottom + y0, x1 - x0 + 1, y1 - y0 + 1);
                            icon = Sprite.Create(texture, crop, new Vector2(.5f, .5f), 16, 0, SpriteMeshType.FullRect);
                            icon.hideFlags = HideFlags.HideAndDontSave;
                        }
                    }
                }
                if (!preview) scanned[path] = this;
            }
            part = ScriptableObject.CreateInstance<BodyPart>();
            part.hideFlags = HideFlags.HideAndDontSave;
            part.name = key;
            part.bodyPartSprite = frames[0];
            part.sortTop = item.sortTop;
        }
    }
}
