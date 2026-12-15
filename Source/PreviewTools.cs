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
        static readonly string[] amounts = { "Auto", "1.5x", "2x", "3x", "4x" };
        Texture2D figureSheet, maskSheet;
        Image mannequinButton, onionButton;
        TMP_Text zoomLabel, panHint;
        Button less, more, figureToggle, onionToggle;
        bool mannequin, onions, dragging;
        Vector2 pan, lastPointer, center;
        Canvas previewCanvas;
        float zoom, previewScale, canvasScale;
        int magnification;

        void MakeTools()
        {
            views = Box(panel, "View options", 0, 0, 140, 110);
            figureToggle = Key(views, "Mannequin", 0, 38, 132, 20, cream, () => { Dismiss(); ToggleFigure(); });
            onionToggle = Key(views, "Onion skin", 0, 13, 132, 20, cream, () => { Dismiss(); ToggleOnions(); });
            mannequinButton = figureToggle.image;
            onionButton = onionToggle.image;
            Key(views, "Preview outfit", 0, -12, 132, 20, cream, () => { Dismiss(); ShowLayers(); });
            panHint = Text(views, "", 0, -37, 130, 14);
            views.gameObject.SetActive(false);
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

        // Fit once per outfit. Nudging a sleeve shouldn't move the mannequin.
        void FitPreview()
        {
            Vector2 min = new Vector2(-10, -1), max = new Vector2(10, 33);
            if (preview != null) FitBounds(preview, ref min, ref max);
            foreach (var other in references)
                if (other != null && !Replaced(other)) FitBounds(other, ref min, ref max);
            center = (min + max) * .5f;
            zoom = Mathf.Min(4.5f, 86 / (max.x - min.x), (cards[0].rectTransform.sizeDelta.y - 8) / (max.y - min.y));
        }

        float PixelScale()
        {
            float scale = zoom * scales[magnification];
            float pixels = panel.localScale.x * canvasScale;
            if (scale * pixels < 1) return scale;
            // Keep the pixel grid lined up between nudges.
            return Mathf.Floor(scale * pixels + .0001f) / pixels;
        }

        void Place(Image img, Vector2 shift)
        {
            var size = img.sprite.rect.size;
            img.rectTransform.sizeDelta = size * previewScale;
            img.rectTransform.anchoredPosition = (shift + Vector2.up * (size.y * .5f) - center + pan) * previewScale;
        }

        void ZoomBy(int change)
        {
            if (change == 0) FitPreview();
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
                pan += (local - lastPointer) / previewScale;
                pan.x = Mathf.Clamp(pan.x, -63 / zoom, 63 / zoom);
                pan.y = Mathf.Clamp(pan.y, -59 / zoom, 59 / zoom);
                Render();
            }
            lastPointer = local;
            dragging = held;
        }
    }
}
