using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Sniccup.Saves
{
    internal sealed class SlotFile
    {
        readonly string path;
        readonly SaveRows rows;
        SaveRows frozen;
        internal const string clothing = "wardrobe";
        internal const string mapPrefix = "sniccup.maps.";
        internal readonly int slot;
        internal bool dirty { get { return rows.revision > saved || rows.pending > 0; } }
        bool recovered;
        int saved, lastWrite;
        long stamp;

        SlotFile(int slot, JObject document)
        {
            this.slot = slot;
            path = FileFor(slot);
            stamp = Stamp(path);
            rows = new SaveRows(document);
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
            if (new FileInfo(path).Length > SaveRows.maxBytes) throw new NotSupportedException("Mod save exceeds 16 MiB.");
            var root = Parse(File.ReadAllText(path), 40);
            if (root["format"] == null)
            {
                // 2.3 and earlier only saved an outfit here
                if (root["owner"] == null || !(root["items"] is JArray))
                    throw new InvalidDataException("Unrecognized outfit.");
                var file = new SlotFile(slot, Empty());
                if (!file.Set(clothing, 1, root)) throw new NotSupportedException("Outfit exceeds 4 MiB.");
                file.lastWrite = file.saved = file.rows.revision;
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
                copy.recovered = true;
                copy.rows.revision++;
                return copy;
            }
        }

        internal bool Has(string id) { return rows.Find(id) != null; }

        internal JObject Get(string id, out int version)
        {
            var row = rows.Find(id);
            version = row == null ? 0 : row.version;
            return row == null ? null : row.data;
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
            return rows.CanWrite(id, version) && !SectionWrites.Busy(rows, id);
        }

        internal void KeepBackup() { recovered = true; }

        internal bool Set(string id, int version, JObject data)
        {
            if (!CanWrite(id, version)) return false;
            var previous = rows.Find(id);
            var row = data == null ? null : SaveRow.Prepare(id, version, data, previous);
            if (row == previous) return row != null;
            if (!rows.Fits(id, row)) return false;
            rows.Replace(id, row);
            frozen = null;
            return true;
        }

        internal Task<bool> Submit(string id, int version, string json)
        {
            var task = SectionWrites.Submit(rows, id, version, json);
            if (!task.IsCompleted) frozen = null;
            return task;
        }

        internal void Leave(bool reset) { SectionWrites.Leave(rows, reset); }

        internal SaveRows Capture()
        {
            if (frozen == null)
            {
                frozen = rows.Copy();
                if (rows.pending > 0) SectionWrites.Include(rows, frozen);
            }
            return frozen;
        }

        internal void Commit(SaveRows copy)
        {
            if (lastWrite >= copy.revision) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
                    copy.Write(writer);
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
            lastWrite = copy.revision;
            recovered = false;
        }

        internal void Saved(int savedRevision)
        {
            saved = savedRevision;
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
