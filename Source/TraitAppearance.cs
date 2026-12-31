using System;

namespace Sniccup.Wardrobe
{
    public sealed class CoatColor
    {
        public readonly string Key;
        public readonly string[] Colors;
        public readonly int Variation;
        public readonly bool WholeCoat;
        public readonly float Shade;

        internal CoatColor(Trait trait, int animalId, string socket)
        {
            Key = trait.key;
            Variation = trait.Variation(animalId);
            Colors = trait.OrderedColors(Variation);
            WholeCoat = trait.wholeCoat;
            Shade = WholeCoat ? CoatColors.Shade(socket) : 1f;
        }
    }

    public struct TraitFrame
    {
        public readonly int Grid, Cell, Column, Row, OffsetX, OffsetY;

        internal TraitFrame(Trait trait, string body, int pose, int grid)
        {
            Grid = grid;
            Cell = pose + grid * trait.Cells;
            Column = Cell % trait.columns;
            Row = Cell / trait.columns;
            var shift = trait.Shift(body);
            OffsetX = trait.x + (shift == null ? 0 : shift.x);
            OffsetY = trait.y + (shift == null ? 0 : shift.y);
        }
    }

    public static partial class Wardrobe
    {
        public static CoatColor GetCoat(Animal animal, string part = "body")
        {
            if (!Main || animal == null) return null;
            var socket = CoatColors.SocketName(part);
            if (socket == null) return null;
            var traits = Genes.Get(animal.coloring);
            var coat = CoatColors.Whole(traits);
            if (coat == null)
                foreach (var t in traits)
                    if (string.Equals(t.part, part, StringComparison.OrdinalIgnoreCase)) { coat = t; break; }
            if (coat == null || coat.kind != animal.type) return null;
            return new CoatColor(coat, animal.id, socket);
        }

        public static bool TryGetTraitFrame(string key, string bodySprite, int animalId, double seconds, out TraitFrame frame)
        {
            frame = default(TraitFrame);
            if (!Main || string.IsNullOrEmpty(key) || string.IsNullOrEmpty(bodySprite)) return false;
            var t = FindTrait(key) ?? Patterns.Find(key) ?? AnimalCloset.Find(key);
            if (t == null || t.part != null || !(seconds >= 0) || double.IsInfinity(seconds) || double.IsInfinity(seconds * t.fps)) return false;
            if (t.replace != null)
            {
                int split = bodySprite.IndexOf('|');
                if (split >= 0 && !AnimalPoses.Sprites(t).Contains(bodySprite.Substring(split+1))) return false;
            }
            int cell = t.Cell(bodySprite);
            if (cell < 0) return false;
            frame = new TraitFrame(t, bodySprite, cell, t.Phase(animalId, seconds));
            return true;
        }
    }
}
