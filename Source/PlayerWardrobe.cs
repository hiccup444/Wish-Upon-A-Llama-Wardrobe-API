using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        public static bool PlayerReady { get { return Main && Plugin.PlayerReady(); } }

        public static bool IsOwned(string key)
        {
            var p = Find(key);
            return p != null && PlayerReady && Plugin.Available(p);
        }

        public static bool Grant(string key) { return Plugin.ChangeOwner(Find(key), true); }
        public static bool Revoke(string key) { return Plugin.ChangeOwner(Find(key), false); }

        public static string GetEquipped(Slot slot)
        {
            return (uint)slot < 7 && PlayerReady ? Plugin.Wearing((int)slot) : null;
        }

        public static bool Equip(string key)
        {
            var p = Find(key);
            if (p == null || !Plugin.CanChange()) return false;
            var outfit = Plugin.Snapshot();
            outfit[(int)p.category] = p.key;
            return Plugin.ChangeClothes(outfit);
        }

        public static bool Unequip(Slot slot)
        {
            if ((uint)slot >= 7 || !Plugin.CanChange()) return false;
            var outfit = Plugin.Snapshot();
            outfit[(int)slot] = null;
            return Plugin.ChangeClothes(outfit);
        }

        public static bool SaveOutfit(string name) { return Plugin.SaveLook(name); }
        public static bool ApplyOutfit(string name) { return Plugin.UseLook(name); }
        public static bool DeleteOutfit(string name) { return Plugin.RemoveLook(name); }
        public static string[] GetOutfits() { return PlayerReady ? Plugin.Names() : new string[0]; }

        public static Color32? GetDye(Slot slot, int channel = 0)
        {
            return PlayerReady ? Plugin.Dye(slot, channel) : null;
        }

        public static bool SetDye(Slot slot, Color32? color, int channel = 0)
        {
            return Plugin.CanChange() && Plugin.ChangeDye(slot, color, channel);
        }
    }

    public sealed partial class Plugin
    {
        [Serializable]
        sealed class Look
        {
            public string name;
            public string[] items, dyes;
        }

        internal static bool PlayerReady()
        {
            if (!instance || !Wardrobe.Events.Ready || GameSaveManager.SelectedAccountId < 0) return false;
            var player = Data<Player>();
            if (!player || player.appearance == null || string.IsNullOrEmpty(player.playerName)) return false;
            Load(player);
            return loadedSlot >= 0 && loadedSlot == GameSaveManager.SelectedAccountId;
        }

        internal static bool CanChange()
        {
            return Wardrobe.Main && !Wardrobe.Events.busy && (!editing || !editing.isActiveAndEnabled) && PlayerReady();
        }

        static void Dirty()
        {
            var player = Data<Player>();
            if (string.IsNullOrEmpty(outfit.owner))
            {
                outfit.owner = player.playerName;
                outfit.original = Vanilla(player.appearance);
            }
            changed = true;
            revision++;
        }

        internal static string Wearing(int index)
        {
            var p = index < 4 ? Current(index) : Extra(outfit.extra[index - 4], index - 4);
            return p == null || p.failed ? null : p.key;
        }

        internal static string[] Snapshot()
        {
            var result = new string[7];
            for (int i = 0; i < result.Length; i++) result[i] = Wearing(i);
            return result;
        }

        internal static bool ChangeOwner(Piece p, bool give)
        {
            if (p == null || !CanChange() || p.definition.unlock == null && p.definition.shop == null) return false;
            if (give)
            {
                if (!p.Front()) return false;
                Grant(p.key, Data<Player>());
                return true;
            }
            if (!owned.Contains(p.key)) return false;
            var before = Snapshot();
            int index = (int)p.category;
            owned.Remove(p.key);
            outfit.owned.RemoveAll(id => id == p.key);
            if (index < 4 && outfit.items[index] == p.key) outfit.items[index] = null;
            if (index >= 4 && outfit.extra[index - 4] == p.key) outfit.extra[index - 4] = null;
            Dirty();
            if (before[index] == p.key) RefreshPlayer();
            Wardrobe.Events.Revoked(p.key);
            Wardrobe.Events.Changed(before);
            return true;
        }

        static void RefreshPlayer()
        {
            // A cutscene can have a second copy of the player.
            foreach (var socket in UnityEngine.Object.FindObjectsByType<PlayerGearSocket>(FindObjectsSortMode.None))
                if (socket.isPlayer && socket.player && Array.IndexOf(Layer.keys, socket.bodyPart) >= 0)
                    try { socket.SetupAnimations(); }
                    catch (Exception ex) { Warn("Couldn't refresh " + socket.bodyPart + ": " + ex.Message); }
        }

        internal static bool ChangeClothes(string[] items, string[] dyes = null)
        {
            if (items == null || items.Length != 7 || dyes != null && dyes.Length != 21) return false;
            // Check the whole outfit before taking anything off.
            for (int i = 0; i < items.Length; i++)
            {
                if (string.IsNullOrEmpty(items[i])) continue;
                var p = Wardrobe.Find(items[i]);
                if (p == null || (int)p.category != i || !Available(p) || !p.Prepare()) return false;
            }
            var before = Snapshot();
            Array.Copy(items, outfit.items, 4);
            Array.Copy(items, 4, outfit.extra, 0, 3);
            bool dyed = false;
            if (dyes != null)
            {
                for (int i = 0; i < dyes.Length; i++)
                    if ((dyes[i] ?? "") != (outfit.dyes[i] ?? "")) dyed = true;
                outfit.dyes = (string[])dyes.Clone();
            }
            Dirty();
            RefreshPlayer();
            Wardrobe.Events.Changed(before, dyed);
            return true;
        }

        static Look Named(string name)
        {
            return outfit.looks.Find(o => o != null && string.Equals(o.name, name, StringComparison.OrdinalIgnoreCase));
        }

        internal static string[] Names()
        {
            return outfit.looks.ConvertAll(o => o.name).ToArray();
        }

        internal static bool SaveLook(string name)
        {
            if (!CanChange() || string.IsNullOrWhiteSpace(name) || name.Length > 64 || name != name.Trim()) return false;
            var look = Named(name);
            if (look == null)
            {
                if (outfit.looks.Count >= 100) return false;
                outfit.looks.Add(look = new Look { name = name });
            }
            look.items = Snapshot();
            look.dyes = (string[])outfit.dyes.Clone();
            Dirty();
            return true;
        }

        internal static bool UseLook(string name)
        {
            if (!CanChange()) return false;
            var look = Named(name);
            return look != null && ChangeClothes(look.items, look.dyes);
        }

        internal static bool RemoveLook(string name)
        {
            if (!CanChange() || !outfit.looks.Remove(Named(name))) return false;
            Dirty();
            return true;
        }

        internal static Color32? Dye(Slot slot, int channel)
        {
            if ((uint)slot >= 7 || (uint)channel >= 3) return null;
            string value = outfit.dyes[(int)slot * 3 + channel];
            Color color;
            if (!string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out color)) return (Color32)color;
            return null;
        }

        internal static bool ChangeDye(Slot slot, Color32? color, int channel)
        {
            if ((uint)slot >= 7 || (uint)channel >= 3) return false;
            var p = Wardrobe.Find(Wearing((int)slot));
            if (color.HasValue && (p == null || !(p.dye && channel == 0 || p.art != null && p.art.dyed))) return false;
            int i = (int)slot * 3 + channel;
            string value = color.HasValue ? "#" + ColorUtility.ToHtmlStringRGB(color.Value) : null;
            if ((outfit.dyes[i] ?? "") == (value ?? "")) return true;
            outfit.dyes[i] = value;
            Dirty();
            RefreshPlayer();
            Wardrobe.Events.Changed(Snapshot(), true);
            return true;
        }
    }
}
