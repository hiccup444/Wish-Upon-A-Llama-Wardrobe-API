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
            ChoicePrompt.Install(h);
            h.Patch(AccessTools.DeclaredMethod(typeof(PlayerMovement), "ClickToWalk"),
                new HarmonyMethod(typeof(Travel), "TownPath"));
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
            var labels = new string[choices.Count+1];
            labels[0] = name == "Beach" ? "Llama Lake" : name == "Island" ? "Moon Island" : "Waterfall Cove";
            for (int i = 0; i < choices.Count; i++)
            {
                var destination = choices[i].data;
                string price = destination.fare == 0 ? "Free" : "$" + destination.fare;
                labels[i+1] = destination.name + " (" + price + ")" +
                    (destination.adoptions > 0 ? "\n" + destination.adoptions + " adoptions" : "");
            }
            ChoicePrompt.Open(ui, labels, index => plugin.StartCoroutine(Select(gate, choices, index)));
            return false;
        }

        static IEnumerator Select(SceneTransition gate, List<Route> routes, int index)
        {
            if (index < 1 || index > routes.Count + 1) yield break;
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
