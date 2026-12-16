# Shared saves

Use `Sniccup.Saves.ModData` for progress that belongs to a character. For example, a plugin can track how much the player spends at a shop. If you sell an item, the game already saves the player's stack in the bag.

## Try Island Notes

1. Install [Starling Key](Maps.md#try-it) and the 2.4.0 preview of Wardrobe API.
2. Open PowerShell in the repository folder. Change the game path if needed.

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Wish Upon A Llama'
.\Examples\IslandNotes\Build.ps1 -Game $game
Copy-Item .\Examples\IslandNotes\IslandNotes.dll "$game\BepInEx\plugins"
```

3. Take the ferry to Starling Key and talk to Piper. You can cancel the purchase.
4. Check `BepInEx/LogOutput.log` for `Conversations with Piper: 1` on a fresh slot. Talk to her again and buy Sea Glass. Look for `Spent at Piper's shop: $15`.
5. Save, reload and buy a Sunset Shell. The total should be $37. The ferry fare doesn't count.

[IslandNotes.cs](../Examples/IslandNotes/IslandNotes.cs) has the whole plugin.

## Save your own data

Reference `Wardrobe.dll` and add `[BepInDependency(Sniccup.Wardrobe.Wardrobe.Guid, "2.4.0")]` to your plugin. Use your plugin ID as the section name. The version here is the version of your data layout.

```csharp
using Sniccup.Saves;

// after the player finds the key
if (ModData.CanWrite("example.lighthouse", 1))
    ModData.Write("example.lighthouse", 1, "{\"foundKey\":true}");
```

| Call | Result |
| --- | --- |
| `ModData.Ready` | The character has finished loading and the shared save is available. |
| `ModData.CanWrite(id, version)` | Checks if you can write now. Returns false for a busy section, a newer version, a reserved ID or an unavailable save. |
| `ModData.Slot` | Current slot number, starting at 0. Returns -1 outside a loaded game. |
| `ModData.TryRead(id, out version, out json)` | Returns true with the stored version and a copy of the JSON. Returns false for a missing or unreadable section. |
| `ModData.Write(id, version, json)` | Checks the JSON now. Returns true when you can read the new value. |
| `ModData.WriteAsync(id, version, json)` | Checks and prepares the JSON in the background. Returns a `Task<bool>`. |
| `ModData.Remove(id, version)` | Queues removal of this section. Returns false if the section is missing or the stored version is newer. |

Call these on the game thread during play. Check `CanWrite` before offering an upgrade or a reward. It checks the slot and section version. Still check the result of `Write` before taking payment. A section can be too large or contain invalid JSON, and a disk write can fail later.

Both methods update the section in memory. The API writes it to disk after the game saves successfully. Quitting without saving discards your changes.

- Use up to 128 lowercase letters, digits, dots, underscores or hyphens. `wardrobe` and names starting with `sniccup.maps.` are reserved. Plugins run in the same process and can access each other's sections.
- Pass a JSON object up to 1,048,576 characters and 32 levels deep. Keep the whole file under 16 MiB. I reserve 4 MiB for clothing. Use finite numbers. The API keeps the digits you pass in a decimal or exponent. It rejects `NaN` and infinity.
- Start with version 1. Read the old version before you change the layout. If it's newer than your plugin understands, leave it alone. Both writes and removals reject downgrades.
- Keep frequently used values in memory. Write when something changes. Each write checks and prepares that section. A save reuses the sections you haven't changed. The file write runs in the background.

## Save a large section

I use `Write` for small changes like a counter. If you're saving a lot of data at once, use `WriteAsync`. Pass in your JSON on the game thread. The API parses it, checks the numbers and prepares the row on a worker thread. Building the string yourself still takes time.

```csharp
// inside a BepInEx plugin
async System.Threading.Tasks.Task SaveJournal(string json)
{
    if (!await ModData.WriteAsync("example.lighthouse", 1, json))
        Logger.LogWarning("Couldn't update the journal.");
}
```

Use `await` or yield in a coroutine until the task finishes. Don't call `Wait()` or read `Result` while it's still running. The game thread has to apply the change.

- `TryRead` returns the last accepted value until the task succeeds. A false result leaves that value alone.
- While a section is busy, `CanWrite`, `Write` and `Remove` return false for that ID. You can queue another `WriteAsync`. Changes are checked in order, including version changes.
- To include data in the current save, call `WriteAsync` before your `Saving` handler returns. The save waits in the background for those entries. Later changes go into the next save.
- Leaving a slot drops any pending edits that weren't part of a save. A true result means the API accepted the data. It doesn't guarantee that the game saved.
- The queue holds up to 64 requests or 16,777,216 characters across all mods. If it's full, the new call returns false. Keep the latest change and retry later.

## Keep data in memory

For a counter like [Island Notes](../Examples/IslandNotes/IslandNotes.cs), read it once when the character loads, update it as you play and write it when the game saves. Subscribe in `Awake` and unsubscribe in `OnDestroy`. Each event gives you the slot number.

| Event | When it runs |
| --- | --- |
| `ModData.Loaded` | After the game loads a character. Use `TryRead` here. If an earlier save for the slot is still finishing, the event waits for it. |
| `ModData.Saving` | When the game starts saving a loaded slot. Call `Write` here to include changes in this save. |
| `ModData.Unloaded` | When the character is cleared or another slot starts loading. Clear your cached data here. |

`Saving` doesn't mean the save succeeded. If the game cancels or fails, your queued changes stay in memory for the next save. Don't start another game save from a callback. The game creates the first save for a new character before `Loaded` runs, so initialize missing data in `Loaded` and save it next time.

## Moving a save

Copy the game's saves and the `Wardrobe` folder together. Slot 0 uses `Wardrobe/0.json`. Outfits, clothing purchases, map NPC history and plugin sections share this file. Animal traits stay with the herd, requests and breeds. Map items stay in the game's inventory.

Close the game before you edit or restore a file. If its timestamp changes while the slot is open, the API skips the write and logs a warning. Reload the slot to pick up the change.

The API reads older outfit files and converts them on the next change. Keep a backup before trying this branch. If you switch back to 2.3.0, restore the older files too.

The in-game copy option copies the shared file and its backup. Deleting or reusing a slot moves its old files aside with an `.orphan-` suffix. Removing a plugin leaves its section in place. If the file is damaged, check [backup recovery](Reference.md#wardrobe-backups) and `BepInEx/LogOutput.log`.
