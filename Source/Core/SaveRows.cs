using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sniccup.Saves
{
    internal sealed class SaveRow
    {
        internal readonly string json;
        internal readonly int bytes, version;
        internal readonly JObject data;

        internal SaveRow(JProperty property)
        {
            json = property.ToString(Formatting.None);
            bytes = Encoding.UTF8.GetByteCount(json);
            var row = property.Value as JObject;
            if (row == null || row["version"] == null || row["version"].Type != JTokenType.Integer ||
                !int.TryParse(row["version"].ToString(), out version) || version < 1) return;
            data = row["data"] as JObject;
            // don't keep the rest of the original file alive through Parent
            if (data != null) row.Remove("data");
        }

        internal static SaveRow Prepare(string id, int version, JObject data, SaveRow old)
        {
            var row = new JObject(new JProperty("version", version), new JProperty("data", data));
            var next = new SaveRow(new JProperty(id, row));
            return old != null && next.json == old.json ? old : next;
        }
    }

    internal sealed class SaveRows
    {
        internal const int maxBytes = 16 * 1024 * 1024;
        const int outfitSpace = 4 * 1024 * 1024;
        readonly string header;
        readonly Dictionary<string, SaveRow> rows;
        internal int revision, pending;
        int used, clothingBytes;

        internal SaveRows(JObject document)
        {
            var sections = (JObject)document["sections"];
            document.Remove("sections");
            var prefix = document.ToString(Formatting.None);
            header = prefix.Substring(0, prefix.Length - 1) + ",\"sections\":{";
            used = Encoding.UTF8.GetByteCount(header) + 2;
            rows = new Dictionary<string, SaveRow>(sections.Count);
            foreach (var property in sections.Properties()) Replace(property.Name, new SaveRow(property));
            revision = 0;
        }

        // edits replace the row, so the save only needs a copy of the index
        SaveRows(SaveRows source)
        {
            rows = new Dictionary<string, SaveRow>(source.rows);
            header = source.header;
            used = source.used;
            clothingBytes = source.clothingBytes;
            revision = source.revision;
            pending = source.pending;
        }

        internal SaveRows Copy() { return new SaveRows(this); }

        internal SaveRow Find(string id)
        {
            SaveRow row;
            return rows.TryGetValue(id, out row) ? row : null;
        }

        internal bool CanWrite(string id, int version)
        {
            var old = Find(id);
            return version > 0 && (old == null || old.data != null && old.version <= version);
        }

        int SizeAfter(string id, SaveRow row)
        {
            var old = Find(id);
            return used + (row == null ? 0 : row.bytes + 1) - (old == null ? 0 : old.bytes + 1);
        }

        internal bool Fits(string id, SaveRow row)
        {
            if (row == null) return true;
            if (id == SlotFile.clothing) return row.bytes <= outfitSpace && used + row.bytes <= maxBytes;
            int next = SizeAfter(id, row);
            return next <= maxBytes - outfitSpace || next < used;
        }

        internal void Replace(string id, SaveRow row)
        {
            if (id == SlotFile.clothing) clothingBytes = row == null ? 0 : row.bytes;
            else used = SizeAfter(id, row);
            if (row == null) rows.Remove(id);
            else rows[id] = row;
            revision++;
        }

        internal void Write(TextWriter writer)
        {
            if (used + clothingBytes > maxBytes) throw new InvalidDataException("Mod save exceeds 16 MiB.");
            writer.Write(header);
            bool first = true;
            foreach (var row in rows.Values)
            {
                if (!first) writer.Write(',');
                writer.Write(row.json);
                first = false;
            }
            writer.Write("}}");
        }
    }
}
