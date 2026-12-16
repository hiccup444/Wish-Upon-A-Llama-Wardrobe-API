using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    internal sealed class TraitPicker : MonoBehaviour
    {
        internal const string prefix = "wardrobe:trait/";
        const string search = "wardrobe:find";
        const int pageSize = 6;
        static readonly System.Reflection.MethodInfo adopted = AccessTools.Method(typeof(ListCreator), "AdoptedAnimals");
        readonly List<Trait> seen = new List<Trait>();
        readonly List<Trait> results = new List<Trait>();
        readonly Button[] rows = new Button[pageSize];
        FilterController owner;
        Image skin;
        TMP_Text font, count;
        RectTransform card;
        Button previous, next;
        int start;

        static string Title(Trait t) { return Loc.AnimalType(t.kind) + " / " + t.name; }

        internal static void Options(FilterController __instance)
        {
            var f = __instance;
            f.breedOptions.Add(search);
            f.breed.options.Add(new TMP_Dropdown.OptionData("Find trait..."));
            var selected = f.adoptionRequest == null ? null : f.adoptionRequest.breed;
            Trait t;
            if (selected != null && selected.StartsWith(prefix, StringComparison.Ordinal) &&
                Genes.catalog.TryGetValue(selected.Substring(prefix.Length), out t)) Select(f, t);
        }

        static void Select(FilterController f, Trait t)
        {
            int i = f.breedOptions.IndexOf(search) + 1;
            if (f.breedOptions.Count == i)
            {
                f.breedOptions.Add("");
                f.breed.options.Add(new TMP_Dropdown.OptionData());
            }
            f.adoptionRequest.breed = f.breedOptions[i] = prefix + t.key;
            f.breed.options[i].text = Title(t);
            f.breed.SetValueWithoutNotify(i);
            f.breed.RefreshShownValue();
        }

        internal static bool Choose(FilterController __instance, TMP_Dropdown target)
        {
            var f = __instance;
            if (!target || f.breedOptions == null || target.value < 0 || target.value >= f.breedOptions.Count) return false;
            if (f.breedOptions[target.value] != search) return true;
            target.SetValueWithoutNotify(Math.Max(0, f.breedOptions.IndexOf(f.adoptionRequest.breed)));
            var parent = target.GetComponentInParent<Canvas>();
            if (!parent || !target.isActiveAndEnabled) return false;
            var canvas = parent.rootCanvas;
            var root = Box(canvas.transform, "Find trait", 0, 0, 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.gameObject.AddComponent<Image>().color = new Color(.1f, .04f, .11f, .72f);
            var picker = root.gameObject.AddComponent<TraitPicker>();
            picker.owner = f;
            try { picker.Show(target); }
            catch (Exception e) { picker.Close(); Plugin.Warn("Trait search: " + e); }
            return false;
        }

        static RectTransform Box(Transform parent, string name, int x, int y, int w, int h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        TMP_Text Text(Transform parent, string value, int y, int width, int size)
        {
            var label = Box(parent, "Label", 0, y, width, size + 6).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font.font;
            label.fontSharedMaterial = font.fontSharedMaterial;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = 13;
            label.enableAutoSizing = true;
            label.richText = false;
            label.color = new Color32(113, 53, 57, 255);
            label.alignment = TextAlignmentOptions.Center;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        Image Background(RectTransform rect, Color tint)
        {
            var bg = rect.gameObject.AddComponent<Image>();
            if (skin && skin.sprite)
            {
                bg.sprite = skin.sprite;
                bg.type = skin.type;
            }
            bg.color = tint;
            return bg;
        }

        Button Key(string name, int x, int y, int width, Action action)
        {
            var rect = Box(card, name, x, y, width, 30);
            var bg = Background(rect, Color.white);
            var key = rect.gameObject.AddComponent<Button>();
            key.targetGraphic = bg;
            var colors = key.colors;
            colors.highlightedColor = colors.selectedColor = new Color32(255, 217, 136, 255);
            key.colors = colors;
            key.onClick.AddListener(() => action());
            Text(rect, name, 0, width - 12, 18);
            return key;
        }

        void Show(TMP_Dropdown dropdown)
        {
            font = dropdown.captionText;
            skin = dropdown.template.GetComponent<Image>();
            card = Box(transform, "Traits", 0, 0, 466, 410);
            var size = ((RectTransform)transform.parent).rect.size;
            card.localScale = Vector3.one * Mathf.Min(size.x / 500, size.y / 440);
            Background(card, new Color32(255, 214, 187, 255));
            Text(card, "Find a trait", 171, 400, 24);
            var field = Box(card, "Search", 0, 132, 414, 30);
            var bg = Background(field, new Color32(255, 248, 230, 255));
            var viewport = Box(field, "Text area", 0, 0, 398, 26);
            viewport.gameObject.AddComponent<RectMask2D>();
            var label = Text(viewport, "", 0, 398, 18);
            var hint = Text(field, "Search by trait, animal or pack", 0, 398, 17);
            hint.alpha = .65f;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = viewport;
            input.textComponent = (TextMeshProUGUI)label;
            input.placeholder = hint;
            input.characterLimit = 64;
            input.onValueChanged.AddListener(Search);

            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i] = Key("Trait " + i, 0, 92 - i * 34, 414, () => Apply(row));
            }
            previous = Key("<", -171, -118, 72, () => { start -= pageSize; Page(); });
            next = Key(">", 171, -118, 72, () => { start += pageSize; Page(); });
            count = Text(card, "", -118, 250, 16);
            Key("Cancel", -108, -164, 198, Close);
            Key("Clear breed filter", 108, -164, 198, () => {
                owner.adoptionRequest.breed = "Any";
                owner.breed.SetValueWithoutNotify(0);
                Close();
                owner.UpdateAnimals();
            });

            CollectTraits();
            Search("");
            input.Select();
        }

        void CollectTraits()
        {
            var list = owner.listView;
            var animals = owner.AdoptedOut && adopted != null
                ? (Animals.DictionaryOfAnimals)adopted.Invoke(list, null) : list.curAnimals.animalDict;
            var found = new HashSet<Trait>();
            var species = owner.adoptionRequest.type;
            foreach (var a in animals.Values)
            {
                if (a == null || (a.age < 0 && !list.isShop)) continue;
                if (species != global::Type.Any && a.type != species) continue;
                foreach (var t in Genes.Get(a.coloring)) if (found.Add(t)) seen.Add(t);
            }
            seen.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.name, b.name));
        }

        void Search(string value)
        {
            results.Clear();
            foreach (var t in seen)
                if (Title(t).IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.packName.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0) results.Add(t);
            start = 0;
            Page();
        }

        void Page()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                int n = start + i;
                rows[i].gameObject.SetActive(n < results.Count);
                if (n >= results.Count) continue;
                var t = results[n];
                rows[i].GetComponentInChildren<TMP_Text>().text = Title(t) + "   /   " + t.packName;
            }
            previous.interactable = start > 0;
            int end = Math.Min(start + pageSize, results.Count);
            next.interactable = end < results.Count;
            if (seen.Count == 0) count.text = "No traits in this list";
            else if (results.Count == 0) count.text = "No matches";
            else count.text = (start + 1) + " - " + end + " of " + results.Count;
        }

        void Apply(int row)
        {
            Select(owner, results[start + row]);
            Close();
            owner.UpdateAnimals();
        }

        void Close()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Update()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (!owner || !owner.breed || !owner.breed.isActiveAndEnabled ||
                keyboard != null && keyboard.escapeKey.wasPressedThisFrame ||
                pad != null && pad.buttonEast.wasPressedThisFrame) Close();
        }
    }
}
