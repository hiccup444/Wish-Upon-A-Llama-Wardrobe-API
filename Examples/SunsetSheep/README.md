# Sunset Sheep

This plugin gives sheep a chance to roll a three-color coat. I use `RollingTraits` to add fireflies when the coat rolls and the fireflies slot is free. The lights keep moving while the sheep stands still.

## Build and install

1. Install [BepInEx 5](https://www.nexusmods.com/wishuponallama/mods/1?tab=files) and [Wardrobe API](https://www.nexusmods.com/wishuponallama/mods/3?tab=files) 2.3.0 or later.
2. Open PowerShell in this folder. Change the game path if your Steam library is elsewhere.

```powershell
.\Build.ps1 -Game "C:\Program Files (x86)\Steam\steamapps\common\Wish Upon A Llama"
```

3. Close the game. Create `BepInEx\plugins\SunsetSheep` and copy both `SunsetSheep.dll` and `Fireflies.png` into it.
4. Restart the game. Check newly generated sheep in the shop or the wild. The base chance is 1% in each. Look for `Sunset sheep` in `BepInEx\LogOutput.log` to see the animal ID and color order.

For a quick check, set `shop = 100` in [SunsetSheep.cs](SunsetSheep.cs), rebuild and replace the DLL. Existing sheep keep their traits.

## How the artwork fits

[Fireflies.png](Fireflies.png) has six 48 x 48 cells stacked vertically. The same animation plays on each pose. The three sleeping poses move the lights down 12 pixels.

See [reading a coat](../../docs/AnimalAPI.md#read-an-animals-colors) and [finding the current cell](../../docs/AnimalAPI.md#find-a-frame-on-the-png) for the C# calls. If you're making a regular pack, the [editor](../../Creator%20Kit/Animals.md) handles both colors and animation without a plugin.
