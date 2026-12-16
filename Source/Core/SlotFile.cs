using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Sniccup.Saves
{
    internal sealed class SlotFile
    {
        const int maxBytes = 16 * 1024 * 1024;
        const int outfitSpace = 4 * 1024 * 1024;
        readonly string path;
        readonly Dictionary<string, string> rows = new Dictionary<string, string>();
        readonly string header;
        int used, clothingBytes;
        string[] snapshot;
        internal const string clothing = "wardrobe";
        internal const string mapPrefix = "sniccup.maps.";
        internal readonly int slot;
        internal int revision;
        internal bool dirty;
        bool recovered;
        int lastWrite = -1;
        long stamp;
        readonly JObject sections;

        SlotFile(int slot, JObject document)
        {
            this.slot = slot;
            path = FileFor(slot);
            stamp = Stamp(path);
            sections = (JObject)document["sections"];
            document.Remove("sections");
            var prefix = document.ToString(Formatting.None);
            header = prefix.Substring(0, prefix.Length - 1) + ",\"sections\":{";
            used = Encoding.UTF8.GetByteCount(header) + 2;
            foreach (var row in sections.Properties())
            {
                string json = row.ToString(Formatting.None);
                rows.Add(row.Name, json);
                if (row.Name == clothing) clothingBytes = Encoding.UTF8.GetByteCount(json);
                else used += Encoding.UTF8.GetByteCount(json) + 1;
            }
        }

        internal static JObject Parse(string json, int depth)
        {
            using (var reader = new SaveReader(json))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.MaxDepth = depth;
                var obj = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new JsonReaderException("Extra data after the object.");
                reader.KeepNumbers(obj);
                return obj;
            }
        }

        static JObject Empty()
        {
            return new JObject(new JProperty("format", 1), new JProperty("sections", new JObject()));
        }

        static string FileFor(int slot)
        {
            return Path.Combine(Application.persistentDataPath, "Wardrobe", slot + ".json");
        }

        static long Stamp(string path)
        {
            var file = new FileInfo(path);
            return file.Exists ? file.LastWriteTimeUtc.Ticks : 0;
        }

        static SlotFile Read(int slot, string path)
        {
            if (new FileInfo(path).Length > maxBytes) throw new NotSupportedException("Mod save exceeds 16 MiB.");
            var root = Parse(File.ReadAllText(path), 40);
            if (root["format"] == null)
            {
                // 2.3 and earlier only saved an outfit here
                if (root["owner"] == null || !(root["items"] is JArray))
                    throw new InvalidDataException("Unrecognized outfit.");
                var file = new SlotFile(slot, Empty());
                if (!file.Set(clothing, 1, root)) throw new NotSupportedException("Outfit exceeds 4 MiB.");
                file.dirty = false;
                return file;
            }
            if (root["format"].Type != JTokenType.Integer || root["format"].ToString() != "1")
                throw new NotSupportedException("Unknown mod save format. Leaving it alone.");
            if (!(root["sections"] is JObject)) throw new InvalidDataException("Missing save sections.");
            return new SlotFile(slot, root);
        }

        internal static SlotFile Open(int slot)
        {
            string path = FileFor(slot);
            if (!File.Exists(path) && !File.Exists(path + ".bak")) return new SlotFile(slot, Empty());
            try { return Read(slot, path); }
            catch (NotSupportedException) { throw; }
            catch (Exception e)
            {
                if (!(e is FileNotFoundException || e is JsonException || e is InvalidDataException) ||
                    !File.Exists(path + ".bak")) throw;
                var copy = Read(slot, path + ".bak");
                Wardrobe.Plugin.Warn("Using the backup for slot " + slot + ". " + e.Message);
                copy.recovered = copy.dirty = true;
                return copy;
            }
        }

        internal bool Has(string id) { return sections[id] != null; }

        internal JObject Get(string id, out int version)
        {
            version = 0;
            var row = sections[id] as JObject;
            if (row == null || row["version"] == null || row["version"].Type != JTokenType.Integer ||
                !int.TryParse(row["version"].ToString(), out version) || version < 1) return null;
            return row["data"] as JObject;
        }

        internal JObject Backup(string id, int version)
        {
            string path = FileFor(slot) + ".bak";
            if (!File.Exists(path)) return null;
            int prior;
            var data = Read(slot, path).Get(id, out prior);
            return prior == version ? data : null;
        }

        internal bool CanWrite(string id, int version)
        {
            if (version < 1) return false;
            int prior;
            return !Has(id) || Get(id, out prior) != null && prior <= version;
        }

        internal void KeepBackup() { recovered = true; }

        internal bool Set(string id, int version, JObject data)
        {
            if (!CanWrite(id, version)) return false;
            string old;
            rows.TryGetValue(id, out old);
            if (data == null)
            {
                if (old == null) return false;
                sections.Remove(id);
                rows.Remove(id);
                if (id == clothing) clothingBytes = 0;
                else used -= Encoding.UTF8.GetByteCount(old) + 1;
            }
            else
            {
                var row = new JObject(new JProperty("version", version), new JProperty("data", data));
                var property = new JProperty(id, row);
                string json = property.ToString(Formatting.None);
                if (old == json) return true;
                int bytes = Encoding.UTF8.GetByteCount(json);
                if (id == clothing)
                {
                    if (bytes > outfitSpace || used + bytes > maxBytes) return false;
                    clothingBytes = bytes;
                }
                else
                {
                    // one comma per row, leave room for clothing
                    int next = used + bytes + 1 - (old == null ? 0 : Encoding.UTF8.GetByteCount(old) + 1);
                    if (next > maxBytes - outfitSpace && next >= used) return false;
                    used = next;
                }
                var previous = sections.Property(id);
                if (previous == null) sections.Add(property);
                else previous.Replace(property);
                rows[id] = json;
            }
            snapshot = null;
            dirty = true;
            revision++;
            return true;
        }

        internal string[] Snapshot()
        {
            if (snapshot != null) return snapshot;
            if (used + clothingBytes > maxBytes) throw new InvalidDataException("Mod save exceeds 16 MiB.");
            // strings stay put if a mod edits its section during a save
            var parts = new List<string>(rows.Count * 2 + 2) { header };
            foreach (var row in rows.Values)
            {
                if (parts.Count > 1) parts.Add(",");
                parts.Add(row);
            }
            parts.Add("}}");
            return snapshot = parts.ToArray();
        }

        internal void Commit(string[] parts, int savedRevision)
        {
            if (lastWrite >= savedRevision) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
                    foreach (var part in parts) writer.Write(part);
                if (Stamp(path) != stamp) throw new IOException("The mod save changed on disk. Reload before saving again.");
                if (File.Exists(path))
                {
                    var backup = recovered ? path + ".damaged-" + DateTime.UtcNow.Ticks : path + ".bak";
                    File.Replace(temp, path, backup);
                }
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            stamp = Stamp(path);
            lastWrite = savedRevision;
            recovered = false;
        }

        internal void Saved(int savedRevision)
        {
            if (savedRevision == revision) dirty = false;
        }

        internal static void Reset(int slot, int copyFrom)
        {
            string suffix = ".orphan-" + DateTime.UtcNow.Ticks;
            var path = FileFor(slot);
            if (File.Exists(path)) File.Move(path, path + suffix);
            if (File.Exists(path + ".bak")) File.Move(path + ".bak", path + suffix + ".bak");
            if (copyFrom < 0) return;
            string source = FileFor(copyFrom);
            if (File.Exists(source)) File.Copy(source, path);
            if (File.Exists(source + ".bak")) File.Copy(source + ".bak", path + ".bak");
        }
    }
}
