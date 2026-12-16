using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using WishUponALlama.Localization;
using Pattern = Animal.StringAndAnimalColor;

namespace Sniccup.Wardrobe
{
    internal static class TraitRules
    {
        static readonly Dictionary<string, string> labels = new Dictionary<string, string> {
            { "body", "Body Color:" }, { "ears", "Ears Color:" }, { "eyes", "Eyes Color:" },
            { "legs", "Legs Color:" }, { "back", "Back Color:" }
        };

        internal static void Install(Harmony h)
        {
            Post(h, typeof(AnimalInformation), "updateAbout", "About");
            Post(h, typeof(BreedRegistration), "StartRegistration", "Registration");
            h.Patch(AccessTools.DeclaredMethod(typeof(BreedRegistration), "Describe"),
                prefix: new HarmonyMethod(typeof(TraitRules), "BreedDescription"));
            h.Patch(AccessTools.DeclaredMethod(typeof(ItemDetails), "BuildAnimalPreview"),
                prefix: new HarmonyMethod(typeof(TraitRules), "Preview"),
                postfix: new HarmonyMethod(typeof(TraitRules), "PreviewText"));
            h.Patch(AccessTools.DeclaredMethod(typeof(FilterController), "BuildUnlockedBreedOptions"),
                postfix: new HarmonyMethod(typeof(TraitPicker), "Options"));
            h.Patch(AccessTools.DeclaredMethod(typeof(FilterController), "UpdateBreedFilter"),
                prefix: new HarmonyMethod(typeof(TraitPicker), "Choose"));
            Post(h, typeof(AnimalBreed), "fitsColoring", "Breed");
            Post(h, typeof(AnimalBreed), "isExactBreed", "Exact");
            Post(h, typeof(Animals), "isSame", "Same");
            Post(h, typeof(AnimalBreed), "fitsBreedPattern", "Filter");
            Post(h, typeof(BreedScript), "GetPriceBreakdown", "Prices");
            h.Patch(AccessTools.DeclaredMethod(typeof(AnimalBreed), "matchRequest"),
                prefix: new HarmonyMethod(typeof(TraitRules), "Compare"));
            h.Patch(AccessTools.DeclaredMethod(typeof(RequestTier), "Chance"),
                prefix: new HarmonyMethod(typeof(TraitRules), "BeforeChance"));
        }

        static void Post(Harmony h, System.Type owner, string original, string name)
        {
            h.Patch(AccessTools.DeclaredMethod(owner, original), postfix: new HarmonyMethod(typeof(TraitRules), name));
        }

        static void About(AnimalInformation __instance)
        {
            var a = __instance.animalTraitInformation;
            if (a == null) return;
            ShowTraits(a.coloring, __instance.type, __instance.body, __instance.eyes, __instance.legs, __instance.ears, __instance.back);
        }

        static void Registration(BreedRegistration __instance)
        {
            ShowTraits(__instance.coloring, __instance.body, __instance.body, __instance.eyes, __instance.legs, __instance.ears, __instance.back);
        }

        static bool BreedDescription(Pattern c, AnimalColors colors, string playerName, ref string __result)
        {
            var traits = Genes.Get(c);
            if (traits.Length == 0) return true;
            var parts = new List<string>();
            var ids = new[] { c.body, c.eyes, c.face, c.ears, c.dots, c.back, c.legs, c.tail, c.star };
            var names = new[] { "body", "eyes", "face", "ears", "spots", "back", "legs", "tail", "star" };
            for (int i = 0; i < names.Length; i++)
            {
                string part = names[i];
                var trait = Array.Find(traits, t => t.part == part);
                string name;
                if (trait != null) name = trait.name;
                else
                {
                    if (!colors.colorDictionary.ContainsKey(ids[i])) continue;
                    string key = colors.colorDictionary[ids[i]].ColorName.Trim();
                    if (key == "Any" || key == "Color1" || key == "Color2" || key == "Invisible" || key == "None") continue;
                    name = Loc.Get("color." + key);
                }
                parts.Add(Loc.Format("ui.breed_part_" + part, name));
            }
            foreach (var t in traits) if (t.part == null) parts.Add(t.name);
            string description = "";
            foreach (string part in parts)
                description = description == "" ? part : Loc.Format("ui.breed_desc_join", description, part);
            __result = Loc.Format("ui.breed_desc_full", playerName, description);
            return false;
        }

        internal static void ShowTraits(Pattern colors, TMP_Text title, TMP_Text body, TMP_Text eyes, TMP_Text legs,
            TMP_Text ears, TMP_Text back, bool request = false)
        {
            string extra = "";
            int count = 0;
            foreach (var t in Genes.Get(colors))
            {
                TMP_Text label;
                switch (t.part)
                {
                    case "body": label = body; break;
                    case "eyes": label = eyes; break;
                    case "legs": label = legs; break;
                    case "ears": label = ears; break;
                    case "back": label = back; break;
                    default:
                        if (++count <= 2) extra += " (" + t.name + ")";
                        continue;
                }
                label.text = t.name;
                if (request) label.alpha = 1;
            }
            if (count > 0) title.text += count > 2 || extra.Length > 32 ? " (+" + count + ")" : extra;
        }

        static void Preview(ref Animal animal)
        {
            // skip covered colors when the shop groups them
            var pattern = PatternCopy(animal.coloring, 27);
            if (pattern == animal.coloring) return;
            animal = new Animal {
                coloring = pattern, animalColors = animal.animalColors, type = animal.type, age = animal.age,
                gender = animal.gender, personality = animal.personality, breed = animal.breed, home = animal.home,
                pregnant = animal.pregnant, id = animal.id
            };
        }

        static void PreviewText(Animal animal, ref string __result)
        {
            var traits = Genes.Get(animal.coloring);
            if (traits.Length > 3)
            {
                __result += "\n+ " + traits.Length + " traits";
                return;
            }
            foreach (var t in traits)
                __result += "\n" + (t.part == null ? t.name : Loc.Format("ui.part_pair", Loc.Get("ui.part_" + t.part), t.name));
        }

        static void Filter(string breedName, Pattern coloring, ref bool __result)
        {
            if (breedName == null || !breedName.StartsWith(TraitPicker.prefix, StringComparison.Ordinal)) return;
            foreach (var t in Genes.Get(coloring))
                if (breedName.Length == TraitPicker.prefix.Length + t.key.Length &&
                    breedName.EndsWith(t.key,StringComparison.Ordinal)) { __result = true; return; }
        }

        // negative IDs for matching only
        static Pattern PatternCopy(Pattern original, int? replacement = null)
        {
            Pattern copy = null;
            foreach (var t in Genes.Get(original))
            {
                if (t.part == null) continue;
                if (copy == null) copy = original.Clone();
                int id = replacement ?? t.matchId;
                switch (t.part)
                {
                    case "body": copy.body = id; break;
                    case "eyes": copy.eyes = id; break;
                    case "legs": copy.legs = id; break;
                    case "ears": copy.ears = id; break;
                    case "back": copy.back = id; break;
                }
            }
            return copy ?? original;
        }

        static void Compare(ref Pattern coloring, ref Pattern request)
        {
            coloring = PatternCopy(coloring);
            request = PatternCopy(request);
        }

        static void BeforeChance(ref AdoptionRequest request)
        {
            if (request == null) return;
            const int anyColor = 31; // the trait already counts
            var pattern = PatternCopy(request.coloring, anyColor);
            if (pattern == request.coloring) return;
            request = new AdoptionRequest {
                id = request.id, charId = request.charId, type = request.type, breed = request.breed,
                personality = request.personality, coloring = pattern
            };
        }

        static bool SameTraits(Trait[] a, Trait[] b)
        {
            if (a.Length != b.Length) return false;
            foreach (var t in a)
                if (Array.IndexOf(b, t) < 0) return false;
            return true;
        }

        // registration needs an exact match
        static void Same(Pattern coloring1, Pattern coloring2, ref bool __result)
        {
            if (__result) __result = SameTraits(Genes.Get(coloring1), Genes.Get(coloring2));
        }

        static void Breed(AnimalBreed __instance, int j, Pattern coloring, global::Type type, ref bool __result)
        {
            var b = __instance.breedArray[j];
            if (b.notIncludeType.Contains(type)) return;
            if (Genes.Get(b.coloring).Length == 0 && Genes.Get(coloring).Length == 0) return;
            __result = __instance.matchRequest(coloring, b.coloring);
        }

        static void Exact(AnimalBreed __instance, Pattern coloring, ref int __result)
        {
            var traits = Genes.Get(coloring);
            if (traits.Length == 0 && (__result < 0 || Genes.Get(__instance.breedArray[__result].coloring).Length == 0)) return;
            var a = PatternCopy(coloring);
            __result = -1;
            for (int i = 0; i < __instance.breedArray.Length; i++)
            {
                var b = PatternCopy(__instance.breedArray[i].coloring);
                if (a.body != b.body || a.eyes != b.eyes || a.ears != b.ears || a.back != b.back ||
                    a.face != b.face || a.tail != b.tail || a.legs != b.legs || a.star != b.star || a.dots != b.dots) continue;
                if (!SameTraits(traits, Genes.Get(b))) continue;
                __result = i;
                break;
            }
        }

        static void Prices(Pattern coloring, global::Type type, List<KeyValuePair<string, double>> __result)
        {
            foreach (var t in Genes.Get(coloring))
            {
                if (t.kind != type) continue;
                if (t.part != null) __result.RemoveAll(p => p.Key == t.part);
                __result.Add(new KeyValuePair<string, double>(t.part ?? t.key, t.Price));
            }
        }

        internal static string Describe(Trait t)
        {
            var rank = t.rarity == "Mystical" ? t.rarity : Loc.Get("rarity." + t.rank);
            if (t.part == null) return "+ " + t.name + " (" + rank + ", $" + t.Price + ")";
            return Loc.Format("ui.cost_part", Loc.Get(labels[t.part]), t.name, rank, t.Price);
        }
    }
}
