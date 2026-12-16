using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sniccup.Maps
{
    internal sealed partial class Visit
    {
        const float closeEnough = .15f;
        static ConfigEntry<bool> clickWalk;
        Footpaths paths;
        readonly List<Vector2> steps = new List<Vector2>();
        InputAction movement;
        Vector2 lastInput;
        int nextStep;
        float deadline;

        internal static void HookWalking(Harmony h, ConfigFile config)
        {
            clickWalk = config.Bind("Maps", "Click to walk", false,
                "Let left click walk to a tile on custom maps. Leaves town controls alone.");
            h.Patch(AccessTools.DeclaredMethod(typeof(PlayerMovement), "ClickToWalk"),
                new HarmonyMethod(typeof(Visit), "Click"));
        }

        static bool Click(PlayerMovement __instance)
        {
            if (Travel.busy) return false;
            if (!active) return true;
            if (__instance == active.hero && active.CanWalk() && Time.unscaledTime - CanvasController.LastClosedTime > .1f &&
                !PlacementController.IsPointerOverUI())
                active.StartWalk();
            // the town's pathfinder doesn't know about this room
            return false;
        }

        bool CanWalk()
        {
            if (!clickWalk.Value && (!gameWideSettings || !gameWideSettings.clickToWalk ||
                centralController && centralController.gameSettings && centralController.gameSettings.hideClickToWalk)) return false;
            if (Travel.busy || !hero || !hero.canMove || hero.blockAllActions || hero.disableMovement || hero.pickMenu ||
                !ui || ui.open || Time.timeScale == 0 || hero.placementManager && hero.placementManager.currActiveController != null) return false;
            var state = hero.currentState;
            return state == PlayerState.walk || state == PlayerState.idle || state == PlayerState.crouch;
        }

        void StartWalk()
        {
            StopWalking();
            if (!Camera.main || InputProvider.ScriptedMovement.HasValue || room == null) return;
            if (paths == null) paths = new Footpaths(room, route.data.solid);
            var target = Approach(Camera.main.ScreenToWorldPoint(inputProvider.MousePosition()));
            movement = inputProvider.GetInputAction("Movement");
            if (movement == null || !paths.Walk(origin, hero.transform.position, target, steps)) return;
            deadline = Time.time + 1.5f;
            InputProvider.ScriptedMovement = lastInput = Vector2.zero;
        }

        Vector2 Approach(Vector2 target)
        {
            var point = target - origin;
            Stop nearest = null;
            float distance = float.MaxValue;
            foreach (var stop in room.stops)
            {
                float dx = point.x - (stop.x + .5f);
                float above = point.y + stop.y + 1;
                // feet win if two sprites overlap
                if (dx >= -.5f && dx < .5f && above >= 0 && above < 1)
                {
                    nearest = stop;
                    break;
                }
                if (stop.sprite == null || above < 0) continue;
                var picture = route.pictures[stop.sprite];
                float half = picture.width * .5f / route.data.tileSize;
                if (dx < -half || dx >= half || above * route.data.tileSize >= picture.height) continue;
                float d = dx * dx + above * above;
                if (d >= distance) continue;
                distance = d;
                nearest = stop;
            }
            return nearest == null ? target : origin + new Vector2(nearest.x + .5f, -nearest.y - 1.5f);
        }

        void FixedUpdate()
        {
            if (steps.Count == 0) return;
            if (!CanWalk() || InputProvider.ScriptedMovement != lastInput ||
                movement.ReadValue<Vector2>().sqrMagnitude > .01f || Time.time > deadline)
            {
                StopWalking();
                return;
            }

            var pos = (Vector2)hero.transform.position;
            while ((steps[nextStep] - pos).sqrMagnitude < closeEnough * closeEnough)
            {
                if (++nextStep == steps.Count)
                {
                    StopWalking();
                    return;
                }
                deadline = Time.time + 1.5f;
            }
            InputProvider.ScriptedMovement = lastInput = (steps[nextStep] - pos).normalized;
        }

        void OnDisable() { StopWalking(); }

        void StopWalking()
        {
            if (steps.Count == 0) return;
            if (InputProvider.ScriptedMovement == lastInput) InputProvider.ScriptedMovement = null;
            steps.Clear();
            nextStep = 0;
        }
    }
}
