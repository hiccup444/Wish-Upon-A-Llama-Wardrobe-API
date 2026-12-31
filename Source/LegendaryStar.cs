using System;
using HarmonyLib;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal static class LegendaryStar
    {
        const int blank = 27;
        static readonly System.Random random = new System.Random();
        static readonly System.Reflection.FieldInfo field = AccessTools.Field(typeof(CustomMonoBehaviour), "animalColors");
        static AnimalColors colors;
        static int best = -1;

        internal static bool Ready(bool preview = false)
        {
            if (colors && best >= 0) return true;
            colors = field.GetValue(null) as AnimalColors;
            if (!colors && preview) colors = Array.Find(Resources.FindObjectsOfTypeAll<AnimalColors>(),
                table => table.ShopArray != null && table.ShopArray.Length > 0);
            if (!colors || colors.ShopArray == null || colors.colorDictionary == null ||
                colors.BreedMatrix == null || colors.BreedMatrix.Length <= blank) return false;
            best = -1;
            foreach (int id in colors.ShopArray)
            {
                if (id < 0 || id >= colors.BreedMatrix.Length || !colors.colorDictionary.ContainsKey(id) ||
                    colors.colorDictionary[id].rarity != Rarity.Legendary) continue;
                if (best < 0 || colors.colorDictionary[id].cost > colors.colorDictionary[best].cost) best = id;
            }
            return best >= 0;
        }

        internal static int Price
        {
            get { return Ready() ? Mathf.RoundToInt(colors.colorDictionary[best].cost * .5f) : 0; }
        }

        internal static double ShopChance
        {
            get { return RequestChance * .1; }
        }

        internal static double RequestChance
        {
            get
            {
                if (!Ready()) return 0;
                int hits = 0;
                foreach (var id in colors.ShopArray) if (id == best) hits++;
                return (double)hits / colors.ShopArray.Length;
            }
        }

        internal static double MutationChance
        {
            get
            {
                if (!Ready()) return 0;
                int hits = 0, total = 0;
                foreach (int id in colors.BreedMatrix[blank].array)
                {
                    if (id >= 31 && id <= 34) continue;
                    if (id == best) hits++;
                    total++;
                }
                // 1 in 40 to mutate, then 1 in 6 to pick it
                return total == 0 ? 0 : hits / (240d * total);
            }
        }

        internal static bool Roll(bool mom, bool dad, Animal mother, Animal father)
        {
            if (!Ready()) return false;
            var dice = TraitForecast.Dice(random);
            // match GenerateColorArray
            int a = mom ? best : blank;
            int b = dad ? best : blank;
            int count = 5;
            int hits = (mom ? 2 : 0) + (dad ? 2 : 0) + (Math.Min(a, b) == best ? 1 : 0);
            if (mom || dad)
            {
                count++;
                if (colors.BreedMatrix[dad ? b : father.coloring.body].array[mom ? a : mother.coloring.body] == best) hits++;
            }
            if (dice.Next(mom || dad ? 20 : 40) == 0)
            {
                count++;
                if (BreedScript.RollMutation(colors.BreedMatrix[a].array) == best) hits++;
            }
            return dice.Next(count) < hits;
        }
    }
}
