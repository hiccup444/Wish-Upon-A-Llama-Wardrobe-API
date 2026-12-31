using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    internal sealed partial class TraitArt : MonoBehaviour
    {
        const int maxIdleSheets = 24;
        const int maxIdleBytes = 12 * 1024 * 1024;
        const int loadsPerFrame = 4;
        const double loadTime = .0015; // 1.5 ms per frame

        sealed class Atlas
        {
            internal Texture2D texture;
            internal readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
            internal int users;
            internal int measured = -1;
            internal Rect bounds;
            internal Trait owner;
            internal LinkedListNode<Atlas> idle;
        }

        static readonly Dictionary<Trait, Atlas> sheets = new Dictionary<Trait, Atlas>();
        static readonly HashSet<Trait> failed = new HashSet<Trait>();
        static readonly LinkedList<Atlas> cache = new LinkedList<Atlas>();
        static readonly List<TraitArt> pending = new List<TraitArt>();
        static readonly ConditionalWeakTable<GameObject, List<TraitArt>> worn = new ConditionalWeakTable<GameObject, List<TraitArt>>();
        static long bytes;
        static int frameId, loads;
        static double until;
        Trait waiting;
        Trait trait;
        Atlas atlas;
        SpriteRenderer body, art;
        Sprite last;
        Image picture;
        // The saddle sits at 9, with the interaction icons above that.
        int frame = -1, phase, animalId, order = 1;

        static Transform Socket(Transform parent, string part)
        {
            if (part == "body") return parent;
            return parent.Find(char.ToUpperInvariant(part[0]) + part.Substring(1) + "Socket");
        }

        internal static void Listed(GameObject model, Animal animal)
        {
            List<TraitArt> layers;
            if (worn.TryGetValue(model, out layers) && layers.Count > 0) return;
            CoatColors coat;
            if (model.TryGetComponent(out coat) && coat.enabled) return;
            if (Genes.Get(animal.coloring).Length > 0 || AnimalCloset.Wearing(animal).Length > 0)
                Wear(model, animal);
            else if (Patterns.Any) CoatColors.Replace(model, animal, false);
        }

        internal static void Redraw(GameObject model, Animal animal)
        {
            CoatColors.Clear(model);
            if (animal.animalColors)
                foreach (string part in Patterns.parts)
                {
                    var socket = Socket(model.transform, part);
                    SpriteRenderer sr;
                    if (!socket || !socket.TryGetComponent(out sr)) continue;
                    sr.color = animal.animalColors.GetColor(animal.getPart(part));
                }
            Wear(model, animal);
        }

        internal static void Wear(GameObject model, Animal animal)
        {
            if (!model || animal == null) return;
            CoatColors.Clear(model);
            List<TraitArt> layers;
            if (worn.TryGetValue(model, out layers))
            {
                foreach (var old in layers)
                    if (old) old.Unwear();
                layers.Clear();
            }
            var additions = Genes.Get(animal.coloring);
            var outfit = AnimalCloset.Wearing(animal);
            var whole = CoatColors.Whole(additions);
            for (int i = 0; i < additions.Length + outfit.Length; i++)
            {
                var wornItem = i < additions.Length ? null : outfit[i - additions.Length];
                var t = wornItem == null ? additions[i] : wornItem.item;
                if (t.part != null)
                {
                    if (whole != null && whole != t) continue;
                    var target = Socket(model.transform, t.part);
                    if (!target) continue;
                    CoatColors.Apply(model, t, target, false, animal.id);
                    continue;
                }
                var view = new GameObject("Wardrobe " + t.name, typeof(SpriteRenderer), typeof(TraitArt));
                view.layer = model.layer;
                view.transform.SetParent(model.transform, false);
                var layer = view.GetComponent<TraitArt>();
                if (layers == null) layers = worn.GetOrCreateValue(model);
                layers.Add(layer);
                layer.body = model.GetComponent<SpriteRenderer>();
                layer.animalId = animal.id;
                layer.art = view.GetComponent<SpriteRenderer>();
                layer.art.sharedMaterial = layer.body.sharedMaterial;
                if (wornItem != null)
                {
                    layer.order += 1 + System.Array.IndexOf(AnimalCloset.slots, wornItem.Slot);
                    layer.art.color = wornItem.tint;
                }
                if (sheets.ContainsKey(t) || layer.body && layer.body.isVisible && Room())
                {
                    layer.Open(t);
                    layer.LateUpdate();
                }
                else
                {
                    layer.waiting = t;
                    pending.Add(layer);
                }
            }
            if (Patterns.Any) CoatColors.Replace(model, animal, false);
        }

        static bool Room()
        {
            if (frameId != Time.frameCount)
            {
                frameId = Time.frameCount;
                loads = 0;
            }
            return loads == 0 || loads < loadsPerFrame && Time.realtimeSinceStartupAsDouble < until;
        }

        internal static void LoadNext()
        {
            if (pending.Count == 0) return;
            // on screen first
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = pending.Count-1; i >= 0; i--)
                {
                    var layer = pending[i];
                    if (layer && layer.body && layer.waiting != null)
                    {
                        if (pass == 0 && !layer.body.isVisible) continue;
                        if (!sheets.ContainsKey(layer.waiting) && !Room()) continue;
                        layer.Open(layer.waiting);
                        layer.waiting = null;
                        layer.LateUpdate();
                    }
                    pending[i] = pending[pending.Count-1];
                    pending.RemoveAt(pending.Count-1);
                }
            }
        }

        void Unwear()
        {
            waiting = null;
            gameObject.SetActive(false);
            transform.SetParent(null, false);
            Release();
            Destroy(gameObject);
        }

        internal static void Portrait(GameObject model, Animal a)
        {
            CoatColors.Clear(model);
            var additions = Genes.Get(a.coloring);
            var outfit = AnimalCloset.Wearing(a);
            var whole = CoatColors.Whole(additions);
            int used = 0;
            for (int i = 0; i < additions.Length + outfit.Length; i++)
            {
                var wornItem = i < additions.Length ? null : outfit[i - additions.Length];
                var t = wornItem == null ? additions[i] : wornItem.item;
                if (t.part != null)
                {
                    if (whole != null && whole != t) continue;
                    var target = Socket(model.transform, t.part);
                    if (!target) continue;
                    var part = target.GetComponent<Image>();
                    if (!part) continue;
                    if (t.colors != null) CoatColors.Apply(model, t, target, true, a.id);
                    else if (part.overrideSprite == part.sprite) part.color = t.tint;
                    continue;
                }
                string name = "Animal layer " + used++;
                var child = model.transform.Find(name);
                if (!child)
                {
                    var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TraitArt));
                    go.layer = model.layer;
                    child = go.transform;
                    child.SetParent(model.transform, false);
                    var rect = (RectTransform)child;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                }
                child.SetAsLastSibling();
                var layer = child.GetComponent<TraitArt>();
                layer.enabled = false;
                layer.picture = child.GetComponent<Image>();
                layer.picture.raycastTarget = false;
                layer.picture.color = wornItem == null ? Color.white : wornItem.tint;
                var image = model.GetComponent<Image>();
                layer.picture.preserveAspect = image.preserveAspect;
                layer.Open(t);
                layer.animalId = a.id;
                layer.phase = t.Phase(a.id, Time.unscaledTimeAsDouble);
                layer.picture.sprite = layer.Frame(image.sprite);
                layer.enabled = t.loop > 0 && layer.picture.sprite;
                layer.picture.enabled = layer.picture.sprite != null;
                if (layer.picture.enabled)
                {
                    var shift = t.Shift(image.sprite.name);
                    var size = image.sprite.rect.size;
                    var center = new Vector2(.5f + (t.x + (shift == null ? 0 : shift.x)) / size.x,
                        .5f + (t.y + (shift == null ? 0 : shift.y)) / size.y);
                    var half = new Vector2(.5f * t.width / size.x, .5f * t.height / size.y);
                    layer.picture.rectTransform.anchorMin = center - half;
                    layer.picture.rectTransform.anchorMax = center + half;
                }
            }
            ClearLayers(model, used);
            if (Patterns.Any) CoatColors.Replace(model, a, true);
        }

        internal static void ClearLayers(GameObject model, int used = 0)
        {
            Transform old;
            while ((old = model.transform.Find("Animal layer " + used++)))
            {
                var layer = old.GetComponent<TraitArt>();
                if (!layer) break;
                layer.enabled = false;
                layer.picture.enabled = false;
                layer.picture.sprite = null;
                layer.Release();
            }
        }

        void Open(Trait t)
        {
            if (t == trait) return;
            Release();
            trait = t;
            if (failed.Contains(t)) return;
            if (!sheets.TryGetValue(t, out atlas))
            {
                try
                {
                    Room();
                    if (loads++ == 0) until = Time.realtimeSinceStartupAsDouble + loadTime;
                    atlas = new Atlas { texture = t.sheet.Decode(false), owner = t };
                    sheets.Add(t, atlas);
                }
                catch (System.Exception e)
                {
                    failed.Add(t);
                    Plugin.Warn(t.key + ": " + e.Message);
                    return;
                }
            }
            if (atlas.idle != null)
            {
                cache.Remove(atlas.idle);
                atlas.idle = null;
                bytes -= Size(atlas);
            }
            atlas.users++;
        }

        Sprite Frame(Sprite source)
        {
            if (!source) last = null;
            if (atlas == null || !source) return null;
            if (last != source)
            {
                last = source;
                frame = trait.Cell(source.name);
            }
            if (frame < 0) return null;
            Sprite sprite;
            int cell = frame + (trait.loop > 0 ? phase * trait.Cells : 0);
            if (atlas.sprites.TryGetValue(cell, out sprite)) return sprite;
            var rect = new Rect((cell % trait.columns) * trait.width,
                (trait.rows - 1 - cell / trait.columns) * trait.height, trait.width, trait.height);
            sprite = Sprite.Create(atlas.texture, rect, Vector2.one * .5f, 16, 0, SpriteMeshType.FullRect);
            sprite.name = trait.key + "/" + cell;
            atlas.sprites[cell] = sprite;
            return sprite;
        }

        void OnBecameVisible() { LateUpdate(); }

        void LateUpdate()
        {
            if (trait == null) return;
            if (picture)
            {
                int grid = trait.Phase(animalId, Time.unscaledTimeAsDouble);
                if (last && phase != grid)
                {
                    phase = grid;
                    picture.sprite = Frame(last);
                }
                return;
            }
            if (!art || !body) return;
            var source = body.sprite;
            int next = trait.Phase(animalId, Time.timeAsDouble);
            bool moved = source != last;
            if (moved || phase != next)
            {
                phase = next;
                art.sprite = Frame(source);
                if (moved && source)
                {
                    var shift = trait.Shift(source.name);
                    var pixels = new Vector2(trait.x + (shift == null ? 0 : shift.x), trait.y + (shift == null ? 0 : shift.y));
                    var offset = (source.rect.size * .5f - source.pivot + pixels) / source.pixelsPerUnit;
                    transform.localPosition = new Vector3(offset.x, offset.y, 0);
                    transform.localScale = Vector3.one * (16f / source.pixelsPerUnit);
                }
            }
            bool visible = body.enabled && source && art.sprite;
            if (art.enabled != visible) art.enabled = visible;
            if (!visible) return;
            if (art.sortingLayerID != body.sortingLayerID) art.sortingLayerID = body.sortingLayerID;
            if (art.sortingOrder != body.sortingOrder + order) art.sortingOrder = body.sortingOrder + order;
            if (art.flipX != body.flipX) art.flipX = body.flipX;
            if (art.color.a != body.color.a)
            {
                var color = art.color;
                color.a = body.color.a;
                art.color = color;
            }
        }

        static long Size(Atlas a) { return 4L * a.texture.width * a.texture.height; }

        void OnDestroy() { Release(); }

        void Release()
        {
            if (atlas != null && --atlas.users == 0)
            {
                atlas.idle = cache.AddLast(atlas);
                bytes += Size(atlas);
                while (cache.Count > maxIdleSheets || bytes > maxIdleBytes)
                {
                    var old = cache.First.Value;
                    cache.RemoveFirst();
                    bytes -= Size(old);
                    sheets.Remove(old.owner);
                    foreach (var sprite in old.sprites.Values) Destroy(sprite);
                    Destroy(old.texture);
                }
            }
            trait = null;
            atlas = null;
            last = null;
            frame = -1;
            phase = 0;
        }
    }
}
