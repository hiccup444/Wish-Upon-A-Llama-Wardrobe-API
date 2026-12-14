# Layers and matching outfits

Use **Layers** for draw order, hidden pieces and dyes. Use **NPCs > Add matching piece** for a pair. For larger sets, back sheets, masks or custom animation timing, edit the manifest. The editor includes the extra PNGs when you export. Check those effects in game.

## Put a coat behind the player

Draw the sleeves and front of the coat on your usual sheet. Draw the part that hangs behind the player on a second sheet. Use the same canvas, frame order and offsets for both. Leave everything else transparent.

```json
{
  "id": "coat",
  "name": "Raincoat",
  "type": "Tops",
  "texture": "coat.png",
  "layout": "animated",
  "width": 20,
  "height": 32,
  "layers": {
    "back": "coat-back.png",
    "order": 3,
    "directions": { "up": 1 },
    "dyeMask": "coat-dyes.png"
  }
}
```

All PNGs go beside manifest.json. For the example above each sheet is 160 x 192. The editor uses the main sheet for the shop icon. Include the important details in its first frame.

Leave order out for normal game sorting. Use a number from -9 to 9 to move the main sheet. Negative numbers put it behind the character. Higher numbers draw closer to the viewer. Use different numbers if two pieces overlap. The back sheet always goes behind the character.

Use `down`, `up`, `right` and `left` in directions to change the order for individual views. Down is the front view. Portraits use that view and draw numbered foreground pieces over the regular clothing.

## Fit a hat over hair

To hide all the hair, add `"layers": { "hide": ["HairStyle"] }` to the hat. Taking the hat off brings the hair back. You can hide several slots at once.

To keep the hair below the brim, use a cutout instead.

```json
"layers": {
  "mask": "brim.png",
  "maskSlot": "HairStyle",
  "hide": ["Earrings"]
}
```

Paint the area you want to remove on brim.png. Leave the rest transparent. Use solid pixels with an alpha of at least 50%. Align the mask with the hat. If two masks target the same slot, use a single combined mask instead.

The slot names are HairStyle, Tops, Bottoms, Accessory, Glasses, Earrings and Hat. A piece can't hide or mask its own slot.

NPCs use a single sprite for the original character. Their back sheets, sorting and hidden custom slots work, but you can't cut the hair out of that original sprite. Use a fitted sheet for that character.

## Dye part of a shirt

Use a separate dyeMask PNG. The mask tells Wardrobe which parts of the main sheet to tint.

| Paint the mask | Dye channel |
| --- | --- |
| Red | 0 |
| Green | 1 |
| Blue | 2 |
| Transparent or black | Keep the original color |

Use pale fabric on the main sheet so the shading shows through. The back sheet keeps its original colors. The three channels are available to [plugins](PluginAPI.md#dressing-the-player). For the game's regular color buttons, leave out dyeMask and use `"dyeable": true`. NPCs keep the original colors.

## Animate a piece on its own

For a hat with ears that twitch at a different speed from the character, add a cycle to an animated cosmetic.

```json
"cycle": {
  "poses": ["idle"],
  "frames": [0, 1, 2, 1],
  "milliseconds": [900, 80, 120, 80],
  "loop": true
}
```

Use frames 0 through 6 from each direction's row of three idle and four walking frames. Wardrobe picks the direction for you. Give each step a duration from 16 to 60000 milliseconds, up to 64 steps. Set loop to false to hold the last frame. The other poses use the regular animation.

The pose names are idle, walk, sit and attack. Leaving poses out applies the cycle to idle and walk. The player cycle restarts when the animation clip changes. NPC timing starts when they get dressed.

## Matching NPC sets

Give each piece the same set name in its NPC entry. Here's a complete pack with a matching coat and hat for Andrew.

```json
{
  "id": "example.rain",
  "cosmetics": [
    {
      "id": "coat", "name": "Raincoat", "type": "Tops",
      "texture": "coat.png", "width": 20, "height": 32,
      "npcs": [
        { "characterId": 5, "seasons": ["Spring"], "set": "rain" }
      ]
    },
    {
      "id": "bucket", "name": "Bucket Hat", "type": "Accessory", "slot": "Hat",
      "texture": "bucket.png", "width": 20, "height": 32,
      "shop": "ClothingStoreInventory", "price": 155,
      "npcs": [
        { "characterId": 5, "seasons": ["Spring"], "set": "rain", "y": 1 }
      ]
    }
  ]
}
```

Both sheets in this example use four views, 20 x 128 each. The player gets the coat for free and can buy the hat. Andrew wears both in spring regardless of what you own.

Use the same seasons on each piece and only one piece per slot. Set names belong to the pack and character. Andrew and Mei can both have a rain set with different pieces. An NPC can wear the same item as part of a set while another NPC wears it on its own.

Each day Wardrobe picks one eligible set for that NPC. Loose pieces can fill the remaining slots. A reload on the same day gives the same result with the same packs. Leave set out to keep the usual independent picks.
