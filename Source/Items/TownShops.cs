using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using System.Linq;

namespace Sniccup.Items
{
    internal static class TownShops
    {
        static readonly Dictionary<string, List<Item>> shops = new Dictionary<string, List<Item>>();
        static Harmony hooks;

        static TownShops()
        {
            foreach (var id in new[] { "ConvenienceInv", "CrystalInv", "DessertInv", "DimSumInv", "FairInv",
                "FancyFoodInv", "FrogGamesInv", "FunFriesInv", "GardenInv", "GroceryInv", "IcecreamInv",
                "SeafoodInv", "SnacksInv", "SouvenirInv", "VetShop" })
                shops.Add(id, new List<Item>());
        }

        internal static string[] Names { get { return shops.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray(); } }

        internal static void Check(string[] ids)
        {
            var seen = new HashSet<string>();
            foreach (var id in ids)
                if (id == null || !shops.ContainsKey(id) || !seen.Add(id))
                    throw new InvalidDataException("Unknown or repeated shop: " + id);
        }

        internal static void Add(Item item, string[] ids)
        {
            if (ids.Length == 0) return;
            if (hooks == null)
            {
                var h = new Harmony("sniccup.llama.shops");
                try
                {
                    h.Patch(AccessTools.DeclaredMethod(typeof(Inventory), "UpdateInventory"),
                        postfix: new HarmonyMethod(typeof(TownShops), "Restock"));
                    hooks = h;
                }
                catch
                {
                    h.UnpatchSelf();
                    throw;
                }
            }
            foreach (string id in ids) shops[id].Add(item);
        }

        internal static void Remove(Item item)
        {
            bool empty = true;
            foreach (var list in shops.Values)
            {
                list.Remove(item);
                if (list.Count != 0) empty = false;
            }
            if (empty && hooks != null)
            {
                hooks.UnpatchSelf();
                hooks = null;
            }
        }

        static void Restock(Inventory __instance)
        {
            if (__instance.itemStringList == null || __instance.itemStringList.Count == 0 || !__instance.itemDictionaryx) return;
            List<Item> list;
            if (!shops.TryGetValue(__instance.name, out list)) return;
            foreach (var item in list)
            {
                if (__instance.items.ContainsKey(item) || __instance.itemDictionaryx.TryGet(item.Id) != item) continue;
                // same stack as the shop's regular stock
                __instance.items.Add(item, new AdditionalItemInfo { count = 40, individualId = new List<string>() });
            }
        }
    }
}
