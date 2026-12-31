using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    internal sealed partial class CoatColors : MonoBehaviour
    {
        // keep a full walk cycle handy for each coat variation
        const int spareFrames = 640;
        const int spareBytes = 8 * 1024 * 1024;
        static int idleBytes;

        sealed class Frame
        {
            internal Sprite original, painted;
            internal string key;
            internal int users, bytes;
            internal LinkedListNode<Frame> idle;
        }

        static readonly LinkedList<Frame> spare = new LinkedList<Frame>();
        static readonly Dictionary<Sprite, Dictionary<string, Frame>> frames =
            new Dictionary<Sprite, Dictionary<string, Frame>>();
        static readonly ConditionalWeakTable<Sprite, Mask> masks = new ConditionalWeakTable<Sprite, Mask>();
        static Material brush;
        readonly List<Part> parts = new List<Part>();
        bool preview, awake;

        // Unity skips OnDestroy if the animal list never showed this portrait.
        static readonly HashSet<CoatColors> waiting = new HashSet<CoatColors>();

        void Awake()
        {
            awake = true;
            waiting.Remove(this);
        }

        static CoatColors For(GameObject model)
        {
            var coat = model.GetComponent<CoatColors>();
            if (!coat) coat = model.AddComponent<CoatColors>();
            if (!coat.awake) waiting.Add(coat);
            return coat;
        }

        internal static void Prune()
        {
            if (waiting.Count == 0) return;
            List<CoatColors> gone = null;
            foreach (var coat in waiting)
            {
                if (coat) continue;
                if (gone == null) gone = new List<CoatColors>();
                gone.Add(coat);
            }
            if (gone != null) foreach (var coat in gone) coat.ClearParts();
        }

        internal static void Clear(GameObject model)
        {
            var old = model.GetComponent<CoatColors>();
            if (old) old.ClearParts();
        }

        internal static Trait Whole(Trait[] traits)
        {
            foreach (var t in traits) if (t.wholeCoat) return t;
            return null;
        }

        static readonly string[] sockets = { "Legs", "Tail", "Back", "Ears", "Face", "Eyes", "Star", "Dots" };

        internal static void Apply(GameObject model, Trait t, Transform socket, bool portrait, int animalId)
        {
            var coat = For(model);
            coat.enabled = true;
            var shades = t.Coat(animalId);
            var main = coat.Add(socket, t, shades, portrait, null, "");
            if (!t.wholeCoat) return;
            foreach (string name in sockets)
                coat.Add(socket.Find(name + "Socket"), t, shades, portrait, main, name);
        }

        internal static string SocketName(string part)
        {
            if (string.Equals(part, "body", StringComparison.OrdinalIgnoreCase)) return "";
            foreach (var name in sockets)
                if (string.Equals(name, part, StringComparison.OrdinalIgnoreCase)) return name;
            return null;
        }

        internal static float Shade(string name)
        {
            switch (name)
            {
                case "Eyes": return .33f;
                case "Star": case "Dots": return .67f;
                case "Face": return .84f;
                default: return 1f;
            }
        }

        Part Add(Transform socket, Trait t, string shades, bool portrait, Part body, string name)
        {
            if (!socket) return null;
            var part = new Part { colored = true, palette = shades, fallback = t.tint, body = body, shade = Shade(name) };
            if (portrait) part.image = socket.GetComponent<Image>();
            else part.target = socket.GetComponent<SpriteRenderer>();
            parts.Add(part);
            part.Update();
            return part;
        }

        internal static void Show(Image image, Sprite source, string shades, Sprite body, float shade)
        {
            var coat = For(image.gameObject);
            coat.preview = true;
            coat.enabled = false;
            if (coat.parts.Count == 0) coat.parts.Add(new Part());
            var part = coat.parts[0];
            part.palette = shades;
            var sprite = part.Paint(source, body);
            if (sprite)
            {
                image.sprite = sprite;
                image.color = new Color(shade,shade,shade,1);
            }
        }

        void OnBecameVisible() { RefreshSocket(transform); }

        internal void RefreshSocket(Transform socket)
        {
            foreach (var part in parts)
            {
                if (!part.target || part.target.transform != socket) continue;
                part.Update();
                return;
            }
        }

        void LateUpdate()
        {
            for (int i=0; i<parts.Count; i++) parts[i].Update();
        }

        void OnDestroy() { ClearParts(); }

        internal void ClearParts()
        {
            if (!awake) waiting.Remove(this);
            if (this) enabled = false;
            foreach (var p in parts)
            {
                if (preview) p.Release();
                else p.Restore();
            }
            parts.Clear();
        }

        sealed class Part
        {
            internal Frame current;
            internal PatternArt pattern;
            internal bool colored;
            internal SpriteRenderer target;
            internal Image image;
            internal Part body;
            internal string palette;
            internal Color fallback;
            internal float shade;
            Sprite reference, failed, failedAnchor;
            int retry;
            string lastPalette;

            internal void Restore()
            {
                if (current != null)
                {
                    if (image && image.overrideSprite == current.painted) image.overrideSprite = null;
                    if (target && target.sprite == current.painted) target.sprite = current.original;
                    Release();
                }
                if (pattern != null) pattern.Restore();
            }

            internal void Update()
            {
                if (!target && !image || !colored && pattern == null) return;
                if (target && (!target.enabled || !target.gameObject.activeInHierarchy || target.color.a == 0)) return;
                var source = target ? target.sprite : image.sprite;
                if (image && image.overrideSprite != source && (current == null || image.overrideSprite != current.painted) &&
                    (pattern == null || image.overrideSprite != pattern.drawn))
                {
                    // another mod owns the override
                    Release();
                    return;
                }
                if (pattern != null)
                {
                    if (current != null && source == current.painted) source = current.original;
                    source = pattern.Frame(source);
                    if (!colored || palette == null || !source)
                    {
                        if (image && image.overrideSprite != source) image.overrideSprite = pattern.drawn;
                        if (target && target.sprite != source) target.sprite = source;
                    }
                }
                if (!source || !colored)
                {
                    if (image && current != null) image.overrideSprite = null;
                    Release();
                    return;
                }
                var anchor = body == null || body.current == null ? null : body.current.original;
                var sprite = palette == null ? null : Paint(source, anchor);
                var color = sprite ? new Color(shade,shade,shade,1) : fallback;
                if (image)
                {
                    if (!sprite && pattern != null) sprite = pattern.drawn;
                    if (image.overrideSprite != sprite) image.overrideSprite = sprite;
                    color.a = image.color.a;
                    if (image.color != color) image.color = color;
                }
                else
                {
                    if (sprite && target.sprite != sprite) target.sprite = sprite;
                    color.a = target.color.a;
                    if (target.color != color) target.color = color;
                }
            }

            internal Sprite Paint(Sprite source, Sprite anchor)
            {
                if (current != null)
                {
                    if (source == current.painted) source = current.original;
                    if (source == current.original && anchor == reference && palette == lastPalette)
                        return current.painted;
                    Release();
                }
                if (source == failed && anchor == failedAnchor && Time.frameCount < retry) return null;
                try
                {
                    lastPalette = palette;
                    reference = anchor;
                    var key = palette;
                    int low = 0, high = 0;
                    if (anchor)
                    {
                        var mask = Mask.For(anchor);
                        float ratio = source.pixelsPerUnit / anchor.pixelsPerUnit;
                        low = Mathf.RoundToInt(source.pivot.y + (mask.low - anchor.pivot.y) * ratio);
                        high = Mathf.RoundToInt(source.pivot.y + (mask.high - anchor.pivot.y) * ratio);
                        key += "/" + low + "/" + high;
                    }
                    Dictionary<string, Frame> table;
                    if (!frames.TryGetValue(source, out table) || !table.TryGetValue(key, out current))
                    {
                        var pixels = Mask.For(source);
                        var painted = pixels.Draw(source, palette, anchor ? low : pixels.low, anchor ? high : pixels.high);
                        if (table == null) frames[source] = table = new Dictionary<string, Frame>();
                        table[key] = current = new Frame { original = source, key = key, painted = painted,
                            bytes = painted.texture.width * painted.texture.height * 4 };
                    }
                    if (current.idle != null)
                    {
                        idleBytes -= current.bytes;
                        spare.Remove(current.idle);
                        current.idle = null;
                    }
                    current.users++;
                    return current.painted;
                }
                catch (Exception e)
                {
                    if (source != failed || anchor != failedAnchor) Plugin.Warn("Coat color: " + source.name + ": " + e.Message);
                    failed = source;
                    failedAnchor = anchor;
                    retry = Time.frameCount + 120;
                    return null;
                }
            }

            internal void Release()
            {
                var f = current;
                current = null;
                if (f == null || --f.users != 0) return;
                f.idle = spare.AddLast(f);
                idleBytes += f.bytes;
                while (spare.Count > spareFrames || idleBytes > spareBytes) DropOldest();
            }

            static void DropOldest()
            {
                var old = spare.First.Value;
                idleBytes -= old.bytes;
                spare.RemoveFirst();
                var table = frames[old.original];
                table.Remove(old.key);
                if (table.Count == 0) frames.Remove(old.original);
                if (old.painted)
                {
                    Destroy(old.painted.texture);
                    Destroy(old.painted);
                }
            }
        }

        // packed sprites can be rotated in the atlas
        sealed class Mask
        {
            readonly Color32[] pixels;
            readonly int width, height;
            internal readonly int low, high;

            internal static Mask For(Sprite source)
            {
                Mask mask;
                if (!masks.TryGetValue(source, out mask)) masks.Add(source, mask = new Mask(source));
                return mask;
            }

            internal Mask(Sprite source)
            {
                width = Mathf.RoundToInt(source.rect.width);
                height = Mathf.RoundToInt(source.rect.height);
                if (width < 1 || height < 1 || width > 256 || height > 256)
                    throw new ArgumentException("Unexpected animal sprite size.");
                var previous = RenderTexture.active;
                var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                Texture2D copy = null;
                try
                {
                    RenderTexture.active = rt;
                    GL.Clear(false, true, Color.clear);
                    if (!brush) brush = new Material(Graphic.defaultGraphicMaterial);
                    brush.mainTexture = source.texture;
                    var uv = source.uv;
                    var verts = source.vertices;
                    var triangles = source.triangles;
                    var pivot = source.pivot;
                    float unit = source.pixelsPerUnit;
                    GL.PushMatrix();
                    try
                    {
                        GL.LoadPixelMatrix(0, width, 0, height);
                        if (!brush.SetPass(0)) throw new InvalidOperationException("Missing sprite material.");
                        GL.Begin(GL.TRIANGLES);
                        try
                        {
                            GL.Color(Color.white);
                            foreach (int k in triangles)
                            {
                                Vector2 p = pivot + verts[k] * unit;
                                GL.TexCoord2(uv[k].x, uv[k].y);
                                GL.Vertex3(p.x, p.y, 0);
                            }
                        }
                        finally { GL.End(); }
                    }
                    finally { GL.PopMatrix(); }
                    copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    copy.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    pixels = copy.GetPixels32();
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt);
                    if (copy) Destroy(copy);
                    if (brush) brush.mainTexture = null;
                }
                int bottom = Array.FindIndex(pixels, p => p.a > 0);
                int top = Array.FindLastIndex(pixels, p => p.a > 0);
                low = bottom / width;
                high = top / width;
            }

            internal Sprite Draw(Sprite source, string shades, int bottom, int top)
            {
                var colors = new Color[shades.Length / 7];
                for (int i=0; i<colors.Length; i++) colors[i] = Trait.Hex(shades.Substring(i*7,7));
                var result = new Color32[pixels.Length];
                for (int y=low; y<=high; y++)
                {
                    float pos = Mathf.Clamp01((top-y) / (float)Math.Max(1, top-bottom)) * (colors.Length-1);
                    int a = Math.Min(colors.Length-2, (int)pos);
                    Color32 tint = Color.Lerp(colors[a], colors[a+1], pos-a);
                    for (int i=y*width; i<(y+1)*width; i++)
                    {
                        var p = pixels[i];
                        if (p.a == 0) continue;
                        result[i] = new Color32((byte)(p.r*tint.r/255), (byte)(p.g*tint.g/255), (byte)(p.b*tint.b/255), p.a);
                    }
                }
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.name = "Painted coat";
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.SetPixels32(result);
                tex.Apply(false,true);
                var center = source.pivot;
                var sprite = Sprite.Create(tex, new Rect(0,0,width,height),
                    new Vector2(center.x/width,center.y/height), source.pixelsPerUnit,0,SpriteMeshType.FullRect);
                sprite.name = source.name;
                return sprite;
            }
        }
    }
}
