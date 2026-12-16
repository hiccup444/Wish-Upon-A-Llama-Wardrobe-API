using System;
using System.Collections.Generic;
using System.IO;

namespace Sniccup.Wardrobe
{
    public sealed class Unlock
    {
        public string[] seasons;
        public int year, day, adoptions, earned, hearts, characterId = -1;
        public string status, condition;
        public bool value;

        internal Unlock Copy()
        {
            var copy = (Unlock)MemberwiseClone();
            if (seasons != null) copy.seasons = (string[])seasons.Clone();
            return copy;
        }

        internal static void Validate(Unlock u)
        {
            if (u == null) return;
            if (u.condition != null && !Registration.valid.IsMatch(u.condition)) throw new InvalidDataException("Use a lowercase condition ID.");
            if (u.day < 0 || u.day > 20 || u.year < 0 || u.adoptions < 0 || u.earned < 0)
                throw new InvalidDataException("Use a day from 1 to 20 and positive year, adoptions and earned values.");
            if (u.hearts < 0 || u.hearts > 10 || u.characterId < -1 || u.characterId > 40 ||
                (u.characterId >= 0) != (u.hearts > 0))
                throw new InvalidDataException("Use characterId (0 to 40) together with hearts (1 to 10).");
            if (u.seasons != null)
            {
                if (u.seasons.Length == 0) throw new InvalidDataException("Choose at least one season.");
                foreach (var season in u.seasons)
                    if (Array.IndexOf(Rules.seasons, season) < 0) throw new InvalidDataException("Unknown season " + season);
            }
            if (u.status != null && string.IsNullOrWhiteSpace(u.status) || u.status == null && u.value)
                throw new InvalidDataException("Set a status ID for the required value.");
        }
    }

    public static partial class Wardrobe
    {
        static readonly Dictionary<string, Func<bool>> conditions = new Dictionary<string, Func<bool>>();
        static readonly HashSet<string> warned = new HashSet<string>();

        public static bool RegisterCondition(string id, Func<bool> test)
        {
            if (!Main || Events.busy || test == null || !Registration.valid.IsMatch(id ?? "") || conditions.ContainsKey(id)) return false;
            conditions.Add(id, test);
            return true;
        }

        public static bool RemoveCondition(string id, Func<bool> test)
        {
            Func<bool> old;
            return Main && !Events.busy && id != null && conditions.TryGetValue(id, out old) && old == test && conditions.Remove(id);
        }

        internal static bool Passes(string id)
        {
            Func<bool> check;
            try
            {
                if (conditions.TryGetValue(id, out check)) return Events.Test(check);
                if (warned.Add(id)) Plugin.Warn("No plugin registered the condition " + id);
            }
            catch (Exception e)
            {
                if (warned.Add(id)) Plugin.Warn("Couldn't check " + id + ": " + e.Message);
            }
            return false;
        }
    }

    public sealed partial class Plugin
    {
        internal static bool Meets(Unlock rule)
        {
            return rule == null || Meets(rule, Data<Player>());
        }

        static bool Meets(Unlock rule, Player player)
        {
            if (!player || GameSaveManager.SelectedAccountId < 0 ||
                player.totalAdoption < rule.adoptions || player.totalEarnedMoney < rule.earned) return false;
            if (rule.year > 0 || rule.day > 0 || rule.seasons != null)
            {
                var clock = Data<CurTime>();
                if (!clock || clock.days < 0 || clock.days / 80 + 1 < rule.year || clock.days % 20 + 1 < rule.day ||
                    rule.seasons != null && Array.IndexOf(rule.seasons, Rules.seasons[clock.days / 20 % 4]) < 0) return false;
            }
            if (rule.status != null)
            {
                var flags = Data<ObjectRetrievalStatuses>();
                if (!flags || !flags.HasStatus(rule.status) || flags.GetStatus(rule.status) != rule.value) return false;
            }
            if (rule.condition != null && !Wardrobe.Passes(rule.condition)) return false;
            if (rule.hearts > 0)
            {
                if (!saves) saves = UnityEngine.Object.FindFirstObjectByType<GameSaveManager>();
                if (!saves) return false;
                foreach (var obj in saves.objects)
                {
                    var person = obj as CharacterInfo;
                    if (!person || person.id != rule.characterId) continue;
                    var level = person.GetFriendshipLevel();
                    return level != null && level.id != FriendshipLevelId.None &&
                        level.IsGreaterEqualThan((FriendshipLevelId)((int)FriendshipLevelId.OneHeart + rule.hearts - 1));
                }
                return false;
            }
            return true;
        }
    }
}
