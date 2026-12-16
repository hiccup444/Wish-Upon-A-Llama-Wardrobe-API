using System;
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
        int used = -1;
        internal const string clothing = "wardrobe";
        internal const string mapPrefix = "sniccup.maps.";
        internal readonly int slot;
        internal int revision;
        internal bool dirty;
        bool recovered;
        int lastWrite = -1;
        long stamp;
        readonly JObject document, sections;

        SlotFile(int slot, JObject document)
        {
            this.slot = slot;
            this.document = document;
            sections = (JObject)document["sections"];
            stamp = Stamp(FileFor(slot));
        }

        internal static JObject Parse(string json, int depth)
        {
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.MaxDepth = depth;
                var obj = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new JsonReaderException("Extra data after the object.");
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

        static int Bytes(JToken obj)
        {
            return obj == null ? 0 : Encoding.UTF8.GetByteCount(obj.ToString(Formatting.None));
        }

        internal bool Set(string id, int version, JObject data)
        {
            int prior;
            var old = Get(id, out prior);
            if (sections[id] != null && (old == null || prior > version)) return false;
            if (data == null)
            {
                if (!sections.Remove(id)) return false;
                used = -1;
            }
            else
            {
                if (prior == version && JToken.DeepEquals(old, data)) return true;
                var row = new JObject(new JProperty("version", version), new JProperty("data", data));
                int bytes = Bytes(row);
                if (id == clothing)
                {
                    if (bytes > outfitSpace) return false;
                }
                else
                {
                    // leave room for the wardrobe, even with a full journal
                    if (used < 0) used = Bytes(document) - Bytes(sections[clothing]);
                    int next = used - Bytes(sections[id]) + bytes + (old == null ? id.Length + 4 : 0);
                    if (next > maxBytes - outfitSpace - 16 && next >= used) return false;
                    used = next;
                }
                sections[id] = row;
            }
            dirty = true;
            revision++;
            return true;
        }

        internal string Snapshot()
        {
            var json = document.ToString(Formatting.None);
            if (Encoding.UTF8.GetByteCount(json) > maxBytes) throw new InvalidDataException("Mod save exceeds 16 MiB.");
            return json;
        }

        internal void Commit(string json, int savedRevision)
        {
            if (lastWrite == savedRevision) return;
            string path = FileFor(slot);
            if (Stamp(path) != stamp) throw new IOException("The mod save changed on disk. Reload before saving again.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, json, new UTF8Encoding(false));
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
