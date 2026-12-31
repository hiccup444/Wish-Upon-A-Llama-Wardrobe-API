using System;
using System.Collections.Generic;
using System.IO;

namespace Sniccup.Wardrobe
{
    public sealed class BreedingPair
    {
        public string first, second;
        public float chance = 100;

        internal BreedingPair Copy() { return (BreedingPair)MemberwiseClone(); }
    }

    public static partial class Wardrobe
    {
        public static bool AddBreedingPair(string result, BreedingPair pair, out string error)
        {
            error = null;
            var trait = FindTrait(result);
            if (trait == null || pair == null || Events.busy)
            {
                error = "Choose a registered trait and add the pair outside a Wardrobe callback.";
                return false;
            }
            try
            {
                var next = new List<BreedingPair>(trait.combinations ?? new BreedingPair[0]);
                next.Add(pair.Copy());
                BreedingPairs.Check(next, trait.species, result.Split('/')[0]);
                BreedingPairs.CheckParents(trait, pair, Genes.catalog);
                trait.combinations = next.ToArray();
                TraitOdds.Clear();
                return true;
            }
            catch (InvalidDataException e) { error = e.Message; return false; }
        }

        public static Dictionary<string, double> GetCombinationChances(Animal first, Animal second)
        {
            var result = new Dictionary<string, double>();
            if (!Main || first == null || second == null || first == second || first.type != second.type ||
                first.coloring == null || second.coloring == null) return result;
            var odds = Genes.Odds(first.type);
            if (odds != null) odds.pairs.Chances(first, second, result);
            return result;
        }
    }

    internal sealed class BreedingPairs
    {
        internal static bool ValidColor(int id)
        {
            return id >= 0 && id <= 36 && id != 27 && (id < 31 || id > 34);
        }

        sealed class Parent
        {
            internal readonly string key, part;
            internal readonly int color;

            internal Parent(string id, string species, string pack)
            {
                if (string.IsNullOrEmpty(id)) throw new InvalidDataException("Choose a trait for each parent.");
                int cut = id.IndexOf(':');
                if (cut >= 0)
                {
                    part = id.Substring(0, cut);
                    if (!Patterns.Uses((global::Type)Enum.Parse(typeof(global::Type), species), part) ||
                        !int.TryParse(id.Substring(cut+1), out color) || id != part + ":" + color ||
                        !ValidColor(color))
                        throw new InvalidDataException("Check the parent color " + id + ".");
                    key = id;
                    return;
                }
                key = id.Contains("/") ? id : pack + "/" + id;
                string[] parts = key.Split('/');
                if (parts.Length != 2) throw new InvalidDataException("Use pack/trait for a parent.");
                foreach (string name in parts) Registration.CheckPackId(name);
            }

            internal void Check(Trait result, Dictionary<string, Trait> traits)
            {
                if (part != null) return;
                Trait t;
                if (!traits.TryGetValue(key, out t) || t.species != result.species || !t.Inherited)
                    throw new InvalidDataException("Can't find " + key + " for " + result.species + ".");
            }

            internal bool Matches(Animal animal, Trait[] traits)
            {
                if (part == null)
                {
                    foreach (var t in traits) if (t.key == key) return true;
                    return false;
                }
                if (animal.getPart(part) != color) return false;
                // A custom coat hides the vanilla color under it.
                foreach (var t in traits)
                    if (t.part == part || t.wholeCoat) return false;
                return true;
            }
        }

        sealed class Rule
        {
            internal Parent first, second;
            internal double chance;

            internal bool Matches(Animal a, Animal b, Trait[] mom, Trait[] dad)
            {
                return first.Matches(a, mom) && second.Matches(b, dad) ||
                    second.Matches(a, mom) && first.Matches(b, dad);
            }
        }

        sealed class Outcome
        {
            internal Trait trait;
            internal readonly List<Rule> rules = new List<Rule>();
        }

        readonly List<Outcome> results = new List<Outcome>();

        internal static void Check(IEnumerable<BreedingPair> pairs, string species, string pack)
        {
            var seen = new HashSet<string>();
            foreach (var pair in pairs)
            {
                if (pair == null || !(pair.chance > 0 && pair.chance <= 100))
                    throw new InvalidDataException("Enter a breeding chance above 0 and up to 100%.");
                string a = new Parent(pair.first, species, pack).key;
                string b = new Parent(pair.second, species, pack).key;
                if (!seen.Add(string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a))
                    throw new InvalidDataException("This pair is already listed. Parent order doesn't matter.");
            }
        }

        internal static void CheckParents(Trait t, BreedingPair pair, Dictionary<string,Trait> traits)
        {
            string pack = t.key.Split('/')[0];
            new Parent(pair.first, t.species, pack).Check(t, traits);
            new Parent(pair.second, t.species, pack).Check(t, traits);
        }

        internal static void CheckPack(IEnumerable<Trait> items, bool editing = false)
        {
            Dictionary<string,Trait> all = null;
            foreach (var t in items)
            {
                if (t.combinations == null) continue;
                if (all == null)
                {
                    all = new Dictionary<string,Trait>();
                    string prefix = t.key.Split('/')[0] + "/";
                    foreach (var other in Genes.catalog.Values)
                        if (!editing || !other.key.StartsWith(prefix, StringComparison.Ordinal)) all[other.key] = other;
                    foreach (var other in items) all[other.key] = other;
                }
                foreach (var pair in t.combinations) CheckParents(t, pair, all);
            }
        }

        internal void Add(Trait t)
        {
            if (t.combinations == null || t.combinations.Length == 0) return;
            var outcome = new Outcome { trait = t };
            string pack = t.key.Split('/')[0];
            foreach (var pair in t.combinations)
            {
                try { CheckParents(t, pair, Genes.catalog); }
                catch (InvalidDataException e) { Plugin.Warn(t.key + ": " + e.Message); continue; }
                outcome.rules.Add(new Rule {
                    first = new Parent(pair.first, t.species, pack),
                    second = new Parent(pair.second, t.species, pack), chance = pair.chance
                });
            }
            if (outcome.rules.Count > 0) results.Add(outcome);
        }

        internal Dictionary<string, TraitOdds.Slot> Match(Animal first, Animal second)
        {
            if (results.Count == 0 || first == null || second == null || first.type != second.type ||
                first.coloring == null || second.coloring == null) return null;
            var mom = Genes.Get(first.coloring);
            var dad = Genes.Get(second.coloring);
            Dictionary<string, TraitOdds.Slot> slots = null;
            foreach (var result in results)
            {
                double best = 0;
                foreach (var rule in result.rules)
                    if (rule.chance > best && rule.Matches(first, second, mom, dad)) best = rule.chance;
                if (best == 0) continue;
                var t = result.trait;
                if (slots == null) slots = new Dictionary<string, TraitOdds.Slot>();
                TraitOdds.Slot slot;
                if (!slots.TryGetValue(t.slot, out slot)) slots[t.slot] = slot = new TraitOdds.Slot();
                slot.Add(t, best);
            }
            return slots;
        }

        internal void Roll(Animal mother, Animal father, ref Dictionary<string, Trait> picked)
        {
            var preview = TraitForecast.current;
            var slots = preview == null ? Match(mother, father) : preview.Matches(this, mother, father);
            if (slots == null) return;
            foreach (var slot in slots.Values)
            {
                var t = slot.Roll();
                if (t == null) continue;
                if (picked == null) picked = new Dictionary<string, Trait>();
                picked[t.slot] = t;
            }
        }

        internal void Chances(Animal first, Animal second, Dictionary<string,double> chances)
        {
            var slots = Match(first, second);
            if (slots == null) return;
            foreach (var slot in slots.Values)
            {
                double last = 0;
                for (int i = 0; i < slot.items.Count; i++)
                {
                    chances[slot.items[i].key] = (slot.ends[i] - last) * Math.Min(1, 100 / slot.total);
                    last = slot.ends[i];
                }
            }
        }
    }
}
