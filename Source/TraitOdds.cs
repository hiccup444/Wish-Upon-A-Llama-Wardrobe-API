using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Species = global::Type;

namespace Sniccup.Wardrobe
{
    internal sealed class TraitOdds
    {
        static readonly Dictionary<Species, TraitOdds> tables = new Dictionary<Species, TraitOdds>();
        static readonly System.Random random = new System.Random();
        static ConfigEntry<int> encounters, requests;
        internal static int EncounterBudget { get { return encounters.Value; } }
        internal static int RequestBudget { get { return requests.Value; } }
        internal readonly Pool shop = new Pool(), wild = new Pool(), mutation = new Pool();
        internal readonly Pool anyBreed = new Pool(), namedBreed = new Pool();
        internal readonly BreedingPairs pairs = new BreedingPairs();
        readonly bool waiting;
        internal bool Ready { get { return !waiting; } }

        internal static void Configure(ConfigFile config)
        {
            var range = new AcceptableValueRange<int>(1, 100);
            encounters = config.Bind("Animals", "Trait budget", 20, new ConfigDescription(
                "Percent shared by new traits per species, separately for shop, wild and mutations. Higher individual chances set the minimum budget. Guaranteed slots roll separately.", range));
            requests = config.Bind("Animals", "Request budget", 20, new ConfigDescription(
                "Percent shared by custom traits on random adoption requests. A higher individual chance sets the minimum budget.", range));
            encounters.SettingChanged += (s, e) => Clear();
            requests.SettingChanged += (s, e) => Clear();
        }

        internal static void Clear()
        {
            tables.Clear();
            RequestTier.ClearCache();
        }

        internal static TraitOdds For(Species kind, List<Trait> list)
        {
            TraitOdds table;
            if (!tables.TryGetValue(kind, out table) || table.waiting && LegendaryStar.Ready())
                tables[kind] = table = new TraitOdds(list, false);
            return table;
        }

        internal static TraitOdds Preview(AnimalPack pack, Trait selected)
        {
            var list = new List<Trait>();
            string prefix = pack.id + "/";
            foreach (var t in Genes.catalog.Values)
                if (t.species == selected.species && !t.key.StartsWith(prefix, StringComparison.Ordinal)) list.Add(t);
            foreach (var t in pack.traits)
                if (t.Inherited && t.species == selected.species) list.Add(t);
            return new TraitOdds(list, true);
        }

        TraitOdds(List<Trait> list, bool preview)
        {
            var star = list.Exists(t => t.benchmark != null);
            waiting = star && !LegendaryStar.Ready(preview);
            double starRequest = star && !waiting ? LegendaryStar.RequestChance * 100 : 0;
            double starSpawn = starRequest / 10;
            double starMutation = star && !waiting ? LegendaryStar.MutationChance * 100 : 0;
            foreach (var t in list)
            {
                if (!preview) pairs.Add(t);
                bool preset = t.benchmark != null;
                double inShop = preset ? starSpawn : t.shop;
                double inWild = preset ? starSpawn : t.wild;
                double mutate = preset ? starMutation : t.mutation;
                shop.Add(t, t.slot, inShop);
                wild.Add(t, t.slot, inWild);
                mutation.Add(t, t.slot, mutate);

                // skip traits the player can't get
                if (inShop + inWild + mutate <= 0) continue;
                double ask = preset ? starRequest : t.request;
                anyBreed.Add(t, "", ask);
                if (t.part == null) namedBreed.Add(t, "", ask);
            }
            shop.Build(EncounterBudget);
            wild.Build(EncounterBudget);
            mutation.Build(EncounterBudget);
            anyBreed.Build(RequestBudget, separateGuaranteed: false);
            namedBreed.Build(RequestBudget, separateGuaranteed: false);
        }

        internal double Availability(Trait t)
        {
            double spawn = Math.Max(shop.Percent(t), wild.Percent(t));
            return Math.Max(spawn, mutation.Percent(t)) / 100;
        }

        internal Trait Request(bool named)
        {
            var pool = named ? namedBreed : anyBreed;
            return pool.slots.Count == 0 ? null : pool.slots[0].Roll();
        }

        internal Trait[] Generate(Trait[] original, bool inWild, Animal mother, Animal father)
        {
            var pool = mother != null ? mutation : inWild ? wild : shop;
            Dictionary<string, Trait> picked = null;
            if (original.Length > 0)
            {
                picked = new Dictionary<string, Trait>();
                foreach (var t in original) picked[t.slot] = t;
            }
            var mom = Genes.Get(mother == null ? null : mother.coloring);
            var dad = Genes.Get(father == null ? null : father.coloring);
            const int indexAfter = 16; // cheaper to scan short lists
            var maternal = mom.Length > indexAfter ? new HashSet<Trait>(mom) : null;
            var paternal = dad.Length > indexAfter ? new HashSet<Trait>(dad) : null;
            if (mom.Length + dad.Length > 0)
            {
                var inherited = new Dictionary<string, Slot>();
                foreach (var t in mom)
                    Inherit(inherited, t, mother, father, fromMom: true, fromDad: Has(dad, paternal, t));
                foreach (var t in dad)
                {
                    if (Has(mom, maternal, t)) continue;
                    Inherit(inherited, t, mother, father, fromMom: false, fromDad: true);
                }

                foreach (var slot in inherited.Values)
                {
                    var t = slot.Roll();
                    if (t == null) continue;
                    if (picked == null) picked = new Dictionary<string, Trait>();
                    picked[t.slot] = t;
                }
            }
            // A successful pair takes its slot. A miss keeps the inherited trait.
            if (mother != null) pairs.Roll(mother, father, ref picked);
            int next = 0;
            while ((next = pool.Next(next)) < pool.slots.Count)
            {
                var t = pool.slots[next++].Pick();
                if (picked != null && picked.ContainsKey(t.slot)) continue;
                if (mother != null && (Has(mom, maternal, t) || Has(dad, paternal, t))) continue;
                if (picked == null) picked = new Dictionary<string, Trait>();
                picked.Add(t.slot, t);
            }
            if (picked == null) return original;
            var result = new Trait[picked.Count];
            picked.Values.CopyTo(result, 0);
            return result;
        }

        static bool Has(Trait[] traits, HashSet<Trait> index, Trait t)
        {
            return index == null ? Array.IndexOf(traits, t) >= 0 : index.Contains(t);
        }

        static void Inherit(Dictionary<string, Slot> slots, Trait t, Animal mother, Animal father, bool fromMom, bool fromDad)
        {
            double chance = fromMom && fromDad ? t.bothParents : t.oneParent;
            if (t.benchmark != null)
                chance = LegendaryStar.Roll(fromMom, fromDad, mother, father) ? 100 : 0;
            if (chance <= 0) return;
            Slot slot;
            if (!slots.TryGetValue(t.slot, out slot)) slots[t.slot] = slot = new Slot();
            slot.Add(t, chance);
        }

        internal sealed class Slot
        {
            internal double total, highest;
            internal readonly List<Trait> items = new List<Trait>();
            internal readonly List<double> ends = new List<double>();

            internal void Add(Trait t, double weight)
            {
                highest = Math.Max(weight, highest);
                items.Add(t);
                ends.Add(total += weight);
            }

            internal Trait Pick()
            {
                return items.Count == 1 ? items[0] : items[Above(ends, 0, TraitForecast.Dice(random).NextDouble() * total)];
            }

            internal Trait Roll() { return TraitForecast.Dice(random).NextDouble() * 100 < total ? Pick() : null; }
        }

        static int Above(List<double> ends, int start, double value)
        {
            int end = ends.Count;
            while (start < end)
            {
                int mid = (start + end) / 2;
                if (ends[mid] <= value) start = mid + 1;
                else end = mid;
            }
            return start;
        }

        internal sealed class Pool
        {
            readonly Dictionary<Trait, double> odds = new Dictionary<Trait, double>();
            internal readonly List<Slot> slots = new List<Slot>();
            readonly List<double> ends = new List<double>();
            Dictionary<string, Slot> groups = new Dictionary<string, Slot>();
            int guaranteed;

            internal double Percent(Trait t)
            {
                double chance;
                return odds.TryGetValue(t, out chance) ? chance : 0;
            }

            internal void Add(Trait t, string name, double weight)
            {
                if (weight <= 0) return;
                Slot slot;
                if (!groups.TryGetValue(name, out slot)) groups[name] = slot = new Slot();
                slot.Add(t, weight);
            }

            internal void Build(int budget, bool separateGuaranteed = true)
            {
                double total = 0, ceiling = budget;
                foreach (var slot in groups.Values)
                {
                    if (separateGuaranteed && slot.highest >= 100) slots.Add(slot);
                    else
                    {
                        total += slot.total;
                        ceiling = Math.Max(ceiling, slot.highest);
                    }
                }
                guaranteed = slots.Count;
                foreach (var slot in groups.Values)
                    if (!separateGuaranteed || slot.highest < 100) slots.Add(slot);
                groups = null;
                double scale = total > ceiling ? ceiling / total : 1;
                double end = 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    var slot = slots[i];
                    double factor = i < guaranteed ? 100 / slot.total : scale;
                    double previous = 0;
                    for (int j = 0; j < slot.items.Count; j++)
                    {
                        double limit = slot.ends[j];
                        odds[slot.items[j]] = (limit - previous) * factor;
                        slot.ends[j] = limit * factor;
                        previous = limit;
                    }
                    slot.total *= factor;

                    // cumulative -log(miss), so Next can skip failed rolls
                    if (i >= guaranteed) end -= Math.Log(Math.Max(1e-15, 1 - slot.total / 100));
                    ends.Add(end);
                }
            }

            internal int Next(int start)
            {
                if (start < guaranteed || start == slots.Count) return start;
                double from = start == 0 ? 0 : ends[start - 1];
                return Above(ends, start, from - Math.Log(1 - TraitForecast.Dice(random).NextDouble()));
            }
        }
    }
}
