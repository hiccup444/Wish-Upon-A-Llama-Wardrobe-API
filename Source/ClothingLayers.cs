using System;
using System.IO;
using System.Collections.Generic;

namespace Sniccup.Wardrobe
{
    public sealed class ClothingLayers
    {
        public string back, mask, dyeMask;
        public string maskSlot = "HairStyle";
        public string[] hide;
        public int order = 100;
        public Dictionary<string, int> directions;

        internal int Order(int facing)
        {
            int value;
            return directions != null && directions.TryGetValue(Piece.facing[facing], out value) ? value : order;
        }
    }

    public sealed class AnimationCycle
    {
        public int[] frames, milliseconds;
        public string[] poses;
        public bool loop = true;
        int duration, modes;

        internal void Check(Cosmetic item)
        {
            if (item.layout != "animated" || frames == null || milliseconds == null ||
                frames.Length == 0 || frames.Length > 64 || frames.Length != milliseconds.Length)
                throw new InvalidDataException("Use an animated sheet and one duration per frame (1 to 64 frames).");
            duration = modes = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] < 0 || frames[i] > 6 || milliseconds[i] < 16 || milliseconds[i] > 60000)
                    throw new InvalidDataException("Use frames 0 to 6 and durations from 16 to 60000 ms.");
                duration += milliseconds[i];
            }
            if (poses == null) modes = 3;
            else foreach (string pose in poses)
            {
                int p = Array.IndexOf(Piece.poses, pose);
                if (p < 0) throw new InvalidDataException("Unknown cycle pose: " + pose);
                modes |= 1 << p;
            }
            if (modes == 0) throw new InvalidDataException("Pick a pose for the animation.");
        }

        internal int Cell(int pose, int direction, int normal, float elapsed)
        {
            if ((modes & (1 << pose)) == 0) return normal;
            double ms = elapsed * 1000.0;
            if (loop) ms %= duration;
            for (int i = 0; i < frames.Length; i++)
            {
                ms -= milliseconds[i];
                if (ms < 0) return 7 * direction + frames[i];
            }
            return 7 * direction + frames[frames.Length - 1];
        }
    }
}
