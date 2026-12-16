using System.Collections.Generic;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed class PreviewSize : MonoBehaviour
    {
        RectTransform box;
        Vector2 original, position;
        bool accessory;

        internal Vector2 Origin(RectTransform rect) { return box == rect ? position : rect.anchoredPosition; }

        internal void Restore()
        {
            if (!box) return;
            box.anchoredPosition = position;
            if (accessory) box.sizeDelta = original;
            box = null;
        }

        internal void Set(RectTransform rect, Sprite sprite, bool isAccessory)
        {
            Restore();
            box = rect;
            original = box.sizeDelta;
            position = box.anchoredPosition;
            accessory = isAccessory;
            box.sizeDelta = sprite.rect.size * 1.875f;
            var offset = sprite.rect.size * .5f - sprite.pivot - Vector2.up * 12.8f;
            box.anchoredPosition = position + offset * 1.875f;
        }
    }

    internal static class Motion
    {
        internal static readonly string[] names = { "Idle", "Walk", "Sit", "Attack" };
        internal static readonly int[] count = { 3, 4, 3, 2 };
        // outfit clips use 60 Hz
        internal static readonly int[][] ticks = {
            new[] { 0, 30, 40, 61 }, new[] { 0, 11, 22, 34, 46 },
            new[] { 0, 30, 40, 61 }, new[] { 0, 11, 33 }
        };

        internal static int Cell(int pose, int facing, int frame)
        {
            if (pose == 2) return 28 + facing * 3 + frame;
            if (pose == 3) return 40 + facing * 2 + frame;
            return facing * 7 + (pose == 1 ? 3 : 0) + frame;
        }

        internal static int Frame(int pose, float tick)
        {
            int i = count[pose] - 1;
            while (i > 0 && tick < ticks[pose][i]) i--;
            return i;
        }
    }

    internal sealed class Layer : MonoBehaviour
    {
        internal static readonly string[] keys = { "hair", "tops", "bottoms", "accessory" };
        static readonly string[] directions = { "Down", "Up", "Right", "Left" };
        readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>(2);
        Animator animator;
        SpriteRenderer target;
        internal Piece piece;
        internal int direction { get { return facing; } }
        internal int cell;
        float since;
        Color tint;
        AnimationClip last;
        int pose, facing;

        internal void Wear(PlayerGearSocket socket, Piece next, SpriteRenderer extra = null, Color? dyeColor = null)
        {
            target = extra ? extra : socket.GetComponent<SpriteRenderer>();
            animator = socket.animator;
            // empty accessory uses idleDown in every sitting pose
            if (next != null && socket.bodyPart == "accessory" && socket.transform.parent)
                foreach (var other in socket.transform.parent.GetComponentsInChildren<PlayerGearSocket>(true))
                    if (other.isPlayer && other.player == socket.player && other.bodyPart == "hair" && other.animator)
                    {
                        animator = other.animator;
                        break;
                    }
            if (next != null && !next.Prepare()) next = null;
            if (piece != null) piece.users--;
            piece = next;
            if (piece != null) piece.users++;
            last = null;
            enabled = next != null;
            if (!enabled) return;
            since = Time.time;
            tint = Tint(next, dyeColor ?? target.color);
        }

        internal static Color Tint(Piece item, Color original)
        {
            if (item.art != null && item.art.dyed)
            {
                try { item.art.Recolor(); }
                catch (System.Exception e) { Plugin.Warn(item.key + ": " + e.Message); }
                return Color.white;
            }
            if (!item.dye) return Color.white;
            var dye = Plugin.Dye(item.category, 0);
            return dye.HasValue ? (Color)dye.Value : original;
        }

        void OnDestroy()
        {
            if (piece != null) piece.users--;
        }

        void Pose(AnimationClip clip)
        {
            if (piece.definition.cycle != null) since = Time.time;
            last = clip;
            string name = clip.name;
            facing = 0;
            for (int i = 0; i < directions.Length; i++)
                if (name.EndsWith(directions[i], System.StringComparison.OrdinalIgnoreCase)) facing = i;
            pose = 0;
            for (int i = 1; i < Motion.names.Length; i++)
                if (name.StartsWith(Motion.names[i], System.StringComparison.OrdinalIgnoreCase)) pose = i;
        }

        void LateUpdate()
        {
            if (!animator || !animator.isActiveAndEnabled || !target || piece == null) return;
            animator.GetCurrentAnimatorClipInfo(0, clips);
            if (clips.Count == 0) return;
            var active = clips[0];
            for (int i = 1; i < clips.Count; i++)
                if (clips[i].weight > active.weight) active = clips[i];
            var clip = active.clip;
            if (!clip) return;
            if (last != clip) Pose(clip);
            int index = facing;
            if (piece.frames.Length == 48)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                float time = state.loop ? Mathf.Repeat(state.normalizedTime, 1) : Mathf.Clamp01(state.normalizedTime);
                index = Motion.Cell(pose, facing, Motion.Frame(pose, time * Motion.ticks[pose][Motion.count[pose]]));
            }
            var cycle = piece.definition.cycle;
            cell = cycle == null ? index : cycle.Cell(pose, facing, index, Time.time - since);
            var frames = piece.art != null && piece.art.painted != null ? piece.art.painted : piece.frames;
            if (target.sprite != frames[cell]) target.sprite = frames[cell];
            if (target.color != tint) target.color = tint;
        }
    }
}
