# Wardrobe API 2.5.0

Wardrobe API lets mods add clothing, hairstyles and accessories to Wish Upon A Llama. Townsfolk can change outfits with the seasons. Animal packs can add [clothing](#whats-new-in-250), new traits to breed for or [redraw existing markings](#whats-new-in-240).

**Installing a pack?** Start with [Install](#install). **Making one?** [Wardrobe Editor](#make-a-pack) writes the JSON and exports your ZIP.

![Wardrobe Editor showing a cardigan from the front, back, right and left](docs/01-Four-views.png)

| I want to... | Start here |
| --- | --- |
| Install clothing or animal packs | [Install](#install) |
| Get Horse Blaze, Jackalope or the Developer Kit | [GitHub examples](#github-examples) |
| Redraw an existing animal marking | [Replace a pattern](Creator%20Kit/Animals.md#replace-a-pattern) |
| Make a new coat color or draw a marking | [Animal traits](#animal-traits) and [animal drawing guide](Creator%20Kit/Animals.md) |
| Make an animal outfit | [Animal clothing](Creator%20Kit/Animals.md#animal-clothing) |
| Give two parents a new result | [Breeding pairs](Creator%20Kit/Animals.md#breeding-pairs) |
| Edit an animal I own | [Edit traits](Creator%20Kit/Animals.md#edit-traits) |
| Check breeding and request chances | [Chances](Creator%20Kit/Animals.md#chances) |
| Draw my first piece | [Make a pack](#make-a-pack) or follow the [Creator Kit guide](Creator%20Kit/README.md) |
| Fit an outfit | [Layers](#layers) and [animation](#animation) |
| Give a townsperson a seasonal outfit | [NPC outfits](#npc-outfits) |
| Sell a piece or set a reward | [Shops and unlocks](#shops-and-unlocks) |
| Share a pack | [Check and export](#check-and-export) and [troubleshooting](#troubleshooting) |
| Edit the JSON myself | [Clothing](docs/Reference.md), [layers](docs/Layers.md) or [animals.json](docs/AnimalTraits.md) |
| Write a plugin | [Clothing API](docs/PluginAPI.md), [animal API](docs/AnimalAPI.md) and [build instructions](#building-wardrobe-api-itself) |

## What's new in 2.5.0

**Animal clothing and accessories.** Open **Animal Info > Wardrobe** on an animal you own. Choose an item, pick a dye and select **Apply**. Buy a piece once and any animal of that species on your farm can wear it. Each animal keeps its own outfit and colors. Clothes don't affect breeding or sale prices.

![Clover wearing a Poppy Pin and a dyed Rose Kerchief](docs/Animal-wardrobe.png)

**Breeding pairs.** You can give a trait a chance to appear when the parents have a specific combination of colors or traits. In [Butterscotch Rabbits](Creator%20Kit/Butterscotch%20Rabbits), breeding a Peach rabbit with a Cream one gives each baby a 35% chance of a Butterscotch coat.

**Editing existing animals.** With the editor installed, use **Edit traits** in Animal Info to try a custom trait on an animal you already own. Review the changes before confirming. This updates the animal's breed and value. Existing offspring keep their traits.

Plugin authors can [register clothes](docs/AnimalAPI.md#animal-clothing), [add breeding pairs](docs/AnimalAPI.md#breeding-pairs) and [edit an animal](docs/AnimalAPI.md#edit-an-existing-animal) from C#.

### 2.4.1

Fixed markings showing in portraits but missing on animals already on the farm when a pack loads. Coats and horns now follow the current pose as soon as the animal comes back on screen.

## What's new in 2.4.0

You can now redraw a vanilla animal pattern for one breed or a whole species. The change applies to new animals and ones you already own. Breeding, prices and adoption requests stay the same.

For [Horse Blaze](Creator%20Kit/Animals.md#replace-a-pattern), I replaced the horse's mask with a blaze that uses its existing face color. In the editor, choose **Create animal pack > Replace pattern**. **Show original** lets you compare the two drawings. **Use original** keeps the game's artwork for a single pose.

![Horse Blaze replacing the horse's face marking in Wardrobe Editor](Creator%20Kit/Images/Pattern.png)

*Thanks to meozzarella for the horse marking idea!*

<details>
<summary>Earlier releases</summary>

### 2.3.3

Fixed an error in 2.3.2 that could disable custom animal traits on **Wish Upon A Llama 1.0.2**.

- On **1.0.2**, choose one trait at a time with **Find trait**.
- On **1.0.3**, you can select several traits alongside regular breeds and clear them together.

### 2.3.1

- If a save uses an animal pack you removed, you can cancel or continue without the pack.
- **Item Details** opens in the editor again, so you can edit names, translations and shop descriptions.
- The jewelry van now charges the price it shows in Chill and Hard modes.

### 2.3.0

- [Blend up to eight colors](Creator%20Kit/Animals.md#blend-colors) on one part or the whole animal. **Vary by animal** gives the same trait different color orders.
- [Animate a layer](Creator%20Kit/Animals.md#animate-a-layer) while the animal stands still. In the editor, **Pose** steps through the animal's movement and **Art** steps through your PNG. Press **Space** to play both.
- [Repair missing or resized artwork](Creator%20Kit/Animals.md#fix-a-missing-or-resized-png) without editing the JSON. Export checks for blank cells and missing pose matches.
- C# plugins can read [the colors an animal displays](docs/AnimalAPI.md#read-an-animals-colors) and [the current animation frame](docs/AnimalAPI.md#find-a-frame-on-the-png).

</details>

## Install

1. Install [BepInEx 5](https://www.nexusmods.com/wishuponallama/mods/1?tab=files) for the Windows Steam version of Wish Upon A Llama. The full Modding Essentials download includes the x64 Mono version. Run the game once, then exit.
2. Download [Wardrobe API on Nexus Mods](https://www.nexusmods.com/wishuponallama/mods/3?tab=files). Extract the runtime ZIP into the folder with `Wish Upon A Llama.exe`. GitHub's **Download ZIP** gives you the source code.
3. If you're installing a pack exported by Wardrobe Editor, extract it into the same folder and restart the game. If the pack opens to a folder containing `manifest.json` or `animals.json`, put that folder inside `BepInEx/plugins/WardrobePacks`.

**Making your own pack?** Extract the Wardrobe API Editor 2.5.0 ZIP into the same game folder. It requires Wardrobe API 2.5.0 or later. Players only need BepInEx, Wardrobe API and their chosen packs.

| Animal pack feature | Minimum Wardrobe API version |
| --- | --- |
| Custom traits | 2.2.0 |
| Multicolor coats and looping artwork | 2.3.0 |
| Pattern replacements | 2.4.0 |
| Animal clothing and breeding pairs | 2.5.0 |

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
      Jackalope/
        animals.json
        antlers.png
      Horse Blaze/
        animals.json
        Blaze.png
```

Keep one copy of each pack, one folder below `WardrobePacks`. The runtime comes without example packs. Close the game before updating. Replace the old DLLs and keep your packs and saves.

## GitHub examples

[Download the repository ZIP](https://github.com/hiccup444/Wish-Upon-A-Llama-Wardrobe-API/archive/refs/heads/main.zip) and extract it outside the game. Copy an example folder from the [Creator Kit](Creator%20Kit) into `BepInEx/plugins/WardrobePacks` and restart the game.

- [Rabbit Tailor](Creator%20Kit/Rabbit%20Tailor) adds a free Poppy Pin and a dyeable Rose Kerchief at Taralynn's for $120.
- [Butterscotch Rabbits](Creator%20Kit/Butterscotch%20Rabbits) adds a body color you can breed for.
- [Horse Blaze](Creator%20Kit/Horse%20Blaze) changes the face marking on horses that already have one. Open [animals.json](Creator%20Kit/Horse%20Blaze/animals.json) in the editor to see how the poses line up with `Blaze.png`.
- [Jackalope](Creator%20Kit/Jackalope) adds antlers that rabbits can pass on to their young.

**Developer Kit for C# modders.** Start with the [animal API guide](docs/AnimalAPI.md) and [trait reference](docs/AnimalTraits.md). [Bluebell Rabbits](Examples/BluebellRabbits) pairs colors. [Sunset Sheep](Examples/SunsetSheep) pairs a varied coat with animated fireflies. Both include source and build scripts.

## Animal traits

Animal packs can add new colors, markings and animated layers to the game's 16 animal species. I used antlers for the [Jackalope example](Creator%20Kit/Jackalope). The rabbit is still a rabbit. It can pass the trait to its offspring, and townsfolk can ask for it even if you haven't found one yet.

A whole coat counts as one trait. If a lamb inherits it, its colors can appear in a different order from its parents. Any order satisfies a request for that coat.

![Jackalope antlers fitted to the rabbit's front idle pose](docs/15-Antlers.png)

- **Find an animal.** Check the pack's description for where its traits appear. They can turn up in shops, in the wild or through breeding. Installing a pack doesn't reroll your herd.
- **Search your herd.** Open the breed filter and select **Find trait**. Search by species, trait or pack name. Results follow your current animal list and species filter.
- **Check the price.** A new color replaces the value of that part. An extra marking adds to the price before the breed multiplier. Open **Trait Analysis** for the breakdown. With more than two custom traits, use the arrows or controller shoulder buttons for the individual values.

![Juniper's antlers add $100 before the breed multiplier](docs/16-Trait-analysis.png)

**Removing a pattern replacement?** The game's original artwork returns when you restart.

**Removing a pack that adds traits?** Back up your save first. Leave Wardrobe API installed and select your save. If the game warns you about a missing pack, cancel and reinstall it to keep those traits. Continuing removes missing markings and replaces missing colors with a close vanilla match by rarity and shade. Your animals stay in the save. Saving again makes those changes permanent.

## Make a pack

Select **Wardrobe Editor** on the title screen. Choose **Create clothing pack** for the hat below or **Create animal pack** for the [rabbit walkthrough](Creator%20Kit/Animals.md). **Open a pack** accepts `manifest.json` for clothes and `animals.json` for animals. **Resume** reopens your last work folder.

![Wardrobe Editor with clothing packs, animal packs and animal guides](docs/04-Welcome.png)

### Draw your first hat

1. Name the pack. Choose **Hat**, **Blank template** and **Four views**. Leave the frame size at 20 x 32.
2. Select **Create pack**, then **Open folder**. The editor puts blank packs in `Documents/Wardrobe Packs`.
3. Open `hat.png` in Aseprite. Paste `guide.png` into a separate layer underneath and lock that layer.
4. Draw the front, back, right and left views from top to bottom. Hide the guide and export the full 20 x 128 canvas over `hat.png` with trimming off.
5. Switch back to the game. The preview updates when the PNG changes. Select **Fit** and use the arrows to line up the hat. Select a view to move just that side.
6. Name the hat under **File > Item details**. Select **Apply**, then **Save pack** or press Ctrl+S.

![New pack with four 20 x 32 hat frames and a 20 x 128 canvas](docs/11-Create-copy.png)

If you already have a drawing, choose **My own PNG**. Check **Layout** before creating the pack. The editor works out the frame size from the PNG and the layout you select.

### Add another piece

Select the piece name above the preview to search your pack, **Edit details** for the selected piece or **Add piece**. You can also use **File > Add piece**. Page Up and Page Down switch pieces.

![Choosing between a bow, a cardigan and a scarf in the same pack](docs/05-Choose-piece.png)

Enter the size of **one frame** for a blank template. An animated hat with 24 x 32 frames needs a 192 x 192 canvas. The editor creates a separate guide for each blank piece. You can leave **Piece ID** blank to generate one.

<details>
<summary>See the animated hat settings</summary>

![Add piece with 24 x 32 frames arranged eight across and six down](docs/12-Add-piece.png)

</details>

Use **File > Artwork** to replace a PNG or change the type or layout. Removing a piece here leaves its PNG in your folder. Use **File > Pack details** to change the pack name, author or version.

## Layers

Use **View > Preview outfit** to try different hair, skin tones and dyes. **Pair** lets you check how two pieces look together. These choices only affect the preview.

Under **Layers**, choose which piece draws on top, whether to hide hair and whether players can dye the piece. For accessories, choose the slot here. **More layer options** lets you hide other pieces or change the draw order for one direction.

![Cardigan on the upper layer with player dyes enabled](docs/02-Layers.png)

See [Layers and matching outfits](docs/Layers.md) for back sheets, cutouts, dye masks and custom animation timing.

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

To fix a sleeve on the second step of a right-facing walk, choose **Walk** and frame **2** under **Preview**. In **Fit**, set **Direction** to **Right** and **Frames** to **Only this frame**. The editor shows cell 18, row 3, column 3 on the [numbered frame guide](Creator%20Kit/Frame%20guide.svg).

Use **View > Mannequin** to hide the rest of the outfit. **View > Onion skin** shows the previous frame in blue and the next in pink. Scroll to zoom, right-drag to pan and select the zoom value to return to **Auto**.

![Checking cell 18 with the mannequin and onion skinning](docs/03-Animation-offsets.png)

Positive X moves right. Positive Y moves up. Hair and accessories line up with the top of the character frame. Tops and bottoms line up with the feet. Each offset accepts -32 to 32 pixels. Offsets add together.

**Preview** changes what you see. **Direction** and **Frames** control what moves. By default, the arrows move the whole piece even when the preview shows frame 1. **Mixed** means the frames have different adjustments. The arrows preserve those differences. **Reset** asks before clearing them. Use Ctrl+Z to undo or Ctrl+Y to redo.

| Direction | Frames | JSON field |
| --- | --- | --- |
| All views | All frames | `x`, `y` |
| One view | All frames | `views` using `down` (front), `up` (back), `right` or `left` |
| All views | This animation | `poses` using `idle`, `walk`, `sit` or `attack` |
| One view | This animation | `frames` for each cell in that view's animation |
| All views | Only this frame | `frames` for the same step in all four views |
| One view | Only this frame | One cell, e.g. `"frames": { "18": { "y": 1 } }` |

## NPC outfits

Here's how I set up the cardigan and ribbon bow for Andrew in spring.

1. Open the cardigan and select **NPCs**.
2. Select **Andrew** under **Who wears it?** and choose **Spring**.
3. Select **Add matching piece** and choose the bow. The pieces need different slots and must belong to the same pack.
4. Select **Adjust fit on Andrew**. Use the arrows under his portrait to turn him. Adjust the position and size for the current view or select **All views**.
5. Select **Apply**, then **Save pack**.

![Andrew wearing the cardigan and ribbon bow as a spring outfit](docs/08-NPCs.png)

The seasons apply to both pieces. Changing seasons keeps each piece's fit and custom PNG. To let Andrew wear them independently, select **Change matching piece > Wear separately**. **Remove assignment** removes the outfit from Andrew and clears his fit and PNG links. The artwork stays in your folder.

### Fit one side of an NPC outfit

You can move and resize a piece for one character and one direction. The player's fit stays the same.

For Aliyah's Meadow Wreath, I used the arrows under her portrait to turn her to the right. You can also use **Q** and **E**. With **Right only** selected, I moved the wreath one pixel to the right and set **Size** to 90%.

![Aliyah facing right with the Meadow Wreath at 90% and X set to 1](docs/13-NPC-fit.png)

Check the other side before saving. For a shirt, I look at where the sleeve ends and whether you can still see the hand. Select **Left only** to adjust this side.

![Aliyah facing left in the Melon Camp Shirt with Left only selected](docs/14-NPC-left.png)

**Size** goes from 50% to 150% in steps of 5%. Choose **All views** to adjust all four sides together. **Reset view** clears just the current side. **Reset all** clears the fit for this character. Both keep the seasons and linked PNG.

Select **Apply**, then **Save pack**.

The game picks outfits each day. NPCs wear them while standing, walking and in supported sitting poses. Portraits and special poses keep the original artwork. The player's shop, price and unlock settings are separate.

See [fitting an NPC](Creator%20Kit/README.md#npc-outfits) for custom artwork and [matching sets](docs/Layers.md#matching-npc-sets) for the JSON.

## Shops and unlocks

Leave **No shop** selected for a free piece. To sell it, select **Shop**, choose the seller and enter a price. Press Enter to finish editing the price or Ctrl+S to save it.

![A cardigan priced at $100 in Taralynn's Clothing Shop](docs/06-Shop.png)

The first frame supplies the shop icon. Select **Preview shop icon** to compare it with an existing item and adjust its size and position. For jewelry, cycle through **Box** to choose a case. Select **Apply**, then **Save pack**.

Under **When to unlock**, select **Right away** to add requirements. In this example, the ribbon bow appears in spring or summer once the player has two adoptions and five hearts with Declan. Players keep it once purchased.

![Ribbon bow available in spring or summer after two adoptions and five hearts with Declan](docs/07-Unlocks.png)

Select **Apply**, then **Save pack**. Free rewards unlock when the player opens customization or saves while eligible. See [unlock conditions](docs/Reference.md#shops-and-unlocks), [character IDs](docs/Reference.md#character-ids) and [shop IDs](docs/Reference.md#shop-ids) for the full lists.

## Check and export

For animal packs, follow [Save and share](Creator%20Kit/Animals.md#save-and-share). For clothing packs, use these steps.

1. Save any changes. An asterisk beside the piece name means you still have unsaved edits.
2. Select **Check pack**. Fix errors and check any warnings. **Show** takes you to the first blank frame. **Artwork** lets you relink a missing PNG.
3. Select **File > Export ZIP**, then **Open folder**. The editor puts the ZIP beside your manifest. If you've exported before, use the filename shown in the editor.
4. Extract that ZIP beside `Wish Upon A Llama.exe` and restart. For the free hat above, look below **Other** in character creation or upstairs at the clothing store.
5. Share the exported ZIP and list Wardrobe API as a requirement. For NPC sizes or separate fits by direction, list Wardrobe API 2.1.0 or later. Keep your work folder separate from the installed copy.

![Check pack listing three cosmetics, their availability and NPC assignments](docs/09-Check-pack.png)

## Manifest

Clothing packs use `manifest.json`. Animal packs have a separate [animals.json reference](docs/AnimalTraits.md). Wardrobe Editor writes both formats for you. If you want to make a pack by hand, put this example in `manifest.json` beside `sunhat.png`. Choose your own pack ID before sharing it.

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

### Shop example

To sell the sun hat for $175 with the same unlock requirements as the ribbon bow, add these fields to the hat entry.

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

## Troubleshooting

- **I still see the original marking.** Check the species and breed selected in **Pattern**. If two packs replace the same marking for the same breed, Wardrobe disables both replacements and lists the packs in `BepInEx/LogOutput.log`. **Any breed** overlaps every breed of that species.
- **The editor shows my item but the game doesn't.** Check that the exported pack is installed. The editor can open files outside the game. Restart after installing a pack. Check the shop, season and unlock requirements.
- **My PNG looks stretched or the wrong frame shows.** Check the size of one frame and the layout under **File > Artwork**. Keep transparent padding when exporting from Aseprite.
- **Export fails.** Save your changes and select **Check pack**. A completely blank sheet or a blank first frame on a shop item blocks export. Select **Show** to jump to a blank frame. Use **Artwork** to reconnect a missing PNG and **Shop** to fix an unavailable seller.
- **I changed the PNG and nothing happened.** Use **File > Open folder** and check the filename shown in the editor. Press Ctrl+R to reload. If the JSON changed too, check your unsaved edits first.
- **I need to move my save.** Copy the Wardrobe folder with your saves from `%USERPROFILE%\AppData\LocalLow\Millionhare Studios\Wish Upon A Llama`. Animal traits travel with the game save. See [wardrobe backups](docs/Reference.md#wardrobe-backups) for recovery details.

When reporting a problem, include the game build, API version, pack ID, item ID and relevant lines from `BepInEx/LogOutput.log`. For animation issues, include the direction, pose and cell number.

## Optional C# registration for plugin authors

See [Replace a pattern in C#](docs/AnimalAPI.md#replace-a-pattern) for a working Horse Blaze plugin. It uses [`Wardrobe.ReplacePattern`](Source/Patterns.cs) to change the face marking for one breed or all horses.

For animal traits, see the [animal plugin guide](docs/AnimalAPI.md), [Bluebell Rabbits](Examples/BluebellRabbits/BluebellRabbits.cs) and [Sunset Sheep](Examples/SunsetSheep/SunsetSheep.cs).

If your plugin gives clothing as a reward, changes outfits or listens for purchases, start with the [plugin API](docs/PluginAPI.md).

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

[Wardrobe.cs](Source/Wardrobe.cs) has the public types, defaults and registration method. [Registration.cs](Source/Registration.cs) handles registration. [Catalog.cs](Source/Catalog.cs) lets you look up registered cosmetics. The startup log counts the cosmetics loaded from disk before your plugin runs. A count of zero there is normal if the only item comes from your plugin. Check the return value of `Wardrobe.Register` for your own item. `Wardrobe.Count` includes everything registered so far.

## Building Wardrobe API itself

Build Wardrobe API 2.5.0 and the editor against the Windows Steam version of Wish Upon A Llama **1.0.3** with BepInEx 5 installed. The source references filter methods added in 1.0.3, even though **Find trait** also supports the older filter in 1.0.2.

The [build script](Source/Build.ps1) uses the 64-bit .NET Framework C# compiler at `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`. It reads the game's managed assemblies and BepInEx core DLLs from your installation.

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
