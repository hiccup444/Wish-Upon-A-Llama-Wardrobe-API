# Using Wardrobe API from a plugin

For a regular clothing pack, all you need is the [manifest and artwork](../README.md#make-a-pack). Use the C# API if you want to equip an outfit, change a dye or react to a player changing clothes.

**Working with animals?** Start with [registration, trait rolls and adoption events](AnimalAPI.md) or build [Bluebell Rabbits](../Examples/BluebellRabbits). For multicolor coats and animated layers, see [Sunset Sheep](../Examples/SunsetSheep).

## Give the player an outfit

Reference BepInEx.dll, Wardrobe.dll, UnityEngine.dll and UnityEngine.CoreModule.dll. For this example, use a pack called `example.rain` with a shop hat called `bucket`. The full ID is `wardrobe:example.rain/bucket`. Change it to your own ID.

```csharp
using BepInEx;
using Sniccup.Wardrobe;

[BepInPlugin("example.rain.reward", "Rain reward", "1.0.0")]
[BepInDependency(Wardrobe.Guid, "2.1.0")]
public sealed class RainReward : BaseUnityPlugin
{
    const string hat = "wardrobe:example.rain/bucket";

    void Awake()
    {
        Wardrobe.Events.CosmeticPurchased += Bought;
    }

    void OnDestroy()
    {
        Wardrobe.Events.CosmeticPurchased -= Bought;
    }

    void Bought(string key)
    {
        if (key == hat) Logger.LogInfo("Bought the bucket hat.");
    }

    // Call this from your quest's reward handler.
    public bool GiveHat()
    {
        if (!Wardrobe.PlayerReady || !Wardrobe.IsRegistered(hat)) return false;
        if (!Wardrobe.Grant(hat)) return false;
        return Wardrobe.Equip(hat);
    }
}
```

Call the API on the game thread. You can [register clothing in Awake](../README.md#optional-c-registration-for-plugin-authors). Wait for `Wardrobe.PlayerReady` before reading or changing a player's wardrobe. If the wardrobe section is unreadable or newer than the installed API, `PlayerReady` stays false. Close character customization first. If a change returns false, leave the player's current selection alone and check your ID, slot, ownership and BepInEx log.

## Find a cosmetic

| Wardrobe member | What you get |
| --- | --- |
| `GetAll()` or `GetAll(Slot.Hat)` | Sorted full IDs, optionally filtered by slot |
| `Count`, `IsRegistered(key)` | Number of registered pieces, or whether a particular ID exists |
| `GetCosmetic(key)` | A copy of the definition, or null |
| `GetPack("example.rain")` | A copy of the registered items in the pack, or null |
| `GetPreview(key)` | The original front sprite, or null if unavailable |

Keep the preview for as long as your UI uses its sprite. Clear the image and call `Dispose()` on the preview when you're done. Don't destroy the sprite or its texture. Keep the full ID if you need to look it up later.

## Dressing the player

The seven slots in order are `HairStyle`, `Tops`, `Bottoms`, `Accessory`, `Glasses`, `Earrings` and `Hat`. Accessory is Other in the game.

- `IsOwned(key)` includes items the player can wear for free.
- `Grant(key)` and `Revoke(key)` work on shop items and unlocks. Grant skips the price and conditions. A free reward can unlock again if its conditions still pass.
- `GetEquipped(Slot.Tops)` returns the full ID, or null for a regular game item.
- `Equip(key)` uses the item's slot. `Unequip(Slot.Tops)` restores the game's clothing underneath.
- `SaveOutfit("Rain")` saves the seven custom slots and their dyes. Reusing a name replaces it. Each save holds up to 100 outfits. Names are 1 to 64 characters.
- `GetOutfits()`, `ApplyOutfit("Rain")` and `DeleteOutfit("Rain")` use these names. If an item is missing or no longer owned, ApplyOutfit leaves the current outfit alone.
- `SetDye(Slot.Tops, new UnityEngine.Color32(120, 180, 255, 255), 0)` sets the primary color. `GetDye(Slot.Tops, 0)` returns a nullable Color32. Pass null to SetDye to clear the override. Colors stay with the slot. Alpha is ignored.

Changes save alongside the next successful game save. I keep custom IDs in the separate Wardrobe file. An outfit doesn't save the player's regular hairstyle, face or other base appearance settings.

## NPCs

`Wardrobe.Npcs.GetOutfit(5)` returns Andrew's seven custom slots for today. Empty slots are null. This is his planned outfit, even if he's off screen or playing a special animation.

```csharp
Wardrobe.Npcs.SetOutfit(5, "wardrobe:example.rain/coat", "wardrobe:example.rain/bucket");
Wardrobe.Npcs.ResetOutfit(5);
```

SetOutfit replaces the whole selection until you reset it or leave the save. It uses the fitted artwork for that character when available. It ignores the normal daily roll and player ownership. Pass no items to show the original artwork. Don't pass two items for the same slot. For a permanent assignment use [matching sets](Layers.md#matching-npc-sets).

## Shops and unlocks

`SetPrice(key, 250)` changes the shop price for this session. Close the shop and empty the cart first. `SetAvailability(key, false)` pauses sales or free unlocks. Pass true to go back to the pack's usual rules. This doesn't take clothing away from anyone who owns it.

The same `Unlock` fields work on clothing, [standalone items](Items.md#seasonal-stock-and-unlocks) and [map NPC offers](Maps.md). `SetPrice` and `SetAvailability` only change clothing.

Use a custom condition when the existing [unlock fields](Reference.md#shops-and-unlocks) don't cover your mod. In your plugin's Awake, call `Wardrobe.RegisterCondition("example.fishing", WonContest)`, where WonContest is a method returning bool. Call `Wardrobe.RemoveCondition("example.fishing", WonContest)` in OnDestroy.

```json
"unlock": { "condition": "example.fishing", "year": 2 }
```

Both checks need to pass. Missing conditions and exceptions keep the item locked. The shop can check more than once, so keep the method quick and don't grant rewards or spend money inside it.

## Events

Subscribe in Awake and unsubscribe in OnDestroy.

- `Wardrobe.Events.PacksLoaded` fires once after startup. Check `Wardrobe.Events.Ready` if your plugin starts later.
- `CosmeticUnlocked`, `CosmeticPurchased`, `CosmeticRevoked`, `CosmeticEquipped` and `CosmeticUnequipped` each pass the full ID. Buying an item fires Unlocked followed by Purchased.
- `OutfitChanged` takes no arguments. It fires once after a change to the custom slots or their dyes.

You can read the wardrobe from a handler. Queue any changes for your next Update. A handler that throws gets logged and the other subscribers still run.
