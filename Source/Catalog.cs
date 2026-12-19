using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public enum Slot { HairStyle, Tops, Bottoms, Accessory, Glasses, Earrings, Hat }

    public sealed class Preview : IDisposable
    {
        Piece item;
        internal Preview(Piece piece) { item = piece; item.users++; }
        public Sprite Sprite { get { return item == null ? null : item.frames[0]; } }

        public void Dispose()
        {
            if (item == null) return;
            item.users--;
            item = null;
        }
    }

    public static partial class Wardrobe
    {
        public const string Version = "2.3.1";
        internal static int mainThread;
        internal static bool Main { get { return System.Threading.Thread.CurrentThread.ManagedThreadId == mainThread; } }

        internal static Piece Find(string key)
        {
            Piece piece;
            return Main && key != null && pieces.TryGetValue(key, out piece) ? piece : null;
        }

        public static bool IsRegistered(string key) { return Find(key) != null; }

        // Return a copy. Pack authors can reuse it as a starting point.
        public static Cosmetic GetCosmetic(string key)
        {
            var p = Find(key);
            return p == null ? null : JObject.FromObject(p.definition).ToObject<Cosmetic>();
        }

        public static string[] GetAll(Slot? slot = null)
        {
            if (!Main) return new string[0];
            var keys = new List<string>();
            foreach (var p in pieces.Values)
                if (!slot.HasValue || slot.Value == p.category) keys.Add(p.key);
            keys.Sort(StringComparer.Ordinal);
            return keys.ToArray();
        }

        public static Pack GetPack(string id)
        {
            if (!Main || string.IsNullOrEmpty(id)) return null;
            var items = new List<Cosmetic>();
            foreach (string key in GetAll())
                if (key.StartsWith("wardrobe:" + id + "/", StringComparison.OrdinalIgnoreCase))
                    items.Add(GetCosmetic(key));
            if (items.Count == 0) return null;
            Pack info;
            Registration.packs.TryGetValue(id, out info);
            return new Pack { id = id, name = info == null ? null : info.name,
                author = info == null ? null : info.author, version = info == null ? null : info.version,
                cosmetics = items.ToArray() };
        }

        public static Preview GetPreview(string key)
        {
            var p = Find(key);
            return p != null && p.Front() ? new Preview(p) : null;
        }
    }
}
