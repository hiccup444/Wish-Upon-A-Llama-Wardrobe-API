using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    [BepInPlugin(Wardrobe.Guid, "Wardrobe API", Wardrobe.Version)]
    [BepInProcess("Wish Upon A Llama.exe")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        internal static readonly string[] slots = { "HairStyle", "Tops", "Bottoms", "Accessory" };
        static Plugin instance;
        Harmony hooks;

        internal static void Warn(string message) { instance.Logger.LogWarning(message); }

        void Awake()
        {
            instance = this;
            Wardrobe.mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            hooks = new Harmony(Wardrobe.Guid);
            try
            {
                try { Registration.Scan(); }
                finally { SheetFile.FinishScan(); }
                Post(typeof(BodyPartsUnlocked.Iterator), "GetCurrBodyPart", "FrontFrame");
                HookShop();
                HookExtras();
                Post(typeof(CharacterCreation), "UpdateStateFromPlayerSO", "Choices");
                Post(typeof(CharacterCreation), "LocBodyPart", "Label");
                Post(typeof(PlayerDesignComplex), "RenderUsingPlayerSO", "Portrait");
                foreach (string method in new[] { "UpdateHair", "UpdateOutfit", "UpdateBottoms", "UpdateAccessory" })
                    Post(typeof(PlayerDesign), method, "Preview");
                Post(typeof(PlatformManager), "SaveFile", "Saved");
                Post(typeof(AccountListCreator), "ResetSlotPreferences", "ResetSlot");
                Post(typeof(Player), "Clear", "Forget");
                hooks.Patch(AccessTools.DeclaredMethod(typeof(GameSaveManager), "LoadScriptables"), prefix: Patch("Forget"));
                foreach (var method in AccessTools.GetDeclaredMethods(typeof(PlayerGearSocket)))
                    if (method.Name == "SetupAnimations") hooks.Patch(method, postfix: Patch("Dress"));
                // patch last so custom IDs stay out of the game save
                hooks.Patch(AccessTools.DeclaredMethod(typeof(Player), "setAppearance"), prefix: Patch("Equip"));
                try
                {
                    Post(typeof(GenericCharacter), "OnEnable", "DressNpc");
                }
                catch (Exception e) { Warn("NPC clothing unavailable. " + e.Message); }
                StartCoroutine(Trim());
                TraitOdds.Configure(Config);
                AnimalHooks.Start(Logger);
                Sniccup.Maps.Travel.Start(this);
                StartCoroutine(Ready());
                Logger.LogInfo("Registered cosmetics: " + Wardrobe.Count);
            }
            catch (Exception ex)
            {
                hooks.UnpatchSelf();
                Logger.LogError("Wardrobe disabled: " + ex);
            }
        }

        System.Collections.IEnumerator Ready()
        {
            yield return null;
            Wardrobe.Events.Loaded();
        }

        static HarmonyMethod Patch(string name) { return new HarmonyMethod(typeof(Plugin), name); }

        void Post(System.Type type, string target, string method)
        {
            hooks.Patch(AccessTools.DeclaredMethod(type, target), postfix: Patch(method));
        }

        static void FrontFrame(ref BodyPart __result)
        {
            if (!__result || __result.bodyPartSprite) return;
            Piece piece;
            if (!Wardrobe.pieces.TryGetValue(__result.name, out piece) || piece.part != __result) return;
            // The changing room reads sprite.rect straight away.
            if (!piece.Front()) __result = defaults[piece.slot];
        }

        static void Label(string rawName, ref string __result)
        {
            Piece piece;
            if (rawName != null && Wardrobe.pieces.TryGetValue(rawName, out piece)) __result = piece.Name;
        }

        // NPCs and unlocks use the original lists too
        static BodyPartsUnlocked.Iterator AddChoices(int slot, BodyPartsUnlocked.Iterator original,
            List<BodyPart> parts, List<string> unlocked)
        {
            var all = new List<BodyPart>(parts);
            var names = new List<string>(unlocked);
            string selected = original.GetCurrBodyPartName();
            defaults[slot] = original.GetCurrBodyPart();
            foreach (var piece in Registration.categories[slot])
            {
                if (!Available(piece) || piece.failed) continue;
                all.Add(piece.part);
                names.Add(piece.key);
                if (piece.key == outfit.items[slot]) selected = piece.key;
            }
            return new BodyPartsUnlocked.Iterator(all, names, selected);
        }

        static void Choices(CharacterCreation __instance, ref BodyPartsUnlocked.Iterator ___hairstyleIt,
            ref BodyPartsUnlocked.Iterator ___topsIt, ref BodyPartsUnlocked.Iterator ___bottomsIt,
            ref BodyPartsUnlocked.Iterator ___accessoriesIt)
        {
            Load(__instance.player);
            if (Wardrobe.Count == 0) return;
            Rewards(__instance.player);
            var parts = __instance.bodyPartManager;
            var unlocked = __instance.bodyPartsUnlocked.m;
            ___hairstyleIt = AddChoices(0, ___hairstyleIt, parts.hairStyles, unlocked.hairStyleNames);
            ___topsIt = AddChoices(1, ___topsIt, parts.tops, unlocked.topsNames);
            ___bottomsIt = AddChoices(2, ___bottomsIt, parts.bottoms, unlocked.bottomsNames);
            ___accessoriesIt = AddChoices(3, ___accessoriesIt, parts.accessories, unlocked.accessoryNames);
            StartExtras(__instance);
        }

        static void Preview(PlayerDesign __instance, Sprite sprite)
        {
            PortraitLayers.Refresh(__instance);
            if (!sprite || Wardrobe.Count == 0) return;
            for (int i = 0; i < slots.Length; i++)
            {
                var image = ImageFor(__instance, i);
                if (!image || image.sprite != sprite) continue;
                var prior = image.GetComponent<PreviewSize>();
                if (prior) prior.Restore();
            }
            Piece piece;
            if (!Wardrobe.previews.TryGetValue(sprite, out piece)) return;
            Apply(__instance, piece);
        }

        static void Apply(PlayerDesign design, Piece piece)
        {
            Image image = ImageFor(design, piece.slot);
            var sprite = piece.Front();
            if (!image || !sprite) return;
            var box = image.rectTransform;
            var size = image.GetComponent<PreviewSize>();
            if (!size) size = image.gameObject.AddComponent<PreviewSize>();
            size.Set(box, sprite, piece.slot == 3);
            image.sprite = sprite;
            image.color = Layer.Tint(piece, image.color);
        }

        static Image ImageFor(PlayerDesign design, int slot)
        {
            return slot == 0 ? design.hair : slot == 1 ? design.tops : slot == 2 ? design.bottoms : design.accessory;
        }

        static void Portrait(PlayerDesignComplex __instance)
        {
            if (Wardrobe.Count == 0) return;
            Load(__instance.player);
            for (int i = 0; i < slots.Length; i++)
            {
                var piece = Current(i);
                if (piece == null || !piece.Front()) continue;
                // let the game sort first
                if (i == 1 && __instance.tops)
                    __instance.UpdateOutfit(piece.Front(), __instance.tops.color, piece.part.sortTop);
                else if (i == 2 && __instance.bottoms)
                    __instance.UpdateBottoms(piece.Front(), __instance.bottoms.color, piece.part.sortTop);
                else Apply(__instance, piece);
            }
            ExtraImages(__instance, outfit.extra, AccessoryColor(__instance.player));
        }

        static void Dress(PlayerGearSocket __instance)
        {
            if (Wardrobe.Count == 0 || !__instance.isPlayer || !__instance.player) return;
            int index = Array.IndexOf(Layer.keys, __instance.bodyPart);
            if (index < 0) return;
            Load(__instance.player);
            var piece = Current(index);
            if (index == 3) ExtraGear(__instance);
            if (piece != null && index != 0)
            {
                var group = __instance.GetComponent<SortingGroup>();
                if (group) group.sortingOrder = piece.part.sortTop ? 1 : index == 3 ? 2 : 0;
            }
            var layer = __instance.GetComponent<Layer>();
            if (piece != null && !layer) layer = __instance.gameObject.AddComponent<Layer>();
            if (layer) layer.Wear(__instance, piece);
            OutfitRenderer.Bind(__instance);
        }

        [Serializable]
        sealed class Outfit
        {
            public string owner;
            public string[] dyes = new string[21];
            public List<Look> looks = new List<Look>();
            public string[] extra = new string[3];
            public List<string> owned = new List<string>();
            public string[] items = new string[4];
            public string[] original = new string[4];
        }

        static readonly BodyPart[] defaults = new BodyPart[4];
        // Fast ownership checks in the shop
        static readonly HashSet<string> owned = new HashSet<string>(StringComparer.Ordinal);
        static Outfit outfit = new Outfit();
        static int loadedSlot = -2;
        static bool changed;
        static int revision;
        static long saveNumber;
        static readonly Dictionary<int, long> committed = new Dictionary<int, long>();
        static string FileFor(int slot)
        {
            return Path.Combine(Application.persistentDataPath, "Wardrobe", slot + ".json");
        }

        System.Collections.IEnumerator Trim()
        {
            var wait = new WaitForSecondsRealtime(2);
            while (true)
            {
                yield return wait;
                TrimIcons();
                var list = TexturePool.loaded;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var piece = list[i];
                    if (piece.users != 0 || Array.IndexOf(outfit.items, piece.key) >= 0 ||
                        Array.IndexOf(outfit.extra, piece.key) >= 0) continue;
                    if (editing && (pendingExtras != null && Array.IndexOf(pendingExtras, piece.key) >= 0 ||
                        ImageUses(editing.playerDesign, piece))) continue;
                    TexturePool.Unload(piece);
                    list.RemoveAt(i);
                }
            }
        }

        static bool ImageUses(PlayerDesign design, Piece piece)
        {
            if (!design) return false;
            var image = ImageFor(design, piece.slot);
            return image && image.sprite == piece.frames[0];
        }

        static void Forget()
        {
            revision++;
            owned.Clear();
            TownWardrobe.ClearOverrides();
            outfit = new Outfit();
            loadedSlot = -2;
            changed = false;
        }

        // copy, delete or first save
        static void ResetSlot(int slot, int copyFrom)
        {
            if (slot < 0 || slot == copyFrom) return;
            committed[slot] = ++saveNumber;
            if (copyFrom < 0 && slot == GameSaveManager.SelectedAccountId && changed && loadedSlot < 0)
                loadedSlot = slot;
            else if (loadedSlot == slot) Forget();
            try
            {
                string path = FileFor(slot);
                string suffix = ".orphan-" + DateTime.UtcNow.Ticks;
                if (File.Exists(path)) File.Move(path, path + suffix);
                if (File.Exists(path + ".bak")) File.Move(path + ".bak", path + suffix + ".bak");
                if (copyFrom < 0) return;
                var source = FileFor(copyFrom);
                if (File.Exists(source)) File.Copy(source, path);
                if (File.Exists(source + ".bak")) File.Copy(source + ".bak", path + ".bak");
            }
            catch (Exception ex) { Warn("Couldn't update the outfit for slot " + slot + ": " + ex.Message); }
        }

        static string[] Vanilla(Player.Appearance a)
        {
            return new[] { a.hairStyleName, a.topsName, a.bottomsName, a.accessoryName };
        }

        static readonly JsonSerializerSettings wardrobeJson = new JsonSerializerSettings {
            TypeNameHandling = TypeNameHandling.None, MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace, MaxDepth = 10
        };

        const int maxOutfit = 4 * 1024 * 1024;

        static Outfit ReadOutfit(string path)
        {
            var file = new FileInfo(path);
            if (file.Length > maxOutfit) throw new InvalidDataException("Outfit file is over 4 MiB.");
            var saved = JsonConvert.DeserializeObject<Outfit>(File.ReadAllText(path), wardrobeJson);
            if (saved == null || string.IsNullOrEmpty(saved.owner) || saved.items == null || saved.items.Length != 4 ||
                saved.original == null || saved.original.Length != 4 || saved.owned == null ||
                saved.extra == null || saved.extra.Length != 3)
                throw new InvalidDataException("Incomplete outfit data.");
            if (saved.looks == null) saved.looks = new List<Look>();
            saved.looks.RemoveAll(o => o == null || string.IsNullOrEmpty(o.name));
            if (saved.dyes == null || saved.dyes.Length != 21) saved.dyes = new string[21];
            return saved;
        }

        static void Load(Player player)
        {
            int slot = GameSaveManager.SelectedAccountId;
            if (slot == loadedSlot || !player || player.appearance == null) return;
            if (loadedSlot == -1 && changed && slot >= 0 && outfit.owner == player.playerName)
            {
                loadedSlot = slot;
                return;
            }
            Forget();
            loadedSlot = slot;
            if (slot < 0 || string.IsNullOrEmpty(player.playerName)) { loadedSlot = -2; return; }
            try
            {
                string path = FileFor(slot);
                if (!File.Exists(path) && !File.Exists(path + ".bak")) return;
                Outfit saved;
                try { saved = ReadOutfit(path); }
                catch (Exception ex)
                {
                    Warn("Couldn't read " + path + ": " + ex.Message);
                    if (!File.Exists(path + ".bak")) return;
                    saved = ReadOutfit(path + ".bak");
                    if (saved.owner != player.playerName) return;
                    Warn("Using the previous outfit for slot " + slot + ".");
                    changed = true;
                }
                if (saved.owner != player.playerName) return;
                string[] current = Vanilla(player.appearance);
                for (int i = 0; i < slots.Length; i++)
                    if (current[i] != saved.original[i]) saved.items[i] = null;
                owned.UnionWith(saved.owned);
                outfit = saved;
            }
            catch (Exception ex) { Warn("Couldn't read outfit: " + ex.Message); }
        }

        static Piece Current(int index)
        {
            Piece piece;
            string key = outfit.items[index];
            return !string.IsNullOrEmpty(key) && Wardrobe.pieces.TryGetValue(key, out piece) && !piece.failed && piece.slot == index && piece.definition.slot == null && Available(piece) ? piece : null;
        }

        static void Equip(Player __instance, ref string hairStyleName, ref string topsName, ref string bottomsName, ref string accessoryName)
        {
            Load(__instance);
            if (Wardrobe.Count == 0 && string.IsNullOrEmpty(outfit.owner)) return;
            if (!string.IsNullOrEmpty(outfit.owner) && outfit.owner != __instance.playerName) changed = true;
            revision++;
            loadedSlot = GameSaveManager.SelectedAccountId;
            if (__instance.appearance == null) __instance.appearance = new Player.Appearance();
            var before = Snapshot();
            string[] selected = { hairStyleName, topsName, bottomsName, accessoryName };
            var prior = Vanilla(__instance.appearance);
            for (int i = 0; i < slots.Length; i++)
            {
                Piece piece;
                if (selected[i] != null && Wardrobe.pieces.TryGetValue(selected[i], out piece) && Available(piece))
                {
                    if (!piece.failed) outfit.items[i] = selected[i];
                    selected[i] = string.IsNullOrEmpty(prior[i]) && defaults[i] ? defaults[i].name : prior[i];
                    changed = true;
                }
                else if (Current(i) != null || selected[i] != prior[i])
                {
                    changed |= !string.IsNullOrEmpty(outfit.items[i]);
                    outfit.items[i] = null;
                }
            }
            hairStyleName = selected[0];
            topsName = selected[1];
            bottomsName = selected[2];
            accessoryName = selected[3];
            outfit.original = selected;
            outfit.owner = __instance.playerName;
            CommitExtras(__instance);
            Wardrobe.Events.Changed(before);
        }

        static void Saved(string fileName, Task<SaveResult> __result)
        {
            if (!changed || loadedSlot < 0 || loadedSlot != GameSaveManager.SelectedAccountId ||
                fileName != loadedSlot + "_save.dat" || __result == null) return;
            try
            {
                // another purchase can land mid-save
                var pending = new OutfitSave {
                    slot = loadedSlot,
                    version = revision,
                    number = ++saveNumber,
                    json = JsonConvert.SerializeObject(outfit, Formatting.Indented, wardrobeJson)
                };
                if (__result.IsCompleted) WriteOutfit(__result, pending);
                else instance.StartCoroutine(WaitForSave(__result, pending));
            }
            catch (Exception ex) { Warn("Couldn't capture outfit: " + ex.Message); }
        }

        sealed class OutfitSave
        {
            internal int slot, version;
            internal long number;
            internal string json;
        }

        static System.Collections.IEnumerator WaitForSave(Task<SaveResult> save, OutfitSave pending)
        {
            while (!save.IsCompleted) yield return null;
            WriteOutfit(save, pending);
        }

        static void WriteOutfit(Task<SaveResult> save, OutfitSave pending)
        {
            if (save.Status != TaskStatus.RanToCompletion || save.Result != SaveResult.Success) return;
            long last;
            if (committed.TryGetValue(pending.slot, out last) && last >= pending.number) return;
            // ignore older saves even if this write needs a retry
            committed[pending.slot] = pending.number;
            try
            {
                string path = FileFor(pending.slot);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path + ".tmp", pending.json);
                if (File.Exists(path))
                {
                    string backup = path + ".bak";
                    try { ReadOutfit(path); }
                    catch (Exception) { backup = path + ".damaged-" + DateTime.UtcNow.Ticks; }
                    File.Replace(path + ".tmp", path, backup);
                }
                else File.Move(path + ".tmp", path);
                if (loadedSlot == pending.slot && revision == pending.version) changed = false;
            }
            catch (Exception ex) { Warn("Couldn't save outfit: " + ex.Message); }
        }
    }
}
