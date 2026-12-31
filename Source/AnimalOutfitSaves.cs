using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sniccup.Wardrobe
{
    internal static class AnimalOutfitSaves
    {
        internal const string field = "wardrobeClothing";

        sealed class Entry
        {
            public string key, pack, dye;
            public int? animal;
        }

        internal static void Reset(Animals __instance)
        {
            AnimalCloset.Restore(__instance, null);
        }

        internal static string Write(Animals herd, string json)
        {
            if (AnimalCloset.items.Count == 0) return json;
            var rows = new List<Entry>();
            var owned = AnimalCloset.Purchased(herd);
            if (owned != null)
                foreach (string key in owned)
                {
                    var item = AnimalCloset.Find(key);
                    if (item != null) rows.Add(new Entry { key = key, pack = item.packName });
                }
            foreach (var pair in herd.animalDict)
            {
                if (pair.Value == null) continue;
                foreach (var piece in AnimalCloset.Wearing(pair.Value))
                    rows.Add(new Entry { animal = pair.Key, key = piece.Key, pack = piece.item.packName, dye = piece.Dye });
            }
            if (rows.Count == 0) return json;
            return json.Substring(0, json.Length-1) + ",\"" + field + "\":" +
                JsonConvert.SerializeObject(rows, Formatting.None, TraitSaves.settings) + "}";
        }

        static IEnumerable<Entry> Entries(string json)
        {
            var rows = TraitSaves.Rows(json, field);
            if (rows == null) yield break;
            var serializer = JsonSerializer.Create(TraitSaves.settings);
            foreach (var row in rows)
            {
                if (row.Type != JTokenType.Object || row["animal"] == null) continue;
                Entry entry;
                try { entry = row.ToObject<Entry>(serializer); }
                catch (JsonException e) { Plugin.Warn("Skipped animal clothing: " + e.Message); continue; }
                if (entry != null && entry.key != null) yield return entry;
            }
        }

        internal static void Missing(string json, List<string> missing)
        {
            foreach (var row in Entries(json))
                if (AnimalCloset.Find(row.key) == null && Genes.Label(row.pack) && !missing.Contains(row.pack))
                    missing.Add(row.pack);
        }

        internal static void SharePurchases(Animals farm, Animals herd)
        {
            if (!farm || farm == herd) return;
            var owned = AnimalCloset.Purchased(herd);
            if (owned == null) return;
            // Boarded animals load separately and can come back in any order.
            var purchases = AnimalCloset.Purchased(farm);
            if (purchases == null) AnimalCloset.Restore(farm, owned);
            else purchases.UnionWith(owned);
            Reset(herd);
        }

        internal static void Read(Animals herd, string json)
        {
            Reset(herd);
            var owned = new HashSet<string>();
            foreach (var row in Entries(json))
            {
                var item = AnimalCloset.Find(row.key);
                if (item == null) continue;
                if (!row.animal.HasValue)
                {
                    owned.Add(row.key);
                    continue;
                }
                Animal animal;
                if (!herd.animalDict.TryGetValue(row.animal.Value, out animal) || animal == null ||
                    animal.type != item.kind || animal.sold || animal.characterOwned || animal.wild) continue;
                // A creator can move a free item into a shop.
                if (item.clothing.shop != null) owned.Add(row.key);
                WornItem piece;
                if (!AnimalCloset.TryWear(item, row.dye, out piece)) AnimalCloset.TryWear(item, null, out piece);
                AnimalCloset.Set(animal, AnimalCloset.Change(AnimalCloset.Wearing(animal), piece.Slot, piece));
            }
            AnimalCloset.Restore(herd, owned);
        }
    }
}
