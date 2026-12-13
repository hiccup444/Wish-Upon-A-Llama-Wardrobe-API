# Wardrobe Creator Kit

You draw the clothes. Wardrobe Editor writes the JSON and makes the ZIP. You can do the whole thing without writing code.

Install [BepInEx 5](https://www.nexusmods.com/wishuponallama/mods/1?tab=files) from the full WUAL Modding Essentials download. Extract Wardrobe API and Wardrobe API Editor into the folder with `Wish Upon A Llama.exe`. Unzip this kit into your art folder. Select **Wardrobe Editor** on the title screen.

## Make your first hat

1. Select **Create New Pack**. Choose `sunhat.png` from [Summer](Summer). Name your pack and hat. Leave the automatic ID alone. Check for **Hat**, **Four views** and **20 x 32** per frame.
2. Select **Create copy**. The editor makes a new folder and leaves the template alone. Use **File > Open folder** and open your new `sunhat.png` in Aseprite.
3. In the editor, select **File > Export guides**, then **Open folder**. Paste `Current-item.png` into your template as the bottom layer and lock it.
4. Draw the hat on a new layer. The views run down the sheet in front, back, right, left order.
5. Hide the guide. Export over your copy of `sunhat.png`. Keep the full 20 x 128 canvas with a transparent background. Turn off trimming. Switch back to the game to see your hat.
6. Use the arrow keys to line up the hat. Select **Right** if only the right side needs adjusting. **Offsets > All** switches back to moving all four views.
7. Press **Ctrl+S**, then select **Validate**. If it looks good, select **File > Export ZIP** and **Open folder**.

Extract that ZIP beside the game executable and restart. Try on the hat below Other in character creation or upstairs at the clothing store. Share the ZIP and list **Wardrobe API** as a requirement. Players can skip the editor and kit.

Already have a drawing? Put your PNG in a new folder, select **Create New Pack** and choose your file. Select **Create** to save the pack beside your PNG. **Create copy** appears when the folder already contains a pack.

## Pick another template

| PNG | Canvas | Layout | Guide |
| --- | --- | --- | --- |
| beads.png | 16 x 32 | Static, one image for every direction | Static-16x32.png |
| sunhat.png | 20 x 128 | Four views stacked vertically | Directions-20x32.png |
| raincoat.png | 128 x 192 | Animated, 48 frames | Animated-16x32.png |

Use **File > Add Cosmetic** to add another piece. Choose the type and layout that fit your drawing. Select the item name to search your pack or use the arrows to switch pieces.

## Keep working on a pack

Select **Resume** to reopen your last pack. For a different pack, select **Open Pack** and choose the original `manifest.json`. Keep your work folder separate from the installed copy.

- **File > Open folder** shows the PNGs the editor uses. It copies outside files here when you add them. Export over the copy and switch back to the game to refresh the preview.
- **File > Artwork** lets you replace a PNG, change the type or layout, or remove a piece from a multi-item pack. You keep the PNG.
- **File > Export guides** includes `Current-item.png` with the selected piece's size and offsets.
- **File > Item details** changes the name, shop description and translations. **Pack details** changes the pack name, author and version. Keep the IDs so players keep their purchases.

## Fitting your artwork

Try different hairstyles, skin tones and dyes under **Layers**. Use **Pair** to check pieces together. Change **Order** if a waistband covers the wrong piece. I use pale colors for parts I want players to dye.

**Mannequin** hides the rest of the outfit. Scroll to zoom and right-drag to pan. Select the zoom percentage to fit the character back on screen.

Press **Escape** while typing to cancel just that field. Use **Ctrl+Z** to undo, **Ctrl+Y** to redo and **Ctrl+S** to save. **Reset** clears just the selected offset.

## Check an animation

Open the [frame guide](Frame%20guide.svg) beside your sheet. The numbers start at 0 in the top left. Press **Space** to play or pause. **Onion skin** shows the previous frame in blue and the next in pink.

If a sleeve jumps during a walk, select **Walk** and the direction. Step to the frame with comma or period. Select **Offsets > Cell** and nudge the sleeve into place. **Pose** moves the entire walk.

## Shops and unlocks

Leave **No shop** selected for a free item. To sell it, open **Shop**, select the seller's name or **No shop**, choose a shop and type a price. Draw the first frame for the icon. Adjust its size and position beside the game item. For jewelry, try the different cases under **Box**.

Under **Unlocks**, try **Spring** and **Summer**, **2** adoptions and **5** hearts with **Declan**. The piece becomes available in either season once both milestones are met. Leave unused fields blank.

- Year and day are minimums. Day 4 means day 4 onward in each selected season.
- Earnings include money the player has spent.
- **After intro** waits for the opening sequence. For a specific event, search **Story flags** and choose True or False. Check the result on a test save.

Select **Apply**, then **Save**. Free rewards unlock when the player opens customization or saves while eligible. Shop items stay available to wear once purchased. **Clear all** removes the conditions and keeps the shop and price.

## Before sharing an update

Save and select **Validate**. **Show** jumps to the first blank frame. **Artwork** lets you reconnect a missing PNG. Fix errors before exporting. Check warnings for any frames you left blank on purpose.

Each export makes a new ZIP beside your manifest. Use the filename shown in the editor. Replace your installed copy, restart and test unlocks on a save that doesn't already own the item.
