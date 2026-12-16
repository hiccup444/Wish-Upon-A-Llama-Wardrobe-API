namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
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
