using System;

namespace Sniccup.Items
{
    internal static class Purchase
    {
        internal static bool Buy(CanvasController ui, BuySellAnimal cashier, Inventory bag, ItemState state, Item item, int price)
        {
            if (!bag || !bag.itemDictionaryx || bag.itemDictionaryx.TryGet(item.Id) != item)
            {
                ui.initiateNotification("This item isn't available.");
                return false;
            }
            if (!bag.HasRoomFor(state, item))
            {
                ui.initiateNotification("Your bag is full.");
                return false;
            }
            if (!cashier.TrySpendMoney(price))
            {
                ui.initiateNotification("You need $" + price + " for this item.");
                return false;
            }

            var count = bag.CountOf(item);
            try { bag.Additem(item); }
            catch (Exception e) { Wardrobe.Plugin.Warn("Purchase failed: " + e); }
            if (bag.CountOf(item) <= count)
            {
                cashier.RefundMoney(price);
                ui.initiateNotification("Couldn't add " + item.DisplayName + ". Your money was returned.");
                return false;
            }
            ui.initiateNotification(item.DisplayName + " added to your bag.", item: item.ItemSprite);
            return true;
        }
    }
}
