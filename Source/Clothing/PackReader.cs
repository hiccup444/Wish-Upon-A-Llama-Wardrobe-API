using System;
using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sniccup.Wardrobe
{
    internal static class PackReader
    {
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
            Registration.CheckPackId(packId != null && packId.Type == JTokenType.String ? (string)packId : null);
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
            if (id != null && id.Type == JTokenType.String && Registration.valid.IsMatch((string)id)) return (string)id;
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
            if (row["layers"] != null)
            {
                var layers = row["layers"] as JObject;
                if (layers == null) throw new InvalidDataException("Use an object for layers.");
                CheckFields(layers, typeof(ClothingLayers));
                if (layers["directions"] is JObject)
                    foreach (var order in ((JObject)layers["directions"]).Properties())
                        if (order.Value.Type != JTokenType.Integer) throw new InvalidDataException("Use whole numbers for layer order.");
            }
            if (row["cycle"] != null)
            {
                var cycle = row["cycle"] as JObject;
                if (cycle == null) throw new InvalidDataException("Use an object for cycle.");
                CheckFields(cycle, typeof(AnimationCycle));
                foreach (var key in new[] { "frames", "milliseconds" })
                    if (cycle[key] is JArray)
                        foreach (var n in cycle[key]) if (n.Type != JTokenType.Integer)
                            throw new InvalidDataException("Use whole numbers in cycle." + key);
            }
            if (row["npcs"] != null)
            {
                var npcs = row["npcs"] as JArray;
                if (npcs == null) throw new InvalidDataException("Use a list for npcs.");
                foreach (var entry in npcs)
                {
                    var npc = entry as JObject;
                    if (npc == null) throw new InvalidDataException("Use an object for " + entry.Path);
                    CheckFields(npc, typeof(NpcOutfit));
                    if (npc["views"] != null)
                    {
                        var views = npc["views"] as JObject;
                        if (views == null) throw new InvalidDataException("Use an object for NPC views.");
                        foreach (var pair in views.Properties())
                        {
                            var view = pair.Value as JObject;
                            if (view == null || Array.IndexOf(Piece.facing, pair.Name) < 0)
                                throw new InvalidDataException("Check NPC view " + pair.Path);
                            CheckFields(view, typeof(NpcFit));
                        }
                    }
                    if (npc["texture"] != null && npc["texture"].Type != JTokenType.String)
                        throw new InvalidDataException("Use a PNG name for " + entry.Path);
                    if (npc["seasons"] != null && !(npc["seasons"] is JArray))
                        throw new InvalidDataException("Use a list of seasons for " + entry.Path);
                }
            }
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

        internal static Pack Read(FileInfo file)
        {
            if (file.Length > Wardrobe.maxManifest || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Use a local manifest.json up to 256 KiB.");
            string text = File.ReadAllText(file.FullName);
            var cache = LocalCache.Manifest(file, text);
            var saved = PackCache.Read(cache);
            if (saved != null) return saved;

            var document = Parse(text);
            var items = new List<Cosmetic>();
            bool clean = true;
            foreach (var row in document["cosmetics"])
            {
                try { items.Add(ReadItem(row)); }
                catch (Exception ex)
                {
                    clean = false;
                    Plugin.Warn(file.Directory.Name + "/" + Entry(row) + ": " + ex.Message);
                }
            }
            var pack = new Pack { id = (string)document["id"], name = (string)document["name"], author = (string)document["author"],
                version = (string)document["version"], cosmetics = items.ToArray() };
            if (clean) PackCache.Save(cache, pack);
            return pack;
        }
    }
}
