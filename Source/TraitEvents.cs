using System;
using Pattern = Animal.StringAndAnimalColor;
using Species = global::Type;

namespace Sniccup.Wardrobe
{
    public enum AnimalSource { Shop, Wild, Offspring }

    public sealed class TraitRoll
    {
        public readonly AnimalSource Source;
        public readonly string Species;
        internal Trait[] entries;
        readonly Trait[] mother, father;
        internal bool open = true;

        internal TraitRoll(string species, AnimalSource source, Trait[] traits, Animal mom, Animal dad)
        {
            Species = species;
            Source = source;
            entries = traits;
            mother = Genes.Get(mom == null ? null : mom.coloring);
            father = Genes.Get(dad == null ? null : dad.coloring);
        }

        public string[] Keys { get { return Array.ConvertAll(entries, t => t.key); } }

        public int ParentCount(string key)
        {
            var t = Wardrobe.FindTrait(key);
            if (t == null) return 0;
            return (Array.IndexOf(mother, t) < 0 ? 0 : 1) + (Array.IndexOf(father, t) < 0 ? 0 : 1);
        }

        public string InSlot(string slot)
        {
            return Genes.InSlot(entries, slot);
        }

        // TODO: mid-game edits need a sprite refresh and updated breed info in the save
        public bool TrySet(string key, bool replace = false)
        {
            if (!open) return false;
            var t = Wardrobe.FindTrait(key);
            if (t == null || t.species != Species) return false;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].slot != t.slot) continue;
                if (entries[i] == t) return true;
                if (!replace) return false;
                entries = (Trait[])entries.Clone();
                entries[i] = t;
                return true;
            }
            Array.Resize(ref entries, entries.Length + 1);
            entries[entries.Length - 1] = t;
            return true;
        }

        public bool Remove(string key)
        {
            if (!open || !Wardrobe.Main) return false;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].key != key) continue;
                var rest = new Trait[entries.Length - 1];
                Array.Copy(entries, rest, i);
                Array.Copy(entries, i + 1, rest, i, rest.Length - i);
                entries = rest;
                return true;
            }
            return false;
        }
    }

    public static partial class Wardrobe
    {
        public static partial class Events
        {
            public static event Action<TraitRoll> RollingTraits;
            public static event Action<Animal, AnimalSource> AnimalGenerated;
            public static event Action<AdoptionRequest, string> TraitRequested;

            internal static bool Roll(Pattern pattern, Species kind, AnimalSource source, Animal mom = null, Animal dad = null)
            {
                var handlers = RollingTraits;
                if (handlers == null || busy || !Main) return false;
                var original = Genes.Get(pattern);
                var selected = original;
                var species = kind.ToString();
                busy = true;
                try
                {
                    foreach (Action<TraitRoll> handler in handlers.GetInvocationList())
                    {
                        // keep earlier edits if this handler throws
                        var roll = new TraitRoll(species, source, selected, mom, dad);
                        try
                        {
                            handler(roll);
                            selected = roll.entries;
                        }
                        catch (Exception e) { Plugin.Warn(handler.Method.Name + ": " + e.Message); }
                        finally { roll.open = false; }
                    }
                }
                finally { busy = false; }
                if (selected == original) return false;
                Genes.Set(pattern, selected);
                return true;
            }

            internal static void Generated(Animal animal, AnimalSource source)
            {
                Tell(AnimalGenerated, animal, source);
            }

            internal static void Requested(AdoptionRequest request)
            {
                if (TraitRequested == null) return;
                var key = RequestedTrait(request);
                if (key != null) Tell(TraitRequested, request, key);
            }

            static void Tell<T, U>(Action<T, U> handlers, T first, U second)
            {
                if (handlers == null || busy || !Main) return;
                busy = true;
                try
                {
                    foreach (Action<T, U> handler in handlers.GetInvocationList())
                    {
                        try { handler(first, second); }
                        catch (Exception e) { Plugin.Warn(handler.Method.Name + ": " + e.Message); }
                    }
                }
                finally { busy = false; }
            }
        }
    }
}
