using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup
{
    internal static class ChoicePrompt
    {
        static QuantityConfirmation picker;
        static string[] labels;
        static string greeting;
        static Sprite[] icons;
        static Image preview;

        internal static void Install(Harmony hooks)
        {
            hooks.Patch(AccessTools.DeclaredMethod(typeof(QuantityConfirmation), "ChangeQuantity"),
                postfix: new HarmonyMethod(typeof(ChoicePrompt), "Show"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(QuantityConfirmation), "OnDisable"),
                postfix: new HarmonyMethod(typeof(ChoicePrompt), "Closed"));
        }

        internal static void Open(CanvasController ui, string[] choices, Action<int> select, Sprite[] pictures = null, string intro = null)
        {
            // the game starts at 1
            ui.InitiateQuantityConfirmation(intro + choices[0], choices.Length, 0, index =>
            {
                var call = select;
                select = null;
                if (call != null && index >= 1 && index <= choices.Length) call(index);
            }, () => select = null, null, false, false, false);
            picker = ui.confirmation.GetComponent<QuantityConfirmation>();
            if (!picker) return;
            greeting = intro;
            labels = choices;
            icons = pictures;
            if (icons != null)
            {
                preview = new GameObject("Item", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                preview.transform.SetParent(picker.quantityText.transform, false);
                preview.raycastTarget = false;
                preview.preserveAspect = true;
            }
            Show(picker);
        }

        static void Show(QuantityConfirmation __instance)
        {
            if (picker != __instance || labels == null) return;
            int i = picker.quantity;
            if (i < 1 || i > labels.Length) return;
            picker.question.text = greeting + labels[i-1];
            var text = picker.quantityText;
            text.text = icons == null ? i + " / " + labels.Length : "Item " + i + "/" + labels.Length;
            if (!preview) return;
            preview.sprite = icons[i-1];
            var size = text.preferredHeight;
            preview.rectTransform.sizeDelta = new Vector2(size, size);
            preview.rectTransform.anchoredPosition = new Vector2(-text.preferredWidth / 2 - size * .8f, -size * .05f);
        }

        static void Closed(QuantityConfirmation __instance)
        {
            if (picker != __instance) return;
            if (preview) UnityEngine.Object.Destroy(preview.gameObject);
            preview = null;
            icons = null;
            picker = null;
            greeting = null;
            labels = null;
        }
    }
}
