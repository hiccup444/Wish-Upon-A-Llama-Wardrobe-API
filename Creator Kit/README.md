# Wardrobe Creator Kit 2.5.0

Start with a [hat](#make-your-first-hat), a [rabbit coat color](Animals.md#make-a-new-color) or [animated antlers](Animals.md#draw-antlers). Wardrobe Editor writes the JSON and exports your ZIP. No coding required.

Install [BepInEx 5](https://www.nexusmods.com/wishuponallama/mods/1?tab=files) from the full WUAL Modding Essentials download. Extract [Wardrobe API and Wardrobe API Editor](https://www.nexusmods.com/wishuponallama/mods/3?tab=files) into the folder with `Wish Upon A Llama.exe`. Unzip this kit into your art folder. Select **Wardrobe Editor** on the title screen.

## Animal packs

[Rabbit Tailor](Rabbit%20Tailor/animals.json) has a [dyeable kerchief and a flower pin](Animals.md#animal-clothing). [Butterscotch Rabbits](Butterscotch%20Rabbits/animals.json) shows how to [breed a new coat color](Animals.md#breeding-pairs) from two vanilla colors. Both examples require Wardrobe API 2.5.0. Use the matching editor to [try a trait on an animal you own](Animals.md#edit-traits).

To change a vanilla marking, see [Replace a pattern](Animals.md#replace-a-pattern). The [Horse Blaze](Horse%20Blaze/animals.json) example requires Wardrobe API and Editor 2.4.0 or later.

Open [Orchard Rabbits](Orchard%20Rabbits/animals.json) or [Jackalope](Jackalope/animals.json) with **Open a pack** to try a working example. For your own pack, use **Create animal pack** so it has its own ID.

![Rabbit with the finished antlers](Images/Jackalope.png)

Follow the [animal guide](Animals.md) for color sliders, Aseprite sheets, fitting, breeding and adoption requests. The templates and frame numbers below are for clothing.

## Make your first hat

1. Select **Create clothing pack**, give it a name and keep **Hat**, **Blank template** and **Four views** selected. Leave the frame size at 20 x 32.
2. Select **Create pack** and **Open folder**. Blank packs go in Documents under Wardrobe Packs.
3. Open `hat.png` in Aseprite. Paste `guide.png` into a separate layer underneath and lock it.
4. Draw on the transparent layer. The views run down the sheet in front, back, right, left order.
5. Hide the guide and export over `hat.png`. Keep the full 20 x 128 canvas. Turn off trimming. Switch back to the game to see your hat.
6. Use the arrow keys to line it up. Select **Right** to adjust just that view. Choose **All views** under **Direction** to move them together again.
7. Name the hat under **File > Item details**. Select **Save pack**, then **Check pack**.
8. Select **File > Export ZIP** and **Open folder**.

Extract that ZIP beside the game executable and restart. Try on the hat below Other in character creation or upstairs at the clothing store. Share the ZIP and list **Wardrobe API** as a requirement. Players can skip the editor and kit.

Already have a drawing? Select **My own PNG** instead of **Blank template**. The editor creates the manifest beside your PNG. If that folder already has a pack, the editor makes a separate copy. Use **File > Artwork** to check the layout.

## Pick another template

| PNG | Canvas | Layout | Guide |
| --- | --- | --- | --- |
| beads.png | 16 x 32 | Static, one image for every direction | Static-16x32.png |
| sunhat.png | 20 x 128 | Four views stacked vertically | Directions-20x32.png |
| raincoat.png | 128 x 192 | Animated, 48 frames | Animated-16x32.png |

Select the piece name above the preview, then **Add piece**. You can also use **File > Add piece**. To rename the current piece, select **Edit details**. Page Up and Page Down switch pieces.

For a blank template, enter the size of **one frame**. Each side can be 1 to 64 pixels. Check the canvas size below before you start drawing. An animated sheet has 8 frames across and 6 down, so a 24 x 32 frame gives you a 192 x 192 canvas. Each extra blank piece gets its own guide, like `hat-2-guide.png`.

For **My own PNG**, check the layout the editor picked. If it guessed wrong, change **Layout**. The frame size updates from your PNG.

## Keep working on a pack

Select **Resume** to reopen your last pack. For a different pack, select **Open Pack** and choose the original `manifest.json`. Keep your work folder separate from the installed copy.

- **File > Open folder** shows the PNGs the editor uses. It copies outside files here when you add them. Export over the copy and switch back to the game to refresh the preview.
- **File > Artwork** lets you replace a PNG, change the type or layout, or remove a piece from a multi-item pack. You keep the PNG.
- **File > Export guides** includes `Current-item.png` with the selected piece's size and offsets.
- **File > Item details** changes the name, shop description and translations. **Pack details** changes the pack name, author and version. Keep the IDs so players keep their purchases.

## Fitting your artwork

Try different hairstyles, skin tones and dyes under **View > Preview outfit**. Use **Pair** to check two pieces together. Nothing you try on here changes the pack.

Under **Layers**, pick the clothing slot, choose what sits in front, hide hair or let players dye the piece. I use pale colors for parts I want players to dye. **More layer options** lets you hide other pieces and change the draw order for just one view.

**View > Mannequin** hides the rest of the outfit. Scroll to zoom and right-drag to pan. Select the zoom value to return to **Auto** and center the character.

Press **Escape** while typing to cancel just that field. Use **Ctrl+Z** to undo, **Ctrl+Y** to redo and **Ctrl+S** to save.

## Check an animation

Open the [frame guide](Frame%20guide.svg) beside your sheet. The numbers start at 0 in the top left. Press **Space** to play or pause. **View > Onion skin** shows the previous frame in blue and the next in pink.

The numbered buttons under **Preview** show a frame. Under **Fit**, use **Direction** and **Frames** to choose what moves.

| Frames | All views | One direction |
| --- | --- | --- |
| All frames | The whole piece | Every animation in that view |
| This animation | The current animation in all four views | The current animation in that view |
| Only this frame | The same step in all four views | One frame in one view |

If a sleeve jumps on the second step of the right-facing walk, preview **Walk** and select **2**. Set **Direction** to **Right** and **Frames** to **Only this frame**. Check that the box below the arrows says **Right view / Walk frame 2** before you move it. On the sheet, that's cell 18, row 3, column 3. Cells start at 0. Rows and columns start at 1.

**Adjustment** shows the offset for your selection. **Mixed** means the frames have different offsets. The arrows move them together and keep those differences. **Reset** shows how many frames it affects and asks before clearing mixed adjustments. Use **Ctrl+Z** to undo the whole change.

## Shops and unlocks

Leave **No shop** selected for a free item. To sell it, open **Shop**, select the seller's name or **No shop**, choose a shop and type a price. Draw the first frame for the icon. Select **Preview shop icon** to adjust its size and position beside the game item. For jewelry, try the different cases under **Box**.

Under **Shop > When to unlock**, try **Spring** and **Summer**, **2** adoptions and **5** hearts with **Declan**. The piece becomes available in either season once both milestones are met. Leave unused fields blank.

- Year and day are minimums. Day 4 means day 4 onward in each selected season.
- Earnings include money the player has spent.
- **After intro** waits for the opening sequence. For a specific event, search **Story flags** and choose True or False. Check the result on a test save.

Select **Apply**, then **Save pack**. Free rewards unlock when the player opens customization or saves while eligible. Shop items stay available to wear once purchased. **Clear all** removes the conditions and keeps the shop and price.

## NPC outfits

Select **NPCs** and choose a name under **Who wears it?**. Pick one or more seasons. You can preview an unassigned piece without picking a season. If you adjust its fit or choose a custom PNG, pick at least one season before you select **Apply**.

To keep a hat and a coat together, open the coat, choose **Add matching piece** and select the hat from the same pack. To switch from spring to summer, select **Summer** and deselect **Spring**. If you deselect the last season first, choose a replacement. Both pieces keep their fits and custom PNGs. **Change matching piece > Wear separately** lets the game pick them independently again.

**Remove assignment** clears the fit and custom PNG links for that character. For a matching outfit, this removes both pieces from their wardrobe. The PNGs stay in your folder.

Select **Adjust fit** and turn the character with the arrows under the portrait or Q and E. The highlighted button tells you which views you're editing.

- **Right only** changes just the right view. Turn the character to edit another side.
- **All views** moves or resizes all four views by the same amount.
- Use **X** and **Y** or the arrow keys to move the piece one pixel. **Size** changes in steps of 5%, from 50% to 150%.
- **Reset view** removes the current view's adjustment. **Reset all** clears the size and position changes on all four views for this character. Both keep the PNG and seasons.

If a hat fits from the front but sticks out too far on the right, turn the character to the right, select **Right only** and try 85%. Check the left side separately. Select **Apply**, then **Save pack**. The player's fit stays the same. Packs with these settings need Wardrobe API 2.1.0 or later.

The game draws each townsperson in one piece. Check the edges of their sleeves and hair. If shifting the whole shirt won't fix it, try a second PNG.

1. Copy your sheet beside `manifest.json`. Give it a different name, like `sweater-judy.png`. Keep the same frame size and layout.
2. Select **Adjust fit on Judy** and choose **Use PNG**. Pick the copy. Adjust the neckline and sleeves in Aseprite. Export over the copy and switch back to the game.
3. Select the seasons, then **Apply** and **Save pack**. Check the fit while Judy walks around town. **Unlink PNG** switches her back to the player artwork and leaves your file alone.

NPC outfits show up in town during ordinary idle, walking and supported sitting animations. Portraits and special poses keep the game's artwork.

## Before sharing an update

Save and select **Check pack**. **Show** jumps to the first blank frame. **Artwork** lets you reconnect a missing PNG. Fix errors before exporting. Check warnings for any frames you left blank on purpose.

Each export makes a new ZIP beside your manifest. Use the filename shown in the editor. Replace your installed copy, restart and test unlocks on a save that doesn't already own the item.
