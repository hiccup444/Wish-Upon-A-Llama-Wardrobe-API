# Make an animal pack

[Replace a marking](#replace-a-pattern), [add a coat color](#make-a-new-color) or [draw antlers](#draw-antlers).

Select **Wardrobe Editor** on the title screen. Use **Open a pack** to try an example in this kit. Select its `animals.json` in the file picker. For your own design, start with **Create animal pack** and give it a unique name. Keep the pack and trait IDs once you've shared it. Players' saves use those IDs.

![Naming a pack and choosing a species and trait type](Images/Create.png)

## Replace a pattern

[Horse Blaze](Horse%20Blaze/animals.json) replaces the horse's face marking. The blaze uses the horse's existing face color.

1. Select **Create animal pack**, name the pack and choose **Horse**. Select **Replace pattern > Face**. Leave **Any breed** selected to use it on every horse with a visible face marking.
2. Select **Create pack > Export guides > Export selected**. Open `Draw.aseprite`. Use the face guide for this step. The horse has 43 face poses and 39 body poses.
3. Draw just the marking in white on **Artwork**. Use gray for shading. Hide **Mannequin** and export the whole sheet as a transparent PNG at 100%.
4. Select **Choose PNG**. For this guide, use **8 columns** and **6 rows** of 64 x 48 pixels. Select **Apply layout**.
5. In **Pattern**, try the color swatches and **Show original**. The swatches only affect the preview. **Show edit** takes you back to your drawing.
6. Turn the horse and play each animation. Pick **Portrait** from the animation list to check the animal menu. Use **This pose** to move one drawing. To keep the game's marking on a pose, click its cell number and choose **Use original**. Assigning a blank cell hides it.
7. **Save pack**, then **File > Export ZIP**. Players need Wardrobe API 2.4.0 or later.

![Horse Blaze in the pattern editor](Images/Pattern.png)

*Thanks to meozzarella for suggesting we replace the horse's mask with a blaze!*

You can also start from **Animal guides > Horse > Replace face** on the editor's home screen.

A replacement changes the drawing on existing and new animals. It doesn't change the breed, value, breeding chances or adoption requests. Removing the pack brings the original drawing back. In co-op, players need the same artwork installed to see the same marking.

If two packs replace the same marking, both replacements are disabled. Check `BepInEx/LogOutput.log` for both pack IDs and folder names. A face for **Any breed** conflicts with a face for **Dutch** on the same species. Separate faces for **Dutch** and **Masked** can both load.

## Make a new color

1. Name your first trait, choose **Rabbit**, select **New color** and then **Create pack**.
2. Choose **Body**. Drag the sliders or enter `#909ADB` to match [Orchard Rabbits](Orchard%20Rabbits/animals.json). The game already has the drawings for each pose.
3. Use the arrows under the rabbit to turn it. Select **Idle** to check another animation.
4. Under **Details**, choose **Rare** and set the value to **75**. This replaces the price of the original body color. Rarity, value and chances are separate settings.

![Choosing a rabbit coat color](Images/Color.png)

## Blend colors

1. In **Color**, select **+ Add color**. The new swatch starts as a copy of the selected shade. Change it with the sliders or the hex field.
2. Select a swatch and use **+** to insert a shade after it or **-** to remove it. You can use up to eight shades. The first one starts at the top.
3. Under **Apply to**, choose **Whole animal** to carry the same blend across the coat, legs, ears and other parts. It counts as one body trait.
4. Select **Fixed order** to switch to **Vary by animal**. Use the arrows beside it to preview the different orders. You don't need to save each variation.

![Previewing one of 14 color orders on a llama](Images/Variations.png)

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

## Animate a layer

A single grid follows the animal's poses. To make a flame flicker or wings flap while the animal stays still, stack a copy of the entire grid below the first for each extra step. Keep each pose in the same cell in every grid. Change just the part that moves.

For my pig wings I used eight grids, each 8 columns by 5 rows. The finished PNG has 8 columns and 40 rows. In **Artwork > Sheet layout**, I set **Stacked grids** to 8 and **Frames / second** to 10. Select **Apply layout**, then **Play**. Try a few directions and check the resting pose too. To keep a pose still, draw it the same way in each grid.

Pause and use the arrows beside **Pose** to step through the animal's movement. Use **Art** to check each grid on that same pose. You can also press **Shift + comma** or **Shift + period** to step the artwork. A cell change or offset applies to that pose in every grid.

![The layout for eight frames of a wing flap](Images/Loop.png)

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

![Checking the wing flap while the pig stands still](Images/Step.png)

## Fix a missing or resized PNG

Open the pack and select the affected trait. Choose **Change PNG** for a missing file or **Sheet layout** if you resized it. The editor keeps your custom cell assignments when they still fit. If you change the number of cells and haven't moved any of them, the editor assigns them again. If the new grid is too small, **Reset and apply** replaces those assignments, including hidden poses.

If export reports blank artwork, check the cells used by the animal. At least one of those cells needs visible pixels in one of the grids.

## Save and share

Once you've shared a color, keep it on the same body part. Moving it to another part removes the old color from existing saves. Add a new trait instead. Switching between Body and Whole animal is fine.

- Select **+ Add** for another trait. Select the trait name to switch. Use **Ctrl+Z** and **Ctrl+Y** to undo and redo.
- Press **Ctrl+S** to save. New packs go in `Documents/Wardrobe Packs`. Select **File > Open folder**. Edit the PNG in this folder after the first save. Switch back from Aseprite to refresh it.
- Select **File > Export ZIP**. Share that ZIP. Players only need BepInEx, Wardrobe API 2.2.0 or later and your pack. Blended colors and stacked animations require 2.3.0 or later. Pattern replacements require 2.4.0 or later.
- To test, close the game, extract the ZIP beside `Wish Upon A Llama.exe` and restart. Export and reinstall after changes. Editing your working copy leaves the installed copy alone.

![Rabbit wearing the finished antlers in game](Images/Jackalope.png)

Open the breed filter and select **Find trait** to search the current animal list. Check **Trait Analysis** for the price breakdown. For a quick test with a new trait, set its Wild or Shop chance to 100% and check a newly generated animal. Restore your intended chances and export again before sharing.
