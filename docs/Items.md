# Add an item to a shop

[Cloudberry Jam](../Examples/Cloudberry) adds one food item to the grocery and dessert shops. The player can buy it at either shop, stack it in their bag, eat it or sell it. You only need an icon and an `items.json` file. You can skip the map pack and the editor.

![Cloudberry Jam in the grocery shop with two jars in the cart](Cloudberry-Jam.png)

## Try the example

1. [Build and install the 2.4.0 preview](../README.md#building-wardrobe-api-itself).
2. Copy the [Cloudberry folder](../Examples/Cloudberry) to `BepInEx/plugins/ItemPacks/`.
3. Check for `BepInEx/plugins/ItemPacks/Cloudberry/items.json` and `jam.png` beside it.
4. Start the game and look for Cloudberry Jam at the grocery store. It costs $35.

## Make a pack

Copy the example folder and change both IDs. Keep the IDs once players have your pack. They're how the game finds an item after you rename it or change the art.

```json
{
  "id": "example.cloudberry",
  "items": [
    {
      "id": "jam",
      "name": "Cloudberry Jam",
      "description": "A little jar of tart golden berries.",
      "icon": "jam.png",
      "category": "Food",
      "energy": 12,
      "price": 35,
      "sell": 10,
      "shops": ["GroceryInv", "DessertInv"]
    }
  ]
}
```

Each pack can hold up to 256 items. Put the next item inside the same `items` list, separated by a comma. Restart the game after editing. If a row fails, the whole pack gets skipped. Look for the path to `items.json` in `BepInEx/LogOutput.log`.

| Field | What to enter |
| --- | --- |
| `id` | Up to 64 letters, digits, periods, underscores or hyphens. Start with a letter or digit. Keep the spelling and capitalization consistent. |
| `name`, `description` | A name up to 48 characters and an optional description up to 420. Use plain text. |
| `icon` | A single PNG beside the JSON. Start with 16 x 16. The limit is 256 x 256 and 2 MiB. |
| `pixelsPerUnit` | Defaults to 16. Use 8 to 128. Increase it to make held artwork smaller. |
| `category` | Defaults to `Generic`. Other choices are `Food`, `Fruits`, `Vegetables`, `Mushrooms`, `Shells`, `Gems` and `Plants`. |
| `energy` | 0 to 100 for Food. Leave it out for other categories. |
| `price` | Cost in town, from 1 to 999999. All town shops use the same price. |
| `sell` | Base resale value, from 0 to 999999. The game's earnings multiplier still applies. |
| `shops` | List each inventory once. Leave this out to register an item without selling it in town. |

These are ordinary inventory items. Choosing Plants doesn't add a growing crop. Use a [clothing pack](../README.md#make-a-pack) for wearable items.

## Seasonal stock and unlocks

To sell the jam in spring and summer after two adoptions, put this next to `"shops"` in the item entry.

```json
"unlock": { "seasons": ["Spring", "Summer"], "adoptions": 2 }
```

Both requirements have to pass. The game checks when you open the shop and again when you pay. In fall the jam comes off the shelf. Any jars you bought stay in your bag.

The item's rule applies to every seller, including map NPCs. To limit just one NPC, put `unlock` on that [stock entry](Maps.md) instead. Leave it out for year-round stock. See the [list of requirements](Reference.md#shops-and-unlocks) for friendship, earnings and other options.

## Shop IDs

Use the inventory ID. Two characters can sell from the same inventory.

| Shop | IDs |
| --- | --- |
| Grocery and snacks | `GroceryInv`, `ConvenienceInv`, `SnacksInv` |
| Sweets | `DessertInv`, `IcecreamInv`, `FairInv` |
| Meals | `DimSumInv`, `FancyFoodInv`, `FunFriesInv`, `SeafoodInv` |
| Other shops | `CrystalInv`, `FrogGamesInv`, `GardenInv`, `SouvenirInv`, `VetShop` |

## Sell the same item on a map

Use the full ID in the [NPC's stock](Maps.md). For the jam, set `"item": "item/example.cloudberry/jam"` and `"price": 30` in a stock entry. That price applies only to that seller. Leave the jam out of the map's own items list so both shops sell the same stack. If the item pack is missing, the NPC can still talk and sell the other items.

## Register from C#

Use this if you're writing a plugin. Keep the PNG next to your DLL and register the item in `Awake`. Use either the plugin or the JSON for a given pack.

```csharp
using System.IO;
using BepInEx;
using Sniccup.Items;

[BepInPlugin("example.pantry", "Pantry", "1.0.0")]
[BepInDependency(Sniccup.Wardrobe.Wardrobe.Guid, "2.4.0")]
public class Pantry : BaseUnityPlugin
{
    void Awake()
    {
        var jam = new ItemDefinition {
            id = "jam", name = "Cloudberry Jam", icon = "jam.png",
            category = ItemCategory.Food, energy = 12, price = 35, sell = 10,
            shops = new[] { "GroceryInv", "DessertInv" }
        };
        string error;
        if (!ItemCatalog.Register("example.pantry", jam, Path.GetDirectoryName(Info.Location), out error))
            Logger.LogWarning(error);
    }
}
```

Call `ItemCatalog.Find("example.pantry", "jam")` on the game thread to get the registered game item. You can also pass the full ID, `item/example.pantry/jam`. If the item isn't installed, you get null. `ItemCatalog.All` lists the full IDs of standalone items. `ItemCatalog.Shops` lists supported shop IDs. Use [Destinations.FindItem](Maps.md#using-a-plugin) for items defined inside a map.

Set `ItemDefinition.unlock` to a `Sniccup.Wardrobe.Unlock` before registration. Call `ItemCatalog.MeetsRequirements("item/example.pantry/jam")` to check the item's rule. An unknown ID returns false. This doesn't check a particular seller's stock, the player's money or bag space. You can also [register a custom condition](PluginAPI.md#shops-and-unlocks).

The game saves purchased items in the regular inventory. Missing items disappear from the bag until their pack is back. Back up your save before removing packs.

## Register several items

Use `RegisterMany` in `Awake` to add 1 to 256 items together. Here's a second jar using the same PNG as the jam above. Replace the single `Register` call with this block.

```csharp
var jelly = new ItemDefinition {
    id = "jelly", name = "Cloudberry Jelly", icon = "jam.png",
    category = ItemCategory.Food, energy = 8, price = 25, sell = 8,
    shops = new[] { "GroceryInv" }
};
var jars = new[] { jam, jelly };
if (!ItemCatalog.RegisterMany("example.pantry", jars, Path.GetDirectoryName(Info.Location), out error))
    Logger.LogWarning(error);
```

If one entry fails, none of the items in that call are added. Earlier calls keep their items. The error includes the pack and the entry that failed. `items[0]` is the first item. Items with the same PNG path and `pixelsPerUnit` share an icon across calls.
