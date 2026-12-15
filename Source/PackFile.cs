using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sniccup.Wardrobe
{
    internal sealed class PackFile
    {
        internal readonly string path;
        internal readonly JObject document;
        internal readonly JArray items;
        string original;
        readonly Dictionary<string, int> indices = new Dictionary<string, int>();

        internal PackFile(string file)
        {
            path = Path.GetFullPath(file);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > Wardrobe.maxManifest || !info.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase) ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Choose a pack JSON under 256 KiB.");
            original = File.ReadAllText(path);
            document = PackReader.Parse(original);
            items = (JArray)document["cosmetics"];
            for (int i = 0; i < items.Count; i++)
            {
                var id = items[i]["id"];
                if (id != null && id.Type == JTokenType.String) indices[(string)id] = i;
            }
        }

        internal bool Unchanged()
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length <= Wardrobe.maxManifest &&
                (info.Attributes & FileAttributes.ReparsePoint) == 0 && File.ReadAllText(path) == original;
        }

        internal int FindId(string id)
        {
            int i;
            return !string.IsNullOrEmpty(id) && indices.TryGetValue(id, out i) ? i : -1;
        }

        internal Cosmetic Read(int index)
        {
            return PackReader.ReadItem(items[index]);
        }

        internal Piece Preview(int index, Cosmetic item)
        {
            var piece = Registration.Create((string)document["id"], item, Path.GetDirectoryName(path), true);
            piece.Prepare();
            return piece;
        }

        static void SaveOffsets(JObject row, string key, Dictionary<string, Offset> offsets)
        {
            if (offsets == null) return;
            var group = row[key] as JObject ?? new JObject();
            foreach (var pair in offsets)
            {
                var v = pair.Value;
                if (v.x == 0 && v.y == 0) { group.Remove(pair.Key); continue; }
                group[pair.Key] = JObject.FromObject(v);
            }
            if (!group.HasValues) row.Remove(key);
            else if (group.Parent == null) row[key] = group;
        }

        static JObject Conditions(Unlock rule)
        {
            var result = new JObject();
            if (rule.seasons != null) result["seasons"] = new JArray(rule.seasons);
            if (rule.year > 0) result["year"] = rule.year;
            if (rule.day > 0) result["day"] = rule.day;
            if (rule.adoptions > 0) result["adoptions"] = rule.adoptions;
            if (rule.earned > 0) result["earned"] = rule.earned;
            if (rule.hearts > 0)
            {
                result["characterId"] = rule.characterId;
                result["hearts"] = rule.hearts;
            }
            if (rule.status != null)
            {
                result["status"] = rule.status;
                result["value"] = rule.value;
            }
            return result;
        }

        static void SaveFits(JObject row, NpcOutfit[] fits)
        {
            if (fits == null || fits.Length == 0) { row.Remove("npcs"); return; }
            var entries = new JArray();
            foreach (var npc in fits)
            {
                var entry = new JObject();
                entry["characterId"] = npc.characterId;
                if (npc.set != null) entry["set"] = npc.set;
                if (npc.texture != null) entry["texture"] = npc.texture;
                if (npc.seasons != null) entry["seasons"] = new JArray(npc.seasons);
                if (npc.x != 0) entry["x"] = npc.x;
                if (npc.y != 0) entry["y"] = npc.y;
                if (npc.scale != 100) entry["scale"] = npc.scale;
                if (npc.views != null && npc.views.Count > 0) entry["views"] = JObject.FromObject(npc.views);
                entries.Add(entry);
            }
            row["npcs"] = entries;
        }

        internal void Save(int index, Cosmetic item, Dictionary<int,NpcOutfit[]> linked = null)
        {
            if (index < 0 || FindId(item.id) != index)
                throw new IOException("The selected item changed. Reload the pack.");
            var copy = (JObject)document.DeepClone();
            var row = (JObject)copy["cosmetics"][index];
            row["name"] = item.name;
            if (item.names == null) row.Remove("names");
            else row["names"] = JObject.FromObject(item.names);
            if (item.description == null) row.Remove("description");
            else row["description"] = item.description;
            if (item.unlock == null) row.Remove("unlock");
            else row["unlock"] = Conditions(item.unlock);
            SaveFits(row, item.npcs);
            if (linked != null)
                foreach (var pair in linked)
                {
                    var other = (JObject)copy["cosmetics"][pair.Key];
                    SaveFits(other, pair.Value);
                    TownWardrobe.Check(PackReader.ReadItem(other).npcs);
                }
            if (item.layers == null) row.Remove("layers");
            else row["layers"] = JObject.FromObject(item.layers, JsonSerializer.Create(new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
            if (item.x != 0 || row["x"] != null) row["x"] = item.x;
            if (item.y != 0 || row["y"] != null) row["y"] = item.y;
            SaveOffsets(row, "views", item.views);
            SaveOffsets(row, "poses", item.poses);
            SaveOffsets(row, "frames", item.frames);
            if (item.dyeable || row["dyeable"] != null) row["dyeable"] = item.dyeable;
            if (item.sortTop || row["sortTop"] != null) row["sortTop"] = item.sortTop;
            if (item.slot == null) row.Remove("slot");
            else row["slot"] = item.slot;
            if (item.shop == null)
            {
                row.Remove("shop");
                row.Remove("price");
            }
            else
            {
                row["shop"] = item.shop;
                row["price"] = item.price;
            }
            if (item.jewelryBox == null) row.Remove("jewelryBox");
            else row["jewelryBox"] = item.jewelryBox;
            if (item.iconScale != .35f || row["iconScale"] != null) row["iconScale"] = item.iconScale;
            if (item.iconOffset.x != 0 || item.iconOffset.y != 0 || row["iconOffset"] != null)
                row["iconOffset"] = JObject.FromObject(item.iconOffset);
            PackReader.ReadItem(row);
            Rules.Validate(item);
            TownWardrobe.Check(item.npcs);
            Write(copy);
            items[index] = row.DeepClone();
            if (linked != null)
                foreach (var pair in linked) items[pair.Key] = copy["cosmetics"][pair.Key].DeepClone();
        }

        internal void Details(string name, string author, string version)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new IOException("Enter a pack name.");
            var copy = (JObject)document.DeepClone();
            copy["name"] = name;
            copy["author"] = author;
            copy["version"] = version;
            Write(copy);
            document["name"] = name;
            document["author"] = author;
            document["version"] = version;
        }

        internal void Replace(int index, JObject row)
        {
            if (FindId((string)row["id"]) != index)
                throw new IOException("The item changed. Reload the pack first.");
            var copy = (JObject)document.DeepClone();
            copy["cosmetics"][index] = row.DeepClone();
            Write(copy);
            items[index] = row;
        }

        static IEnumerable<JObject> Matches(JArray rows, int index, NpcOutfit fit)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (i == index) continue;
                var list = rows[i]["npcs"] as JArray;
                if (list == null) continue;
                foreach (var entry in list.Children<JObject>())
                    if ((string)entry["set"] == fit.set && (int?)entry["characterId"] == fit.characterId)
                        yield return entry;
            }
        }

        internal bool Paired(int index, NpcOutfit fit)
        {
            if (fit.set == null) return false;
            foreach (var other in Matches(items, index, fit)) return true;
            return false;
        }

        internal void Remove(int index)
        {
            if (items.Count < 2) throw new IOException("Keep at least one item in the pack.");
            var copy = (JObject)document.DeepClone();
            var rows = (JArray)copy["cosmetics"];
            var fits = Read(index).npcs;
            if (fits != null)
                foreach (var fit in fits)
                {
                    if (fit.set == null) continue;
                    JObject last = null;
                    foreach (var other in Matches(rows, index, fit))
                    {
                        // Leave larger sets together.
                        if (last != null) { last = null; break; }
                        last = other;
                    }
                    if (last != null) last.Remove("set");
                }
            rows.RemoveAt(index);
            Write(copy);
            original = null;
        }

        internal void Append(JObject row)
        {
            string id = (string)row["id"];
            if (indices.ContainsKey(id)) throw new IOException("That item ID is already taken.");
            var copy = (JObject)document.DeepClone();
            ((JArray)copy["cosmetics"]).Add(row.DeepClone());
            Write(copy);
            indices.Add(id, items.Count);
            items.Add(row);
        }

        void Write(JObject copy)
        {
            string next = copy.ToString(Formatting.Indented) + Environment.NewLine;
            var encoding = new UTF8Encoding(false);
            if (encoding.GetByteCount(next) > Wardrobe.maxManifest)
                next = copy.ToString(Formatting.None) + Environment.NewLine;
            if (encoding.GetByteCount(next) > Wardrobe.maxManifest) throw new IOException("Result exceeds 256 KiB.");
            PackReader.Parse(next);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, next, encoding);
                if (!Unchanged()) throw new IOException("File changed outside the editor. Reopen it first.");
                File.Replace(temp, path, path + ".bak");
                original = next;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Picker
        {
            public int size;
            public IntPtr owner, instance;
            public string filter;
            public IntPtr custom;
            public int maxCustom, filterIndex;
            public IntPtr filename;
            public int maxFile;
            public IntPtr fileTitle;
            public int maxTitle;
            public string initial, title;
            public int flags;
            public short offset, extension;
            public IntPtr defaultExt, data, hook, template, reserved;
            public int reserved2, flagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern bool GetOpenFileNameW(ref Picker picker);
        [DllImport("comdlg32.dll")]
        static extern int CommDlgExtendedError();
        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        internal static string Choose(string directory, bool png = false)
        {
            var dialog = new Picker {
                size = Marshal.SizeOf(typeof(Picker)),
                owner = GetActiveWindow(),
                filter = png ? "PNG artwork (*.png)\0*.png\0\0" : "Wardrobe packs (*.json)\0*.json\0\0",
                filterIndex = 1,
                initial = directory,
                title = png ? "Choose PNG artwork" : "Open wardrobe pack",
                maxFile = 32768,
                flags = 0x1000 | 0x800 | 8 | 4 // existing file, keep the working folder
            };
            dialog.filename = Marshal.AllocHGlobal(dialog.maxFile * 2);
            try
            {
                Marshal.WriteInt16(dialog.filename, 0);
                if (GetOpenFileNameW(ref dialog)) return Marshal.PtrToStringUni(dialog.filename);
                int error = CommDlgExtendedError();
                if (error != 0) throw new IOException("File picker failed (" + error + ").");
                return null;
            }
            finally { Marshal.FreeHGlobal(dialog.filename); }
        }
    }
}
