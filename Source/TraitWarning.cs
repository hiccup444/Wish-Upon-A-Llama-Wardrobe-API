using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Sniccup.Wardrobe
{
    internal static class TraitWarning
    {
        static AccountListCreator checking;
        static readonly System.Reflection.FieldInfo reads = AccessTools.Field(typeof(AccountListCreator), "slotSummaryReads");
        static int visit;
        static bool approved;

        static int Visit(AccountListCreator menu)
        {
            return reads == null ? 0 : (int)reads.GetValue(menu);
        }

        static bool Check(AccountListCreator __instance, int i, float ___swallowUntil)
        {
            if (approved || Time.unscaledTime < ___swallowUntil) return true;
            // Unity stops the read coroutine if the player backs out of the slot list.
            if (checking == __instance && visit == Visit(__instance)) return false;
            if (!__instance.accounts.accountDict.ContainsKey(i)) return true;
            checking = __instance;
            visit = Visit(__instance);
            __instance.StartCoroutine(Inspect(__instance, i, visit));
            return false;
        }

        static IEnumerator Inspect(AccountListCreator menu, int slot, int current)
        {
            var read = PlatformManager.Instance.LoadFile(slot + "_save.dat");
            while (!read.IsCompleted) yield return null;
            if (checking != menu || visit != current) yield break;
            if (!menu || !menu.isActiveAndEnabled || Visit(menu) != current ||
                !menu.selectBackground.activeInHierarchy || !menu.accounts.accountDict.ContainsKey(slot))
            {
                checking = null;
                yield break;
            }
            List<string> names = null;
            try
            {
                if (read.Result.LoadResult == LoadResult.Success) names = TraitSaves.Missing(read.Result.Data);
            }
            catch (Exception e) { Plugin.Warn("Checking animal packs: " + e.Message); }

            if (names == null || names.Count == 0)
            {
                Continue(menu, slot);
                yield break;
            }
            Show(menu, slot, names);
        }

        static void Continue(AccountListCreator menu, int slot)
        {
            checking = null;
            approved = true;
            try { menu.selectGame(slot); }
            finally { approved = false; }
        }

        internal static void Show(AccountListCreator menu, int slot, List<string> names)
        {
            var popup = menu.confirmationModal.GetComponent<Confirmation>();
            bool load = false;
            int index = 0;
            Action ask = null;
            ask = delegate
            {
                string page = names.Count > 1 ? " (" + (index + 1) + "/" + names.Count + ")" : "";
                string message = "This save uses " + names[index] + "." + page +
                    "\nContinuing without it may erase its mod data.\nYour vanilla data is safe. Continue?";
                menu.selectBackground.SetActive(false);
                menu.confirmationBackground.SetActive(true);
                popup.initiateConfirmation(message, delegate { load = true; }, delegate { }, delegate
                {
                    menu.selectBackground.SetActive(true);
                    menu.confirmationBackground.SetActive(false);
                    if (!load)
                    {
                        checking = null;
                        menu.selfArrowButtonSet.Subscribe(null, slot);
                    }
                    else if (++index < names.Count)
                    {
                        load = false;
                        menu.StartCoroutine(Next(ask));
                    }
                    else Continue(menu, slot);
                });
                popup.SelectCancel(default(InputAction.CallbackContext));
            };
            menu.selfArrowButtonSet.Unsubscribe();
            ask();
        }

        static IEnumerator Next(Action show)
        {
            yield return new WaitForSecondsRealtime(.35f);
            show();
        }
    }
}
