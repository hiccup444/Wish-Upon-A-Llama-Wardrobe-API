using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    internal sealed partial class AnimalDresser
    {
        static readonly Color edge = new Color32(165, 89, 82, 255);
        static readonly Color paper = new Color32(250, 225, 213, 255);
        static readonly Color pink = new Color32(255, 205, 208, 255);
        static readonly Color gold = new Color32(255, 216, 129, 255);
        static readonly Color ink = new Color32(112, 51, 53, 255);
        readonly List<Button> controls = new List<Button>();
        RectTransform card;
        int cursor;
        bool pad, padHint;

        static RectTransform Box(Transform parent, string name, int x, int y, int w, int h, Color color)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            rect.GetComponent<Image>().color = color;
            return rect;
        }

        void Label(Transform parent, string text, int x, int y, int w, int h, int size)
        {
            var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.gameObject.layer = parent.gameObject.layer;
            label.transform.SetParent(parent, false);
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.font = info.type.font;
            label.fontSharedMaterial = info.type.fontSharedMaterial;
            label.color = ink;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = Math.Min(11, size);
            label.enableAutoSizing = true;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.raycastTarget = false;
            label.text = text;
        }

        Button Key(string text, int x, int y, int w, int h, Action click, Color? fill = null)
        {
            var border = Box(card, text, x, y, w, h, edge);
            var face = Box(border, "Fill", 0, 0, w - 4, h - 4, fill ?? pink);
            var button = border.gameObject.AddComponent<Button>();
            button.targetGraphic = face.GetComponent<Image>();
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color32(255, 236, 190, 255);
            colors.pressedColor = new Color32(236, 195, 161, 255);
            colors.fadeDuration = .05f;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { if (button && button.isActiveAndEnabled) click(); });
            if (text.Length != 0) Label(border, text, 0, 0, w - 9, h - 3, 14);
            if (panel) controls.Add(button);
            return button;
        }

        void ShowButton(Transform profile)
        {
            if (!open)
            {
                card = (RectTransform)profile;
                open = Key("Wardrobe", 0, -132, 123, 28, Open);
            }
            open.gameObject.SetActive(true);
            padHint = LastUsedInputDevice.IsGamepad;
            open.GetComponentInChildren<TMP_Text>(true).text = (clothes ? "Wardrobe" : "Edit traits") +
                (padHint ? "  [X]" : "  [C]");
        }

        void Focus(int next)
        {
            if (cursor >= 0 && cursor < controls.Count) controls[cursor].GetComponent<Image>().color = edge;
            cursor = next;
            if (pad) controls[next].GetComponent<Image>().color = new Color32(44, 92, 116, 255);
        }

        void Move(Vector2 way)
        {
            if (!panel || info.ModalIsUp()) return;
            var point = ((RectTransform)controls[cursor].transform).anchoredPosition;
            float best = float.MaxValue;
            int next = cursor;
            for (int i = 0; i < controls.Count; i++)
            {
                var delta = ((RectTransform)controls[i].transform).anchoredPosition - point;
                float along = Vector2.Dot(way, delta);
                if (along <= 0) continue;
                float across = Mathf.Abs(delta.x * way.y - delta.y * way.x);
                float score = along + 2 * across;
                if (way.x != 0 && across > 0) score += 500;
                if (score >= best) continue;
                best = score;
                next = i;
            }
            pad = true;
            Focus(next);
        }

        InputProvider input;

        void Listen(bool listen)
        {
            if (listen)
            {
                input = (InputProvider)HarmonyLib.AccessTools.Field(typeof(CustomMonoBehaviour), "inputProvider").GetValue(null);
                input.OnLeft += Left;
                input.OnRight += Right;
                input.OnUp += Up;
                input.OnDown += Down;
                input.OnInteract += Select;
            }
            else if (input != null)
            {
                input.OnLeft -= Left;
                input.OnRight -= Right;
                input.OnUp -= Up;
                input.OnDown -= Down;
                input.OnInteract -= Select;
                input = null;
            }
        }

        void Left(InputAction.CallbackContext _) { Move(Vector2.left); }
        void Right(InputAction.CallbackContext _) { Move(Vector2.right); }
        void Up(InputAction.CallbackContext _) { Move(Vector2.up); }
        void Down(InputAction.CallbackContext _) { Move(Vector2.down); }
        void Select(InputAction.CallbackContext _)
        {
            if (panel && !info.ModalIsUp()) controls[cursor].onClick.Invoke();
        }

        void Update()
        {
            if (!open || !open.gameObject.activeSelf) return;
            if (padHint != LastUsedInputDevice.IsGamepad) ShowButton(open.transform.parent);
            var keys = Keyboard.current;
            var gamepad = Gamepad.current;
            if (keys != null && keys.cKey.wasPressedThisFrame || gamepad != null && gamepad.buttonWest.wasPressedThisFrame)
            {
                if (ControllerKeyboard.IsOpen || info.animalName.isFocused || info.HomeDropdownOpen) return;
                pad = true;
                Open();
            }
        }
    }
}
