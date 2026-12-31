using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    internal sealed partial class AnimalDresser : MonoBehaviour
    {
        internal static bool editTraits;
        AnimalInformation info;
        Animal animal, preview;
        GameObject portrait;
        Button open;
        RectTransform panel;
        bool clothes, genetics, editing, confirm;
        readonly List<Trait> choices = new List<Trait>();
        Trait selected;
        WornItem[] original, outfit;
        Trait[] inherited;
        List<Trait> traits;
        int page, lastCancel = -1;
        string warning;
        const int pageSize = 5;

        internal static void Bind(AnimalInformation info)
        {
            AnimalDresser room;
            if (info.TryGetComponent(out room)) room.Hide(false);
            var animal = info.animalTraitInformation;
            string error;
            if (!AnimalChanges.CanEdit(animal, out error)) return;
            bool clothing = false, genes = false;
            foreach (var t in AnimalCloset.items.Values)
                if (t.kind == animal.type) { clothing = true; break; }
            if (editTraits)
                foreach (var t in Genes.catalog.Values)
                    if (t.kind == animal.type) { genes = true; break; }
            if (!clothing && !genes) return;
            var image = info.transform.Find("Profile/ProfileImage");
            if (!image) return;
            if (!room) room = info.gameObject.AddComponent<AnimalDresser>();
            room.info = info;
            room.animal = animal;
            room.portrait = image.gameObject;
            room.clothes = clothing;
            room.genetics = genes;
            room.ShowButton(image.parent);
        }

        internal static bool Cancel(AnimalInformation info)
        {
            AnimalDresser room;
            if (!info || !info.TryGetComponent(out room)) return false;
            // The backpack and Animal Info both listen for the same press.
            if (room.lastCancel == Time.frameCount) return true;
            if (!room.panel) return false;
            room.lastCancel = Time.frameCount;
            room.Hide(true);
            return true;
        }

        void OnDisable()
        {
            if (waiting != null) StopCoroutine(waiting);
            waiting = null;
            Hide(false);
        }

        void Hide(bool resume)
        {
            if (open) open.gameObject.SetActive(resume);
            if (!panel) return;
            if (active == this) active = null;
            Listen(false);
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
            panel = null;
            controls.Clear();
            choices.Clear();
            preview = null;
            if (portrait && animal != null && info.animalTraitInformation == animal)
                animal.colorAnimal(portrait);
            if (!resume) return;
            if (refreshInfo && info.animalTraitInformation == animal) RefreshInfo(info, animal);
            else info.MoveToTab();
        }

        void Open()
        {
            string error;
            if (panel || info.ModalIsUp() || !AnimalChanges.CanEdit(animal, out error)) return;
            if (info.homeDropdown) info.homeDropdown.Hide();
            info.animalName.DeactivateInputField();
            info.UnsubscribeFromAll();
            EventSystem.current.SetSelectedGameObject(null);
            open.gameObject.SetActive(false);

            // The preview never shares the live animal's color record.
            preview = new Animal { id = animal.id, type = animal.type, age = animal.age, health = animal.health, breed = animal.breed,
                animalColors = animal.animalColors, coloring = animal.coloring.Clone() };
            original = outfit = AnimalCloset.Wearing(animal);
            inherited = Genes.Get(animal.coloring);
            traits = new List<Trait>(inherited);
            active = this;
            refreshInfo = false;
            Listen(true);
            Show(!clothes);
        }

        void Show(bool edit)
        {
            editing = edit;
            choices.Clear();
            foreach (var t in (edit ? Genes.catalog : AnimalCloset.items).Values)
                if (t.kind == animal.type) choices.Add(t);
            choices.Sort((a, b) => {
                if (!editing)
                {
                    int unlock = AnimalCloset.Available(b).CompareTo(AnimalCloset.Available(a));
                    if (unlock != 0) return unlock;
                }
                int name = string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
                return name == 0 ? string.CompareOrdinal(a.key, b.key) : name;
            });
            confirm = false;
            warning = null;
            page = 0;
            selected = choices.Find(Has) ?? choices[0];
            page = choices.IndexOf(selected) / pageSize;
            Draw();
        }

        bool Has(Trait t)
        {
            if (editing) return traits.Contains(t);
            return Array.Exists(outfit, i => i.item == t);
        }

        bool Dirty()
        {
            return editing ? !TraitRules.SameTraits(inherited, traits.ToArray()) : !AnimalCloset.Same(outfit, original);
        }

        void Preview(string notice = null, bool review = false)
        {
            warning = notice;
            confirm = review;
            Genes.Set(preview.coloring, traits.ToArray());
            if (editing) AnimalChanges.Reprice(preview);
            AnimalCloset.Set(preview, outfit);
            preview.colorAnimal(portrait);
            Draw();
        }

        void Choose(Trait t)
        {
            selected = t;
            if (editing && !Has(t))
            {
                traits.RemoveAll(other => other.slot == t.slot);
                traits.Add(t);
            }
            else if (!editing && AnimalCloset.Available(t) && !Has(t))
            {
                var item = Array.Find(original, i => i.item == t);
                if (item == null) AnimalCloset.TryWear(t, null, out item);
                outfit = AnimalCloset.Change(outfit, t.clothing.slot, item);
            }
            Preview();
        }

        void Remove()
        {
            if (editing) traits.Remove(selected);
            else outfit = AnimalCloset.Change(outfit, selected.clothing.slot, null);
            Preview();
        }

        void Dye(string color)
        {
            WornItem item;
            if (!AnimalCloset.TryWear(selected, color, out item)) return;
            outfit = AnimalCloset.Change(outfit, item.Slot, item);
            Preview();
            int swatch = controls.FindIndex(b => b.name == (color == null ? "Original" : "Dye " + color));
            if (swatch >= 0) Focus(swatch);
        }

        void Apply()
        {
            string error;
            if (!AnimalChanges.CanEdit(animal, out error))
            {
                warning = error;
                confirm = false;
                Draw();
                return;
            }
            if (editing)
            {
                if (!confirm) { confirm = true; Draw(); return; }
                if (!TraitRules.SameTraits(inherited, Genes.Get(animal.coloring)))
                    warning = "Traits changed. Close and reopen to edit.";
                else if (Wardrobe.TrySetAnimalTraits(animal, traits.ConvertAll(t => t.key).ToArray(), out error))
                {
                    if (panel) Hide(true);
                    return;
                }
                else warning = error;
                confirm = false;
                Draw();
                return;
            }
            if (!AnimalCloset.Same(original, AnimalCloset.Wearing(animal)) ||
                Array.Exists(outfit, i => !AnimalCloset.Available(i.item)))
            {
                warning = "The outfit changed. Close and reopen to edit.";
                Draw();
                return;
            }
            Hide(true);
            AnimalCloset.Apply(animal, outfit);
        }
    }
}
