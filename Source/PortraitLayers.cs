using System;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    // Player portraits don't use the world renderer or its SpriteMasks.
    internal sealed class PortraitLayers : MonoBehaviour
    {
        sealed class Part
        {
            internal Piece piece;
            internal Image image, back, behind;
            internal bool hidden;
            internal Sprite crop, replacement;
            internal int order, original;
        }

        PlayerDesign design;
        readonly Part[] parts = new Part[7];
        bool dirty;

        internal static void Refresh(PlayerDesign view)
        {
            if (!view || !Registration.hasLayers) return;
            var layers = view.GetComponent<PortraitLayers>();
            if (!layers)
            {
                layers = view.gameObject.AddComponent<PortraitLayers>();
                layers.design = view;
                for (int i = 0; i < 7; i++) layers.parts[i] = new Part();
            }
            layers.dirty = true;
        }

        void OnEnable() { dirty = true; }
        void OnDisable() { ResetImages(false); }

        void OnDestroy()
        {
            foreach (var p in parts)
            {
                if (p == null) continue;
                if (p.back) Destroy(p.back.gameObject);
                if (p.behind) Destroy(p.behind.gameObject);
            }
        }

        void ResetImages(bool reorder = true)
        {
            foreach (var part in parts)
            {
                if (part == null) continue;
                if (part.image)
                {
                    if (part.hidden) part.image.enabled = true;
                    if (part.replacement && part.image.overrideSprite == part.replacement) part.image.overrideSprite = null;
                }
                if (part.back) part.back.enabled = false;
                if (part.behind) part.behind.enabled = false;
                if (part.crop)
                {
                    Destroy(part.crop.texture);
                    Destroy(part.crop);
                }
                if (part.piece != null) part.piece.users--;
                part.hidden = false;
                part.piece = null;
                part.replacement = part.crop = null;
            }
            if (!reorder) return;
            foreach (var p in parts)
                if (p != null && p.image && p.order >= 0 && p.order != 100)
                {
                    p.image.transform.SetSiblingIndex(p.original);
                    p.order = 100;
                }
        }

        void LateUpdate()
        {
            if (!dirty || !design) return;
            dirty = false;
            ResetImages();
            int hide = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                part.order = 100;
                part.image = Plugin.PortraitImage(design, i);
                var image = part.image;
                if (!image || !image.gameObject.activeInHierarchy || !image.sprite ||
                    !Wardrobe.previews.TryGetValue(image.sprite, out part.piece)) continue;
                var p = part.piece;
                p.users++;
                if (p.art == null) continue;
                part.order = p.definition.layers.Order(0);
                part.original = image.transform.GetSiblingIndex();
                hide |= p.art.hide;
                if (p.art.painted != null) image.overrideSprite = part.replacement = p.art.painted[0];
            }
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part.image && part.image.enabled && (hide & (1 << i)) != 0)
                {
                    part.hidden = true;
                    part.image.enabled = false;
                }
                var art = part.piece == null ? null : part.piece.art;
                if (art == null || art.cutout == null) continue;
                var target = parts[art.target];
                if (!target.image || !target.image.overrideSprite || target.crop) continue;
                try
                {
                    target.crop = Clip(target.image.overrideSprite, art.cutout[0]);
                    target.image.overrideSprite = target.replacement = target.crop;
                }
                catch (Exception e) { Plugin.Warn("Couldn't clip the portrait: " + e.Message); }
            }
            foreach (var part in parts)
            {
                if (part.piece == null || part.hidden || !part.image.enabled) continue;
                var art = part.piece.art;
                if (art != null && art.rear != null) Behind(part, ref part.back, art.rear[0]);
            }
            for (int order = -9; order <= 9; order++)
                foreach (var p in parts)
                {
                    if (p.order != order || !p.image || !p.image.enabled) continue;
                    if (order >= 0) p.image.transform.SetAsLastSibling();
                    else
                    {
                        Behind(p, ref p.behind, p.image.overrideSprite);
                        p.hidden = true;
                        p.image.enabled = false;
                    }
                }
        }

        void Behind(Part part, ref Image copy, Sprite sprite)
        {
            var rect = part.image.rectTransform;
            var body = design.body ? design.body.rectTransform : (RectTransform)rect.parent;
            if (!copy)
            {
                var obj = new GameObject("Back " + part.piece.category, typeof(RectTransform), typeof(Image));
                obj.transform.SetParent(body.parent, false);
                obj.layer = rect.gameObject.layer;
                copy = obj.GetComponent<Image>();
                copy.raycastTarget = false;
            }
            // The body image is also the parent of the clothing.
            var rear = copy.rectTransform;
            rear.pivot = rect.pivot;
            rear.localScale = Vector3.Scale(rect.localScale, body == rect.parent ? body.localScale : Vector3.one);
            rear.sizeDelta = rect.rect.size;
            rear.position = rect.position;
            rear.SetAsLastSibling();
            rear.SetSiblingIndex(body.GetSiblingIndex());
            copy.sprite = sprite;
            copy.color = part.image.color;
            copy.enabled = true;
        }

        // The game's hair atlas isn't readable. Copy just the front frame.
        static Texture2D Read(Sprite frame)
        {
            var rect = frame.rect;
            var size = new Vector2(frame.texture.width, frame.texture.height);
            var old = RenderTexture.active;
            var rt = RenderTexture.GetTemporary((int)rect.width, (int)rect.height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(frame.texture, rt, rect.size / size, rect.position / size);
                RenderTexture.active = rt;
                copy = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                copy.filterMode = FilterMode.Point;
                copy.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                return copy;
            }
            catch { if (copy) Destroy(copy); throw; }
            finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); }
        }

        static Sprite Clip(Sprite source, Sprite mask)
        {
            var copy = Read(source);
            Texture2D stencil = null;
            try
            {
                stencil = Read(mask);
                var pixels = copy.GetPixels32();
                var alpha = stencil.GetPixels32();
                var shift = Vector2Int.RoundToInt(mask.pivot - source.pivot);
                for (int i = 0; i < pixels.Length; i++)
                {
                    int x = i % copy.width + shift.x, y = i / copy.width + shift.y;
                    if (x >= 0 && x < stencil.width && y >= 0 && y < stencil.height &&
                        alpha[y * stencil.width + x].a >= 128) pixels[i].a = 0;
                }
                copy.SetPixels32(pixels);
                copy.Apply(false, true);
                return Sprite.Create(copy, new Rect(Vector2.zero, source.rect.size), source.pivot / source.rect.size,
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            catch { Destroy(copy); throw; }
            finally { if (stencil) Destroy(stencil); }
        }
    }

    public sealed partial class Plugin
    {
        internal static Image PortraitImage(PlayerDesign design, int i)
        {
            if (i < 4) return ImageFor(design, i);
            if (!design.accessory) return null;
            var rect = design.accessory.transform.parent.Find(layerNames[i - 4]);
            return rect ? rect.GetComponent<Image>() : null;
        }
    }
}
