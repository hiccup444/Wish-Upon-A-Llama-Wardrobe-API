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
        const int maxSectionChars = 1024 * 1024;
        static Plugin host;
        static SlotFile current;
        static readonly HashSet<int> failedResets = new HashSet<int>();
        static int active = -1, waiting = -1, unreadable = -1;
        static bool capturing, polling;

        public static event Action<int> Loaded;
        public static event Action<int> Saving;
        public static event Action<int> Unloaded;
        internal static event Action<int> Capturing;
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
                h.Patch(AccessTools.DeclaredMethod(typeof(CustomMonoBehaviour), "GSMLoadScriptableObjectsComplete"),
                    postfix: Hook("Open"));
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
                if (SaveQueue.Contains(slot)) return null;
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
            if (string.IsNullOrEmpty(id) || id.Length > 128 || id == SlotFile.clothing ||
                id.StartsWith(SlotFile.mapPrefix, StringComparison.Ordinal)) return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return false;
            return true;
        }

        public static int Slot
        {
            get { return Api.Main && active >= 0 && active == GameSaveManager.SelectedAccountId ? active : -1; }
        }

        public static bool Ready { get { return Slot >= 0 && Current != null; } }

        static void Open()
        {
            int slot = GameSaveManager.SelectedAccountId;
            if (slot < 0 || active == slot || !host) return;
            SaveQueue.Flush();
            if (SaveQueue.Contains(slot))
            {
                waiting = slot;
                return;
            }
            waiting = -1;
            if (Current == null) return;
            active = slot;
            Tell(Loaded, slot);
        }

        static void Tell(Action<int> handlers, int slot)
        {
            if (handlers == null) return;
            foreach (Action<int> call in handlers.GetInvocationList())
                try { call(slot); }
                catch (Exception e) { Plugin.Warn(call.Method.Name + " in slot " + slot + ": " + e.Message); }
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

        public static bool CanWrite(string id, int version)
        {
            return Valid(id) && Ready && current.CanWrite(id, version);
        }

        public static bool Write(string id, int version, string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > maxSectionChars || !CanWrite(id, version)) return false;
            try { return current.Set(id, version, SlotFile.Parse(json, 32)); }
            catch (JsonException e)
            {
                Plugin.Warn(id + ": " + e.Message);
                return false;
            }
        }

        public static Task<bool> WriteAsync(string id, int version, string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > maxSectionChars || !Valid(id) || !Ready)
                return Task.FromResult(false);
            var result = current.Submit(id, version, json);
            Poll();
            return result;
        }

        public static bool Remove(string id, int version)
        {
            var file = Valid(id) && Ready ? current : null;
            return file != null && file.Set(id, version, null);
        }

        static void Forget()
        {
            int previous = active;
            active = waiting = -1;
            if (current != null) current.Leave(false);
            current = null;
            unreadable = -1;
            if (Unloading != null) Unloading();
            if (previous >= 0) Tell(Unloaded, previous);
        }

        static void Reset(int slot, int copyFrom)
        {
            if (slot < 0 || slot == copyFrom) return;
            if (copyFrom >= 0) SaveQueue.Drain(copyFrom);
            SaveQueue.Cancel(slot);
            if (waiting == slot) waiting = -1;
            if (active == slot)
            {
                active = -1;
                Tell(Unloaded, slot);
            }
            if (current != null && current.slot == slot)
            {
                current.Leave(true);
                current = null;
            }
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
            if (capturing) return;
            capturing = true;
            try
            {
                if (active == slot) Tell(Saving, slot);
                // first outfit is saved before the new character finishes loading
                Tell(Capturing, slot);
            }
            finally { capturing = false; }

            var file = current;
            if (file == null || file.slot != slot || !file.dirty) return;
            try
            {
                SaveQueue.Add(file, __result);
                Poll();
            }
            catch (Exception e) { Plugin.Warn("Couldn't capture mod data. " + e.Message); }
        }

        static void Poll()
        {
            if (!polling && !SaveQueue.Empty) host.StartCoroutine(Finish());
        }

        static IEnumerator Finish()
        {
            polling = true;
            try
            {
                while (!SaveQueue.Empty)
                {
                    yield return null;
                    SaveQueue.Flush();
                    if (waiting >= 0 && !SaveQueue.Contains(waiting) && waiting == GameSaveManager.SelectedAccountId) Open();
                }
            }
            finally { polling = false; }
        }
    }
}
