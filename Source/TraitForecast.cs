using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Pattern = Animal.StringAndAnimalColor;

namespace Sniccup.Wardrobe
{
    internal sealed class TraitForecast
    {
        [ThreadStatic] internal static TraitForecast current;

        readonly Dictionary<Result, long> keys = new Dictionary<Result, long>();
        readonly Animal mother, father;
        readonly Random dice;
        BreedingPairs table;
        Dictionary<string, TraitOdds.Slot> pairs;

        TraitForecast(Animal mother, Animal father)
        {
            this.mother = mother;
            this.father = father;
            dice = new Random(unchecked(mother.id * 486187739 + father.id * 16777619));
        }

        internal static void Install(Harmony hooks)
        {
            var roll = AccessTools.DeclaredMethod(typeof(BreedScript), "ForecastRoll");
            if (roll == null) return;
            // BreedAnimals rolls once before asking for the forecast.
            hooks.Patch(AccessTools.DeclaredMethod(typeof(BreedScript), "BreedAnimals"),
                prefix: new HarmonyMethod(typeof(TraitForecast), "Prepare"),
                finalizer: new HarmonyMethod(typeof(TraitForecast), "End"));
            hooks.Patch(roll, prefix: new HarmonyMethod(typeof(TraitForecast), "Begin"),
                finalizer: new HarmonyMethod(typeof(TraitForecast), "End"),
                transpiler: new HarmonyMethod(typeof(TraitForecast), "GroupByTraits"));
        }

        static void Prepare(Animal __0, Animal __1, out TraitForecast __state)
        {
            __state = current;
            current = __0 != null && __1 != null && Genes.Supports(__0.type)
                ? new TraitForecast(__0, __1) : null;
        }

        static void Begin(BreedScript __instance, out TraitForecast __state)
        {
            Prepare(__instance.femaleAnimal, __instance.maleAnimal, out __state);
        }

        static void End(TraitForecast __state) { current = __state; }

        internal static Random Dice(Random normal) { return current == null ? normal : current.dice; }

        internal Dictionary<string, TraitOdds.Slot> Matches(BreedingPairs rules, Animal mom, Animal dad)
        {
            if (mom != mother || dad != father) return rules.Match(mom, dad);
            // The same parents can roll 1,000 times before the player even confirms.
            if (table != rules)
            {
                pairs = rules.Match(mom, dad);
                table = rules;
            }
            return pairs;
        }

        struct Result : IEquatable<Result>
        {
            internal long colors;
            internal Trait[] traits;

            public bool Equals(Result other)
            {
                return colors == other.colors && TraitRules.SameTraits(traits, other.traits);
            }

            public override int GetHashCode()
            {
                int hash = colors.GetHashCode();
                foreach (var t in traits) hash ^= t.GetHashCode();
                return hash;
            }
        }

        // ForecastRoll packs seven bits per part, with the face last.
        static readonly string[] parts = { "face", "tail", "legs", "ears", "star", "dots", "back", "eyes", "body" };

        static long VisibleColors(long colors, ref Trait[] traits)
        {
            if (CoatColors.Whole(traits) != null)
            {
                if (Array.Exists(traits, t => t.part != null && !t.wholeCoat))
                    traits = Array.FindAll(traits, t => t.part == null || t.wholeCoat);

                // A rainbow hides the color of a spot, but not the spot itself.
                long hidden = 0;
                for (int i = 0; i < parts.Length; i++, colors >>= 7)
                    if ((colors & 127) == 27) hidden |= 1L << i;
                return hidden;
            }
            foreach (var t in traits)
            {
                if (t.part == null) continue;
                int i = Array.IndexOf(parts, t.part);
                if (i >= 0) colors &= ~(127L << (i * 7));
            }
            return colors;
        }

        static long Key(long colors, Pattern sample, bool picture)
        {
            if (current == null) return colors;
            var traits = Genes.Get(sample);
            if (traits.Length == 0) return colors;
            if (picture) colors = VisibleColors(colors, ref traits);

            // Vanilla packs nine colors into 63 bits. Negative keys are free.
            var result = new Result { colors = colors, traits = traits };
            long key;
            if (!current.keys.TryGetValue(result, out key))
                current.keys.Add(result, key = -1L - current.keys.Count);
            return key;
        }

        // The breed tally and the pictures group by color at different points.
        static IEnumerable<CodeInstruction> GroupByTraits(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var codes = new List<CodeInstruction>(instructions);
            var sample = generator.DeclareLocal(typeof(Pattern));
            var roll = AccessTools.DeclaredMethod(typeof(BreedScript), "GenerateColor");
            var key = AccessTools.DeclaredMethod(typeof(TraitForecast), "Key");
            int generated = codes.FindIndex(c => c.Calls(roll));
            var lookups = new List<int>();
            for (int i = generated + 3; i < codes.Count; i++)
            {
                var call = codes[i].operand as MethodInfo;
                if (call == null || call.Name != "TryGetValue" || call.GetParameters()[0].ParameterType != typeof(long)) continue;
                var local = codes[i-2].operand as LocalBuilder;
                if (local != null && local.LocalType == typeof(long) && codes[i-2].IsLdloc()) lookups.Add(i-2);
            }
            if (generated < 0 || lookups.Count != 2)
            {
                Plugin.Warn("Couldn't match the breeding forecast. The preview may group custom traits together.");
                return codes;
            }
            int picture = lookups[1];
            lookups.Reverse();
            foreach (int i in lookups)
            {
                codes.InsertRange(i + 1, new[] {
                    new CodeInstruction(OpCodes.Ldloc, sample),
                    new CodeInstruction(i == picture ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0),
                    new CodeInstruction(OpCodes.Call, key),
                    new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, codes[i].operand)
                });
            }
            codes.InsertRange(generated + 1, new[] {
                new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, sample)
            });
            return codes;
        }
    }
}
