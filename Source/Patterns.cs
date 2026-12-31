using System;
using System.Collections.Generic;
using System.IO;
using Species = global::Type;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        public static bool ReplacePattern(string packId, string packName, string part, Trait artwork, string folder, out string error)
        {
            if (artwork == null || string.IsNullOrWhiteSpace(part))
            {
                error = "Choose a pattern and its artwork.";
                return false;
            }
            var copy = artwork.Copy();
            copy.replace = part;
            return RegisterTrait(packId, packName, copy, folder, out error);
        }

        public static string[] GetPatternParts(string species)
        {
            Species kind;
            if (!Enum.TryParse(species, out kind) || !Enum.IsDefined(typeof(Species), kind) ||
                kind == Species.Any || kind.ToString() != species) return new string[0];
            return Array.FindAll(Patterns.parts, part => Patterns.Uses(kind, part));
        }

        public static string[] GetPatternBreeds(string species, string part)
        {
            part = Patterns.Part(part);
            if (!Main || Array.IndexOf(GetPatternParts(species), part) < 0) return new string[0];
            Species kind;
            Enum.TryParse(species, out kind);
            var names = new SortedSet<string>(StringComparer.Ordinal) { "Generic" };
            var example = new Animal();
            foreach (var b in Patterns.Breeds())
            {
                if (b == null || b.userCreated || b.coloring == null || string.IsNullOrEmpty(b.breedName) ||
                    b.notIncludeType != null && b.notIncludeType.Contains(kind)) continue;
                example.coloring = b.coloring;
                if (Patterns.Visible(example.getPart(part))) names.Add(b.breedName);
            }
            var choices = new string[names.Count];
            names.CopyTo(choices);
            return choices;
        }

        public static string GetPatternReplacement(string species, string part, string breed = null)
        {
            Species kind;
            if (!Main || !Enum.TryParse(species, out kind) || kind.ToString() != species) return null;
            var list = Patterns.For(kind);
            if (list == null) return null;
            part = Patterns.Part(part);
            foreach (var sheet in list)
                if (sheet.trait.replace == part && sheet.Matches(breed)) return sheet.trait.key;
            return null;
        }
    }

    internal static class Patterns
    {
        internal static readonly string[] parts = { "dots", "star", "back", "face", "tail", "legs", "ears", "eyes", "body" };
        static readonly Dictionary<Species, List<PatternSheet>> bySpecies = new Dictionary<Species, List<PatternSheet>>();

        static readonly Dictionary<string, PatternSheet> byKey = new Dictionary<string, PatternSheet>();
        internal static readonly HashSet<Species> byBreed = new HashSet<Species>();
        static AnimalBreed book;

        internal static bool Any { get { return bySpecies.Count > 0; } }

        internal static Trait Find(string key)
        {
            PatternSheet sheet;
            return byKey.TryGetValue(key, out sheet) && sheet.Active ? sheet.trait : null;
        }

        internal static void CheckId(Trait t)
        {
            PatternSheet other;
            if (Genes.catalog.ContainsKey(t.key) || AnimalCloset.items.ContainsKey(t.key) || byKey.TryGetValue(t.key, out other) && !Overlap(t, other.trait))
                throw new InvalidDataException("Duplicate " + t.key);
        }

        internal static AnimalBreed.Breed[] Breeds()
        {
            // GenericAnimalBreeds contains request rules like "All 2".
            if (!book)
                book = Array.Find(UnityEngine.Resources.FindObjectsOfTypeAll<AnimalBreed>(), b => b && b.name == "AnimalBreeds");
            return book && book.breedArray != null ? book.breedArray : new AnimalBreed.Breed[0];
        }

        internal static string BabyBreed(Animal animal)
        {
            if (Breeds().Length == 0) return null;
            int index = book.isBreed(animal.coloring, animal.type);
            return index < 0 ? "Generic" : book.breedArray[index].breedName;
        }

        internal static string ExampleBreed(Animal animal)
        {
            foreach (var b in Breeds())
                if (b != null && b.exampleColoring == animal.coloring) return b.breedName;
            return null;
        }

        internal static string Part(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var part = name.Trim().ToLowerInvariant();
            return part == "spots" ? "dots" : part;
        }

        internal static bool Visible(int color)
        {
            // Invisible is 27. Parts the animal doesn't have use 34.
            return color != 27 && color != 34;
        }

        internal static bool Uses(Species kind, string part)
        {
            if (part == "ears") return kind != Species.Fish && kind != Species.Frog && kind != Species.Goose && kind != Species.Duck;
            if (part == "tail") return kind != Species.Pig && kind != Species.Capybara && kind != Species.Frog &&
                kind != Species.Hedgehog && kind != Species.GuineaPig;
            return Array.IndexOf(parts, part) >= 0;
        }

        internal static void Check(Trait t)
        {
            t.replace = Part(t.replace);
            if (!Uses(t.kind, t.replace))
                throw new InvalidDataException("Choose a pattern used by " + t.species + ".");
            if (t.part != null || t.color != null || t.colors != null || t.wholeCoat || t.varyColors)
                throw new InvalidDataException("Patterns use the animal's own colors.");
            if (t.breed != null)
            {
                t.breed = t.breed.Trim();
                if (!Genes.Label(t.breed) || string.Equals(t.breed, "Any", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Use a breed name or leave it out.");
            }
            if (t.benchmark != null || t.value != 0 || t.shop != 0 || t.wild != 0 || t.request != 0 ||
                t.mutation != 0 || t.oneParent != 50 || t.bothParents != 100 || t.rarity != "Common")
                throw new InvalidDataException("Pattern replacements don't use trait stats.");
            t.slot = "";
        }

        internal static List<PatternSheet> For(Species kind)
        {
            List<PatternSheet> list;
            return bySpecies.TryGetValue(kind, out list) ? list : null;
        }

        internal static bool Overlap(Trait a, Trait b)
        {
            return a.species == b.species && a.replace == b.replace &&
                (a.breed == null || b.breed == null || string.Equals(a.breed, b.breed, StringComparison.OrdinalIgnoreCase));
        }

        internal static string Target(Trait t)
        {
            return t.species + " " + (t.replace == "dots" ? "spots" : t.replace) + (t.breed == null ? "" : " (" + t.breed + ")");
        }

        static string Source(Trait t)
        {
            return t.packName + " [" + t.key + "] in " + t.sheet.FolderName;
        }

        // Keep disabled entries. A third pack can't win by loading last.
        internal static void Add(Trait t)
        {
            var list = For(t.kind);
            if (list == null) bySpecies[t.kind] = list = new List<PatternSheet>();
            var next = new PatternSheet(t);
            foreach (var old in list)
            {
                var other = old.trait;
                if (!Overlap(t, other) || !old.CanClaim()) continue;
                if (!next.CanClaim()) return;
                old.Disable();
                next.Disable();
                Plugin.Warn("Incompatible pattern replacements for " + Target(t.breed == null ? other : t) +
                    ": " + Source(other) + " and " + Source(t) + ". Both disabled. Using the original pattern.");
            }
            if (t.breed != null) byBreed.Add(t.kind);
            list.Add(next);
            byKey[t.key] = next;
        }

        internal static void Trim()
        {
            CoatColors.Prune();
            PatternSheet.Trim();
        }

        internal static void Collect(string prefix, List<Trait> result)
        {
            foreach (var list in bySpecies.Values)
                foreach (var sheet in list)
                    if (sheet.Active && sheet.trait.key.StartsWith(prefix, StringComparison.Ordinal))
                        result.Add(sheet.trait.Copy());
        }
    }
}
