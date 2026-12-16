# Map packs

[Starling Key](../Examples/Starling) is a small island with one shop. The ferry takes you there for $40. Walk north from the dock, enter the shop and talk to Piper. She sells Sea Glass for $15 and a Sunset Shell for $22. The signs take you back out.

## Try it

1. [Build Wardrobe API](../README.md#building-wardrobe-api-itself) from `full-api`. Use one copy of Wardrobe.dll. The editor is optional.
2. Copy the [Starling folder](../Examples/Starling) to `BepInEx/plugins/MapPacks/`. You should have `MapPacks/Starling/map.json` with the PNGs beside it.
3. Use a test save. Go to the ferry at the east end of the long pier in Llama Town.
4. Interact with the travel point. Moon Island is first. Use the plus button to select Starling Key and confirm. With a controller, move up to the plus button, select it, then move down to confirm.

To make your own pack, copy Starling, change its folder name and give it a new `id`. Edit the JSON and PNGs, then restart the game. You don't need Unity or a plugin for this.

## Preview a map without the game

1. Open [Map Preview.html](../Creator%20Kit/Map%20Preview.html) from your downloaded copy in Chrome or Edge. It runs locally. If the browser asks to upload a folder, choose only your map folder. The preview reads those files on your computer.
2. Select **Open map folder** and choose the folder containing `map.json`. Try [Starling](../Examples/Starling) first.
3. Select a tile or use the arrow keys. Clicking a sprite selects its foot tile. Use the arrow keys to reach a tile behind it. **Copy position** gives you a pair like `"x": 19, "y": 9` to paste into a stop.
4. Turn on **Grid** and **Solid tiles** to check the floor. Look below the map for blocked entrances, unreachable stops and rooms with no route from the entry.
5. Select **Piper's shop**, then **View shop**. Select **Piper** to see her default greeting and all the items she can sell.

![Starling Key with the shop door selected in Map Preview](Map-preview.png)

Reopen the folder after editing. The preview reads the layout and artwork. Check unlocks, dialogue changes and purchases in the game.

## Walk with the mouse

Use the keyboard or controller as usual. For mouse movement, open **Mods > Wardrobe API** in Modding Essentials and turn on **Click to walk**, then select **Save**. You can also set `Click to walk = true` under `[Maps]` in `BepInEx/config/sniccup.llama.wardrobe.cfg` with the game closed. The setting appears after you start the game with a map pack installed.

Left click a tile to walk there. Click Piper or a door to walk up to it, then use Interact. Moving with the keyboard or controller cancels the walk. This setting only affects custom maps.

## Pick a route

| Set `transport` to | Travel point | Original destination |
| --- | --- | --- |
| `Ferry` | Southeast pier | Moon Island |
| `Llamaboat` | Southwest pier | Waterfall Cove |
| `Train` | North station | Llama Lake |

Each pack adds one destination. Several packs can share a travel point. Set `fare` for the trip out and `adoptions` for the number of completed adoptions needed to board. Both default to zero. The ride back is free. The original destination keeps its own requirements.

## Draw the map

Put your tiles in one PNG. Set `tileset` to its filename and `tileSize` to the width of one square in pixels. Use 8 to 64 pixels per tile, with no gaps or margins. Starling uses 16.

Number the tiles from zero, going left to right, then down. Give each one a character in `tiles`. This example uses the first five tiles from [tiles.png](../Examples/Starling/tiles.png).

```json
"tiles": { ".": 0, ":": 1, "~": 2, "-": 3, "#": 4 },
"solid": "~#"
```

Each string in `rows` draws one row. Here the player can walk on grass and sand. Water and brick block movement.

```json
"rows": [
  "~~~~~~~~~",
  "~...#...~",
  "~...:...~",
  "~...:...~",
  "~...:...~",
  "~.......~",
  "~~~~~~~~~"
]
```

Keep the rows the same length. Each area can be 5 to 160 tiles across and 5 to 160 tiles tall. For a full screen at the usual zoom, start with at least 32 by 18. Small rooms can leave space around the edges.

## Connect the doors

The `entry` field names the first area. Give it one stop with `"to": "town"`. This is where the player arrives and where they can catch the return trip.

Each stop uses tile coordinates. The top left is `x: 0, y: 0`. Count right for X and down for Y. Put stops on open tiles. Leave the tile below each one open too.

Here's the shop door on the shore.

```json
{ "id": "shop", "name": "Piper's shop", "x": 19, "y": 9, "to": "shop", "sprite": "door.png" }
```

Inside the area named `shop`, add a door back to `shore`. Set `"indoor": true` on the area to hide outdoor weather particles.

```json
{ "id": "out", "name": "Starling Key", "x": 16, "y": 15, "to": "shore", "sprite": "sign.png", "arrivalX": -1 }
```

The player appears one tile below the matching door. Use `arrivalX` to start one tile left (-1) or right (1) of that spot. I use this on the dock so the sign is out of the way when you walk north.

Each pair of areas needs one door in each direction. All stops must be reachable on foot. If a route is missing, check `BepInEx/LogOutput.log` for the name of your pack.

## Add an NPC

Give the NPC a stop in the area where they live. A character sprite is a single transparent PNG, anchored at the bottom center. Piper is about two tiles tall. Keep individual sprites and icons within 256 by 256 pixels.

```json
{
  "id": "piper",
  "name": "Piper",
  "x": 16,
  "y": 6,
  "sprite": "piper.png",
  "dialogue": "Found these by the dock.",
  "greetings": [
    { "purchases": 1, "text": "How'd you like your last find?" },
    { "talks": 1, "text": "Back for another look?" }
  ],
  "stock": [
    { "item": "glass", "price": 15 },
    { "item": "shell", "price": 22 }
  ]
}
```

Piper uses `dialogue` on the first visit. After a purchase, both rules match, so put `purchases` first.

### Change what an NPC says

Add up to 32 optional `greetings`. The first matching line wins, so put specific lines first. Keep `dialogue` as the fallback. Each greeting needs `text` and at least one requirement.

| Field | When it matches |
| --- | --- |
| `talks` | The player has spoken to this NPC at least this many times before. Opening the conversation counts even if the player cancels. |
| `purchases` | The player has bought at least this many items from this NPC. A failed purchase doesn't count. |
| `unlock` | The player meets the [same requirements as a shop item](Items.md#seasonal-stock-and-unlocks). |

Combine fields to require both. For example, `{ "talks": 1, "unlock": { "seasons": ["Winter"] }, "text": "The pier froze over again." }` only plays in winter after you've met.

The [shared save](Saves.md) keeps a separate count for each character, map, area and NPC. Keep those IDs when you rename a character or change their artwork.

### Sell items

Leave out `stock` for a conversation. For a shopkeeper, list up to 32 different items in the order you want players to see them. Keep names to 42 characters. Use one line of up to 160 characters for `dialogue` and each greeting. Map items allow 48 characters for the name and 420 for the description. Leave out rich text tags.

For a seasonal offer, change the shell entry to `{ "item": "shell", "price": 22, "unlock": { "seasons": ["Summer"] } }`. Piper still sells Sea Glass all year. If the item has [its own requirements](Items.md#seasonal-stock-and-unlocks), those have to pass too. When there's nothing for sale, you can still talk to Piper.

Use the plus and minus buttons to browse the stock. Confirm buys one of the item on screen. Cancel closes the shop. If there's only one item, the game goes straight to the purchase prompt. For a single item you can also put `"item": "glass", "price": 15` directly on the NPC and leave out `stock`.

![Piper selling the second item on her list, a Sunset Shell](Piper-stock.png)

Define local items in the pack's `items` list.

```json
"items": [
  { "id": "glass", "name": "Sea Glass", "description": "A bit of green glass worn smooth by the tide.", "icon": "glass.png", "sell": 6 },
  { "id": "shell", "name": "Sunset Shell", "description": "A ridged pink shell from Starling Key.", "icon": "shell.png", "sell": 9 }
]
```

`price` is what the player pays. `sell` is the item's base resale value. Purchased items go in the regular bag. Keep the pack and item IDs stable once players have saved. Changing either ID breaks the link to the saved item. Back up a save before removing a pack.

To sell an item from a [standalone item pack](Items.md#sell-the-same-item-on-a-map), use its full ID in a stock entry. For example, `"item": "item/example.cloudberry/jam"` uses the same jar the grocery store sells. Set the price for this seller in the same entry. If a player is missing an item pack, the other items stay available.

The game needs the icon even when the player is back in town. Tiles and local sprites load during a visit and unload on return. Restart after changing a PNG. If the tileset can't load when you board, you keep the fare.

## Current limits

- NPCs stay in their own area. They can talk and sell up to 32 items each. They don't have schedules, friendship or romance.
- Trips use the town's player and camera. The clock pauses during a visit. Save data keeps the regular spawn point. Reloading a save ends the trip.
- Finish animal and family walks and dismount before boarding.
- Maps use a single tile layer. The editor doesn't edit maps yet.

## Using a plugin

Reference the 2.4.0 preview of `Wardrobe.dll`. Use `Sniccup.Maps.Destinations` on the game thread. `All` lists the pack IDs. `Current` and `Room` return the active IDs or null outside a visit. `FindItem("sniccup.starling", "glass")` returns the game's Item or null.

```csharp
using BepInEx;
using Sniccup.Maps;

[BepInPlugin("example.island", "Island Notes", "1.0.0")]
[BepInDependency(Sniccup.Wardrobe.Wardrobe.Guid, "2.4.0")]
public class IslandNotes : BaseUnityPlugin
{
    void Awake() { if (Destinations.Ready) Destinations.Talked += OnTalk; }
    void OnDestroy() { Destinations.Talked -= OnTalk; }

    void OnTalk(string pack, string npc)
    {
        if (pack == "sniccup.starling" && Destinations.Room == "shop" && npc == "piper")
            Logger.LogInfo("Talked to Piper");
    }
}
```

`Arrived(pack, area)` fires when you enter the destination or change rooms. `Talked(pack, npc)` fires when the conversation opens, even if the player cancels the purchase. `Purchased(pack, npc, itemId, price)` fires once after a successful map purchase. It gives you the full inventory ID, such as `map/sniccup.starling/shell`, and the amount paid. `Returned(pack)` fires when the visit ends, including a scene change.

To check how often a player has met Piper, use the map, area and NPC IDs. The counts already include the current interaction inside `Talked` and `Purchased`.

```csharp
int talks, purchases;
if (Destinations.TryGetHistory("sniccup.starling", "shop", "piper", out talks, out purchases))
    Logger.LogInfo("Talks " + talks + ", purchases " + purchases);
```

A new character starts at zero. The call returns false if the character hasn't loaded, the NPC doesn't exist or the history can't be read. It works from town too.

`Ready` tells you whether the map hooks and item registration finished. Check `All` for a specific pack. A bad pack gets skipped and the reason goes in `BepInEx/LogOutput.log`.

[Island Notes](../Examples/IslandNotes) tracks how much each character spends at Piper's shop. See [shared saves](Saves.md) to try it.
