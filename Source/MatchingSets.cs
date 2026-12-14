using System;
using System.Collections.Generic;
using System.IO;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        public static class Npcs
        {
            public static string[] GetOutfit(int characterId)
            {
                int day = Plugin.Today();
                if (day < 0 || (uint)characterId >= TownWardrobe.count) return null;
                var result = new TownWardrobe.Choice[7];
                TownWardrobe.Pick(characterId, day, result);
                return Array.ConvertAll(result, c => c == null ? null : c.key);
            }

            public static bool SetOutfit(int characterId, params string[] keys)
            {
                if (!Plugin.CanChange() || (uint)characterId >= TownWardrobe.count || keys == null || keys.Length > 7) return false;
                var choices = new TownWardrobe.Choice[7];
                foreach (var key in keys)
                {
                    if (string.IsNullOrEmpty(key)) continue;
                    var p = Find(key);
                    if (p == null || choices[(int)p.category] != null) return false;
                    var pick = TownWardrobe.ForPerson(characterId, p);
                    if (!pick.piece.Prepare()) return false;
                    choices[pick.slot] = pick;
                }
                TownWardrobe.Override(characterId, choices);
                Plugin.RefreshNpcs();
                return true;
            }

            public static bool ResetOutfit(int characterId)
            {
                if (!Plugin.CanChange() || (uint)characterId >= TownWardrobe.count) return false;
                TownWardrobe.Override(characterId, null);
                return true;
            }
        }
    }

    public sealed partial class Plugin
    {
        internal static int Today()
        {
            var clock = Wardrobe.PlayerReady ? Data<CurTime>() : null;
            return clock ? clock.days : -1;
        }
    }

    internal static partial class TownWardrobe
    {
        static readonly Choice[][] overrides = new Choice[count][];
        static readonly HashSet<string> broken = new HashSet<string>();

        internal static void Override(int id, Choice[] choices)
        {
            overrides[id] = choices;
            version++;
        }

        internal static void ClearOverrides()
        {
            Array.Clear(overrides, 0, count);
            version++;
        }

        internal static Choice ForPerson(int id, Piece p)
        {
            if (pools[id] != null)
                foreach (var pick in pools[id]) if (pick.key == p.key) return pick;
            return new Choice { fit = new NpcOutfit { characterId = id }, piece = p, slot = (int)p.category, key = p.key };
        }

        static string SetId(Piece p, NpcOutfit fit)
        {
            if (fit.set == null) return null;
            return p.key.Substring(0, p.key.IndexOf('/')) + "/" + fit.set + "/" + fit.characterId;
        }

        internal static void CheckSet(Piece p)
        {
            if (p.definition.npcs == null) return;
            foreach (var fit in p.definition.npcs)
            {
                if (fit.set == null) continue;
                var group = SetId(p, fit);
                var list = pools[fit.characterId];
                if (list == null) continue;
                foreach (var old in list)
                    if (old.group == group && (old.slot == (int)p.category || old.seasons != Mask(fit.seasons)))
                        throw new InvalidDataException("Use different slots and the same seasons for each piece in " + fit.set);
            }
        }

        // One roll for the whole set. Loose pieces can fill the spare slots.
        static void Match(List<Choice> available, int season, uint salt, Choice[] result)
        {
            Choice winner = null;
            uint best = 0;
            foreach (var c in available)
            {
                if (c.group == null || (c.seasons & season) == 0 || broken.Contains(c.group)) continue;
                uint score = Score(c.seed ^ salt);
                if (winner == null || score > best || score == best && string.CompareOrdinal(c.group, winner.group) < 0)
                {
                    winner = c;
                    best = score;
                }
            }
            if (winner == null) return;
            foreach (var c in available)
                if (c.group == winner.group) result[c.slot] = c;
        }

        internal static void CheckArtwork(Choice[] picks)
        {
            foreach (var pick in picks)
            {
                if (pick == null || pick.group == null || pick.piece.Prepare()) continue;
                broken.Add(pick.group);
                for (int i = 0; i < picks.Length; i++)
                    if (picks[i] != null && picks[i].group == pick.group) picks[i] = null;
                return;
            }
        }
    }
}
