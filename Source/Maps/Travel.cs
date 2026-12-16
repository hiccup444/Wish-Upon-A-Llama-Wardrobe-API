using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace Sniccup.Maps
{
    internal static class Travel
    {
        static BaseUnityPlugin plugin;
        static SceneTransition bypass;
        static QuantityConfirmation picker;
        static List<Route> options;
        static string first;
        internal static bool busy;

        internal static void Warn(string message) { Wardrobe.Plugin.Warn("Maps: " + message); }

        internal static void Start(BaseUnityPlugin owner)
        {
            plugin = owner;
            var h = new Harmony("sniccup.llama.maps");
            try
            {
                Packs.Read();
                if (Packs.list.Count == 0) return;
                var prefix = new HarmonyMethod(typeof(Travel), "Choose");
                h.Patch(AccessTools.DeclaredMethod(typeof(SceneTransition), "EnterAsPlayer"), prefix);
                h.Patch(AccessTools.DeclaredMethod(typeof(IslandTicket), "EnterAsPlayer"), prefix);
                h.Patch(AccessTools.DeclaredMethod(typeof(QuantityConfirmation), "ChangeQuantity"),
                    postfix: new HarmonyMethod(typeof(Travel), "ShowRoute"));
                h.Patch(AccessTools.DeclaredMethod(typeof(PlayerMovement), "ClickToWalk"),
                    new HarmonyMethod(typeof(Travel), "TownPath"));
                h.Patch(AccessTools.DeclaredMethod(typeof(QuantityConfirmation), "OnDisable"),
                    postfix: new HarmonyMethod(typeof(Travel), "Closed"));
                if (Packs.goods.Count != 0)
                {
                    h.Patch(AccessTools.DeclaredMethod(typeof(ItemDictionary), "UpdateItemDict"),
                        postfix: new HarmonyMethod(typeof(Travel), "RegisterStock"));
                    h.Patch(AccessTools.DeclaredMethod(typeof(Item), "ApplyLoc"),
                        postfix: new HarmonyMethod(typeof(Travel), "ItemLabel"));
                }
                SceneManager.sceneUnloaded += Visit.Unloaded;
                BepInEx.Logging.Logger.CreateLogSource("Map Packs").LogInfo("Destinations: " + string.Join(", ", Destinations.All.ToArray()));
            }
            catch (Exception e)
            {
                h.UnpatchSelf();
                Warn(e.ToString());
            }
        }

        static bool TownPath() { return Visit.Current == null && !busy; }

        static void RegisterStock(ItemDictionary __instance, ref int ___registeredExtras)
        {
            if (__instance.GetType() != typeof(ItemDictionary)) return;
            foreach (var kv in Packs.goods)
            {
                if (__instance.itemDict.ContainsKey(kv.Key)) continue;
                __instance.itemDict[kv.Key] = kv.Value;
                ___registeredExtras++;
            }
        }

        static void ItemLabel(Item __instance)
        {
            string label;
            if (Packs.labels.TryGetValue(__instance, out label)) __instance.locItemName = label;
        }

        static bool Choose(SceneTransition __instance)
        {
            var gate = __instance;
            if (gate == bypass || !gate.sceneinfo || !gate.player || gate.charactersOnly ||
                gate.gameObject.scene.name != "MainScene" || !gate.canvasController) return true;
            var name = gate.sceneinfo.sceneName;
            if (!(gate is IslandTicket) && !(gate.onTrain && name == "Beach")) return true;
            var routes = Packs.list.FindAll(r => r.vanilla == name);
            if (routes.Count == 0) return true;
            var ui = gate.canvasController;
            if (busy || ui.open || SceneTransition.transitionInProgress || Visit.Current != null) return false;
            first = name == "Beach" ? "Llama Lake" : name == "Island" ? "Moon Island" : "Waterfall Cove";
            options = routes;
            ui.InitiateQuantityConfirmation(first, routes.Count + 1, 0,
                index => plugin.StartCoroutine(Select(gate, routes, index)), null, null, false, false, false);
            picker = ui.confirmation.GetComponent<QuantityConfirmation>();
            if (picker) ShowRoute(picker);
            return false;
        }

        static void Closed(QuantityConfirmation __instance)
        {
            if (picker != __instance) return;
            picker = null;
            options = null;
        }

        static void ShowRoute(QuantityConfirmation __instance)
        {
            if (picker != __instance || options == null || picker.quantity < 1 || picker.quantity > options.Count+1) return;
            int i = picker.quantity;
            if (i == 1) picker.question.text = first;
            else
            {
                var destination = options[i-2].data;
                string price = destination.fare == 0 ? "Free" : "$" + destination.fare;
                picker.question.text = destination.name + " (" + price + ")" +
                    (destination.adoptions > 0 ? "\n" + destination.adoptions + " adoptions" : "");
            }
            picker.quantityText.text = i + " / " + picker.max;
        }

        static IEnumerator Select(SceneTransition gate, List<Route> routes, int index)
        {
            picker = null;
            options = null;
            yield return null;
            while (gate && Confirmation.AnyClosing) yield return null;
            if (!gate || busy || SceneTransition.transitionInProgress) yield break;
            if (index == 1)
            {
                // Let the original ticket handle its own unlocks and payment.
                bypass = gate;
                try { AccessTools.Method(gate.GetType(), "EnterAsPlayer").Invoke(gate, null); }
                finally { bypass = null; }
                yield break;
            }
            var route = routes[index-2];
            var ui = gate.canvasController;
            if (gate.player.totalAdoption < route.data.adoptions)
            {
                ui.initiateNotification("Adoptions needed for " + route.data.name + ": " +
                    gate.player.totalAdoption + " / " + route.data.adoptions);
                yield break;
            }
            var animals = gate.animalList ? gate.animalList.GetComponent<AnimalList>() : null;
            if ((animals && animals.CurrentlyFollowingAnimals() > 0) ||
                UnityEngine.Object.FindObjectsByType<Children>(UnityEngine.FindObjectsSortMode.None).Any(c => c.info != null && c.info.m.follow))
            {
                ui.initiateNotification("Finish your walk before travelling here.");
                yield break;
            }
            Visit.Begin(gate, route);
        }

        internal static void Move(Action change)
        {
            if (!busy) plugin.StartCoroutine(Fade(change));
        }

        static IEnumerator Fade(Action change)
        {
            busy = true;
            try
            {
                var fader = ScreenFader.Instance;
                if (fader) yield return fader.FadeOutCo(.24f);
                try { change(); }
                catch (Exception e)
                {
                    Warn(e.ToString());
                    Visit.Return();
                }
                if (fader) yield return fader.FadeInCo(.24f);
            }
            finally { busy = false; }
        }
    }
}
