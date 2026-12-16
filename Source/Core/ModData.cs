using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using Newtonsoft.Json;
using Sniccup.Wardrobe;
using Api = Sniccup.Wardrobe.Wardrobe;

namespace Sniccup.Saves
{
    public static class ModData
    {
        static Plugin host;
        static SlotFile current;
        static int unreadable = -1;
        static readonly HashSet<int> failedResets = new HashSet<int>();
        static long number;
        static readonly Dictionary<int, long> committed = new Dictionary<int, long>();
        internal static event Action<int> Saving;
        internal static event Action<int, int> Resetting;
        internal static event Action Unloading;

        internal static void Start(Plugin plugin)
        {
            var h = new Harmony("sniccup.llama.saves");
            try
            {
                h.Patch(AccessTools.DeclaredMethod(typeof(PlatformManager), "SaveFile"), postfix: Hook("Saved"));
                h.Patch(AccessTools.DeclaredMethod(typeof(AccountListCreator), "ResetSlotPreferences"), postfix: Hook("Reset"));
                h.Patch(AccessTools.DeclaredMethod(typeof(GameSaveManager), "LoadScriptables"), prefix: Hook("Forget"));
                h.Patch(AccessTools.DeclaredMethod(typeof(Player), "Clear"), postfix: Hook("Forget"));
                host = plugin;
            }
            catch
            {
                h.UnpatchSelf();
                throw;
            }
        }

        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(ModData), name); }

        internal static bool Installed { get { return host; } }

        internal static SlotFile Current
        {
            get
            {
                if (!Api.Main || !host) return null;
                int slot = GameSaveManager.SelectedAccountId;
                if (slot < 0 || slot == unreadable || failedResets.Contains(slot)) return null;
                if (current != null && current.slot == slot) return current;
                try { current = SlotFile.Open(slot); }
                catch (Exception e)
                {
                    current = null;
                    unreadable = slot;
                    Plugin.Warn("Can't open mod data for slot " + slot + ". " + e.Message);
                }
                return current;
            }
        }

        static bool Valid(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 128 || id == SlotFile.clothing) return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return false;
            return true;
        }

        public static bool Ready
        {
            get
            {
                if (!Api.Main || !host || GameSaveManager.SelectedAccountId < 0) return false;
                var player = Plugin.Data<Player>();
                return player && !string.IsNullOrEmpty(player.playerName) && Current != null;
            }
        }

        public static bool TryRead(string id, out int version, out string json)
        {
            version = 0;
            json = null;
            var file = Valid(id) && Ready ? current : null;
            if (file == null) return false;
            var data = file.Get(id, out version);
            if (data == null) return false;
            json = data.ToString(Formatting.None);
            return true;
        }

        public static bool Write(string id, int version, string json)
        {
            if (!Valid(id) || version < 1 || string.IsNullOrEmpty(json) || json.Length > 1024 * 1024) return false;
            if (!Ready) return false;
            try { return current.Set(id, version, SlotFile.Parse(json, 32)); }
            catch (JsonException e)
            {
                Plugin.Warn(id + ": " + e.Message);
                return false;
            }
        }

        public static bool Remove(string id, int version)
        {
            var file = Valid(id) && Ready ? current : null;
            return file != null && file.Set(id, version, null);
        }

        static void Forget()
        {
            current = null;
            unreadable = -1;
            if (Unloading != null) Unloading();
        }

        static void Reset(int slot, int copyFrom)
        {
            if (slot < 0 || slot == copyFrom) return;
            committed[slot] = ++number;
            if (current != null && current.slot == slot) current = null;
            failedResets.Remove(slot);
            if (unreadable == slot) unreadable = -1;
            if (Resetting != null) Resetting(slot, copyFrom);
            try { SlotFile.Reset(slot, copyFrom); }
            catch (Exception e)
            {
                failedResets.Add(slot);
                Plugin.Warn("Can't reset mod data for slot " + slot + ". " + e.Message);
            }
        }

        static void Saved(string fileName, Task<SaveResult> __result)
        {
            int slot = GameSaveManager.SelectedAccountId;
            if (slot < 0 || fileName != slot + "_save.dat" || __result == null) return;
            if (Saving != null)
                foreach (Action<int> capture in Saving.GetInvocationList())
                    try { capture(slot); }
                    catch (Exception e) { Plugin.Warn("Couldn't capture " + capture.Method.Name + ". " + e.Message); }

            var file = current;
            if (file == null || file.slot != slot || !file.dirty) return;
            try
            {
                // another purchase can land while Steam is saving
                string json = file.Snapshot();
                long ticket = ++number;
                if (__result.IsCompleted) Commit(__result, file, ticket, file.revision, json);
                else host.StartCoroutine(Finish(__result, file, ticket, file.revision, json));
            }
            catch (Exception e) { Plugin.Warn("Couldn't capture mod data. " + e.Message); }
        }

        static IEnumerator Finish(Task<SaveResult> save, SlotFile file, long ticket, int revision, string json)
        {
            while (!save.IsCompleted) yield return null;
            Commit(save, file, ticket, revision, json);
        }

        static void Commit(Task<SaveResult> save, SlotFile file, long ticket, int revision, string json)
        {
            if (save.Status != TaskStatus.RanToCompletion || save.Result != SaveResult.Success) return;
            long last;
            if (committed.TryGetValue(file.slot, out last) && last >= ticket) return;
            committed[file.slot] = ticket;
            try { file.Commit(json, revision); }
            catch (Exception e) { Plugin.Warn("Couldn't save mod data for slot " + file.slot + ". " + e.Message); }
        }
    }
}
