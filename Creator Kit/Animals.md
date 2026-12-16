# Make an animal pack

Try a [coat color](#make-a-new-color) or [draw antlers](#draw-antlers). Both use the same [chances](#chances) and [export steps](#save-and-share).

Select **Wardrobe Editor** on the title screen. Use **Open a pack** to try either example in this kit. Select its `animals.json` in the file picker. For your own design, start with **Create animal pack** and give it a unique name. Keep the pack and trait IDs once you've shared it. Players' saves use those IDs.

![Naming a pack and choosing a species and trait type](Images/Create.png)

## Make a new color

1. Name your first trait, choose **Rabbit**, select **New color** and then **Create pack**.
2. Choose **Body**. Drag the sliders or enter `#909ADB` to match [Orchard Rabbits](Orchard%20Rabbits/animals.json). The game already has the drawings for each pose.
3. Use the arrows under the rabbit to turn it. Select **Idle** to check another animation.
4. Under **Details**, choose **Rare** and set the value to **75**. This replaces the price of the original body color. Rarity, value and chances are separate settings.

![Choosing a rabbit coat color](Images/Color.png)

## Draw antlers

I drew the [Jackalope](Jackalope/animals.json) over the rabbit guide. You can use the same steps for spots, stripes or a new tail.

1. Select **Animal guides** on the home screen, or **File > Export guides** inside an animal pack. Choose **Rabbit** and select **Open folder** after export. You can export all 16 animals at once. Each export gets a new folder under `BepInEx/WardrobeGuides`.
2. Open `Draw.aseprite`, turn on the grid and draw on **Artwork**. Use `Motion.aseprite` to see how the animal moves. In another drawing program, open `Mannequin.png` and add a layer above it.
3. Hide **Mannequin**. Export the whole sheet as a transparent PNG at 100%. Leave unused cells blank. The rabbit sheet is 192 x 160 pixels, with six columns and five rows of 32 x 32 cells.

![Choosing an animal drawing guide](Images/Guides.png)

4. Select **Create animal pack**, name the pack and trait, choose **Rabbit** and **PNG artwork**, then select **Create pack**. On **Artwork**, import the PNG and check the grid against `Frames.txt`. For a single image use one row and one column. A four-cell sheet uses front, back, right and left.
5. Turn the rabbit and check each animation. **Space** plays or pauses. **Comma** and **period** step through the frames. Scroll to zoom and hold the right mouse button to pan.
6. Use **All poses** to move the whole layer or **This pose** to adjust one drawing. Tap the arrow keys to move it a pixel at a time. Select the cell number to change the drawing or hide it for that pose.
7. In **Details**, set the slot to `horns`. Two traits in that slot can't appear together. Give a marking its own slot if you want it to appear with the antlers. Extra artwork adds to the animal's value.

![Adjusting the antlers on a rabbit](Images/Artwork.png)

**Why did two frames move?** The rabbit's front idle uses cells 20, 24, then 20 again. Moving the first pose also moves the third. Check `Frames.txt` to see where the game reuses a drawing.

For Jackalope I chose **Match Legendary star**. This sets the rarity to **Mystical** and uses the value and odds of the game's highest value Legendary star marking. Select **Use custom values** to set your own.

## Chances

**Base %** is what you save in the pack. **Now** shows the odds with your edits and other installed packs. A player with a different mix of packs can see different odds.

![Comparing base and current chances](Images/Chances.png)

| Setting | What it affects |
| --- | --- |
| Shop, Wild | Newly generated animals in each location. |
| Neither parent | A baby can get the trait as a mutation if its slot is free. |
| One parent, Both parents | Passing the trait on. These numbers assume nothing else competes for its slot. |
| Adoption request | A request for this species can ask for the trait before you've found it. |

For Bluebell, set **Shop** to 1%, **Wild** to 4%, **Neither parent** to 0%, **One parent** to 50%, **Both parents** to 100% and **Adoption request** to 2%.

Shop, wild, mutations and requests have separate pools per species. By default, 40 rabbit traits at 1% each scale down to 0.5% each. A single chance over 20% raises that pool. A 100% slot rolls separately for shop, wild and mutations.

Requests can ask for one custom trait. If Shop, Wild and Neither parent are all zero, random requests skip it. **Now** shows requests without a specific breed. Named breeds skip custom colors.

## Save and share

- Select **+ Add** for another trait. Select the trait name to switch. Use **Ctrl+Z** and **Ctrl+Y** to undo and redo.
- Press **Ctrl+S** to save. New packs go in `Documents/Wardrobe Packs`. Select **File > Open folder**. Edit the PNG in this folder after the first save. Switch back from Aseprite to refresh it.
- Select **File > Export ZIP**. Share that ZIP. Players only need BepInEx, Wardrobe API 2.2.0 or later and your pack.
- To test, close the game, extract the ZIP beside `Wish Upon A Llama.exe` and restart. Export and reinstall after changes. Editing your working copy leaves the installed copy alone.

![Rabbit wearing the finished antlers in game](Images/Jackalope.png)

Open the breed filter and select **Find trait** to search the current animal list. Check **Trait Analysis** for the price breakdown. For a quick test, set a trait's Wild or Shop chance to 100% and check a newly generated animal. Restore your intended chances and export again before sharing.
