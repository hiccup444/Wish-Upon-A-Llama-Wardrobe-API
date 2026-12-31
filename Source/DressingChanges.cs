using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed partial class AnimalDresser
    {
        static readonly System.Reflection.FieldInfo tab = AccessTools.Field(typeof(TabGroup), "selectedTab");
        static AnimalDresser active;
        bool refreshInfo;
        Coroutine waiting;

        internal static void Restock()
        {
            if (!active || !active.panel || active.editing) return;
            var available = Array.FindAll(active.outfit, i => AnimalCloset.Available(i.item));
            if (available.Length == active.outfit.Length) active.Draw();
            else
            {
                active.outfit = available;
                active.Preview("The purchase didn't go through. Check the outfit again.");
            }
        }

        static bool Busy(AnimalInformation menu)
        {
            return menu.animalName.isFocused || (menu.homeDropdown && menu.homeDropdown.IsExpanded) || menu.ModalIsUp();
        }

        internal static void RefreshInfo(AnimalInformation menu, Animal target)
        {
            // updateAbout resets the name field and sends us back to the first tab.
            if (Busy(menu))
            {
                AnimalDresser room;
                if (!menu.TryGetComponent(out room)) room = menu.gameObject.AddComponent<AnimalDresser>();
                if (room.waiting != null) room.StopCoroutine(room.waiting);
                room.waiting = room.StartCoroutine(room.AfterEdit(menu, target));
                return;
            }

            var previous = tab == null ? null : tab.GetValue(menu.tabGroup) as Tab;
            menu.updateAbout(target, menu.animal);
            if (previous && menu.tabGroup.IsInteractable(previous)) menu.tabGroup.OnTabUp(previous);
        }

        IEnumerator AfterEdit(AnimalInformation menu, Animal target)
        {
            while (menu && menu.isActiveAndEnabled && menu.animalTraitInformation == target && Busy(menu))
                yield return null;
            waiting = null;
            if (!menu || !menu.isActiveAndEnabled || menu.animalTraitInformation != target) yield break;
            if (panel) refreshInfo = true;
            else RefreshInfo(menu, target);
        }

        internal static bool Refresh(AnimalInformation info, bool clothes)
        {
            if (!active || !active.panel || active.info != info || active.animal != info.animalTraitInformation)
                return false;
            active.UpdatePreview(clothes);
            return true;
        }

        // updateAbout closes the wardrobe. Refresh the stats when we go back to Animal Info.
        void UpdatePreview(bool clothes)
        {
            var live = Genes.Get(animal.coloring);
            string notice = null;
            if (!clothes)
            {
                refreshInfo = true;
                if (editing && Dirty() && !TraitRules.SameTraits(live, traits.ToArray()))
                    notice = "Traits changed. Check the new traits before editing.";
                inherited = live;
                traits = new List<Trait>(live);
                preview.coloring = animal.coloring.Clone();
            }

            var current = AnimalCloset.Wearing(animal);
            if (!AnimalCloset.Same(current, original))
            {
                // A new hat shouldn't undo a dye the player picked for a scarf.
                foreach (string slot in AnimalCloset.slots)
                {
                    var before = Array.Find(original, i => i.Slot == slot);
                    var now = Array.Find(current, i => i.Slot == slot);
                    if (AnimalCloset.Same(now, before)) continue;
                    var mine = Array.Find(outfit, i => i.Slot == slot);
                    if (!AnimalCloset.Same(mine, before) && !AnimalCloset.Same(mine, now))
                        notice = "The outfit changed. Check the new look before applying.";
                    outfit = AnimalCloset.Change(outfit, slot, now);
                }
                original = current;
            }
            Preview(notice, clothes && confirm);
        }
    }
}
