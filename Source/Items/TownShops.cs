using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using WishUponALlama.Localization;

namespace Sniccup.Items
{
    internal static class TownShops
    {
        static readonly Dictionary<string, List<Item>> shops = new Dictionary<string, List<Item>>();
        static readonly Dictionary<Item, Wardrobe.Unlock> rules = new Dictionary<Item, Wardrobe.Unlock>();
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

        internal static void Add(Item item, ItemDefinition row)
        {
            if (row.unlock != null) rules.Add(item, row.unlock.Copy());
            if (row.shops.Length == 0) return;
            if (hooks == null)
            {
                var h = new Harmony("sniccup.llama.shops");
                try
                {
                    h.Patch(AccessTools.DeclaredMethod(typeof(Inventory), "UpdateInventory"),
                        postfix: new HarmonyMethod(typeof(TownShops), "Restock"));
                    h.Patch(AccessTools.DeclaredMethod(typeof(ListCreator), "GetShopItems"),
                        prefix: new HarmonyMethod(typeof(TownShops), "Open"));
                    h.Patch(AccessTools.DeclaredMethod(typeof(ShoppingCart), "MakePurchase"),
                        prefix: new HarmonyMethod(typeof(TownShops), "CheckStock"));
                    h.Patch(AccessTools.DeclaredMethod(typeof(BuySellAnimal), "Checkout"),
                        prefix: new HarmonyMethod(typeof(TownShops), "CheckCart"));
                    h.Patch(AccessTools.DeclaredMethod(typeof(BuySellAnimal), "buyItem"),
                        prefix: new HarmonyMethod(typeof(TownShops), "CheckSingle"));
                    hooks = h;
                }
                catch
                {
                    h.UnpatchSelf();
                    throw;
                }
            }
            foreach (string id in row.shops) shops[id].Add(item);
        }

        internal static void Remove(Item item)
        {
            rules.Remove(item);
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

        internal static bool Unlocked(Item item)
        {
            Wardrobe.Unlock rule;
            return !rules.TryGetValue(item, out rule) || Wardrobe.Plugin.Meets(rule);
        }

        static bool CheckSingle(Item item) { return Unlocked(item); }

        static bool CheckStock(ShoppingCart __instance, CanvasController ___canvasController)
        {
            // a failed Checkout always says the player is broke
            if (!__instance.gameObject.activeInHierarchy || CheckCart(__instance.shoppingCart)) return true;
            ___canvasController.initiateNotification(Loc.Get("ui.item_out_of_stock"), _onlyCloseSelf: true);
            return false;
        }

        static bool CheckCart(Inventory inventory)
        {
            if (rules.Count == 0) return true;
            foreach (var row in inventory.items)
                if (!Unlocked(row.Key)) return false;
            return true;
        }

        static void Restock(Inventory __instance) { Fill(__instance, false); }

        static void Open(ListCreator __instance)
        {
            if (rules.Count != 0) Fill(__instance.shop, true);
        }

        static void Fill(Inventory shop, bool opening)
        {
            if (!shop || shop.itemStringList == null || shop.itemStringList.Count == 0 || !shop.itemDictionaryx || shop.items == null) return;
            List<Item> list;
            if (!shops.TryGetValue(shop.name, out list)) return;
            foreach (var item in list)
            {
                // player data can still be loading during UpdateInventory
                Wardrobe.Unlock rule;
                if (rules.TryGetValue(item, out rule) && (!opening || !Wardrobe.Plugin.Meets(rule)))
                {
                    shop.items.Remove(item);
                    continue;
                }
                if (shop.items.ContainsKey(item) || shop.itemDictionaryx.TryGet(item.Id) != item) continue;
                shop.items.Add(item, new AdditionalItemInfo { count = 40, individualId = new List<string>() });
            }
        }
    }
}
