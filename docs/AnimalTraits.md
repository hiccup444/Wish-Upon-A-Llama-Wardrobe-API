# Animal pack reference

Wardrobe Editor writes `animals.json` for you. Follow the [drawing guide](../Creator%20Kit/Animals.md) to make a pack without editing it. For a plugin, see the [C# API](AnimalAPI.md).

[Colors and extra layers](#color-or-artwork) | [Replace a pattern](#replace-a-pattern) | [Price and rarity](#price-and-rarity) | [Chances](#percentages)

## A complete color pack

Place this file at `BepInEx/plugins/WardrobePacks/Orchard Rabbits/animals.json` and restart the game. This [example](../Creator%20Kit/Orchard%20Rabbits/animals.json) needs no artwork.

```json
{
  "id": "orchard-rabbits",
  "name": "Orchard Rabbits",
  "traits": [
    {
      "id": "bluebell",
      "name": "Bluebell",
      "species": "Rabbit",
      "part": "body",
      "color": "#909ADB",
      "rarity": "Rare",
      "value": 75,
      "shop": 1,
      "wild": 4,
      "mutation": 0,
      "oneParent": 50,
      "bothParents": 100,
      "request": 2
    }
  ]
}
```

## IDs and species

- A pack has an `id`, a `name` and a `traits` array. Each trait needs its own `id`, `name` and `species`. Use one or more traits. Keep the file under 256 KiB and use only the documented fields.
- The saved key is `orchard-rabbits/bluebell`. Keep both IDs stable. Use 1 to 64 lowercase letters, digits, dots, underscores or hyphens. Start with a letter or digit and leave off any final dot. Artwork slots follow the same rules.
- Display names can change. Keep them on one line, 1 to 36 characters, without angle brackets.
- Use the exact spelling of a species below.

`Axolotl`, `Capybara`, `Cow`, `Deer`, `Duck`, `Fish`, `Frog`, `Goose`, `GuineaPig`, `Hedgehog`, `Horse`, `Llama`, `Pig`, `Rabbit`, `Sheep`, `Squirrel`.

## Color or artwork

For a **color**, use `color` in `#RRGGBB` format and a `part` of `body`, `ears`, `eyes`, `legs` or `back`. Duck, Goose, Frog and Fish don't use ears. The API supplies a slot such as `color.body`. Omit `texture`.

For a **blend**, replace `color` with `colors`, an array of 2 to 8 hex colors in top-to-bottom order. This requires 2.3.0 or later.

```json
{
  "id": "sunset",
  "name": "Sunset",
  "species": "Sheep",
  "part": "body",
  "colors": ["#F5A6C4", "#FFC875", "#A2ABF7"],
  "wholeCoat": true,
  "varyColors": true,
  "rarity": "Rare",
  "value": 75,
  "shop": 1,
  "wild": 1,
  "request": 2
}
```

- `wholeCoat` requires `part` set to `body`. The blend covers the animal's other colors without changing their saved values. It takes the body slot and replaces the body price once. Extra artwork keeps its own colors. A covered custom color still counts toward price, inheritance and requests.
- `varyColors` changes the starting shade and direction using the animal's ID. An offspring can inherit the trait with a different order. Any order satisfies the same request.
- Both flags default to false. If a blend is missing, the game looks for a vanilla replacement of similar rarity using the middle shade in the saved definition. With an even number of colors it uses the second of the middle two. The animal's variation doesn't change that fallback.

For an **extra layer**, omit `color`, `colors` and `part`. See [Jackalope](../Creator%20Kit/Jackalope/animals.json) for a complete animated layer.

| Field | Meaning |
| --- | --- |
| `slot` | A name such as `horns`. Only one trait can occupy a slot across all packs. The `color.` prefix is reserved. |
| `texture` | PNG filename beside the JSON, no directory. Up to 2 MiB and 2048 pixels per side. |
| `width`, `height` | Cell size in pixels, 1 to 256 each. Both default to 32. |
| `columns`, `rows` | Grid dimensions, 1 to 64 each. Both default to 1. The PNG must match the grid. |
| `loop`, `fps` | Optional in 2.3.0 and later. Stack 2 to 64 equal grids vertically. Set `loop` to the number of grids, `rows` to the total row count and `fps` to 1 through 24. Map cells in the first grid. Leave both fields out for ordinary sheets. |
| `frames` | Map at least one body sprite name to a cell index. Count from zero, across each row starting at the top left. `{"*": 0}` uses cell zero for every pose. Unmapped poses hide the layer unless there's a `*` fallback. |
| `x`, `y` | Whole layer offset in pixels. Both default to zero. |
| `offsets` | Extra offsets by body sprite, e.g. `{"Body_19": {"x": 1, "y": 0}}`. Each offset accepts integers from -256 to 256. |

Look up sprite names in the exported `Frames.txt`. The editor numbers cells from 1. For example, the first idle pose on the rabbit uses cell 20, so the entry is `"Body_19": 19`. Poses that reuse this sprite share its cell and offset.

## Replace a pattern

Wardrobe API 2.4.0 lets you redraw an existing part. [Horse Blaze](../Creator%20Kit/Horse%20Blaze/animals.json) uses all 43 face poses. This shorter pack uses the same [Blaze.png](../Creator%20Kit/Horse%20Blaze/Blaze.png) for three front idle poses.

```json
{
  "id": "meadow-blazes",
  "name": "Meadow Blazes",
  "traits": [
    {
      "id": "horse-blaze",
      "name": "Horse Blaze",
      "species": "Horse",
      "replace": "face",
      "texture": "Blaze.png",
      "width": 64, "height": 48,
      "columns": 8, "rows": 6,
      "frames": { "Horse_19": 19, "Horse_20": 20, "Horse_21": 21 }
    }
  ]
}
```

- `replace` selects the original part. Use `face`, `dots` (or `spots`), `star`, `back`, `tail`, `legs`, `ears`, `eyes` or `body` where the species supports it.
- Omit `breed` for all breeds. Add `"breed": "Dutch"` to limit this example to Dutch horses. Use `"Generic"` for animals without a named breed.
- Draw in white with gray shading. The game tints the artwork with the animal's existing color. An invisible marking stays invisible.
- Leave out `slot`, `part`, color fields and trait stats. Replacements don't roll or change the animal's value.

### Match a pose

Use the keys in `Frames.txt` from the [guide for the part you're replacing](../Creator%20Kit/Animals.md#replace-a-pattern). A face can change while the body stays on the same frame. For example, `Horse_14|HorseFace_12` and `Horse_14|HorseFace_13` use different drawings.

Wardrobe checks the exact pair first, then the body name, then `*`. Map a pose to `-1` to keep the original even with a wildcard. Unmapped poses also keep the original. A transparent cell hides the marking. At least one matching pose must point to a cell on the sheet.

Use the same pose keys in `offsets`. The editor counts cells from 1, so cell 20 is index 19 in JSON and C#.

Two packs can replace the same part on different breeds. If their breeds overlap, Wardrobe disables both replacements and logs the conflict. See [replacing a pattern from C#](AnimalAPI.md#replace-a-pattern).

## Price and rarity

`rarity` defaults to `Common`. Other choices are `Uncommon`, `Rare`, `Epic`, `Legendary` and `Mystical`. Mystical uses Legendary rank. Set `value` to an integer from 0 to 1000. It defaults to 0. Colors replace the original part's value and artwork adds to the total before the breed multiplier.

To use the star preset, pair `"rarity": "Mystical"` with `"benchmark": "legendaryStar"` to follow the game's highest value Legendary star marking. This preset handles value, appearance, inheritance, mutation and request odds. Omit `benchmark` to use your own numbers. Rarity alone doesn't set them.

## Percentages

Use 0 to 100. A value of 4 means 4%.

| Field | Default | When it rolls |
| --- | ---: | --- |
| `shop` | 0 | New shop animal |
| `wild` | 0 | New wild animal |
| `oneParent` | 50 | One parent has the trait |
| `bothParents` | 100 | Both parents have the trait |
| `mutation` | 0 | A free slot after inheritance |
| `request` | 0 | A random adoption request for this species |

**Trait budget** applies separately to shop, wild and mutation rolls per species. **Request budget** controls requests. Both settings default to 20%. A higher individual chance raises that pool. If the total exceeds the pool, chances scale proportionally. A slot with a 100% entry rolls separately for encounters and mutations. Its traits still compete for the slot.

A request can ask for one custom trait even if the player has never owned it. Traits with no shop, wild or mutation chance are excluded. Named breeds skip custom colors. The [C# API](AnimalAPI.md#look-up-traits) reports both request chances.

## Updating a pack

Keep the IDs when replacing artwork or changing a label. Restart to load changes. Removing a pattern replacement restores the original artwork.

Back up your save before retiring a trait. If you continue past a missing pack warning, missing artwork traits are removed and missing colors use a vanilla match by rarity and shade. Saving keeps the replacements.
