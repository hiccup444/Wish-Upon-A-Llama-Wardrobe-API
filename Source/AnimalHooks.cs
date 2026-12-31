using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Pattern = Animal.StringAndAnimalColor;

namespace Sniccup.Wardrobe
{
    internal static class AnimalHooks
    {
        static bool savesReady, active, artReady;
        [ThreadStatic] static int breeding;

        internal static void Start(BepInEx.Logging.ManualLogSource log)
        {
            var hooks = new Harmony(Wardrobe.Guid + ".animals");
            try
            {
                var root = Path.Combine(Paths.PluginPath, "WardrobePacks");
                var folders = Directory.Exists(root) ? Directory.GetDirectories(root) : new string[0];
                Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
                foreach (var folder in folders)
                {
                    try { Genes.Read(folder); }
                    catch (Exception ex) { Plugin.Warn(Path.GetFileName(folder) + "/animals.json: " + ex.Message); }
                }
                // Mono can inline createAnimal before a plugin registers its first pattern.
                Post(hooks, typeof(GenericAnimal), "createAnimal", "Spawn");
                TraitSaves.Install(hooks);
                savesReady = true;
                if (Genes.catalog.Count != 0) Enable();
                else if (Patterns.Any || AnimalCloset.items.Count > 0) EnableArt();
                log.LogInfo("Animal traits: " + Genes.catalog.Count + ", clothing: " + AnimalCloset.items.Count);
            }
            catch (Exception e)
            {
                if (!savesReady) hooks.UnpatchSelf();
                log.LogError("Animal traits disabled: " + e);
            }
            finally { SheetFile.FinishScan(); }
        }

        // a plugin can register the first pack in Awake
        internal static void Enable()
        {
            if (active) return;
            if (!savesReady) throw new InvalidOperationException("Animal save hooks unavailable.");
            var hooks = new Harmony(Wardrobe.Guid + ".traits");
            try
            {
                Post(hooks, typeof(BreedScript), "RandomShopAnimal", "Stock");
                Post(hooks, typeof(BreedScript), "RandomBreedAnimal", "Special");
                Post(hooks, typeof(BreedScript), "GenerateColor", "Inherit");
                hooks.Patch(AccessTools.DeclaredMethod(typeof(BreedScript), "GenerateAnimal"),
                    prefix: Method("BeginBreeding"), postfix: Method("Offspring"), finalizer: Method("EndBreeding"));
                TraitRules.Install(hooks);
                TraitForecast.Install(hooks);
                Post(hooks, typeof(Pattern), "Clone", "Clone");
                Post(hooks, typeof(AdoptionController), "BuildRequestForCharacter", "Request");
                hooks.Patch(AccessTools.DeclaredMethod(typeof(AdoptionController), "ResyncRequestColoring"),
                    prefix: Method("BeforeSync"), postfix: Method("AfterSync"));
                Post(hooks, typeof(AnimalBreed), "matchRequest", "Matches");
                Post(hooks, typeof(RequestTier), "Chance", "Chance");
                Post(hooks, typeof(AdoptionInformation), "updateSelectedRequest", "Card");
                hooks.Patch(AccessTools.DeclaredMethod(typeof(AnimalInformation), "CostAnalysis"),
                    prefix: Method("Inspect"), finalizer: Method("Done"), transpiler: Method("AnalysisRows"));
                hooks.Patch(AccessTools.DeclaredMethod(typeof(CanvasController), "InitiateTutorialText"), prefix: Method("Breakdown"));
                Post(hooks, typeof(Notification), "InitiateTutorialText", "Pages");
                EnableArt();
                active = true;
            }
            catch
            {
                hooks.UnpatchSelf();
                throw;
            }
            TraitPicker.Install();
        }

        internal static void EnableArt()
        {
            if (artReady) return;
            var hooks = new Harmony(Wardrobe.Guid + ".animalArt");
            try
            {
                Post(hooks, typeof(Animal), "colorAnimal", "Portrait");
                Post(hooks, typeof(AnimalInformation), "updateAbout", "AnimalInfo");
                hooks.Patch(AccessTools.DeclaredMethod(typeof(AnimalInformation), "Cancel"), prefix: Method("CancelDressing"));
                hooks.Patch(AccessTools.DeclaredMethod(typeof(PlayerInformation), "Close", System.Type.EmptyTypes),
                    prefix: Method("CloseBag"));
                Post(hooks, typeof(AnimalList), "addExistingAnimal", "Listed");
                var visible = AccessTools.DeclaredMethod(typeof(GearSocket), "OnBecameVisible");
                if (visible != null) hooks.Patch(visible, postfix: Method("Visible"));
                Post(hooks, typeof(FamilyTree), "SetUpMember", "Relative");
                var examples = AccessTools.DeclaredMethod(typeof(BreedScript), "ShowExampleBabies");
                if (examples != null) hooks.Patch(examples, postfix: new HarmonyMethod(typeof(TraitArt), "FitExamples"));
                Post(hooks, typeof(BreedScript), "RefreshBreeds", "RefreshPatterns");
                Post(hooks, typeof(SpawnGameAnimal), "SetAnimalColour", "Game");
                artReady = true;
            }
            catch
            {
                hooks.UnpatchSelf();
                throw;
            }
        }

        static HarmonyMethod Method(string name) { return new HarmonyMethod(typeof(AnimalHooks), name); }

        static void Post(Harmony hooks, System.Type type, string method, string handler)
        {
            hooks.Patch(AccessTools.DeclaredMethod(type, method), postfix: Method(handler));
        }

        static void Stock(BreedScript __instance, Animals paramAnimals, bool wild, int __result)
        {
            Add(__instance, paramAnimals ? paramAnimals : __instance.shopAnimals, wild, __result);
        }

        static void Special(BreedScript __instance, AnimalBreed.Breed curBreed, Animals paramAnimals, bool wild, int __result)
        {
            Add(__instance, paramAnimals ? paramAnimals : __instance.shopBreedAnimals, wild, __result, curBreed);
        }

        static void Add(BreedScript breeder, Animals stock, bool wild, int id, AnimalBreed.Breed breed = null)
        {
            Animal a;
            if (!stock || !stock.animalDict.TryGetValue(id, out a) || a == null || a.coloring == null) return;
            if (!Genes.Supports(a.type)) return;
            if (!wild && stock != breeder.wildAnimals && stock != breeder.shopAnimals && stock != breeder.shopBreedAnimals) return;
            a.coloring = a.coloring.Clone();
            if (breed != null && breed.userCreated)
                Genes.Set(a.coloring, Array.FindAll(Genes.Get(breed.coloring), t => t.kind == a.type));
            Genes.Generate(a.coloring, a.type, wild, null, null);
            var source = wild ? AnimalSource.Wild : AnimalSource.Shop;
            bool changed = Wardrobe.Events.Roll(a.coloring, a.type, source);
            if (changed || Genes.Get(a.coloring).Length != 0)
            {
                int index = breeder.animalBreed.isBreed(a.coloring, a.type);
                a.breed = index < 0 ? "Generic" : breeder.animalBreed.breedArray[index].breedName;
                a.cost = breeder.GetPrice(a);
                a.shopCost = 4 * a.cost;
            }
            Wardrobe.Events.Generated(a, source);
        }

        static void Inherit(BreedScript __instance, Pattern __result)
        {
            var mom = __instance.femaleAnimal;
            Genes.Generate(__result, mom.type, false, mom, __instance.maleAnimal);
            if (breeding > 0 && Genes.Supports(mom.type))
                Wardrobe.Events.Roll(__result, mom.type, AnimalSource.Offspring, mom, __instance.maleAnimal);
        }

        // GenerateColor also runs on the confirmation screen
        static void BeginBreeding() { breeding++; }
        static void EndBreeding() { breeding--; }
        static void Offspring(BreedScript __instance, int __result)
        {
            Animal child;
            if (__instance.curAnimals.animalDict.TryGetValue(__result, out child) && child != null && Genes.Supports(child.type))
                Wardrobe.Events.Generated(child, AnimalSource.Offspring);
        }

        static void Clone(Pattern __instance, Pattern __result)
        {
            var traits = Genes.Get(__instance);
            if (traits.Length > 0) Genes.Set(__result, traits);
        }

        static void Request(AdoptionRequest __result)
        {
            Genes.Request(__result);
            Wardrobe.Events.Requested(__result);
        }

        static void BeforeSync(AdoptionRequest request, out Pattern __state)
        {
            __state = request == null ? null : request.coloring;
        }

        static void AfterSync(AdoptionRequest request, Pattern __state)
        {
            // named breeds replace the pattern
            var traits = Genes.Get(__state);
            if (traits.Length != 0) Genes.Set(request.coloring, traits);
        }

        static void Matches(Pattern coloring, Pattern request, ref bool __result)
        {
            if (!__result) return;
            // adoption only checks what the NPC asked for
            var wanted = Genes.Get(request);
            if (wanted.Length == 0) return;
            var actual = Genes.Get(coloring);
            foreach (var t in wanted)
                if (Array.IndexOf(actual, t) < 0) { __result = false; return; }
        }

        static void Chance(AdoptionRequest request, ref double __result)
        {
            if (request == null) return;
            foreach (var t in Genes.Get(request.coloring))
                __result *= Genes.Availability(t);
        }

        static void Card(AdoptionInformation __instance)
        {
            var r = __instance.selectedAdoption;
            if (r == null) return;
            TraitRules.ShowTraits(r.coloring, __instance.type, __instance.body, __instance.eyes,
                __instance.legs, __instance.ears, __instance.back, true);
        }

        static Animal inspected;
        static void Inspect(AnimalInformation __instance) { inspected = __instance.animalTraitInformation; }
        static string[] pages;
        static void Done() { inspected = null; pages = null; }

        static void Pages(Notification __instance)
        {
            var controls = __instance.GetComponent<TraitPages>();
            if (controls) controls.Hide();
            if (pages == null) return;
            if (!controls) controls = __instance.gameObject.AddComponent<TraitPages>();
            controls.Show(__instance, pages);
        }

        // CostAnalysis only knows vanilla parts
        static IEnumerable<CodeInstruction> AnalysisRows(IEnumerable<CodeInstruction> instructions)
        {
            var price = AccessTools.DeclaredMethod(typeof(BreedScript), "GetPriceBreakdown");
            var rows = AccessTools.DeclaredMethod(typeof(AnimalHooks), "VanillaRows");
            bool found = false;
            foreach (var code in instructions)
            {
                if (code.Calls(price))
                {
                    code.opcode = System.Reflection.Emit.OpCodes.Call;
                    code.operand = rows;
                    found = true;
                }
                yield return code;
            }
            if (!found) throw new MissingMethodException("CostAnalysis changed.");
        }

        static List<KeyValuePair<string, double>> VanillaRows(BreedScript breeder, Pattern pattern, global::Type type)
        {
            var rows = breeder.GetPriceBreakdown(pattern, type);
            var custom = new HashSet<string>();
            foreach (var t in Genes.Get(pattern)) custom.Add(t.part ?? t.key);
            rows.RemoveAll(p => custom.Contains(p.Key));
            return rows;
        }

        static void Breakdown(ref string text)
        {
            if (inspected == null || string.IsNullOrEmpty(text)) return;
            var additions = Genes.Get(inspected.coloring);
            if (additions.Length == 0) return;
            int at = text.IndexOf("\n\n", StringComparison.Ordinal);
            if (at < 0) return;
            var lines = Array.ConvertAll(additions, TraitRules.Describe);
            if (lines.Length <= 2)
            {
                text = text.Insert(at + 2, string.Join("\n", lines) + "\n");
                return;
            }
            long total = 0;
            foreach (var t in additions) total += t.Price;
            const int perPage = 10;
            pages = new string[1 + (lines.Length + perPage - 1) / perPage];
            string title = text.Substring(0, at);
            text = text.Insert(at + 2, "+ " + lines.Length + " traits ($" + total + ")\n");
            pages[0] = text;
            for (int i = 1; i < pages.Length; i++)
            {
                int start = (i - 1) * perPage;
                pages[i] = title + "\n\n" + string.Join("\n", lines, start, Math.Min(perPage, lines.Length - start));
            }
        }

        static void Listed(GameObject newAnimal)
        {
            // Both spawners finish here, even if Mono inlined createAnimal.
            if (!newAnimal) return;
            GenericAnimal view;
            if (newAnimal.TryGetComponent(out view) && view.animalTrait != null)
                TraitArt.Listed(newAnimal, view.animalTrait);
        }

        static void Visible(GearSocket __instance)
        {
            // GearSocket can reset the sprite after LateUpdate.
            var socket = __instance.transform;
            var model = socket.parent;
            CoatColors coat;
            if (model && model.TryGetComponent(out coat) && coat.enabled) coat.RefreshSocket(socket);
        }

        static void RefreshPatterns() { RefreshAnimals(Patterns.byBreed); }

        internal static void RefreshAnimals(HashSet<global::Type> species)
        {
            if (species.Count == 0) return;
            foreach (var view in UnityEngine.Object.FindObjectsByType<GenericAnimal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var animal = view.animalTrait;
                if (animal != null && species.Contains(animal.type))
                    CoatColors.RefreshBreed(view.gameObject, animal);
            }
        }

        static void Relative(FamilyTree __instance, GameObject go)
        {
            // Boarded parents have a portrait but no clickable animal.
            if (go.GetComponent<UnityEngine.UI.Image>().sprite != __instance.questionMark) return;
            CoatColors.Clear(go);
            TraitArt.ClearLayers(go);
        }

        static void AnimalInfo(AnimalInformation __instance) { AnimalDresser.Bind(__instance); }
        static bool CancelDressing(AnimalInformation __instance) { return !AnimalDresser.Cancel(__instance); }

        static bool CloseBag(PlayerInformation __instance)
        {
            var modal = __instance.animalModal;
            return !modal || !modal.activeInHierarchy || !AnimalDresser.Cancel(modal.GetComponent<AnimalInformation>());
        }

        static void Portrait(Animal __instance, GameObject instance) { TraitArt.Portrait(instance, __instance); }
        static void Spawn(GenericAnimal __instance, Animal trait)
        {
            if (artReady) TraitArt.Wear(__instance.gameObject, trait);
        }
        static void Game(GameObject instance, Animal a) { TraitArt.Wear(instance, a); }
    }
}
