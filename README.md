# Wardrobe API

**To add a cosmetic, all you need is a PNG and a `manifest.json` file.** You don't need to write a BepInEx plugin or compile a DLL.

When Wish Upon A Llama starts, Wardrobe API reads each pack in `BepInEx/plugins/WardrobePacks` and registers the cosmetics listed in its manifest. You can list a whole outfit in one manifest. The manifest also handles animation, dyes, shop prices and unlock conditions.

I use [Wardrobe Editor](#make-a-pack) to line up the artwork, write the manifest and export the ZIP. If you prefer to edit JSON yourself, start with the [hat example](#manifest). Either way, the only files you ship are your artwork and the manifest. List Wardrobe API as a requirement for your pack.

[Download on Nexus Mods](https://www.nexusmods.com/wishuponallama/mods/3?tab=files) | [Install](#install) | [Make a pack](#make-a-pack) | [Manifest](#manifest) | [Animation](#animation) | [Shops and unlocks](#shops-and-unlocks) | [Troubleshooting](#troubleshooting) | [Reference](docs/Reference.md) | [Plugin authors](#optional-c-registration-for-plugin-authors) | [Build](#building-wardrobe-api-itself)

![Wardrobe Editor showing one walking frame from four directions](docs/01-Four-views.png)

I used the game's clothing for the editor screenshots. The [Summer templates](Creator%20Kit/Summer) are blank so you can draw your own pieces.

## Install

1. Install [BepInEx 5](https://www.nexusmods.com/wishuponallama/mods/1?tab=files) x64 for Mono in the Windows Steam version of Wish Upon A Llama. The full WUAL Modding Essentials download includes BepInEx 5.4.23.6. Run the game once, then exit.
2. Download [Wardrobe API 1.0.0 from Nexus Mods](https://www.nexusmods.com/wishuponallama/mods/3?tab=files). Extract `WardrobeAPI-1.0.0.zip` beside `Wish Upon A Llama.exe`. The GitHub source ZIP contains the code. If you want to compile it yourself, see [Build](#building-wardrobe-api-itself).
3. For the editor, extract `WardrobeAPIEditor-1.0.0.zip` in the same place. Select **Wardrobe Editor** on the title screen.
4. Keep the [Creator Kit](Creator%20Kit) in your work folder. Players only need BepInEx, Wardrobe API and the packs they want to wear.

```text
Wish Upon A Llama/
  Wish Upon A Llama.exe
  BepInEx/plugins/
    WardrobeAPI/Wardrobe.dll
    WardrobeAPIEditor/WardrobeAPIEditor.dll
    WardrobePacks/
      Wardrobe-example.summer/
        manifest.json
        sunhat.png
```

The tree shows the [handwritten example](#manifest) after export. The editor names the installed folder `Wardrobe-<pack ID>`. Keep one copy of each pack, with `manifest.json` exactly one folder below `WardrobePacks`. Keep your work folder outside the game.

## Make a pack

If you have your own PNG, put it in a new folder. Select **Create New Pack**, choose your artwork, name the pack and first item, then check the type and layout. **Create** writes the manifest beside your PNG.

To start with a blank hat, select `Summer/sunhat.png` in the [Creator Kit](Creator%20Kit/README.md). Select **Create copy** to leave the template and its sample manifest alone.

![Starting a hat pack with the four-view template](docs/11-Create-copy.png)

1. Select **File > Open folder**. Open the new `sunhat.png` in Aseprite.
2. Select **File > Export guides**, then **Open folder**. Paste `Current-item.png` into the template as the bottom layer. Lock it.
3. Draw on a transparent layer above it. The views run down the sheet in front, back, right, left order.
4. Hide the guide and export the full 20 x 128 canvas over your copy of `sunhat.png`. Turn off trimming. Switch back to the game to refresh the preview.
5. Use **Offsets > All** to line up the hat. Select a direction to adjust just that view.
6. Save with Ctrl+S. Use **File > Add Cosmetic** for each additional piece. If the editor copied a PNG into the pack folder, export future changes to that copy.
7. Save the last item and select **Validate**. Fix any errors, then select **File > Export ZIP**. Extract the latest ZIP into the game folder, restart and look for the hat below Other.

Use **Resume** to reopen your last work folder or **Open Pack** to choose another `manifest.json`. Select the item name above the preview to search the pack. **File > Pack details** changes the name, author and version.

Use **File > Artwork** to replace a PNG, fix a missing file or change the type or layout. If you remove an item from a pack, the PNG stays in your folder. **File > Export guides** includes `Current-item.png` for the selected piece, sized and positioned for the sheet you're working on.

For pairing, dyes, shop icons and animation controls, see the [fitting guide](Creator%20Kit/README.md#fitting-your-artwork).

![Previewing a cardigan with a bow and a different dye](docs/02-Layers.png)

## Manifest

If you used the editor, it already created this file with a suggested pack ID and `item` as the first cosmetic ID. Keep your existing IDs when updating a pack.

If you're writing the manifest yourself, put this example in `manifest.json` beside `sunhat.png`. Choose your own pack ID before sharing it.

```json
{
  "id": "example.summer",
  "name": "Summer",
  "author": "Your name",
  "version": "1.0.0",
  "cosmetics": [
    {
      "id": "sunhat",
      "name": "Sun Hat",
      "type": "Accessory",
      "slot": "Hat",
      "texture": "sunhat.png",
      "layout": "directions",
      "width": 20,
      "height": 32,
      "views": { "right": { "x": 1 } }
    }
  ]
}
```

**Keep the pack and item IDs stable once you publish.** The save uses `wardrobe:example.summer/sunhat` to identify this hat. You can change its display name without losing the player's purchase.

| Field | What to use |
| --- | --- |
| `id` | 1 to 64 lowercase letters, digits, dots, underscores or hyphens. Start with a letter or digit. A pack ID can't end in a dot. Pick a unique pack ID and keep item IDs unique within that pack. |
| `name`, `names` | Give each item a display name up to 64 characters. Optional translations use the game's language codes, e.g. `"names": { "fr": "Chapeau de soleil" }`. |
| `type` | `HairStyle`, `Tops`, `Bottoms` or `Accessory`. |
| `slot` | For accessories only. Choose `Glasses`, `Earrings` or `Hat`. Leave it out for Other. |
| `texture` | PNG filename beside the manifest. Multiple items can share a PNG. |
| `width`, `height` | Pixels in one frame. Defaults to 16 x 32. Maximum 64 x 64. |
| `dyeable` | Set to true for the game's tint. Start with pale artwork. Accessories share the Other dye. |
| `sortTop` | Set to true to draw a top or bottom above the other piece. Bottoms win a tie when both use true. |

Field names are case-sensitive. Leave comments out of the JSON. Keep the manifest within 256 KiB and each PNG within 2 MiB.

## Animation

| Layout | Sheet | Example with 16 x 32 frames |
| --- | --- | --- |
| `static` | One frame for every direction | 16 x 32 |
| `directions` (default) | Four frames stacked vertically | 16 x 128 |
| `animated` | Eight columns, six rows | 128 x 192 |

Count from zero across each row, starting at the top left. Each pose uses front, back, right, left order.

| Cells | Contents |
| --- | --- |
| 0 to 27 | Three idle frames, then four walking frames for each direction |
| 28 to 39 | Three seated frames for each direction |
| 40 to 47 | Two attack frames for each direction |

Use the [numbered frame guide](Creator%20Kit/Frame%20guide.svg) to find a frame. For example, cell 18 is the second frame of the right-facing walk.

![Checking cell 18 with the mannequin and onion skinning](docs/03-Animation-offsets.png)

Positive X moves right. Positive Y moves up. Hair and accessories line up with the top of the character frame. Tops and bottoms line up with the feet. Each offset accepts -32 to 32 pixels. Offsets add together.

| Editor | JSON field | Applies to |
| --- | --- | --- |
| All | `x`, `y` | Entire item |
| View | `views` | `down` (front), `up` (back), `right`, `left` |
| Pose | `poses` | `idle`, `walk`, `sit`, `attack` on animated sheets |
| Cell | `frames` | One animated frame, e.g. `"frames": { "18": { "y": 1 } }` |

## Shops and unlocks

Select **Unlocks** to set seasons, year, day, adoptions, lifetime earnings, friendship and story flags. See [the editor guide](Creator%20Kit/README.md#shops-and-unlocks) for a worked example. Use **File > Item details** for the default name, shop description and translations. You can do all of this without editing JSON.

![Spring or summer after two adoptions and five hearts with Declan](docs/07-Unlocks.png)

By default a piece is available immediately. To give your hat the bow's unlock conditions, add these fields to its entry in `cosmetics`.

```json
{
  "shop": "ClothingStoreInventory",
  "price": 175,
  "description": "For long afternoons outside.",
  "iconScale": 0.35,
  "iconOffset": { "x": 0, "y": 11 },
  "unlock": { "seasons": ["Spring", "Summer"], "adoptions": 2, "characterId": 7, "hearts": 5 }
}
```

The hat costs $175 and appears in spring and summer once the player has two adoptions and five hearts with Declan. The player keeps it once purchased. Leave out `shop` and `price` to give it away when the player meets the conditions. Free rewards are checked when opening customization or saving the game.

The first frame supplies the shop icon. Use **Shop** to compare it with an existing item, adjust its price and position, then select **Apply** and **Save**. For jewelry, try `"jewelryBox": "Earrings"`. Ring, Bracelet and Necklace are also available.

See [unlock conditions](docs/Reference.md#shops-and-unlocks), [character IDs](docs/Reference.md#character-ids) and [shop IDs](docs/Reference.md#shop-ids) for the complete lists.

## Troubleshooting

- **The editor shows my item but the game doesn't.** Check that the exported pack is installed. The editor can open files outside the game. Restart after installing a pack. Check the shop, season and unlock requirements.
- **My PNG looks stretched or the wrong frame shows.** Check the size of one frame and the layout under **File > Artwork**. Keep transparent padding when exporting from Aseprite.
- **Export fails.** Save your changes and select Validate. A completely blank sheet or a blank first frame on a shop item blocks export. Select **Show** to jump to a blank frame. Use **Artwork** to reconnect a missing PNG and **Shop** to fix an unavailable seller.
- **I changed the PNG and nothing happened.** Use **File > Open folder** and check the filename shown in the editor. Press Ctrl+R to reload. If the JSON changed too, check your unsaved edits first.
- **I need to move my save.** Copy the Wardrobe folder with your saves from `%USERPROFILE%\AppData\LocalLow\Millionhare Studios\Wish Upon A Llama`. See [wardrobe backups](docs/Reference.md#wardrobe-backups) for recovery details.

When reporting a problem, include the game build, API version, pack ID, item ID and relevant lines from `BepInEx/LogOutput.log`. For animation issues, include the direction, pose and cell number.

## Optional C# registration for plugin authors

Use this if your plugin needs to decide which cosmetics to register at startup. For example, you might choose a different set of items based on a plugin setting. For a regular clothing pack, you can skip this section and the build instructions.

Reference `BepInEx/core/BepInEx.dll`, `BepInEx/plugins/WardrobeAPI/Wardrobe.dll`, and `UnityEngine.dll` and `UnityEngine.CoreModule.dll` from `Wish Upon A Llama_Data/Managed`. Place `sunhat.png` beside your plugin DLL. Use a 20 x 128 PNG for this example.

```csharp
using System.IO;
using BepInEx;
using Sniccup.Wardrobe;

[BepInPlugin("example.summer.plugin", "Summer Hat", "1.0.0")]
[BepInDependency(Wardrobe.Guid)]
public sealed class SummerHat : BaseUnityPlugin
{
    void Awake()
    {
        var hat = new Cosmetic {
            id = "sunhat",
            name = "Sun Hat",
            type = "Accessory",
            slot = "Hat",
            texture = "sunhat.png",
            layout = "directions",
            width = 20,
            height = 32
        };

        string error;
        var folder = Path.GetDirectoryName(Info.Location);
        if (!Wardrobe.Register("example.summer", hat, folder, out error))
            Logger.LogWarning(error);
    }
}
```

Call `Wardrobe.Register(string packId, Cosmetic item, string folder, out string error)` on the game thread in Awake. The dependency loads Wardrobe API first. The method copies the definition and returns true on success. On failure, it returns false and sets `error`. Register each item once through code or a manifest. Installing both versions of this example will give you a duplicate ID.

[Wardrobe.cs](Source/Wardrobe.cs) contains the public types, defaults and registration code. The startup log counts the cosmetics loaded from disk before your plugin runs. A count of zero there is normal if the only item comes from your plugin. Check the return value of `Wardrobe.Register` for your own item. `Wardrobe.Count` includes everything registered so far.

## Building Wardrobe API itself

On Windows, install the game and BepInEx first. The [build script](Source/Build.ps1) uses the 64-bit .NET Framework C# compiler at `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`. It reads the game's managed assemblies and BepInEx core DLLs from your installation.

Open PowerShell in the repository root. Change the path if your Steam library is elsewhere.

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Wish Upon A Llama'
.\Source\Build.ps1 -Game $game
```

Close the game before copying the output. Create the destination folders if needed.

| Output | Destination under the game folder |
| --- | --- |
| `Source/Wardrobe.dll` | `BepInEx/plugins/WardrobeAPI/` |
| `Source/WardrobeAPIEditor.dll` | `BepInEx/plugins/WardrobeAPIEditor/` |

## License

Wardrobe API, Wardrobe Editor and the Creator Kit are available under the [MIT License](LICENSE). The game artwork shown in the screenshots belongs to its respective owners.
