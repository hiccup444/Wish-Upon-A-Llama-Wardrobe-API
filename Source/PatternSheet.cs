using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed class PatternSheet
    {
        internal readonly Trait trait;
        internal readonly string socket;
        bool disabled, failed, checkedSheet;
        internal bool Active { get { return !disabled && !failed; } }
        const int idleLimit = 12 * 1024 * 1024;
        static int idleBytes;
        static readonly LinkedList<PatternSheet> idle = new LinkedList<PatternSheet>();
        readonly HashSet<Action> users = new HashSet<Action>();
        LinkedListNode<PatternSheet> spare;
        int bytes;
        readonly Dictionary<string, Sprite[]> poses = new Dictionary<string, Sprite[]>();
        readonly bool splitPoses;
        readonly HashSet<string> originals;
        Texture2D texture;

        internal PatternSheet(Trait t)
        {
            trait = t;
            socket = CoatColors.SocketName(t.replace);
            originals = AnimalPoses.Sprites(t);
            foreach (var key in t.frames.Keys)
                if (key.IndexOf('|') >= 0) { splitPoses = true; break; }
            if (t.offsets != null)
                foreach (var key in t.offsets.Keys)
                    if (key.IndexOf('|') >= 0) { splitPoses = true; break; }
        }

        internal bool Matches(string breed)
        {
            return Active && (trait.breed == null || string.Equals(breed, trait.breed, StringComparison.OrdinalIgnoreCase));
        }

        // A broken PNG shouldn't knock out a working pack.
        internal bool CanClaim()
        {
            if (failed) return false;
            if (texture || disabled) return true;
            try
            {
                if (checkedSheet) trait.sheet.CheckDate();
                else UnityEngine.Object.Destroy(trait.sheet.Decode(false));
                checkedSheet = true;
                return true;
            }
            catch (Exception ex)
            {
                Fail(ex);
                return false;
            }
        }

        void Fail(Exception ex)
        {
            failed = true;
            Plugin.Warn(trait.key + ": " + ex.Message + " Skipping this pattern.");
        }

        internal void Disable()
        {
            if (disabled) return;
            disabled = true;
            foreach (var restore in new List<Action>(users)) restore();
            Clear();
        }

        internal void Attach(Action restore)
        {
            Resume();
            users.Add(restore);
        }

        void Resume()
        {
            if (spare == null) return;
            idle.Remove(spare);
            idleBytes -= bytes;
            spare = null;
        }

        internal void Detach(Action restore)
        {
            if (!users.Remove(restore) || users.Count != 0 || disabled || !texture) return;
            // Paging through the animal list reuses the same sheets.
            spare = idle.AddLast(this);
            idleBytes += bytes;
            while (idle.Count > 24) idle.First.Value.Clear();
        }

        internal static void Trim()
        {
            while (idleBytes > idleLimit && idle.Count != 0) idle.First.Value.Clear();
        }

        void Clear()
        {
            Resume();
            foreach (var pose in poses.Values)
                foreach (var sprite in pose)
                    if (sprite)
                    {
                        if (sprite.texture != texture) UnityEngine.Object.Destroy(sprite.texture);
                        UnityEngine.Object.Destroy(sprite);
                    }
            poses.Clear();
            if (texture) UnityEngine.Object.Destroy(texture);
            texture = null;
            bytes = 0;
        }

        internal Sprite Frame(Sprite body, Sprite original, int phase)
        {
            if (!body || !original || !Active) return null;
            try
            {
                string key = body.name;
                string source = original.name;
                if (!originals.Contains(source)) return null;
                if (splitPoses)
                {
                    // Llamas reuse a body frame while their spots are still moving.
                    key += "|" + source;
                }
                int cell = trait.Cell(key);
                if (cell < 0) return null;
                Sprite[] frames;
                if (!poses.TryGetValue(key, out frames)) poses[key] = frames = new Sprite[Math.Max(1, trait.loop)];
                if (!frames[phase])
                {
                    if (!texture)
                    {
                        texture = trait.sheet.Decode(true);
                        texture.name = "Wardrobe pattern";
                        bytes = texture.width * texture.height * 8;
                    }
                    var frame = new TraitFrame(trait, key, cell, phase);
                    frames[phase] = Slice(texture, trait, frame, body);
                    if (!frames[phase]) return null;
                    if (frames[phase].texture != texture) bytes += (int)(body.rect.width * body.rect.height * 4);
                    frames[phase].name = trait.replace == "body" ? body.name : trait.key + "/" + frame.Cell;
                }
                return frames[phase];
            }
            catch (Exception ex)
            {
                Fail(ex);
                return null;
            }
        }

        // Portraits stretch the socket to the body. Bake the offset into the same frame for both views.
        internal static Sprite Slice(Texture2D sheet, Trait t, TraitFrame frame, Sprite body)
        {
            int w = (int)body.rect.width, h = (int)body.rect.height;
            if (w <= 0 || h <= 0 || w > 256 || h > 256) return null;
            int x = frame.Column * t.width, y = (t.rows - 1 - frame.Row) * t.height;
            var pivot = new Vector2(body.pivot.x / w, body.pivot.y / h);
            if (w == t.width && h == t.height && frame.OffsetX == 0 && frame.OffsetY == 0)
                return Sprite.Create(sheet, new Rect(x,y,w,h), pivot, body.pixelsPerUnit, 0, SpriteMeshType.FullRect);

            int left = (w - t.width) / 2 + frame.OffsetX, bottom = (h - t.height) / 2 + frame.OffsetY;
            int dx = Math.Max(0, left), dy = Math.Max(0, bottom);
            int width = Math.Min(w, left + t.width) - dx, height = Math.Min(h, bottom + t.height) - dy;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.name = "Wardrobe pattern";
            copy.filterMode = FilterMode.Point;
            copy.wrapMode = TextureWrapMode.Clamp;
            copy.SetPixels32(new Color32[w*h]);
            if (width > 0 && height > 0)
                copy.SetPixels(dx, dy, width, height, sheet.GetPixels(x + dx - left, y + dy - bottom, width, height));
            copy.Apply(false, true);
            return Sprite.Create(copy, new Rect(0,0,w,h), pivot, body.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
    }
}
