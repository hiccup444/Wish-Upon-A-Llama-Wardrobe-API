using System;
using UnityEngine;
using TMPro;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        string testDye;

        void AnimalClothingTab()
        {
            var item = trait.clothing;
            TraitName();
            var slots = AnimalCloset.slots;
            Label(fileCard, "Slot", 14, 40, 91, 17);
            var slot = Key(fileCard, item.slot, 213, 40, 204, 27, cream,
                () => ListAt(fileCard, 207, 40, 201, slots, Array.IndexOf(slots, item.slot), i => {
                    item.slot = slots[i];
                    AnimalChange();
                    AnimalDesk();
                }));
            Arrow(slot.transform, 89, 0, 0);
            Label(fileCard, "Shop", 14, 4, 91, 17);
            var shop = Key(fileCard, item.shop == null ? "Free" : ShopName(item.shop), 213, 4, 204, 27, cream, AnimalShopList, 16);
            Caption(shop).rectTransform.sizeDelta = new Vector2(170, 24);
            Arrow(shop.transform, 89, 0, 0);
            if (item.shop == null)
                Text(fileCard, "Available on every farm.", 164, -30, 298, 16);
            else
            {
                Label(fileCard, "Price ($)", 14, -31, 91, 17);
                var price = Input("Price", item.price.ToString(), 213, -31, 204, 9);
                price.textComponent.alignment = TextAlignmentOptions.Center;
                price.onEndEdit.AddListener(s => {
                    int n;
                    if (!ReadCost(s, out n)) packNote.text = "Use a price from 0 to " + Rules.maxPrice + ".";
                    else { item.price = n; AnimalChange(); }
                    price.text = item.price.ToString();
                });
            }
            Label(fileCard, "Dyeable", 14, -67, 91, 17);
            Key(fileCard, item.dyeable ? "Yes" : "No", 213, -67, 204, 27, item.dyeable ? gold : cream, () => {
                item.dyeable = !item.dyeable;
                testDye = null;
                AnimalChange();
                AnimalDesk();
            });
            if (item.dyeable)
            {
                Text(fileCard, "Preview dye", 164, -98, 288, 15);
                for (int i = 0; i < AnimalDresser.dyes.Length; i++)
                {
                    string color = AnimalDresser.dyes[i];
                    var key = Key(fileCard, "", 26 + 25*i, -126, 22, 23, color == testDye ? gold : cream, () => {
                        testDye = color;
                        AnimalDesk();
                    });
                    key.name = "Preview " + color;
                    Fill(key.transform, 0, 0, 16, 17, Convert.ToInt32(color.Substring(1), 16));
                }
                Key(fileCard, "Original", 279, -126, 72, 23, cream, () => { testDye = null; AnimalDesk(); }, 15);
            }
            else Text(fileCard, "Keeps the colors in your PNG.", 164, -118, 302, 15);
        }

        void AnimalShopList()
        {
            var item = trait.clothing;
            AnimalCard("Where to get " + trait.name, AnimalDesk);
            for (int i = 0; i <= Rules.shops.Length; i++)
            {
                string shop = i == 0 ? null : Rules.shops[i - 1];
                Key(fileCard, shop == null ? "Free in Animal Info" : ShopName(shop),
                    282 * (i % 2) - 141, 122 - (i / 2) * 28, 273, 23, item.shop == shop ? gold : cream, () => {
                        item.shop = shop;
                        if (shop == null) item.price = 0;
                        AnimalChange();
                        AnimalDesk();
                    });
            }
            Key(fileCard, "Back", 0, -139, 158, 26, rose, AnimalDesk);
            packNote.text = "One purchase unlocks the item for every " + DisplaySpecies(trait.species) + " on the farm.";
        }
    }
}
