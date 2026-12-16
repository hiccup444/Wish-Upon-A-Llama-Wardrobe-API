using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal static partial class TownWardrobe
    {
        internal const int count = 41;
        internal const int slots = 7; // hair, top, bottom, other, glasses, earrings, hat

        internal sealed class Choice
        {
            internal Piece piece;
            internal NpcOutfit fit;
            internal int slot;
            internal int seasons;
            internal uint seed;
            internal string key, group;
        }

        static readonly List<Choice>[] pools = new List<Choice>[count];
        internal static int version;

        static int Mask(string[] seasons)
        {
            if (seasons == null) return 15;
            if (seasons.Length == 0) throw new InvalidDataException("Pick a season for this NPC.");
            int mask = 0;
            foreach (var season in seasons)
            {
                int i = Array.IndexOf(Rules.seasons, season);
                if (i < 0) throw new InvalidDataException("Unknown NPC season " + season);
                if ((mask & 1 << i) != 0) throw new InvalidDataException("Repeated NPC season " + season);
                mask |= 1 << i;
            }
            return mask;
        }

        internal static void Check(NpcOutfit[] fits)
        {
            if (fits == null) return;
            long seen = 0;
            foreach (var fit in fits)
            {
                if (fit == null || fit.characterId < 0 || fit.characterId >= count)
                    throw new InvalidDataException("Choose an NPC from 0 to 40.");
                if (fit.set != null && !Registration.valid.IsMatch(fit.set)) throw new InvalidDataException("Use a lowercase NPC set ID.");
                long bit = 1L << fit.characterId;
                if ((seen & bit) != 0) throw new InvalidDataException("Put all seasons for NPC " + fit.characterId + " in one entry.");
                seen |= bit;
                fit.Check();
                if (fit.views != null)
                    foreach (var pair in fit.views)
                    {
                        if (Array.IndexOf(Piece.facing, pair.Key) < 0 || pair.Value == null)
                            throw new InvalidDataException("Check NPC view " + pair.Key);
                        pair.Value.Check();
                    }
                if (fit.texture != null && (fit.texture != Path.GetFileName(fit.texture) ||
                    fit.texture.IndexOf(':') >= 0 || !fit.texture.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Keep NPC artwork beside manifest.json.");
                Mask(fit.seasons);
            }
        }

        internal static void Add(Piece piece, string folder)
        {
            var item = piece.definition;
            if (item.npcs == null || item.npcs.Length == 0) return;
            int slot = item.slot == null ? piece.slot : 4 + Array.IndexOf(Rules.extras, item.slot);

            var sheets = new Dictionary<string, Piece>(StringComparer.OrdinalIgnoreCase);
            foreach (var fit in item.npcs)
            {
                int id = fit.characterId;
                var group = SetId(piece, fit);
                uint seed = 2166136261u;
                foreach (char c in group ?? piece.key) seed = unchecked((seed ^ c) * 16777619u);
                var use = piece;
                if (fit.texture != null && !sheets.TryGetValue(fit.texture, out use))
                {
                    try
                    {
                        var copy = item.Fitting(fit.texture);
                        use = new Piece(piece.key + "/npc/" + id, piece.slot, copy, Path.Combine(folder, fit.texture), false);
                        sheets.Add(fit.texture, use);
                    }
                    catch (Exception e)
                    {
                        if (group != null) broken.Add(group);
                        Plugin.Warn("Skipped " + piece.key + " on NPC " + id + ". " + e.Message);
                        continue;
                    }
                }
                if (pools[id] == null) pools[id] = new List<Choice>();
                pools[id].Add(new Choice { key = piece.key, group = group, fit = fit, piece = use, slot = slot, seed = seed, seasons = Mask(fit.seasons) });
            }
            version++;
        }

        internal static bool Has(int id)
        {
            return id >= 0 && id < count && (pools[id] != null || overrides[id] != null);
        }

        // Same outfit after travel or a reload. Leave Unity's random state alone.
        static uint Score(uint n)
        {
            unchecked
            {
                n ^= n >> 16;
                n *= 0x7feb352d;
                n ^= n >> 15;
                n *= 0x846ca68b;
                return n ^ (n >> 16);
            }
        }

        internal static void Pick(int id, int day, Choice[] result)
        {
            Array.Clear(result, 0, result.Length);
            if (!Has(id) || day < 0) return;
            if (overrides[id] != null)
            {
                Array.Copy(overrides[id], result, slots);
                return;
            }
            uint salt = Score((uint)day ^ (uint)(id + 1) * 0x9e3779b9u);
            int season = 1 << (day / 20 % 4);
            Match(pools[id], season, salt, result);
            foreach (var next in pools[id])
            {
                if (next.group != null || next.piece.failed || (next.seasons & season) == 0) continue;
                var old = result[next.slot];
                if (old != null && old.group != null) continue;
                int order = old == null ? 1 : Score(next.seed ^ salt).CompareTo(Score(old.seed ^ salt));
                if (order > 0 || order == 0 && string.CompareOrdinal(next.piece.key, old.piece.key) < 0)
                    result[next.slot] = next;
            }
        }
    }

    internal struct TownFrame
    {
        internal int direction, cell, height, seatX;
        internal string sprite;

        // NPC clips have their own frame counts and timing.
        static readonly Dictionary<string, TownFrame[]>[] clips =
            new Dictionary<string, TownFrame[]>[TownWardrobe.count];

        static TownFrame()
        {
            using (var stream = typeof(TownFrame).Assembly.GetManifestResourceStream("TownFrames"))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    var parts = line.Split('|');
                    int id = int.Parse(parts[0], CultureInfo.InvariantCulture);
                    if (clips[id] == null) clips[id] = new Dictionary<string, TownFrame[]>();
                    var frames = new TownFrame[parts.Length - 3];
                    for (int i = 3; i < parts.Length; i++)
                    {
                        var data = parts[i].Split(':');
                        frames[i - 3] = new TownFrame {
                            direction = int.Parse(parts[2], CultureInfo.InvariantCulture),
                            sprite = data[0],
                            cell = int.Parse(data[1], CultureInfo.InvariantCulture),
                            height = int.Parse(data[2], CultureInfo.InvariantCulture),
                            seatX = data.Length > 3 ? int.Parse(data[3], CultureInfo.InvariantCulture) : 0
                        };
                    }
                    clips[id][parts[1]] = frames;
                }
            }
        }

        internal static TownFrame[] Frames(int id, string clip)
        {
            TownFrame[] frames;
            return id >= 0 && id < clips.Length && clips[id] != null && clips[id].TryGetValue(clip, out frames) ? frames : null;
        }

        internal static TownFrame BetweenClips(int id, string sprite)
        {
            // The sprite can change a frame before the animator reports the new clip.
            foreach (var sequence in clips[id].Values)
                foreach (var frame in sequence)
                    if (frame.sprite == sprite) return frame;
            return default(TownFrame);
        }

        internal static TownFrame Front(int id) { return Facing(id, 0); }

        internal static TownFrame Facing(int id, int view)
        {
            if (clips[id] != null)
                foreach (var frames in clips[id].Values)
                    if (frames[0].cell == view * 7 + 3) return frames[0];
            return new TownFrame { height = 27, direction = view, cell = view * 7 + 3 };
        }

        internal int Index(Piece piece) { return piece.frames.Length == 4 ? direction : cell; }

        internal Vector2 Adjust(Piece piece, NpcOutfit fit, Sprite body)
        {
            int reference = 27;
            if (piece.frames.Length == 48)
            {
                if (cell >= 28) reference = direction == 0 ? 24 : direction == 1 ? 20 : 26;
                else
                {
                    int step = cell % 7;
                    if (step == 1 || step == 2) reference--;
                    else if (step == 4 || step == 6) reference++;
                }
            }
            int rise = height - reference;
            int shift = seatX;
            // The side sitting frames lean two pixels away from the player's feet.
            if (cell >= 28 && piece.frames.Length == 48)
            {
                if (fit.texture != null) shift = 0;
                else if (direction == 2) shift += 2;
                else if (direction == 3) shift -= 2;
            }
            // Trousers follow the feet. A hat follows the top of the head.
            if (piece.slot == 2 || fit.texture != null && piece.frames.Length == 48) rise = 0;
            else if (piece.slot == 1) rise = Mathf.RoundToInt(rise * .65f);
            var pivot = body.pivot;
            var view = fit.View(direction);
            var delta = new Vector2(view.x + shift + Mathf.Round(pivot.x) - pivot.x,
                view.y + rise + .2f + Mathf.Round(pivot.y) - pivot.y);
            if (view.scale == 100) return delta;

            // Shrink a hat towards the head, not the feet.
            float anchor = piece.slot == 2 ? 5 : piece.slot == 1 ? 12 :
                height - (piece.category == Slot.Hat ? 1 : 5);
            var center = new Vector2(seatX - shift, anchor - rise + .2f);
            return delta + center * (1f - view.scale * .01f);
        }
    }

    public sealed partial class Plugin
    {
        internal static void RefreshNpcs()
        {
            if (!instance || instance.pendingRefresh) return;
            instance.pendingRefresh = true;
            instance.StartCoroutine(instance.CheckNpcs());
        }

        bool pendingRefresh;

        void Update()
        {
            TraitArt.LoadNext();
            if (TownLook.waiting.Count == 0) return;
            TownLook.FitNext();
        }

        System.Collections.IEnumerator CheckNpcs()
        {
            yield return null;
            pendingRefresh = false;
            foreach (var person in UnityEngine.Object.FindObjectsByType<GenericCharacter>(FindObjectsSortMode.None))
                DressNpc(person);
        }

        static void DressNpc(GenericCharacter __instance)
        {
            if (TownWardrobe.version == 0 || !__instance || !__instance.info || !TownWardrobe.Has(__instance.info.id)) return;
            if (!__instance.GetComponent<TownLook>()) __instance.gameObject.AddComponent<TownLook>();
        }
    }

    internal sealed class TownLook : MonoBehaviour
    {
        readonly TownWardrobe.Choice[] worn = new TownWardrobe.Choice[TownWardrobe.slots];
        readonly TownWardrobe.Choice[] picks = new TownWardrobe.Choice[TownWardrobe.slots];
        readonly SpriteRenderer[] overlays = new SpriteRenderer[TownWardrobe.slots];
        readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>(2);
        sealed class Pose
        {
            internal TownFrame[] frames;
            internal readonly Dictionary<Sprite, TownFrame> known = new Dictionary<Sprite, TownFrame>();
        }

        readonly Dictionary<AnimationClip, Pose> poses = new Dictionary<AnimationClip, Pose>();
        GenericCharacter actor;
        SpriteRenderer body;
        Animator animator;
        int lastState;
        int sortLayer, sortOrder;
        Color tint;
        Sprite lastSprite;
        int day = -1, id = -1, version;
        bool dressed, showing, flip, cycling;
        readonly SpriteRenderer[] backs = new SpriteRenderer[TownWardrobe.slots];
        TownFrame currentFrame;
        int hidden;
        float start;

        void Awake()
        {
            actor = GetComponent<GenericCharacter>();
            animator = GetComponent<Animator>();
            body = GetComponent<SpriteRenderer>();
        }

        internal static readonly List<TownLook> waiting = new List<TownLook>();
        bool queued;

        // Dress people on screen first.
        internal static void FitNext()
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int n = 0; n < 2 && waiting.Count > 0; n++)
            {
                int index = 0;
                for (int i = 0; i < waiting.Count; i++)
                {
                    var look = waiting[i];
                    if (look && look.body && look.body.isVisible) { index = i; break; }
                }
                var next = waiting[index];
                waiting.RemoveAt(index);
                if (!next) continue;
                next.queued = false;
                var npc = next.actor;
                if (!npc || !npc.isActiveAndEnabled || !npc.info || !npc.curTime || !next.body) continue;
                try { next.Dress(npc.info.id, npc.curTime.days); }
                catch (Exception e)
                {
                    Plugin.Warn("Couldn't fit " + npc.name + ". " + e.Message);
                    next.enabled = false;
                }
                if (System.Diagnostics.Stopwatch.GetTimestamp() - start >= System.Diagnostics.Stopwatch.Frequency / 500) break;
            }
        }

        void OnDisable()
        {
            if (queued) waiting.Remove(this);
            queued = false;
            for (int i = 0; i < worn.Length; i++) Remove(i);
            dressed = showing = false;
            day = -1;
            lastSprite = null;
        }

        void Remove(int i)
        {
            if (worn[i] == null) return;
            if (backs[i]) { backs[i].enabled = false; backs[i].sprite = null; }
            worn[i].piece.users--;
            worn[i] = null;
            if (!overlays[i]) return;
            overlays[i].enabled = false;
            overlays[i].sprite = null;
        }

        void Dress(int who, int today)
        {
            Hide();
            if (who != id) poses.Clear();
            id = who;
            day = today;
            version = TownWardrobe.version;
            TownWardrobe.Pick(id, day, picks);
            TownWardrobe.CheckArtwork(picks);
            hidden = 0;
            cycling = false;
            start = Time.time;
            dressed = showing = false;
            lastSprite = null;
            for (int i = 0; i < picks.Length; i++)
            {
                var next = picks[i];
                if (worn[i] != next)
                {
                    Remove(i);
                    if (next == null) continue;
                    if (!next.piece.Prepare()) continue;
                    if (!overlays[i])
                    {
                        var layer = new GameObject("Wardrobe " + i, typeof(SpriteRenderer));
                        layer.transform.SetParent(transform, false);
                        layer.layer = gameObject.layer;
                        overlays[i] = layer.GetComponent<SpriteRenderer>();
                        overlays[i].sharedMaterial = body.sharedMaterial;
                        overlays[i].enabled = false;
                    }
                    worn[i] = next;
                    next.piece.users++;
                }
                if (next == null || worn[i] == null) continue;
                dressed = true;
                cycling |= next.piece.definition.cycle != null;
                var art = next.piece.art;
                if (art == null) continue;
                hidden |= art.hide;
                if (art.rear != null && !backs[i])
                {
                    var obj = new GameObject("Back " + (Slot)i, typeof(SpriteRenderer));
                    obj.transform.SetParent(transform, false);
                    obj.layer = gameObject.layer;
                    backs[i] = obj.GetComponent<SpriteRenderer>();
                    backs[i].sharedMaterial = body.sharedMaterial;
                    backs[i].enabled = false;
                }
            }
        }

        int Order(int slot)
        {
            if (slot == 0) return 3;
            if (slot > 2) return slot + 1;
            bool bottomFirst = worn[1] != null && worn[1].piece.definition.sortTop &&
                (worn[2] == null || !worn[2].piece.definition.sortTop);
            return bottomFirst ? 3 - slot : slot;
        }

        void Hide()
        {
            if (!showing) return;
            for (int i = 0; i < worn.Length; i++)
            {
                if (worn[i] != null) overlays[i].enabled = false;
                if (backs[i]) backs[i].enabled = false;
            }
            showing = false;
            lastSprite = null;
        }

        TownFrame PoseFor(Sprite sprite)
        {
            animator.GetCurrentAnimatorClipInfo(0, clips);
            if (clips.Count == 0 && animator.IsInTransition(0))
                animator.GetNextAnimatorClipInfo(0, clips);
            if (clips.Count == 0) return TownFrame.BetweenClips(id, sprite.name);
            var active = clips[0];
            for (int i = 1; i < clips.Count; i++)
                if (clips[i].weight > active.weight) active = clips[i];
            var clip = active.clip;
            if (!clip) return default(TownFrame);
            Pose pose;
            if (!poses.TryGetValue(clip, out pose))
            {
                pose = new Pose { frames = TownFrame.Frames(id, clip.name) };
                poses.Add(clip, pose);
            }
            // Leave special poses like swimming and sleeping alone.
            if (pose.frames == null) return default(TownFrame);
            TownFrame frame;
            if (pose.known.TryGetValue(sprite, out frame)) return frame;
            string key = sprite.name;
            foreach (var candidate in pose.frames)
                if (candidate.sprite == key) { frame = candidate; break; }
            if (frame.height == 0) frame = TownFrame.BetweenClips(id, key);
            pose.known[sprite] = frame;
            return frame;
        }

        void LateUpdate()
        {
            if (!actor || !actor.isActiveAndEnabled || !actor.info || !actor.curTime ||
                !body || !animator || !animator.isActiveAndEnabled)
            {
                Hide();
                return;
            }
            if (day != actor.curTime.days || actor.info.id != id || version != TownWardrobe.version)
            {
                if (!queued)
                {
                    queued = true;
                    waiting.Add(this);
                }
                if (actor.info.id != id) { Hide(); return; }
            }
            if (!dressed) return;
            var sprite = body.sprite;
            if (!body.enabled || !sprite || body.forceRenderingOff || body.flipY) { Hide(); return; }
            int state = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            bool changed = sprite != lastSprite || body.flipX != flip || state != lastState;
            if (changed)
            {
                lastState = state;
                lastSprite = sprite;
                flip = body.flipX;
                currentFrame = PoseFor(sprite);
                TownFrame frame = currentFrame;
                if (frame.height == 0) { Hide(); return; }
                for (int i = 0; i < worn.Length; i++)
                {
                    var outfit = worn[i];
                    if (outfit == null) continue;
                    var layer = overlays[i];
                    layer.sprite = outfit.piece.frames[frame.Index(outfit.piece)];
                    var delta = frame.Adjust(outfit.piece, outfit.fit, sprite);
                    float size = outfit.fit.View(frame.direction).scale * .01f;
                    layer.transform.localScale = new Vector3(size, size, 1);
                    layer.flipX = flip;
                    if (flip) delta.x = -delta.x;
                    layer.transform.localPosition = delta / 16f;
                    layer.enabled = (hidden & (1 << i)) == 0;
                    var art = outfit.piece.art;
                    if (art != null && art.rear != null)
                    {
                        var rear = backs[i];
                        rear.sprite = art.rear[frame.Index(outfit.piece)];
                        rear.flipX = flip;
                        rear.transform.localScale = layer.transform.localScale;
                        rear.transform.localPosition = layer.transform.localPosition;
                        rear.enabled = layer.enabled;
                    }
                }
                showing = true;
            }
            if (!showing) return;
            if (cycling)
            {
                int cell = currentFrame.cell;
                int pose = cell >= 40 ? 3 : cell >= 28 ? 2 : cell % 7 >= 3 ? 1 : 0;
                for (int i = 0; i < worn.Length; i++)
                {
                    if (worn[i] == null) continue;
                    var p = worn[i].piece;
                    var cycle = p.definition.cycle;
                    if (cycle == null) continue;
                    int next = cycle.Cell(pose, currentFrame.direction, cell, Time.time - start);
                    if (overlays[i].sprite != p.frames[next]) overlays[i].sprite = p.frames[next];
                    if (backs[i] && backs[i].enabled) backs[i].sprite = p.art.rear[next];
                }
            }
            if (!changed && tint == body.color && sortLayer == body.sortingLayerID && sortOrder == body.sortingOrder) return;
            tint = body.color;
            sortLayer = body.sortingLayerID;
            sortOrder = body.sortingOrder;
            for (int i = 0; i < worn.Length; i++)
            {
                if (worn[i] == null) continue;
                var layer = overlays[i];
                if (layer.color != tint) layer.color = tint;
                if (layer.sortingLayerID != sortLayer) layer.sortingLayerID = sortLayer;
                var layers = worn[i].piece.definition.layers;
                int offset = layers == null ? 100 : layers.Order(currentFrame.direction);
                int order = sortOrder + (offset == 100 ? Order(i) : offset);
                if (backs[i] && backs[i].enabled)
                {
                    backs[i].color = tint;
                    backs[i].sortingLayerID = sortLayer;
                    backs[i].sortingOrder = sortOrder - 10 + i;
                }
                if (layer.sortingOrder != order) layer.sortingOrder = order;
            }
        }
    }
}
