# Animal traits, clothing and patterns from C#

Register traits and pattern replacements in `Awake` on the game thread. For a pack without a plugin, see [animals.json](AnimalTraits.md) or the [editor guide](../Creator%20Kit/Animals.md).

| Example | What it covers | Minimum API |
| --- | --- | --- |
| [Bluebell Rabbits](#build-bluebell-rabbits) | Pair a coat with an ear color and listen for adoption requests. | 2.2.0 |
| [Sunset Sheep](#sunset-sheep) | Vary the coat by animal and animate a separate PNG. | 2.3.0 |
| [Horse Blaze](#replace-a-pattern) | Replace the horse's face marking and check which pack supplies it. | 2.4.0 |
| [Dress a rabbit](#animal-clothing) | Register a shop item and dye it on one animal. | 2.5.0 |
| [Butterscotch](#breeding-pairs) | Add a result for two parents and read the chance per baby. | 2.5.0 |
| [Edit an existing animal](#edit-an-existing-animal) | Change traits after an animal joins the farm. | 2.5.0 |

## Llama Multiplayer

Register animal packs and call `AddBreedingPair` before hosting or joining a farm. Llama Multiplayer checks artwork and breeding rules when you connect. Registration returns `false` with an error during a session.

Call the equip and trait methods on the player making the change. The host saves the result on the animal. Purchases unlock a piece for the farm. Dyes stay with the individual animal.

`AnimalOutfitChanged`, `AnimalTraitsChanged` and `AnimalClothingUnlocked` also fire for changes received from another player. Read the current state in your callback. A local purchase can still be refused if another player spent the money first.

## Animal clothing

Use `[BepInDependency(Wardrobe.Guid, "2.5.0")]` and import `Sniccup.Wardrobe`. Only the runtime is required. Here's the [Rose Kerchief](../Creator%20Kit/Rabbit%20Tailor/kerchief.png) from Rabbit Tailor. Put the PNG beside your DLL and register it in `Awake`.

```csharp
var frames = new System.Collections.Generic.Dictionary<string, int>();
for (int i = 0; i < 24; i++)
    if (i != 13) frames["Body_" + i] = i;
frames["Rabbit Sleep (3)_0"] = 24;
frames["Rabbit Sleep (3)_1"] = 25;

var art = new Trait {
    id = "kerchief", name = "Rose Kerchief", species = "Rabbit",
    texture = "kerchief.png", columns = 6, rows = 5, frames = frames
};
var item = new AnimalClothing {
    slot = "Neck", shop = "ClothingStoreInventory", price = 120, dyeable = true
};
string error;
var folder = System.IO.Path.GetDirectoryName(Info.Location);
if (!Wardrobe.RegisterAnimalClothing("example.tailor", "Rabbit Tailor", art, item, folder, out error))
    Logger.LogWarning(error);
```

The rabbit guide leaves cell 13 blank. For other animals, use the sprite names and cells from their own `Frames.txt`. You can also set `Trait.clothing` and pass the entry to `RegisterAnimalPack`. Leave out the shop and price for a free item.

Once the player owns the piece, pass the farm's current `Animal` to equip it. The dye is optional. Omitting it restores the PNG colors.

```csharp
const string key = "example.tailor/kerchief";
string error;
if (Wardrobe.IsAnimalClothingUnlocked(key) &&
    !Wardrobe.TryEquipAnimalClothing(animal, key, out error, "#58D3DF"))
    Logger.LogWarning(error);
```

| Method on `Wardrobe` | Result |
| --- | --- |
| `GetAnimalClothingSlots()` | Slot names in draw order. |
| `GetAllAnimalClothing("Rabbit", "Neck")` | Sorted item keys. Both filters are optional. |
| `GetAnimalClothing(key)` | A copy of the artwork and its `clothing` settings, or null. |
| `GetAnimalOutfit(animal)` | Equipped items with `Key`, `Slot` and `Dye` (`#RRGGBB` or null). |
| `IsAnimalClothingUnlocked(key)` | True for free items and ones this farm owns. |
| `UnlockAnimalClothing(key)` | Grants a shop item to the farm as a reward without charging the player. Returns true for a new unlock. |
| `TryRemoveAnimalClothing(animal, "Neck", out error)` | Takes off the item in that slot. The farm keeps it. |

Listen for `Wardrobe.Events.AnimalClothingUnlocked` (`string key`) and `Wardrobe.Events.AnimalOutfitChanged` (`Animal`). Clothes have a separate catalog from `GetAllTraits`.

## Breeding pairs

Put the pair on the result trait. This coat has a 35% chance per baby when one rabbit has a Peach body and the other has a Cream body.

```csharp
var coat = new Trait {
    id = "butterscotch", name = "Butterscotch", species = "Rabbit",
    part = "body", color = "#F4B660", value = 10,
    combinations = new[] {
        new BreedingPair { first = "body:10", second = "body:9", chance = 35 }
    }
};
string error;
if (!Wardrobe.RegisterTrait("example.coats", "Rabbit Coats", coat, null, out error))
    Logger.LogWarning(error);
```

For a custom parent, use its local ID or the full `pack/trait` key. Register related traits together with `RegisterAnimalPack` to reference entries later in the same pack. For another plugin's traits, wait until they're registered. If you're listening to `Wardrobe.Events.PacksLoaded`, call `AddBreedingPair` on the next frame. Registration is blocked inside the callback.

To add a pair to an existing result, use `AddBreedingPair`. This example also lets two Peach rabbits produce Butterscotch.

```csharp
var pair = new BreedingPair { first = "body:10", second = "body:10", chance = 5 };
string error;
if (!Wardrobe.AddBreedingPair("example.coats/butterscotch", pair, out error))
    Logger.LogWarning(error);
```

`Wardrobe.GetCombinationChances(mother, father)` returns effective percentages keyed by the full trait key, e.g. `example.coats/butterscotch`. Unmatched results are absent. It doesn't roll a baby or include ordinary inheritance, mutation or a plugin's changes to the roll. See [how pairs compete](AnimalTraits.md#breeding-pairs).

## Edit an existing animal

Use the current `Animal` from `curAnimals.animalDict` after the animal joins the farm. A shop preview, boarded animal, unborn baby or copy from an earlier save won't work. Run edits on the game thread, outside Wardrobe callbacks.

```csharp
string error;
if (!Wardrobe.TrySetAnimalTrait(animal, "example.coats/butterscotch", out error, replace: true))
    Logger.LogWarning(error);
```

- `TrySetAnimalTrait` keeps other slots. It returns false if another trait uses that slot unless you pass `replace: true`.
- `TryRemoveAnimalTrait(animal, key, out error)` removes one custom trait. Removing a color reveals the underlying vanilla color.
- `TrySetAnimalTraits(animal, keys, out error)` replaces the whole list of custom traits. It validates all keys before applying any. Pass `new string[0]` to clear the list.

An edit refreshes the animal's appearance and recalculates its breed and price. The breed book keeps its original example. Existing offspring keep their traits. The next game save includes the edit. Listen for `Wardrobe.Events.AnimalTraitsChanged` (`Animal`) to refresh your own UI. Schedule any follow-up edit for a later frame.

## Replace a pattern

[`Wardrobe.ReplacePattern`](../Source/Patterns.cs) changes the artwork on animals that already have the marking. The game still uses the animal's own color. Breeding, prices and adoption requests stay the same.

Use the [plugin references](#build-bluebell-rabbits) with Wardrobe API 2.4.0 or later. Put [Blaze.png](../Creator%20Kit/Horse%20Blaze/Blaze.png) beside your DLL. This example maps the three body sprites from the front idle animation. Unmapped poses keep the original artwork.

```csharp
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Sniccup.Wardrobe;

[BepInPlugin("example.horseblaze", "Horse Blaze", "1.0.0")]
[BepInDependency(Wardrobe.Guid, "2.4.0")]
public sealed class HorseBlaze : BaseUnityPlugin
{
    void Awake()
    {
        var folder = Path.GetDirectoryName(Info.Location);
        var blaze = new Trait {
            id = "horse-blaze", name = "Horse Blaze", species = "Horse",
            texture = "Blaze.png", width = 64, height = 48, columns = 8, rows = 6,
            frames = new Dictionary<string, int> {
                { "Horse_19", 19 }, { "Horse_20", 20 }, { "Horse_21", 21 }
            }
        };

        string error;
        if (!Wardrobe.ReplacePattern("meadow-blazes", "Meadow Blazes", "face", blaze, folder, out error))
            Logger.LogWarning(error);
    }
}
```

Pass the part as the third argument. Wardrobe sets `replace` on a copy of your artwork. Leave `Trait.part` and the trait stats at their defaults. To limit the blaze to Dutch horses, set `blaze.breed = "Dutch";` before registering. Leave `breed` null for all breeds.

### Use all 43 poses

Copy [animals.json](../Creator%20Kit/Horse%20Blaze/animals.json) beside the DLL and PNG. Reference `Newtonsoft.Json.dll` from the game's `Managed` folder. Replace just the `var blaze = new Trait { ... };` block with these two lines.

```csharp
var json = File.ReadAllText(Path.Combine(folder, "animals.json"));
var blaze = Newtonsoft.Json.JsonConvert.DeserializeObject<AnimalPack>(json).traits[0];
```

Keep the plugin folder outside `WardrobePacks`. Installing the example there as well registers the same face twice and disables both replacements.

For a pack with several entries, set `Trait.replace` on each replacement and call `Wardrobe.RegisterAnimalPack(pack, folder, out error)` once. A mixed pack can load even if a conflict disables one of its replacements.

### Look up a replacement

`ReplacePattern` returns false and sets `error` if registration fails. A later pack can still conflict with a successful registration. Check the active key in `Wardrobe.Events.PacksLoaded`, or directly if `Wardrobe.Events.Ready` is true. Registration inside the callback is blocked.

| Method | Result |
| --- | --- |
| `Wardrobe.GetPatternParts("Horse")` | Part names supported by this species. |
| `Wardrobe.GetPatternBreeds("Horse", "face")` | Breed names for this part, including `Generic`. Query once the game's breed list has loaded. |
| `Wardrobe.GetPatternReplacement("Horse", "face", "Dutch")` | Active key for Dutch horses, including a match for all breeds. Returns null if none applies. |
| `Wardrobe.GetPatternReplacement("Horse", "face")` | Only a replacement that applies to all breeds. |

For a specific horse, call `Wardrobe.GetPatternReplacement("Horse", "face", animal.breed)`. The example returns `meadow-blazes/horse-blaze`. Use `Wardrobe.GetAnimalPack("meadow-blazes")` to read its definition. `GetTrait`, `GetAllTraits` and `IsTraitRegistered` only cover traits an animal can carry.

`TryGetTraitFrame` also accepts replacement keys. With the full sheet, `Horse_14|HorseFace_12` uses cell 14 and `Horse_14|HorseFace_13` uses cell 10. Pass the [full pose key](AnimalTraits.md#match-a-pose) when the face changes independently of the body.

If two replacements overlap, Wardrobe restores the original pattern and logs both entries in `BepInEx/LogOutput.log`. Separate replacements for Dutch and Masked horses can coexist. An all-breeds face overlaps both.

## Build Bluebell Rabbits

[BluebellRabbits.cs](../Examples/BluebellRabbits/BluebellRabbits.cs) adds a blue coat to rabbits. If a rabbit rolls that coat, it gets matching ears unless another trait already fills that slot. The game handles breeding, prices and adoption requests.

1. Install [BepInEx 5](https://www.nexusmods.com/wishuponallama/mods/1?tab=files) and [Wardrobe API](https://www.nexusmods.com/wishuponallama/mods/3?tab=files).
2. Open PowerShell in [Examples/BluebellRabbits](../Examples/BluebellRabbits). Run the command below with your game's install path.
3. Copy `BluebellRabbits.dll` to `BepInEx\plugins\BluebellRabbits` and start the game.
4. Look for `Bluebell chance in the wild` in `BepInEx\LogOutput.log`. It's 4% without other rabbit packs. The example also logs each Bluebell rabbit and adoption request it sees.

```powershell
.\Build.ps1 -Game "C:\Program Files (x86)\Steam\steamapps\common\Wish Upon A Llama"
```

If you moved the API, pass `-Wardrobe` with the full path to Wardrobe.dll. The script uses the Windows .NET Framework C# compiler. For your own project, reference BepInEx.dll, Wardrobe.dll, Assembly-CSharp.dll, UnityEngine.dll and UnityEngine.CoreModule.dll. The last three are in `Wish Upon A Llama_Data\Managed`. Keep those references out of your release ZIP.

## Sunset Sheep

[Sunset Sheep](../Examples/SunsetSheep) adds a three-color coat and six frames of moving fireflies. Use Wardrobe API 2.3.0 or later. Run the [build command above](#build-bluebell-rabbits) from the [SunsetSheep folder](../Examples/SunsetSheep). Put `SunsetSheep.dll` and `Fireflies.png` together in `BepInEx\plugins\SunsetSheep`.

I register both traits in one pack. The coat can roll in the wild or the shop. When it rolls, `AddFireflies` fills the fireflies slot if it's free. The lights have no rolls of their own.

### Read an animal's colors

```csharp
var coat = Wardrobe.GetCoat(animal, "eyes");
if (coat != null)
    Logger.LogInfo(coat.Key + "   " + string.Join(" / ", coat.Colors));
```

`GetCoat(animal, part)` returns the custom color applied to that part, or null for a vanilla color, an unknown part or a missing animal. Leave out `part` for the body. Use `body`, `ears`, `back`, `legs`, `eyes`, `face`, `tail`, `star` or `dots`. A whole coat can cover a part even if the animal doesn't draw that layer in the current pose.

- `Key` is the pack and trait ID. `WholeCoat` tells you whether it covers the other colors.
- `Colors` is a copy in this animal's top-to-bottom order. A solid color has one entry. `Variation` starts at zero.
- `Shade` is the brightness multiplier for the part. For example, the eyes use a darker tint on a whole coat. The sprite still supplies its own shading.

Use `GetTraitInSlot(animal, "color.eyes")` for the underlying eye trait key. A whole coat can hide that color, but it still counts toward inheritance, requests and price.

### Find a frame on the PNG

Use the body sprite name from the exported `Frames.txt` and the ID of the individual animal. You can also preview a trait before the animal has it.

```csharp
TraitFrame frame;
if (Wardrobe.TryGetTraitFrame("example.sunset/fireflies", "Sheep sleep_0",
    animal.id, UnityEngine.Time.timeAsDouble, out frame))
{
    Logger.LogInfo("Cell " + frame.Cell + " at " + frame.Column + ", " + frame.Row);
}
```

Pass game time in seconds for the world and `Time.unscaledTimeAsDouble` for portraits. The animal ID sets the starting grid. The loop keeps running when the animal turns.

`Grid`, `Cell`, `Column` and `Row` start at zero. `Cell` is the index across the full PNG from the top left. `OffsetX` and `OffsetY` include the pose adjustment. Positive Y moves the art up. The call returns false for a color, an unknown key, a hidden pose or an invalid time.

For example, with two columns, six rows and three stacked grids, each grid has four cells. Mapping a pose to cell 1 cycles through cells 1, 5 and 9. See [sheet layout and color options](AnimalTraits.md#color-or-artwork).

## Register a trait

The [trait fields](AnimalTraits.md) are the same ones the editor writes to `animals.json`. Register your pack at startup. Restart the game to change definitions. To change which traits an animal has during play, use the [editing methods](#edit-an-existing-animal).

Import `Sniccup.Wardrobe` and declare the minimum API version your plugin uses. For pattern replacements, use `[BepInDependency(Wardrobe.Guid, "2.4.0")]`. Keep the pack and trait IDs stable. Saves refer to the combination, e.g. `example.bluebell/coat`.

```csharp
var spots = new Trait {
    id = "spots", name = "Freckles", species = "Rabbit", slot = "freckles",
    texture = "freckles.png", width = 32, height = 32, columns = 1, rows = 1,
    frames = new System.Collections.Generic.Dictionary<string,int> { { "*", 0 } },
    rarity = "Rare", value = 15, wild = 2, shop = 1, request = 1
};

string error;
var folder = System.IO.Path.GetDirectoryName(Info.Location);
if (!Wardrobe.RegisterTrait("example.markings", "Rabbit Markings", spots, folder, out error))
    Logger.LogWarning(error);
```

That example uses a single 32 x 32 PNG beside your DLL. `*` uses the same cell for every pose. For an animated marking, use the body sprite names from the editor's exported Frames.txt. Cell numbers start at zero and run across each row. Use `x` and `y` for the whole sheet and `offsets` for individual poses.

For a color, use `part` and `color` instead of a PNG. Parts are `body`, `ears`, `legs`, `back` and `eyes` where the animal supports them. The API assigns the slot, e.g. `color.ears`. Colors replace the original part's value. Extra markings add to it.

For multiple traits, pass an `AnimalPack` to `RegisterAnimalPack(pack, folder, out error)`. Pass null for the folder if the pack only adds colors. The API checks the whole batch before adding anything. It copies your definitions, so later edits to them won't change registered traits. Register a given key through code or JSON once per session.

## Look up traits

Call these on `Wardrobe` from the game thread. Catalog queries include both plugin and JSON packs.

| Method | Result |
| --- | --- |
| `GetAllTraits("Rabbit", "color.body")` | Sorted keys. Both filters are optional. |
| `IsTraitRegistered(key)` | Whether this key exists. |
| `GetTrait(key)` | A copy of a trait, or null. For a replacement, use [GetPatternReplacement](#look-up-a-replacement). |
| `GetAnimalPack(id)` | Copies of the pack's traits, clothing and active pattern replacements, or null if none remain. |
| `GetTraitChances(key)` | Effective percentages and value, or null for an unknown trait or pending game data. |
| `AnimalTraits(animal)` | All custom trait keys on this animal. |
| `HasTrait(animal, key)` | Checks one trait without copying the list. |
| `GetTraitInSlot(animal, "horns")` | The current key or null. |
| `GetCoat(animal, part)` | [Custom color and shade](#read-an-animals-colors) for a part. |
| `TryGetTraitFrame(key, bodySprite, animalId, seconds, out frame)` | [PNG cell and offsets](#find-a-frame-on-the-png) for a layer, clothing or replacement. |
| `RequestedTrait(request)` | The requested custom key or null. |
| `MatchesRequestedTrait(animal, request)` | True if the request has a custom trait and the animal has it. The game still checks its other requirements. |

Use `Wardrobe.Events.PacksLoaded` to read the catalog after startup registration. If `Wardrobe.Events.Ready` is already true, read it directly. Legendary star odds depend on the game's color tables. If the result is still null, try again when you enter the world.

`GetTrait` gives you the base percentages. `GetTraitChances` gives you a snapshot of `Shop`, `Wild`, `Mutation`, `Request`, `NamedRequest` and `Value`. A chance of 4 means 4%. Read it again after a settings change. The snapshot covers the built-in rolls before plugins make changes.

Shop, wild and mutations each share a separate 20% pool per species by default. Higher individual chances raise the pool. Larger totals scale proportionally. A slot with a 100% entry rolls separately. Only one trait wins each slot.

Inheritance uses `oneParent` and `bothParents` first. The Legendary star preset uses the game's parent colors instead. Breeding pairs roll next. Mutations roll for free slots. A random adoption request can ask for one custom trait. Named breeds skip custom colors. Give a trait a way to appear through shop, wild or mutation rolls if you want random requests for it.

## Change a roll or listen for the result

Subscribe on `Wardrobe.Events` and unsubscribe in `OnDestroy`. Bluebell Rabbits uses all three hooks.

- `RollingTraits(TraitRoll roll)` runs after the normal trait rolls for a supported species. Use `roll.Species`, `roll.Source`, `roll.Keys`, `roll.InSlot(slot)` and `roll.ParentCount(key)` to decide what to change. Sources are `Shop`, `Wild` and `Offspring`. The breeding confirmation preview doesn't trigger this event.
- `AnimalGenerated(Animal animal, AnimalSource source)` runs after the final breed and price are set, including rolls that leave the animal without custom traits. Offspring are reported before birth. The game can discard or recolor wild candidates, so don't count these events as animals acquired.
- `TraitRequested(AdoptionRequest request, string key)` runs when the game generates a request with a custom trait. A generated request may be discarded before it reaches the board.

`roll.TrySet(key)` keeps an occupied slot intact. Use `roll.TrySet(key, replace: true)` to take it over deliberately. Unknown keys and traits for other species return false. `roll.Remove(key)` removes that exact trait. Changes only apply to the animal being generated.

Handlers run in subscription order. A failing roll handler loses its own edits and the next handler still runs. Finish your edits inside the callback. Treat the animal and request in the other events as read-only. Keep IDs if you need them later. Registration inside wardrobe callbacks is blocked.
