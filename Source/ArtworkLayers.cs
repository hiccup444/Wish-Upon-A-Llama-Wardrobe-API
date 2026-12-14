using System;
using System.IO;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed class ArtworkLayers
    {
        readonly Piece piece;
        readonly SheetFile back, mask, dyeMask;
        internal readonly int hide, target;
        internal bool dyed { get { return dyeMask != null; } }
        internal Sprite[] rear, cutout, painted;
        readonly Color32[] colors = new Color32[3];

        internal ArtworkLayers(Piece p, string path, int cols, int rows, bool preview)
        {
            piece = p;
            var layers = p.definition.layers;
            if (layers.order != 100) CheckOrder(layers.order);
            if (layers.directions != null)
                foreach (var pair in layers.directions)
                {
                    if (Array.IndexOf(Piece.facing, pair.Key) < 0) throw new InvalidDataException("Unknown view: " + pair.Key);
                    CheckOrder(pair.Value);
                }
            if (layers.hide != null)
                foreach (var slot in layers.hide) hide |= 1 << Target(slot);
            target = layers.mask == null ? -1 : Target(layers.maskSlot);
            back = Open(layers.back, path, cols, rows, preview);
            mask = Open(layers.mask, path, cols, rows, preview);
            dyeMask = Open(layers.dyeMask, path, cols, rows, preview);
        }

        int Target(string slot)
        {
            for (int i = 0; i < 7; i++)
                if (((Slot)i).ToString() == slot && (int)piece.category != i) return i;
            throw new InvalidDataException("Use another clothing slot for hide or maskSlot: " + slot);
        }

        static void CheckOrder(int order)
        {
            if (order < -9 || order > 9) throw new InvalidDataException("Use a layer order from -9 to 9.");
        }

        SheetFile Open(string name, string path, int cols, int rows, bool preview)
        {
            if (name == null) return null;
            if (Path.GetFileName(name) != name || name.IndexOf(':') >= 0 || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Keep layer PNGs beside manifest.json.");
            return SheetFile.Open(Path.Combine(Path.GetDirectoryName(path), name), piece.definition, cols, rows, preview);
        }

        Sprite[] Slice(Texture2D texture)
        {
            var sprites = new Sprite[piece.frames.Length];
            try { piece.BuildFrames(texture, 0, sprites.Length, sprites); }
            catch { Drop(ref sprites); UnityEngine.Object.Destroy(texture); throw; }
            return sprites;
        }

        internal void Load()
        {
            if (back != null && rear == null) rear = Slice(back.Decode(false));
            if (mask != null && cutout == null) cutout = Slice(mask.Decode(false));
        }

        // Only repaint when a dye changes. NPCs keep the original sheet.
        internal void Recolor()
        {
            if (!dyed) return;
            bool changed = false, any = false;
            for (int i = 0; i < 3; i++)
            {
                var color = Plugin.Dye(piece.category, i) ?? new Color32(255, 255, 255, 255);
                if (!color.Equals(colors[i])) changed = true;
                colors[i] = color;
                any |= color.r < 255 || color.g < 255 || color.b < 255;
            }
            if (!changed && (!any || painted != null)) return;
            Drop(ref painted);
            if (!any) return;
            var layer = dyeMask.Decode(true);
            Texture2D source = null;
            try
            {
                source = piece.sheet.Decode(true);
                var pixels = source.GetPixels32();
                var channels = layer.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    var m = channels[i];
                    if (m.a == 0 || (m.r | m.g | m.b) == 0) continue;
                    var c = colors[m.r >= m.g && m.r >= m.b ? 0 : m.g >= m.b ? 1 : 2];
                    var p = pixels[i];
                    pixels[i] = new Color32((byte)(p.r * c.r / 255), (byte)(p.g * c.g / 255), (byte)(p.b * c.b / 255), p.a);
                }
                source.SetPixels32(pixels);
                source.Apply(false, true);
                painted = Slice(source);
                source = null;
            }
            finally
            {
                UnityEngine.Object.Destroy(layer);
                if (source) UnityEngine.Object.Destroy(source);
            }
        }

        static void Drop(ref Sprite[] frames)
        {
            if (frames == null) return;
            if (frames[0]) UnityEngine.Object.Destroy(frames[0].texture);
            foreach (var sprite in frames) if (sprite) UnityEngine.Object.Destroy(sprite);
            frames = null;
        }

        internal void Release()
        {
            Drop(ref rear);
            Drop(ref cutout);
            Drop(ref painted);
        }
    }
}
