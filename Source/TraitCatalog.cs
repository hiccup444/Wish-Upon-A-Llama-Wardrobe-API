using System;
using System.Collections.Generic;
using System.IO;

namespace Sniccup.Wardrobe
{
    public sealed class TraitChances
    {
        public readonly double Shop, Wild, Mutation, Request, NamedRequest;
        public readonly int Value;

        internal TraitChances(Trait t, TraitOdds odds)
        {
            Shop = odds.shop.Percent(t);
            Wild = odds.wild.Percent(t);
            Mutation = odds.mutation.Percent(t);
            Request = odds.anyBreed.Percent(t);
            NamedRequest = odds.namedBreed.Percent(t);
            Value = t.Price;
        }
    }

    public static partial class Wardrobe
    {
        internal static Trait FindTrait(string key)
        {
            Trait t;
            return Main && key != null && Genes.catalog.TryGetValue(key, out t) ? t : null;
        }

        public static bool RegisterTrait(string packId, string packName, Trait trait, string folder, out string error)
        {
            var pack = new AnimalPack { id = packId, name = packName, traits = new[] { trait } };
            return RegisterAnimalPack(pack, folder, out error);
        }

        public static bool RegisterAnimalPack(AnimalPack pack, string folder, out string error)
        {
            error = null;
            if (!Main || Events.busy)
            {
                error = "Register on the game thread outside a wardrobe callback.";
                return false;
            }
            try
            {
                if (pack == null || !Genes.Label(pack.name) || pack.traits == null || pack.traits.Length == 0)
                    throw new InvalidDataException("Give the pack a name and at least one trait.");
                Registration.CheckPackId(pack.id);
                var ids = new HashSet<string>();
                var pending = new List<Trait>(pack.traits.Length);
                foreach (var item in pack.traits)
                {
                    if (item == null) throw new InvalidDataException("Missing trait.");
                    if (item.part == null && string.IsNullOrWhiteSpace(folder))
                        throw new InvalidDataException("Missing artwork folder for " + item.id + ".");
                    var t = item.Copy();
                    t.Setup(pack, folder);
                    if (!ids.Add(t.key)) throw new InvalidDataException("Duplicate " + t.key);
                    Patterns.CheckId(t);
                    pending.Add(t);
                }

                BreedingPairs.CheckPack(pending);
                // don't register half a pack
                bool hasTraits = pending.Exists(t => t.Inherited);
                if (hasTraits)
                {
                    AnimalHooks.Enable();
                    TraitOdds.Clear();
                }
                else AnimalHooks.EnableArt();
                foreach (var t in pending) Genes.Register(t);
                var species = new HashSet<global::Type>();
                foreach (var t in pending)
                    if (t.replace != null && Patterns.Find(t.key) == t) species.Add(t.kind);
                AnimalHooks.RefreshAnimals(species);
                if (hasTraits || species.Count != 0 || pending.Exists(t => t.clothing != null)) return true;
                error = "No active patterns in this pack. Check the log for conflicts or invalid artwork.";
                return false;
            }
            catch (Exception ex) { error = ex.Message; return false; }
            finally { SheetFile.FinishScan(); }
        }

        public static bool IsTraitRegistered(string key) { return FindTrait(key) != null; }

        public static Trait GetTrait(string key)
        {
            var t = FindTrait(key);
            return t == null ? null : t.Copy();
        }

        public static string[] GetAllTraits(string species = null, string slot = null)
        {
            if (!Main) return new string[0];
            var keys = new List<string>();
            foreach (var t in Genes.catalog.Values)
                if ((species == null || species == t.species) && (slot == null || slot == t.slot)) keys.Add(t.key);
            keys.Sort(StringComparer.Ordinal);
            return keys.ToArray();
        }

        public static AnimalPack GetAnimalPack(string id)
        {
            if (!Main || string.IsNullOrEmpty(id)) return null;
            var list = new List<Trait>();
            string prefix = id + "/";
            foreach (var t in Genes.catalog.Values)
                if (t.key.StartsWith(prefix, StringComparison.Ordinal)) list.Add(t.Copy());
            foreach (var t in AnimalCloset.items.Values)
                if (t.key.StartsWith(prefix, StringComparison.Ordinal)) list.Add(t.Copy());
            Patterns.Collect(prefix, list);
            if (list.Count == 0) return null;
            list.Sort((a, b) => StringComparer.Ordinal.Compare(a.id, b.id));
            return new AnimalPack { id = id, name = list[0].packName, traits = list.ToArray() };
        }

        public static TraitChances GetTraitChances(string key)
        {
            var t = FindTrait(key);
            if (t == null) return null;
            var odds = Genes.Odds(t);
            if (!odds.Ready && Events.Ready && LegendaryStar.Ready(true)) odds = Genes.Odds(t);
            return odds.Ready ? new TraitChances(t, odds) : null;
        }

        public static bool HasTrait(Animal animal, string key)
        {
            var t = FindTrait(key);
            return t != null && animal != null && animal.type == t.kind && Array.IndexOf(Genes.Get(animal.coloring), t) >= 0;
        }

        public static string GetTraitInSlot(Animal animal, string slot)
        {
            if (!Main || animal == null) return null;
            return Genes.InSlot(Genes.Get(animal.coloring), slot);
        }

        public static bool MatchesRequestedTrait(Animal animal, AdoptionRequest request)
        {
            var key = RequestedTrait(request);
            return key != null && HasTrait(animal, key);
        }
    }
}
