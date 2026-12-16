# Animal traits from C#

Use the Wardrobe Editor for a regular animal pack. It writes `animals.json` and copies your artwork. You only need a plugin for things like pairing traits, adding your own rules to breeding, or reading traits from another mod.

## Build Bluebell Rabbits

[BluebellRabbits.cs](../Examples/BluebellRabbits/BluebellRabbits.cs) adds a blue coat to rabbits. If a rabbit rolls that coat, it gets matching ears unless another trait already fills that slot. The game handles breeding, prices and adoption requests.

1. Install [BepInEx 5](https://www.nexusmods.com/wishuponallama/mods/1?tab=files) and [Wardrobe API 2.2.0 or later](https://www.nexusmods.com/wishuponallama/mods/3?tab=files).
2. Open PowerShell in [Examples/BluebellRabbits](../Examples/BluebellRabbits). Run the command below with your game's install path.
3. Copy `BluebellRabbits.dll` to `BepInEx\plugins\BluebellRabbits` and start the game.
4. Look for `Bluebell chance in the wild` in `BepInEx\LogOutput.log`. It's 4% without other rabbit packs. The example also logs each Bluebell rabbit and adoption request it sees.

```powershell
.\Build.ps1 -Game "C:\Program Files (x86)\Steam\steamapps\common\Wish Upon A Llama"
```

If you moved the API, pass `-Wardrobe` with the full path to Wardrobe.dll. The script uses the Windows .NET Framework C# compiler. For your own project, reference BepInEx.dll, Wardrobe.dll, Assembly-CSharp.dll, UnityEngine.dll and UnityEngine.CoreModule.dll. The last three are in `Wish Upon A Llama_Data\Managed`. Keep those references out of your release ZIP.

## Register a trait

The [trait fields](AnimalTraits.md) are the same ones the editor writes to `animals.json`. Register your pack at startup. Restart the game to change definitions. Changing a trait on a live animal can leave its saved breed or appearance out of date.

Use `using Sniccup.Wardrobe;` and put `[BepInDependency(Wardrobe.Guid, "2.2.0")]` on your plugin. Register in `Awake` on the game thread. Use a stable lowercase pack ID and trait ID. Saves refer to the combination, e.g. `example.bluebell/coat`. Changing either ID makes it a different trait.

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
| `GetTrait(key)`, `GetAnimalPack(id)` | A copy of the definition, or null. |
| `GetTraitChances(key)` | Effective percentages and value, or null for an unknown trait or pending game data. |
| `AnimalTraits(animal)` | All custom trait keys on this animal. |
| `HasTrait(animal, key)` | Checks one trait without copying the list. |
| `GetTraitInSlot(animal, "horns")` | The current key or null. |
| `RequestedTrait(request)` | The requested custom key or null. |
| `MatchesRequestedTrait(animal, request)` | True if the request has a custom trait and the animal has it. The game still checks its other requirements. |

Use `Wardrobe.Events.PacksLoaded` to read the catalog after startup registration. If `Wardrobe.Events.Ready` is already true, read it directly. Legendary star odds depend on the game's color tables. If the result is still null, try again when you enter the world.

`GetTrait` gives you the base percentages. `GetTraitChances` gives you a snapshot of `Shop`, `Wild`, `Mutation`, `Request`, `NamedRequest` and `Value`. A chance of 4 means 4%. Read it again after a settings change. The snapshot covers the built-in rolls before plugins make changes.

Shop, wild and mutations each share a separate 20% pool per species by default. Higher individual chances raise the pool. Larger totals scale proportionally. A slot with a 100% entry rolls separately. Only one trait wins each slot.

Inheritance uses `oneParent` and `bothParents` first. The Legendary star preset uses the game's parent colors instead. Mutations roll for free slots. A random adoption request can ask for one custom trait. Named breeds skip custom colors. Give a trait a way to appear through shop, wild or mutation rolls if you want random requests for it.

## Change a roll or listen for the result

Subscribe on `Wardrobe.Events` and unsubscribe in `OnDestroy`. The example shows all three hooks.

- `RollingTraits(TraitRoll roll)` runs after the normal trait rolls for a supported species. Use `roll.Species`, `roll.Source`, `roll.Keys`, `roll.InSlot(slot)` and `roll.ParentCount(key)` to decide what to change. Sources are `Shop`, `Wild` and `Offspring`. The breeding confirmation preview doesn't trigger this event.
- `AnimalGenerated(Animal animal, AnimalSource source)` runs after the final breed and price are set, including rolls that leave the animal without custom traits. Offspring are reported when generated, before birth.
- `TraitRequested(AdoptionRequest request, string key)` runs when the game generates a request with a custom trait. A generated request may be discarded before it reaches the board.

`roll.TrySet(key)` keeps an occupied slot intact. Use `roll.TrySet(key, replace: true)` to take it over deliberately. Unknown keys and traits for other species return false. `roll.Remove(key)` removes that exact trait. Changes only apply to the animal being generated.

Handlers run in subscription order. A failing roll handler loses its own edits and the next handler still runs. Finish your edits inside the callback. Treat the animal and request in the other events as read-only. Keep IDs if you need them later. Registration inside wardrobe callbacks is blocked.
