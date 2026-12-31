using System;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        public static partial class Events
        {
            internal static bool busy;
            public static bool Ready { get; private set; }
            public static event Action PacksLoaded;
            public static event Action<string> CosmeticEquipped, CosmeticUnequipped, CosmeticPurchased, CosmeticUnlocked, CosmeticRevoked;
            public static event Action OutfitChanged;

            internal static void Loaded()
            {
                Ready = true;
                Tell(PacksLoaded);
            }

            internal static bool Test(Func<bool> condition)
            {
                if (busy) return false;
                busy = true;
                try { return condition(); }
                finally { busy = false; }
            }

            static void Tell(Delegate handlers, object key = null)
            {
                if (handlers == null || busy) return;
                busy = true;
                try
                {
                    foreach (var handler in handlers.GetInvocationList())
                    {
                        try
                        {
                            if (key == null) ((Action)handler)();
                            else if (key is Animal) ((Action<Animal>)handler)((Animal)key);
                            else ((Action<string>)handler)((string)key);
                        }
                        catch (Exception e) { Plugin.Warn(handler.Method.Name + ": " + e.Message); }
                    }
                }
                finally { busy = false; }
            }

            internal static void Unlocked(string key, bool bought)
            {
                Tell(CosmeticUnlocked, key);
                if (bought) Tell(CosmeticPurchased, key);
            }

            internal static void Revoked(string key) { Tell(CosmeticRevoked, key); }

            internal static void Changed(string[] before, bool dyed = false)
            {
                bool changed = dyed;
                for (int i = 0; i < before.Length; i++)
                {
                    var now = Plugin.Wearing(i);
                    if (string.Equals(before[i] ?? "", now ?? "", StringComparison.Ordinal)) continue;
                    if (!string.IsNullOrEmpty(before[i])) Tell(CosmeticUnequipped, before[i]);
                    if (!string.IsNullOrEmpty(now)) Tell(CosmeticEquipped, now);
                    changed = true;
                }
                if (changed) Tell(OutfitChanged);
            }
        }
    }
}
