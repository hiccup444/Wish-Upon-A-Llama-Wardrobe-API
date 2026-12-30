# Wardrobe reference

[Back to Wardrobe API](../README.md) | [Artist guide](../Creator%20Kit/README.md) | [Character IDs](#character-ids) | [Shop IDs](#shop-ids)

For animal packs, see [animals.json](AnimalTraits.md) and the [animal plugin API](AnimalAPI.md). To redraw a vanilla marking, use [`replace` in JSON](AnimalTraits.md#replace-a-pattern) or [`Wardrobe.ReplacePattern` in C#](AnimalAPI.md#replace-a-pattern).

## Shops and unlocks

An item with no shop or unlock goes straight into character customization. Add a shop and a price to sell it. Add unlock conditions if you want the player to reach a milestone first.

This is one entry in the `cosmetics` array. It uses a 20 x 128 PNG. The hat costs $175 and shows up in the clothing store in spring and summer once the player has two adoptions.

```json
{
  "id": "orchard",
  "name": "Orchard Hat",
  "description": "Keeps the sun out of your eyes.",
  "type": "Accessory",
  "slot": "Hat",
  "texture": "orchard.png",
  "width": 20,
  "height": 32,
  "layout": "directions",
  "shop": "ClothingStoreInventory",
  "price": 175,
  "iconScale": 0.35,
  "iconOffset": { "x": 0, "y": 11 },
  "unlock": {
    "seasons": ["Spring", "Summer"],
    "adoptions": 2
  }
}
```

Use a whole number from 0 to 9,999,999 for `price`. A shop entry without a price costs $0. For the jewelry van, enter the base fee. The game doubles it in Chill mode and halves it in Hard mode, rounding up to the next dollar. The icon comes from the front of your sheet with the transparent border trimmed. Use description for the shop text.

| If you want | Set |
| --- | --- |
| Available straight away | Leave out shop, price and unlock |
| Free reward | Set unlock and leave out shop and price |
| Always for sale until bought | Set shop and price |
| Limited stock by season or progress | Set shop, price and unlock |

All the conditions in unlock must pass together. For a shop item, the game checks when the shop list opens and again at checkout. A free reward is granted when the player opens character customization or saves while eligible. Once unlocked, the item stays on that save even if the season changes.

| Field inside unlock | Meaning |
| --- | --- |
| seasons | Any of Spring, Summer, Fall and Winter in an array |
| year | Earliest year, starting at 1 |
| day | Earliest day of each season, from 1 to 20 |
| adoptions | Minimum lifetime adoptions |
| earned | Minimum lifetime earnings, independent of the current wallet |
| characterId and hearts | Minimum friendship with that character, 1 to 10 hearts |
| status and value | Exact game status ID and required boolean. Missing IDs never pass. The default value is false. |

For example, `"unlock": { "characterId": 7, "hearts": 5 }` requires five hearts with Declan. Use the numeric ID even if you play in a different language.

### Shop preview

Draw the first frame before selling your item. The shop uses that frame for the icon. If it's blank, the game skips the item and Check pack tells you which entry needs artwork.

Select Shop in the editor to compare your item with a game item. Select the seller name to see all the shops or use the arrows to cycle through them. No shop removes the price and seller, and keeps any unlock conditions. A seller only gets the items you assign to that inventory. Choosing Hat or Earrings doesn't assign a store.

Type a price or use the price buttons. The size buttons adjust iconScale in steps of 5%. The default is 0.35. Use 0.25 to 1 for 25% to 100% of the slot.

Use the arrow keys or the X and Y buttons to move the icon. The center is 0, 0 on a 32 by 32 grid. Positive X moves right and positive Y moves up. The editor limits movement to keep the artwork inside the box. Reset icon restores the default size and centers it.

Use the arrows next to Box to pick a case. Ring is the narrowest, followed by Bracelet. Earrings and Necklace use the same wide case, but each shows a different game item beside yours for comparison. Pick Off if the artwork already includes a case.

Size and position only affect the jewelry. The case stays put. You can use any case in any shop. In the JSON, use "Ring", "Bracelet", "Earrings" or "Necklace" for jewelryBox, or leave it out for Off.

For a pair of earrings, I'd start with these settings and compare them with Pearl Earrings in the preview.

```json
{
  "shop": "JewelryInv",
  "price": 150,
  "jewelryBox": "Earrings",
  "iconScale": 0.30,
  "iconOffset": { "x": 0, "y": -1 }
}
```

Select Apply, then Save. The shop and cart use the same icon. None of these settings change how the item looks on your character.

### Character IDs

| ID | Character | ID | Character | ID | Character |
| --- | --- | --- | --- | --- | --- |
| 0 | Lily | 14 | Oliver | 28 | Joshie |
| 1 | Lorrie | 15 | Ryder | 29 | Daisy |
| 2 | Dandy | 16 | Tracy | 30 | Colin |
| 3 | Shea | 17 | Jessalyn | 31 | Aliyah |
| 4 | Ruby | 18 | Tiger | 32 | Prisha |
| 5 | Andrew | 19 | Andy | 33 | Violet |
| 6 | Tristan | 20 | Grandpa | 34 | Scott |
| 7 | Declan | 21 | Jason | 35 | Henry |
| 8 | Grandma | 22 | Crystal | 36 | Natasha |
| 9 | James | 23 | Taralynn | 37 | Jake |
| 10 | Mei | 24 | Logan | 38 | Judy |
| 11 | Clara | 25 | Teddy | 39 | Annie |
| 12 | Big Ace | 26 | Willow | 40 | Robert |
| 13 | Sammy | 27 | Richard |  |  |

Use a character who actually has friendship levels on the player's save. A story status is a separate check. For example, the opening sequence uses `"status": "startingScene", "value": false` once it is over.

### Shop IDs

In the editor, choose a seller by name. If you're writing your own manifest, copy the matching ID into `shop`.

| Seller in the editor | Shop ID |
| --- | --- |
| Convenience Store | `ConvenienceInv` |
| Crystal's Essential Oils | `CrystalInv` |
| Fair | `FairInv` |
| Fresh Fresh Groceries | `GroceryInv` |
| Frog Games | `FrogGamesInv` |
| Fun Fries | `FunFriesInv` |
| Furniture Shop | `FurnitureInv` |
| Goosey's Seafood | `SeafoodInv` |
| Happy Pets Vet Clinic | `VetShop` |
| Ice Cream | `IcecreamInv` |
| Jewelry Van | `JewelryInv` |
| Juice Bar | `JuiceBarInv` |
| Mei's Dessert Shop | `DessertInv` |
| Oliver's Flower Shop | `GardenInv` |
| Sunshine Souvenirs | `SouvenirInv` |
| Taralynn's Clothing Shop | `ClothingStoreInventory` |
| The Lantern (Dim Sum) | `DimSumInv` |

Items sold at the Jewelry Van appear below the regular designs in the crafting menu. Players pay the listed price once. They don't need crafting materials or an empty inventory slot.

## NPC outfits

Add `npcs` to a cosmetic. This example gives Mei the piece in summer and Judy a fitted version all year.

```json
"npcs": [
  { "characterId": 10, "seasons": ["Summer"], "y": 1 },
  { "characterId": 38, "texture": "sweater-judy.png" }
]
```

| Field | Use |
| --- | --- |
| `characterId` | One [character ID](#character-ids) per entry. List each character once per item. |
| `seasons` | Any combination of `Spring`, `Summer`, `Fall` and `Winter`. Leave it out for all year. Remove the entry to stop assigning the piece. |
| `x`, `y` | Optional whole pixels from -32 to 32. Positive values move right and up. These apply after the item's offsets. |
| `scale` | Whole percent from 50 to 150. The default is 100. |
| `views` | Separate fits for `down` (front), `up` (back), `left` and `right`. Each entry replaces the NPC's usual fit for that direction. Missing directions use the NPC's usual fit. |
| `texture` | Optional PNG beside the manifest. Use the same layout and dimensions as the player sheet. A fitted animated sheet uses its own frame positions without the automatic height adjustment. |

In this example Aliyah wears the hat at 100% from the front and back. The right view moves one pixel left and the left view moves one pixel right. Both use 85%. These settings require Wardrobe API 2.1.0 or later.

```json
"npcs": [
  {
    "characterId": 31,
    "views": {
      "right": { "x": -1, "y": 0, "scale": 85 },
      "left": { "x": 1, "y": 0, "scale": 85 }
    }
  }
]
```

Each character gets one pick per slot per day. The pick uses the day, character ID and cosmetic ID including the pack ID. It stays the same across scene changes and reloads with the same packs. Hats, glasses and earrings each have a separate slot. A top and hat can turn up in different combinations unless you assign them to a [matching set](Layers.md#matching-npc-sets).

The shop and unlock rules only apply to the player. NPCs use the PNG's original colors. Removing the pack restores the original outfits on the next launch. Nothing gets written to the save for NPC picks.

## Wardrobe backups

The game keeps a regular outfit in its save. I keep custom choices in a separate Wardrobe folder beside the saves, one JSON file per slot. Include that folder when backing up your saves. If you remove a pack, the regular outfit shows up instead.

When the API replaces a wardrobe file, it keeps the previous copy beside it. For example, the first slot uses 0.json and 0.json.bak. If 0.json is missing or damaged, the API tries the backup for the same character. You may lose outfit changes or purchases made since that backup. If the damaged file still exists, the next successful wardrobe save adds `.damaged-` and a number to its filename. Check BepInEx/LogOutput.log for recovery messages.

This only covers your wardrobe. Back up the game saves and the Wardrobe folder together before moving your save to another PC.
