using System;
using System.Collections.Generic;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        static readonly Dictionary<string, Func<bool>> conditions = new Dictionary<string, Func<bool>>();
        static readonly HashSet<string> warned = new HashSet<string>();

        public static bool RegisterCondition(string id, Func<bool> test)
        {
            if (!Main || Events.busy || test == null || !Registration.valid.IsMatch(id ?? "") || conditions.ContainsKey(id)) return false;
            conditions.Add(id, test);
            return true;
        }

        public static bool RemoveCondition(string id, Func<bool> test)
        {
            Func<bool> old;
            return Main && !Events.busy && id != null && conditions.TryGetValue(id, out old) && old == test && conditions.Remove(id);
        }

        internal static bool Passes(string id)
        {
            Func<bool> check;
            try
            {
                if (conditions.TryGetValue(id, out check)) return Events.Test(check);
                if (warned.Add(id)) Plugin.Warn("No plugin registered the condition " + id);
            }
            catch (Exception e)
            {
                if (warned.Add(id)) Plugin.Warn("Couldn't check " + id + ": " + e.Message);
            }
            return false;
        }

        public static bool SetPrice(string key, int price)
        {
            var p = Find(key);
            if (p == null || p.definition.shop == null || price < 0 || price > Rules.maxPrice || Events.busy) return false;
            if (price == p.definition.price) return true;
            if (Plugin.Shopping()) return false;
            p.definition.price = price;
            if (p.stock) p.stock.cost = price;
            return true;
        }

        public static bool SetAvailability(string key, bool available)
        {
            var p = Find(key);
            if (p == null || Events.busy || p.definition.shop == null && p.definition.unlock == null) return false;
            p.unavailable = !available;
            return true;
        }
    }

    public sealed partial class Plugin
    {
        internal static bool Shopping()
        {
            foreach (var cart in carts)
                if (cart && cart.shoppingCart && cart.shoppingCart.items != null && cart.shoppingCart.items.Count > 0) return true;
            return UnityEngine.Object.FindFirstObjectByType<ShopInformation>() ||
                UnityEngine.Object.FindFirstObjectByType<JewelryCrafting>();
        }
    }
}
