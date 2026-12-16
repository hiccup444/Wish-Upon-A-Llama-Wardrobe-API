using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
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

        internal static List<Route> routes { get; private set; }
        static ManualLogSource log;

        internal static void Warn(string message) { log.LogWarning("Maps: " + message); }

        internal static void Start(BaseUnityPlugin owner, ManualLogSource logger)
        {
            plugin = owner;
            log = logger;
            var pending = new List<Route>();
            var hooks = new Harmony("sniccup.llama.maps");
            try
            {
                Packs.Read(pending);
                if (pending.Count != 0)
                {
                    HookTravel(hooks);
                    foreach (var route in pending) route.stock.Register();
                    SceneManager.sceneUnloaded += Visit.Unloaded;
                }
                routes = pending;
            }
            catch
            {
                SceneManager.sceneUnloaded -= Visit.Unloaded;
                foreach (var route in pending) route.stock.Discard();
                hooks.UnpatchSelf();
                throw;
            }
            if (routes.Count > 0) log.LogInfo("Destinations: " + string.Join(", ", Destinations.All.ToArray()));
        }

        static void HookTravel(Harmony h)
        {
            var prefix = new HarmonyMethod(typeof(Travel), "Choose");
            h.Patch(AccessTools.DeclaredMethod(typeof(SceneTransition), "EnterAsPlayer"), prefix);
            h.Patch(AccessTools.DeclaredMethod(typeof(IslandTicket), "EnterAsPlayer"), prefix);
            h.Patch(AccessTools.DeclaredMethod(typeof(QuantityConfirmation), "ChangeQuantity"),
                postfix: new HarmonyMethod(typeof(Travel), "ShowRoute"));
            h.Patch(AccessTools.DeclaredMethod(typeof(PlayerMovement), "ClickToWalk"),
                new HarmonyMethod(typeof(Travel), "TownPath"));
            h.Patch(AccessTools.DeclaredMethod(typeof(QuantityConfirmation), "OnDisable"),
                postfix: new HarmonyMethod(typeof(Travel), "Closed"));
        }

        static bool TownPath() { return Visit.Current == null && !busy; }

        static bool Choose(SceneTransition __instance)
        {
            var gate = __instance;
            if (gate == bypass || !gate.sceneinfo || !gate.player || gate.charactersOnly ||
                gate.gameObject.scene.name != "MainScene" || !gate.canvasController) return true;
            var name = gate.sceneinfo.sceneName;
            if (!(gate is IslandTicket) && !(gate.onTrain && name == "Beach")) return true;
            if (routes == null) return true;
            var choices = routes.FindAll(r => r.vanilla == name);
            if (choices.Count == 0) return true;
            var ui = gate.canvasController;
            if (busy || ui.open || SceneTransition.transitionInProgress || Visit.Current != null) return false;
            first = name == "Beach" ? "Llama Lake" : name == "Island" ? "Moon Island" : "Waterfall Cove";
            options = choices;
            ui.InitiateQuantityConfirmation(first, choices.Count + 1, 0,
                index => plugin.StartCoroutine(Select(gate, choices, index)), null, null, false, false, false);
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
                    Visit.Failed();
                }
                if (fader) yield return fader.FadeInCo(.24f);
            }
            finally { busy = false; }
        }
    }
}
