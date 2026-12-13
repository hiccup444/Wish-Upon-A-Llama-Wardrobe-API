using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        readonly RectTransform[] trails = new RectTransform[4];
        readonly Image[,] ghosts = new Image[4, 2];
        readonly Sprite[] figures = new Sprite[48], masks = new Sprite[48];
        static readonly float[] scales = { 1, 1.5f, 2, 3, 4 };
        static readonly string[] amounts = { "Fit", "150%", "200%", "300%", "400%" };
        Texture2D figureSheet, maskSheet;
        Image mannequinButton, onionButton;
        TMP_Text zoomLabel, panHint;
        Button less, more, figureToggle, onionToggle;
        bool mannequin, onions, dragging;
        Vector2 pan, lastPointer;
        int magnification;

        RectTransform timeline, offsetRow;
        Image offsetButton;
        bool expanded;

        void ToggleOffsets()
        {
            if (showOptions) { expanded = true; ShowLayers(); return; }
            expanded = !expanded;
            Select(view);
        }

        void LayoutTools()
        {
            bool editing = expanded && !showOptions;
            int extra = expanded || showOptions ? 0 : 32;
            timeline.gameObject.SetActive(!showOptions);
            timeline.anchoredPosition = new Vector2(0, -extra);
            offsetRow.gameObject.SetActive(editing);
            offsetButton.color = editing ? activeColor : Color.white;
            offsetButton.GetComponent<Button>().interactable = item != null;
            for (int i = 0; i < cards.Length; i++)
            {
                var rect = cards[i].rectTransform;
                rect.sizeDelta = new Vector2(136, 126 + extra);
                rect.anchoredPosition = new Vector2(-216 + 144 * i, 28 - extra / 2);
            }
        }

        void MakeTools()
        {
            mannequinButton = Button(panel, "Mannequin", -219, 106, 130, ToggleFigure);
            onionButton = Button(panel, "Onion skin", -88, 106, 118, ToggleOnions);
            figureToggle = mannequinButton.GetComponent<Button>();
            onionToggle = onionButton.GetComponent<Button>();
            less = Button(panel, "-", 5, 106, 46, () => ZoomBy(-1)).GetComponent<Button>();
            zoomLabel = Button(panel, "Fit", 76, 106, 82, () => ZoomBy(0)).GetComponentInChildren<TMP_Text>();
            more = Button(panel, "+", 147, 106, 46, () => ZoomBy(1)).GetComponent<Button>();
            panHint = Text(panel, "", 231, 106, 116, 14);
            foreach (var control in new[] { mannequinButton, onionButton, less.image, more.image, zoomLabel.transform.parent.GetComponent<Image>() })
                control.rectTransform.sizeDelta = new Vector2(control.rectTransform.sizeDelta.x, 23);
            for (int i = 0; i < 4; i++)
            {
                trails[i] = Box(cards[i].transform, "Adjacent frames", 0, 0, 0, 0);
                for (int j = 0; j < 2; j++)
                {
                    var img = Box(trails[i], j == 0 ? "Previous" : "Next", 0, 0, 0, 0).gameObject.AddComponent<Image>();
                    img.raycastTarget = false;
                    img.color = j == 0 ? new Color(.1f, .38f, .97f, .56f) : new Color(.96f, .21f, .45f, .56f);
                    ghosts[i, j] = img;
                }
            }
        }

        static void ReleaseSheet(ref Texture2D sheet, Sprite[] frames)
        {
            foreach (var sprite in frames) if (sprite) Destroy(sprite);
            Array.Clear(frames, 0, frames.Length);
            if (sheet) Destroy(sheet);
            sheet = null;
        }

        void ClearTools()
        {
            ReleaseSheet(ref figureSheet, figures);
            ReleaseSheet(ref maskSheet, masks);
            onions = mannequin = dragging = false;
            magnification = 0;
            pan = Vector2.zero;
        }

        static void SliceSheet(Texture2D sheet, Sprite[] frames)
        {
            sheet.filterMode = FilterMode.Point;
            sheet.wrapMode = TextureWrapMode.Clamp;
            sheet.Apply(false, true);
            int w = sheet.width / 8, h = sheet.height / 6;
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(sheet, new Rect(i % 8 * w, (5 - i / 8) * h, w, h), Vector2.one * .5f, 16, 0, SpriteMeshType.FullRect);
        }

        void ToggleFigure()
        {
            if (!figureSheet)
            {
                try
                {
                    var frames = GuideFrames();
                    figureSheet = new Texture2D(128, 192, TextureFormat.RGBA32, false);
                    for (int i = 0; i < 48; i++)
                        figureSheet.SetPixels32(i % 8 * 16, (5 - i / 8) * 32, 16, 32, frames[i]);
                    SliceSheet(figureSheet, figures);
                }
                catch (Exception e)
                {
                    ReleaseSheet(ref figureSheet, figures);
                    status.text = "Couldn't load the mannequin. " + e.Message;
                    return;
                }
            }
            mannequin = !mannequin;
            Render();
        }

        void ToggleOnions()
        {
            if (preview == null || item.layout != "animated") return;
            if (playing)
            {
                Toggle();
                onions = true;
            }
            else onions = !onions;
            Render();
        }

        void MakeMasks()
        {
            // alpha only, ignore the clothing color
            var source = preview.frames[0].texture;
            var prior = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                maskSheet = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                maskSheet.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                var pixels = maskSheet.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, pixels[i].a);
                maskSheet.SetPixels32(pixels);
                SliceSheet(maskSheet, masks);
            }
            finally
            {
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        void DrawOnions()
        {
            bool available = preview != null && item.layout == "animated";
            onionToggle.interactable = available;
            bool show = available && onions && !playing;
            if (show && !maskSheet)
            {
                try { MakeMasks(); }
                catch (Exception e)
                {
                    ReleaseSheet(ref maskSheet, masks);
                    show = onions = false;
                    status.text = "Couldn't load adjacent frames. " + e.Message;
                }
            }
            onionButton.color = show ? activeColor : Color.white;
            for (int i = 0; i < 4; i++)
            {
                trails[i].gameObject.SetActive(show);
                if (!show) continue;
                var current = layers[i, LayerIndex(preview)].transform;
                if (trails[i].GetSiblingIndex() + 1 != current.GetSiblingIndex())
                {
                    trails[i].SetAsLastSibling();
                    trails[i].SetSiblingIndex(current.GetSiblingIndex());
                }
                int count = Motion.count[pose];
                for (int j = 0; j < 2; j++)
                {
                    var img = ghosts[i, j];
                    // same frame on both sides
                    img.enabled = j == 0 || count > 2;
                    if (!img.enabled) continue;
                    int cell = Motion.Cell(pose, i, (frameNumber + count + (j == 0 ? -1 : 1)) % count);
                    img.sprite = masks[cell];
                    Place(img, Piece.Shift(item, preview.slot, i, cell));
                }
            }
        }

        void Place(Image img, Vector2 shift)
        {
            var size = img.sprite.rect.size;
            float scale = zoom * scales[magnification];
            img.rectTransform.sizeDelta = size * scale;
            img.rectTransform.anchoredPosition = (shift + Vector2.up * (size.y * .5f) - center + pan) * scale;
        }

        void ZoomBy(int change)
        {
            magnification = change == 0 ? 0 : Mathf.Clamp(magnification + change, 0, scales.Length - 1);
            if (magnification == 0) pan = Vector2.zero;
            Render();
        }

        void ReadZoom()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 point = mouse.position.ReadValue();
            float scroll = mouse.scroll.ReadValue().y;
            bool held = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            if (!held) dragging = false;
            if (!dragging && scroll == 0 && !mouse.rightButton.wasPressedThisFrame && !mouse.middleButton.wasPressedThisFrame) return;
            var root = cards[0].canvas.rootCanvas;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            if (!dragging)
            {
                bool over = false;
                foreach (var card in cards)
                    if (RectTransformUtility.RectangleContainsScreenPoint(card.rectTransform, point, camera)) { over = true; break; }
                if (!over) return;
                if (scroll != 0) ZoomBy(scroll > 0 ? 1 : -1);
            }
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, point, camera, out local)) return;
            if (dragging && magnification != 0 && local != lastPointer)
            {
                pan += (local - lastPointer) / (zoom * scales[magnification]);
                pan.x = Mathf.Clamp(pan.x, -63 / zoom, 63 / zoom);
                pan.y = Mathf.Clamp(pan.y, -59 / zoom, 59 / zoom);
                Render();
            }
            lastPointer = local;
            dragging = held;
        }
    }
}
