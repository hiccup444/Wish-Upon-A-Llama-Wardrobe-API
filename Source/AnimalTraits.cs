using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using UnityEngine;
using Pattern = Animal.StringAndAnimalColor;
using Species = global::Type;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        public static string[] AnimalTraits(Animal animal)
        {
            if (!Main || animal == null) return new string[0];
            return Array.ConvertAll(Genes.Get(animal.coloring), t => t.key);
        }

        public static string RequestedTrait(AdoptionRequest request)
        {
            if (!Main || request == null) return null;
            var traits = Genes.Get(request.coloring);
            return traits.Length == 0 ? null : traits[0].key;
        }
    }

    public sealed class AnimalPack
    {
        public string id = "", name = "";
        public Trait[] traits = null;
    }

    public sealed class Trait
    {
        public string id = "", species = "", name = "", slot = "", rarity = "Common";
        public string texture = null, color = null, part = null, benchmark = null;
        public int width = 32, height = 32, columns = 1, rows = 1;
        public Dictionary<string, int> frames = null;
        public int x, y;
        public Dictionary<string, Offset> offsets;
        public int value = 0;
        public float shop = 0, wild = 0, mutation = 0, oneParent = 50, bothParents = 100, request = 0;

        internal string key, packName;
        internal Species kind;
        internal int matchId;
        internal Rarity rank;
        internal Color tint;
        internal SheetFile sheet;
        internal int Price { get { return benchmark == null ? value : LegendaryStar.Price; } }

        internal Trait Copy()
        {
            var copy = (Trait)MemberwiseClone();
            copy.sheet = null;
            if (frames != null) copy.frames = new Dictionary<string, int>(frames, StringComparer.Ordinal);
            if (offsets != null)
            {
                copy.offsets = new Dictionary<string, Offset>();
                foreach (var pair in offsets)
                {
                    var p = pair.Value;
                    copy.offsets.Add(pair.Key, p == null ? null : new Offset { x = p.x, y = p.y });
                }
            }
            return copy;
        }

        internal Offset Shift(string body)
        {
            Offset shift;
            return offsets != null && offsets.TryGetValue(body, out shift) ? shift : null;
        }

        internal int Cell(string body)
        {
            int cell;
            return frames.TryGetValue(body, out cell) || frames.TryGetValue("*", out cell) ? cell : -1;
        }

        internal void Setup(AnimalPack pack, string folder, bool preview = false)
        {
            Registration.CheckPackId(id);
            key = pack.id + "/" + id;
            packName = pack.name;
            if (!Enum.TryParse(species, out kind) || kind == Species.Any || kind.ToString() != species ||
                !Enum.TryParse(rarity == "Mystical" ? "Legendary" : rarity, out rank) || !Enum.IsDefined(typeof(Rarity), rank) ||
                (rank.ToString() != rarity && rarity != "Mystical") ||
                !Enum.IsDefined(typeof(Species), kind)) throw new InvalidDataException("Check species and rarity.");
            if (benchmark != null && (benchmark != "legendaryStar" || part != null))
                throw new InvalidDataException("Use legendaryStar on an extra marking.");
            if (!Genes.Label(name) || value < 0 || value > 1000) throw new InvalidDataException("Check name and value.");
            foreach (float n in new[] { shop, wild, mutation, oneParent, bothParents, request })
                if (!(n >= 0 && n <= 100)) throw new InvalidDataException("Use percentages from 0 to 100.");

            if (part != null)
            {
                if (texture != null || (part != "body" && part != "ears" && part != "legs" && part != "back" && part != "eyes") ||
                    color == null || color.Length != 7 || color[0] != '#' || !ColorUtility.TryParseHtmlString(color, out tint))
                    throw new InvalidDataException("Use a coat part and #RRGGBB.");
                if (part == "ears" && (kind == Species.Fish || kind == Species.Frog || kind == Species.Duck || kind == Species.Goose))
                    throw new InvalidDataException(species + " doesn't use the ears layer.");
                slot = "color." + part;
                return;
            }
            Registration.CheckPackId(slot);
            if (slot.StartsWith("color.", StringComparison.Ordinal) || color != null ||
                string.IsNullOrEmpty(texture) || texture != Path.GetFileName(texture) || texture.IndexOf(':') >= 0 ||
                !texture.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Use a slot and local PNG.");
            if (columns < 1 || rows < 1 || columns > 64 || rows > 64 || width < 1 || height < 1 ||
                width > 256 || height > 256 || width * columns > 2048 || height * rows > 2048 ||
                frames == null || frames.Count == 0) throw new InvalidDataException("Check the sprite grid and frames.");
            foreach (int index in frames.Values)
                if (index < 0 || index >= columns * rows) throw new InvalidDataException("Frame outside the sheet.");
            if (x < -256 || x > 256 || y < -256 || y > 256) throw new InvalidDataException("Keep offsets within 256 pixels.");
            if (offsets != null)
                foreach (var p in offsets.Values)
                    if (p == null || p.x < -256 || p.x > 256 || p.y < -256 || p.y > 256)
                        throw new InvalidDataException("Check the frame offsets.");
            sheet = SheetFile.Open(Path.Combine(folder, texture), new Cosmetic { width = width, height = height }, columns, rows, preview);
        }
    }

    internal static class Genes
    {
        static readonly Dictionary<Species, List<Trait>> species = new Dictionary<Species, List<Trait>>();
        internal static readonly Dictionary<string, Trait> catalog = new Dictionary<string, Trait>();
        static readonly ConditionalWeakTable<Pattern, Trait[]> live = new ConditionalWeakTable<Pattern, Trait[]>();
        static readonly Trait[] none = new Trait[0];
        internal static bool Supports(Species type) { return species.ContainsKey(type); }

        internal static bool Label(string s)
        {
            return !string.IsNullOrWhiteSpace(s) && s.Length <= 36 && s.IndexOfAny(new[] { '<', '>', '\n', '\r' }) < 0;
        }

        internal static AnimalPack Parse(string json)
        {
            var pack = JsonConvert.DeserializeObject<AnimalPack>(json,
                new JsonSerializerSettings { MaxDepth = 12, MissingMemberHandling = MissingMemberHandling.Error,
                    TypeNameHandling = TypeNameHandling.None, MetadataPropertyHandling = MetadataPropertyHandling.Ignore });
            if (pack == null || !Label(pack.name) || pack.traits == null) throw new InvalidDataException("Missing name or traits.");
            Registration.CheckPackId(pack.id);
            return pack;
        }

        internal static void Read(string folder)
        {
            var file = new FileInfo(Path.Combine(folder, "animals.json"));
            if (!file.Exists) return;
            if (file.Length > Wardrobe.maxManifest || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Check animals.json size and location.");
            var pack = Parse(File.ReadAllText(file.FullName));
            TraitOdds.Clear();
            foreach (var t in pack.traits)
            {
                try
                {
                    t.Setup(pack, folder);
                    if (catalog.ContainsKey(t.key)) throw new InvalidDataException("Duplicate " + t.key);
                    Add(t);
                }
                catch (Exception e) { Plugin.Warn(pack.name + ": " + e.Message); }
            }
        }

        internal static void Add(Trait t)
        {
            List<Trait> list;
            if (!species.TryGetValue(t.kind, out list)) species[t.kind] = list = new List<Trait>();
            list.Add(t);
            t.matchId = -2 - catalog.Count;
            catalog.Add(t.key, t);
        }

        internal static TraitOdds Odds(Trait t)
        {
            return TraitOdds.For(t.kind, species[t.kind]);
        }

        internal static Trait[] Get(Pattern colors)
        {
            Trait[] result;
            return colors != null && live.TryGetValue(colors, out result) ? result : none;
        }

        internal static string InSlot(Trait[] traits, string slot)
        {
            foreach (var t in traits) if (t.slot == slot) return t.key;
            return null;
        }

        internal static void Set(Pattern colors, Trait[] traits)
        {
            if (colors == null) return;
            live.Remove(colors);
            if (traits.Length > 0) live.Add(colors, traits);
        }

        internal static void Clear(Pattern colors)
        {
            if (colors != null) live.Remove(colors);
        }

        internal static double Availability(Trait t)
        {
            List<Trait> list;
            return species.TryGetValue(t.kind, out list) ? TraitOdds.For(t.kind, list).Availability(t) : 0;
        }

        internal static void Generate(Pattern colors, Species kind, bool wild, Animal mother, Animal father)
        {
            List<Trait> list;
            if (!species.TryGetValue(kind, out list)) return;
            var old = Get(colors);
            var next = TraitOdds.For(kind, list).Generate(old, wild, mother, father);
            if (next != old) Set(colors, next);
        }

        internal static void Request(AdoptionRequest r)
        {
            List<Trait> options;
            if (r == null || r.coloring == null || !species.TryGetValue(r.type, out options)) return;
            var t = TraitOdds.For(r.type, options).Request(r.breed != "Any");
            if (t == null) return;
            r.coloring = r.coloring.Clone();
            Set(r.coloring, new[] { t });
        }
    }
}
