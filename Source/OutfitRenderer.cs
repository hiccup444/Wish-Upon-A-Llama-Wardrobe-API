using UnityEngine;
using UnityEngine.Rendering;

namespace Sniccup.Wardrobe
{
    [DefaultExecutionOrder(800)]
    internal sealed class OutfitRenderer : MonoBehaviour
    {
        sealed class Part
        {
            internal SpriteRenderer source, copy, back;
            internal SortingGroup group, original;
            internal SpriteMask mask;
            internal Layer layer;
            internal bool hidden;

            internal void Restore()
            {
                if (hidden && source) source.forceRenderingOff = false;
                hidden = false;
                if (copy) copy.enabled = false;
                if (mask) mask.enabled = false;
                if (back) back.enabled = false;
            }
        }

        readonly Part[] parts = new Part[7];
        bool dirty;
        readonly Layer[] masks = new Layer[7];

        internal static void Bind(PlayerGearSocket socket)
        {
            var root = socket.transform.parent;
            if (!root || !Registration.hasLayers) return;
            var rig = root.GetComponent<OutfitRenderer>();
            if (!rig)
            {
                if (!Plugin.HasLayers()) return;
                rig = root.gameObject.AddComponent<OutfitRenderer>();
                for (int i = 0; i < 7; i++) rig.parts[i] = new Part();
            }
            rig.enabled = true;
            rig.dirty = true;
        }

        // The game can replace the accessory children when leaving the mirror.
        void Scan()
        {
            foreach (var part in parts)
            {
                part.Restore();
                part.layer = null;
                part.source = null;
            }
            foreach (var socket in GetComponentsInChildren<PlayerGearSocket>(true))
            {
                if (!socket.isPlayer || socket.transform.parent != transform) continue;
                int i = System.Array.IndexOf(Layer.keys, socket.bodyPart);
                if (i < 0) continue;
                parts[i].source = socket.GetComponent<SpriteRenderer>();
                parts[i].original = socket.GetComponent<SortingGroup>();
            }
            bool active = false;
            foreach (var layer in GetComponentsInChildren<Layer>(true))
            {
                if (layer.piece == null || !layer.enabled) continue;
                int i = (int)layer.piece.category;
                parts[i].source = layer.GetComponent<SpriteRenderer>();
                parts[i].layer = layer;
                active |= layer.piece.art != null;
            }
            enabled = active;
        }

        void OnDisable()
        {
            foreach (var part in parts) if (part != null) part.Restore();
        }

        SpriteRenderer Create(string name, SpriteRenderer source)
        {
            var obj = new GameObject(name, typeof(SpriteRenderer));
            obj.transform.SetParent(transform, false);
            obj.layer = source.gameObject.layer;
            var renderer = obj.GetComponent<SpriteRenderer>();
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.sortingLayerID = SortingLayer.NameToID("Player");
            return renderer;
        }

        void LateUpdate()
        {
            if (dirty) { dirty = false; Scan(); if (!enabled) return; }
            int hide = 0;
            System.Array.Clear(masks, 0, masks.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var layer = part.layer;
                if (!layer || !layer.isActiveAndEnabled || layer.piece == null) continue;
                var art = layer.piece.art;
                if (art == null) continue;
                hide |= art.hide;
                if (art.cutout != null) masks[art.target] = layer;
            }
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var src = part.source;
                if (!src || !src.enabled || !src.gameObject.activeInHierarchy || !src.sprite || !part.hidden && src.forceRenderingOff)
                {
                    part.Restore();
                    continue;
                }
                var layer = part.layer;
                var art = layer && layer.piece != null ? layer.piece.art : null;
                bool hidden = (hide & (1 << i)) != 0;
                int order = art == null ? 100 : layer.piece.definition.layers.Order(layer.direction);
                var cut = masks[i];
                bool copy = !hidden && (order != 100 || cut);
                if (part.hidden != (hidden || copy))
                {
                    part.hidden = hidden || copy;
                    src.forceRenderingOff = part.hidden;
                }
                if (!hidden && art != null && art.rear != null)
                {
                    if (!part.back) part.back = Create("Back " + (Slot)i, src);
                    if (!part.back.enabled) part.back.enabled = true;
                    if (part.back.sortingOrder != -10 + i) part.back.sortingOrder = -10 + i;
                    if (part.back.sprite != art.rear[layer.cell]) part.back.sprite = art.rear[layer.cell];
                    if (part.back.color != src.color) part.back.color = src.color;
                    if (part.back.flipX != src.flipX) part.back.flipX = src.flipX;
                }
                else if (part.back) part.back.enabled = false;

                if (!copy)
                {
                    if (part.copy) part.copy.enabled = false;
                    if (part.mask) part.mask.enabled = false;
                    continue;
                }
                if (!part.copy)
                {
                    part.copy = Create("Front " + (Slot)i, src);
                    part.group = part.copy.gameObject.AddComponent<SortingGroup>();
                    part.group.sortingLayerID = part.copy.sortingLayerID;
                }
                if (order == 100) order = part.original ? part.original.sortingOrder : 3 + i;
                if (part.group.sortingOrder != order) part.group.sortingOrder = order;
                if (part.copy.sprite != src.sprite) part.copy.sprite = src.sprite;
                if (part.copy.flipX != src.flipX) part.copy.flipX = src.flipX;
                if (part.copy.color != src.color) part.copy.color = src.color;
                if (!part.copy.enabled) part.copy.enabled = true;
                // The mask lives in its own group so it only clips this slot.
                if (cut)
                {
                    if (!part.mask)
                    {
                        var obj = new GameObject("Cutout", typeof(SpriteMask));
                        obj.layer = src.gameObject.layer;
                        obj.transform.SetParent(part.copy.transform, false);
                        part.mask = obj.GetComponent<SpriteMask>();
                        part.mask.alphaCutoff = .5f;
                    }
                    var sprite = cut.piece.art.cutout[cut.cell];
                    if (part.mask.sprite != sprite) part.mask.sprite = sprite;
                    if (!part.mask.enabled) part.mask.enabled = true;
                    if (part.copy.maskInteraction != SpriteMaskInteraction.VisibleOutsideMask)
                        part.copy.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
                }
                else if (part.mask)
                {
                    part.mask.enabled = false;
                    part.copy.maskInteraction = SpriteMaskInteraction.None;
                }
            }
        }
    }

    public sealed partial class Plugin
    {
        internal static bool HasLayers()
        {
            for (int i = 0; i < 7; i++)
            {
                var p = Wardrobe.Find(Wearing(i));
                if (p != null && p.art != null) return true;
            }
            return false;
        }
    }
}
