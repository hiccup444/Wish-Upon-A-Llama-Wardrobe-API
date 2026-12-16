using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    internal sealed class TraitPages : MonoBehaviour
    {
        TMP_Text text;
        Button previous, next;
        string[] pages;
        int index;

        internal void Show(Notification popup, string[] content)
        {
            var close = transform.Find("Cancel") as RectTransform;
            if (!close) return;
            text = popup.questionTMP;
            if (!previous)
            {
                previous = Arrow(close, -1);
                next = Arrow(close, 1);
            }
            pages = content;
            pages[0] = text.text;
            previous.gameObject.SetActive(true);
            next.gameObject.SetActive(true);
            enabled = true;
            Turn(0);
        }

        Button Arrow(RectTransform close, int direction)
        {
            var go = new GameObject(direction < 0 ? "Previous" : "Next", typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = close.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(close.parent, false);
            rect.anchorMin = rect.anchorMax = (close.anchorMin + close.anchorMax) * .5f;
            rect.sizeDelta = new Vector2(48, close.rect.height);
            rect.anchoredPosition = close.anchoredPosition + Vector2.right * direction * (close.rect.width / 2 + 32);
            var image = go.GetComponent<Image>();
            var skin = close.GetComponent<Image>();
            if (skin)
            {
                image.sprite = skin.sprite;
                image.type = skin.type;
                image.color = skin.color;
            }
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => Turn(index + direction));
            var label = new GameObject("Arrow", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.gameObject.layer = go.layer;
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            label.font = text.font;
            label.fontSize = 19;
            label.color = text.color;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = direction < 0 ? "<" : ">";
            return button;
        }

        void Turn(int page)
        {
            index = Mathf.Clamp(page, 0, pages.Length - 1);
            string body = index == 0 ? pages[0] : Loc.SubstituteNames(pages[index]);
            text.text = body.Insert(body.IndexOf('\n'), "    " + (index + 1) + " / " + pages.Length);
            previous.interactable = index > 0;
            next.interactable = index + 1 < pages.Length;
        }

        void Update()
        {
            if (pages == null) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys != null && keys.leftArrowKey.wasPressedThisFrame || pad != null && pad.leftShoulder.wasPressedThisFrame) Turn(index - 1);
            if (keys != null && keys.rightArrowKey.wasPressedThisFrame || pad != null && pad.rightShoulder.wasPressedThisFrame) Turn(index + 1);
        }

        internal void Hide() { enabled = false; }

        void OnDisable()
        {
            if (previous) previous.gameObject.SetActive(false);
            if (next) next.gameObject.SetActive(false);
            pages = null;
            enabled = false;
        }
    }
}
