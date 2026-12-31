using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public sealed class AnimalClothing
    {
        public string slot = "Neck", shop;
        public int price;
        public bool dyeable = true;

        internal int Cost { get { return shop == "JewelryInv" ? GameWideSettings.Earned(price) : price; } }

        internal AnimalClothing Copy() { return (AnimalClothing)MemberwiseClone(); }

        internal void Check(Trait t)
        {
            if (t.replace != null || t.part != null || t.benchmark != null || t.breed != null ||
                t.shop != 0 || t.wild != 0 || t.mutation != 0 || t.request != 0 || t.value != 0 ||
                t.oneParent != 50 || t.bothParents != 100)
                throw new InvalidDataException("Clothing uses a shop price and doesn't roll as a trait.");
            if (Array.IndexOf(AnimalCloset.slots, slot) < 0)
                throw new InvalidDataException("Choose a clothing slot.");
            if (shop != null && Array.IndexOf(Rules.shops, shop) < 0)
                throw new InvalidDataException("Unknown shop " + shop + ".");
            if (price < 0 || price > Rules.maxPrice || shop == null && price != 0)
                throw new InvalidDataException("Choose a shop and a price from 0 to " + Rules.maxPrice + ".");
        }
    }

    public sealed class WornItem
    {
        public readonly string Key, Slot, Dye;
        internal readonly Trait item;
        internal readonly Color tint;

        internal WornItem(Trait t, string dye, Color color)
        {
            item = t;
            Key = t.key;
            Slot = t.clothing.slot;
            Dye = dye;
            tint = color;
        }
    }

    public static partial class Wardrobe
    {
        public static bool RegisterAnimalClothing(string packId, string packName, Trait artwork,
            AnimalClothing clothing, string folder, out string error)
        {
            if (artwork == null || clothing == null) { error = "Choose artwork and clothing details."; return false; }
            var t = artwork.Copy();
            t.clothing = clothing.Copy();
            return RegisterTrait(packId, packName, t, folder, out error);
        }

        public static string[] GetAnimalClothingSlots() { return (string[])AnimalCloset.slots.Clone(); }

        public static string[] GetAllAnimalClothing(string species = null, string slot = null)
        {
            var keys = new List<string>();
            if (Main)
                foreach (var t in AnimalCloset.items.Values)
                    if ((species == null || species == t.species) && (slot == null || slot == t.clothing.slot))
                        keys.Add(t.key);
            keys.Sort(StringComparer.Ordinal);
            return keys.ToArray();
        }

        public static Trait GetAnimalClothing(string key)
        {
            var item = AnimalCloset.Find(key);
            return item == null ? null : item.Copy();
        }

        public static WornItem[] GetAnimalOutfit(Animal animal)
        {
            return !Main || animal == null ? new WornItem[0] : (WornItem[])AnimalCloset.Wearing(animal).Clone();
        }

        public static bool IsAnimalClothingUnlocked(string key)
        {
            var t = AnimalCloset.Find(key);
            return t != null && AnimalCloset.Available(t);
        }

        public static bool UnlockAnimalClothing(string key)
        {
            var t = AnimalCloset.Find(key);
            return t != null && !Events.busy && AnimalCloset.Grant(t);
        }

        public static bool TryEquipAnimalClothing(Animal animal, string key, out string error, string dye = null)
        {
            if (!AnimalChanges.CanEdit(animal, out error)) return false;
            var item = AnimalCloset.Find(key);
            if (item == null || item.kind != animal.type) { error = "Choose clothing for this animal."; return false; }
            if (!AnimalCloset.Available(item)) { error = "You don't own this item yet."; return false; }
            WornItem next;
            if (!AnimalCloset.TryWear(item, dye, out next)) { error = "Check the dye color and whether this item can be dyed."; return false; }
            var outfit = AnimalCloset.Change(AnimalCloset.Wearing(animal), next.Slot, next);
            AnimalCloset.Apply(animal, outfit);
            return true;
        }

        public static bool TryRemoveAnimalClothing(Animal animal, string slot, out string error)
        {
            if (!AnimalChanges.CanEdit(animal, out error)) return false;
            var current = AnimalCloset.Wearing(animal);
            if (!Array.Exists(current, i => i.Slot == slot)) { error = "That slot is empty."; return false; }
            AnimalCloset.Apply(animal, AnimalCloset.Change(current, slot, null));
            return true;
        }
    }

    internal static class AnimalCloset
    {
        // Back to front. A scarf sits over a coat.
        internal static readonly string[] slots = { "Body", "Legs", "Back", "Tail", "Neck", "Face", "Head" };
        internal static readonly Dictionary<string, Trait> items = new Dictionary<string, Trait>();
        static readonly ConditionalWeakTable<Animal,WornItem[]> worn = new ConditionalWeakTable<Animal,WornItem[]>();
        static readonly ConditionalWeakTable<Animals,HashSet<string>> purchases = new ConditionalWeakTable<Animals,HashSet<string>>();
        static readonly WornItem[] none = new WornItem[0];

        internal static Trait Find(string key)
        {
            Trait t;
            return Wardrobe.Main && key != null && items.TryGetValue(key, out t) ? t : null;
        }

        internal static void Add(Trait t)
        {
            items.Add(t.key, t);
            if (t.clothing.shop != null) AnimalShop.Add(t);
        }

        internal static bool Available(Trait t)
        {
            if (t.clothing.shop == null) return true;
            var farm = AnimalChanges.Herd;
            HashSet<string> owned;
            return farm && purchases.TryGetValue(farm, out owned) && owned.Contains(t.key);
        }

        internal static bool Grant(Trait t)
        {
            var farm = AnimalChanges.Herd;
            if (!farm || t.clothing.shop == null || !purchases.GetOrCreateValue(farm).Add(t.key)) return false;
            AnimalDresser.Restock();
            Wardrobe.Events.UnlockedAnimalItem(t.key);
            return true;
        }

        internal static HashSet<string> Purchased(Animals farm)
        {
            HashSet<string> keys;
            return purchases.TryGetValue(farm, out keys) ? keys : null;
        }

        internal static void Restore(Animals farm, HashSet<string> keys)
        {
            purchases.Remove(farm);
            if (keys != null && keys.Count > 0) purchases.Add(farm, keys);
            AnimalDresser.Restock();
        }

        internal static bool TryWear(Trait t, string dye, out WornItem item)
        {
            item = null;
            Color color = Color.white;
            if (dye != null && (!t.clothing.dyeable || dye.Length != 7 || dye[0] != '#' ||
                !ColorUtility.TryParseHtmlString(dye, out color))) return false;
            item = new WornItem(t, dye, color);
            return true;
        }

        internal static WornItem[] Wearing(Animal a)
        {
            WornItem[] clothes;
            return !a.characterOwned && !a.sold && a.status == AnimalStatus.ONFARM &&
                worn.TryGetValue(a, out clothes) ? clothes : none;
        }

        internal static WornItem[] Change(WornItem[] current, string slot, WornItem next)
        {
            var outfit = new List<WornItem>(current);
            outfit.RemoveAll(i => i.Slot == slot);
            if (next != null) outfit.Add(next);
            outfit.Sort((a,b) => Array.IndexOf(slots, a.Slot).CompareTo(Array.IndexOf(slots, b.Slot)));
            return outfit.ToArray();
        }

        internal static void Set(Animal a, WornItem[] outfit)
        {
            worn.Remove(a);
            if (outfit != null && outfit.Length > 0) worn.Add(a, outfit);
        }

        internal static bool Same(WornItem a, WornItem b)
        {
            return a == b || (a != null && b != null && a.Key == b.Key &&
                string.Equals(a.Dye, b.Dye, StringComparison.OrdinalIgnoreCase));
        }

        internal static bool Same(WornItem[] a, WornItem[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (!Same(a[i], b[i])) return false;
            return true;
        }

        internal static void Apply(Animal a, WornItem[] outfit)
        {
            if (Same(Wearing(a), outfit)) return;
            Set(a, outfit);
            AnimalChanges.Refresh(a, true);
        }
    }
}
