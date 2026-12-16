using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Pattern = Animal.StringAndAnimalColor;

namespace Sniccup.Wardrobe
{
    internal static class TraitSaves
    {
        [Serializable]
        internal sealed class Entry
        {
            public int id;
            public string breed, pack, key, part;
            public int rarity;
            public string tint;
            public global::Type species;

            internal Trait Find()
            {
                Trait t;
                return key != null && Genes.catalog.TryGetValue(key, out t) && t.kind == species && t.part == part ? t : null;
            }
        }

        [Serializable]
        sealed class Extras
        {
            public List<Entry> wardrobeTraits = new List<Entry>();

            public void Add(int id, Pattern colors, string breed = null)
            {
                foreach (var t in Genes.Get(colors))
                    wardrobeTraits.Add(new Entry { id = id, breed = breed, key = t.key, pack = t.packName,
                        species = t.kind, part = t.part, rarity = (int)t.rank, tint = t.color });
            }
        }

        static readonly FieldInfo palette = AccessTools.Field(typeof(CustomMonoBehaviour), "animalColors");

        internal static void Install(Harmony h)
        {
            var manager = typeof(GameSaveManager);
            var load = AccessTools.DeclaredMethod(manager, "LoadScriptables");
            var machine = load.GetCustomAttribute<AsyncStateMachineAttribute>();
            var state = machine == null ? Array.Find(manager.GetNestedTypes(BindingFlags.NonPublic),
                t => t.Name.StartsWith("<LoadScriptables>", StringComparison.Ordinal)) : machine.StateMachineType;
            if (state == null) throw new MissingMethodException("LoadScriptables");
            h.Patch(AccessTools.DeclaredMethod(state, "MoveNext"), transpiler: new HarmonyMethod(typeof(TraitSaves), "Redirect"));
            h.Patch(AccessTools.DeclaredMethod(manager, "SaveScriptables"), transpiler: new HarmonyMethod(typeof(TraitSaves), "Redirect"));
            h.Patch(AccessTools.DeclaredMethod(typeof(AccountListCreator), "selectGame"),
                prefix: new HarmonyMethod(typeof(TraitWarning), "Check"));
        }

        // keep traits with the herd for slot copies and backups
        static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            bool save = original.Name == "SaveScriptables";
            var target = save ? AccessTools.Method(typeof(JsonUtility), "ToJson", new[] { typeof(object) })
                : AccessTools.Method(typeof(JsonUtility), "FromJsonOverwrite", new[] { typeof(string), typeof(object) });
            var wrapper = AccessTools.Method(typeof(TraitSaves), save ? "Write" : "Read");
            bool found = false;
            foreach (var code in instructions)
            {
                if (code.Calls(target)) { code.operand = wrapper; found = true; }
                yield return code;
            }
            if (!found) throw new MissingMethodException(original.Name + " serialization changed.");
        }

        internal static string Write(object state)
        {
            string json = JsonUtility.ToJson(state);
            var herd = state as Animals;
            var board = state as AdoptionRequests;
            var book = state as AnimalBreed;
            if (!herd && !board && !book) return json;

            var extra = new Extras();
            if (herd)
                foreach (var pair in herd.animalDict)
                    if (pair.Value != null) extra.Add(pair.Key, pair.Value.coloring);
            if (board && board.requests != null)
                foreach (var card in board.requests)
                    if (card != null) extra.Add(card.id, card.coloring);
            if (book && book.breedArray != null)
                foreach (var b in book.breedArray)
                    if (b != null && b.userCreated) extra.Add(0, b.coloring, b.breedName);

            if (extra.wardrobeTraits.Count == 0) return json;
            var data = JsonConvert.SerializeObject(extra.wardrobeTraits, Formatting.None, settings);
            return json.Substring(0, json.Length - 1) + ",\"wardrobeTraits\":" + data + "}";
        }

        static readonly JsonSerializerSettings settings = new JsonSerializerSettings {
            TypeNameHandling = TypeNameHandling.None, MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            MaxDepth = 8, DateParseHandling = DateParseHandling.None,
            CheckAdditionalContent = false
        };

        static List<Entry> Entries(string json)
        {
            const string marker = "\"wardrobeTraits\"";
            if (string.IsNullOrEmpty(json)) return null;
            int index = 0, start;
            do
            {
                index = json.IndexOf(marker, index, StringComparison.Ordinal);
                if (index < 0) return null;
                index += marker.Length;
                start = index;
                while (start < json.Length && char.IsWhiteSpace(json[start])) start++;
            } while (start >= json.Length || json[start] != ':');

            // skip bad rows individually
            var entries = new List<Entry>();
            try
            {
                var rows = JsonConvert.DeserializeObject<JArray>(json.Substring(start + 1), settings);
                var serializer = JsonSerializer.Create(settings);
                if (rows == null) return null;
                foreach (var row in rows)
                {
                    Entry entry = null;
                    try
                    {
                        if (row.Type == JTokenType.Object && row["id"] != null && row["species"] != null)
                            entry = row.ToObject<Entry>(serializer);
                    }
                    catch (Exception e) { Plugin.Warn("Animal trait skipped: " + e.Message); }
                    entries.Add(entry != null && !string.IsNullOrEmpty(entry.key) ? entry : null);
                }
            }
            catch (JsonException e)
            {
                Plugin.Warn("Animal traits: " + e.Message);
                entries.Add(null);
            }
            return entries;
        }

        internal static List<string> Missing(string json)
        {
            var missing = new List<string>();
            if (json.IndexOf("wardrobeTraits", StringComparison.Ordinal) < 0) return missing;
            foreach (var state in JsonUtility.FromJson<ISavableContainer>(json).JsonStates)
            {
                var rows = Entries(state);
                if (rows == null) continue;
                foreach (var row in rows)
                {
                    if (row != null && row.Find() != null) continue;
                    var name = row != null && Genes.Label(row.pack) ? row.pack : "Unknown pack";
                    if (!missing.Contains(name)) missing.Add(name);
                }
            }
            return missing;
        }

        internal static void Read(string json, object state)
        {
            JsonUtility.FromJsonOverwrite(json, state);
            var herd = state as Animals;
            var board = state as AdoptionRequests;
            var book = state as AnimalBreed;
            if (!herd && !board && !book) return;
            // FromJsonOverwrite can reuse colors across saves
            if (herd)
                foreach (var a in herd.animalDict.Values)
                    if (a != null) Genes.Clear(a.coloring);
            if (board && board.requests != null)
                foreach (var card in board.requests)
                    if (card != null) Genes.Clear(card.coloring);
            if (book && book.breedArray != null)
                foreach (var b in book.breedArray)
                    if (b != null && b.userCreated) Genes.Clear(b.coloring);
            var entries = Entries(json);
            if (entries == null) return;
            var restored = new Dictionary<Pattern,Dictionary<string,Trait>>();
            foreach (var row in entries)
            {
                if (row == null) continue;
                Pattern colors = null;
                if (herd)
                {
                    Animal a;
                    if (herd.animalDict.TryGetValue(row.id, out a) && a != null && a.type == row.species)
                        colors = a.coloring;
                }
                if (board && board.requests != null)
                {
                    var r = Array.Find(board.requests, x => x != null && x.id == row.id && x.type == row.species);
                    if (r != null) colors = r.coloring;
                }
                if (book && book.breedArray != null)
                {
                    var breed = Array.Find(book.breedArray, x => x != null && x.userCreated && x.breedName == row.breed);
                    if (breed != null) colors = breed.coloring;
                }
                if (colors == null) continue;
                var t = row.Find();
                if (t == null)
                {
                    if (!string.IsNullOrEmpty(row.part)) ReplaceColor(colors, row);
                    continue;
                }
                Dictionary<string,Trait> slots;
                if (!restored.TryGetValue(colors, out slots)) restored[colors] = slots = new Dictionary<string,Trait>();
                if (!slots.ContainsKey(t.slot)) slots.Add(t.slot,t);
            }
            foreach (var pair in restored)
            {
                var next = new Trait[pair.Value.Count];
                pair.Value.Values.CopyTo(next, 0);
                Genes.Set(pair.Key, next);
            }
            if (book && book.breedArray != null)
                foreach (var b in book.breedArray)
                    if (b != null && b.userCreated) b.exampleColoring = b.coloring.Clone();
        }

        static void ReplaceColor(Pattern colors, Entry row)
        {
            var table = palette.GetValue(null) as AnimalColors;
            if (!table) table = Array.Find(Resources.FindObjectsOfTypeAll<AnimalColors>(), a => a.BreedMatrix != null && a.BreedMatrix.Length > 0);
            if (!table || table.colorDictionary == null || table.BreedMatrix == null || string.IsNullOrEmpty(row.tint)) return;
            Color tint;
            if (!ColorUtility.TryParseHtmlString(row.tint, out tint)) return;
            int id = -1, gap = int.MaxValue;
            float best = float.MaxValue;
            foreach (var pair in table.colorDictionary)
            {
                var c = pair.Value;
                int k = pair.Key;
                if (k < 0 || k >= table.BreedMatrix.Length || k == 27 || (k >= 31 && k <= 34) || c == null || c.color.a < .5f) continue;
                if (row.part == "eyes" && (table.EyesArray == null || Array.IndexOf(table.EyesArray, k) < 0)) continue;
                int diff = Math.Abs((int)c.rarity - Mathf.Clamp(row.rarity, 0, 4));
                float distance = ((Vector4)(c.color - tint)).sqrMagnitude;
                if (diff > gap || (diff == gap && (distance > best || (distance == best && k >= id)))) continue;
                gap = diff;
                best = distance;
                id = k;
            }
            if (id < 0) return;
            switch (row.part)
            {
                case "body": colors.body = id; break;
                case "ears": colors.ears = id; break;
                case "legs": colors.legs = id; break;
                case "back": colors.back = id; break;
                case "eyes": colors.eyes = id; break;
            }
        }
    }
}
