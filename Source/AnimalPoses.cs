using System;
using System.Collections.Generic;
using System.IO;

namespace Sniccup.Wardrobe
{
    internal static class AnimalPoses
    {
        internal static readonly string[] parts = { "body", "legs", "tail", "back", "face", "ears", "eyes", "dots", "star" };
        static readonly Dictionary<string, List<string[]>> poses = new Dictionary<string, List<string[]>>();
        static readonly Dictionary<string, HashSet<string>> sprites = new Dictionary<string, HashSet<string>>();

        internal static List<string[]> For(string species)
        {
            List<string[]> rows;
            if (poses.TryGetValue(species, out rows)) return rows;
            rows = new List<string[]>();
            using (var data = typeof(Wardrobe).Assembly.GetManifestResourceStream("AnimalFrames"))
            using (var reader = new StreamReader(data))
            {
                string line, prefix = species + "|";
                while ((line = reader.ReadLine()) != null)
                    if (line.StartsWith(prefix, StringComparison.Ordinal)) rows.Add(line.Split('|'));
            }
            if (rows.Count == 0) throw new IOException("No poses for " + species);
            poses[species] = rows;
            return rows;
        }

        internal static HashSet<string> Sprites(Trait t)
        {
            string key = t.species + "/" + t.replace;
            HashSet<string> names;
            if (sprites.TryGetValue(key, out names)) return names;
            int slot = 4 + Array.IndexOf(parts, t.replace);
            names = new HashSet<string>();
            foreach (var row in For(t.species))
                if (row[slot] != "") names.Add(row[slot]);
            sprites[key] = names;
            return names;
        }

        internal static bool HasArtwork(Trait t)
        {
            int slot = 4 + Array.IndexOf(parts, t.replace);
            foreach (var row in For(t.species))
            {
                if (row[slot] == "") continue;
                string key = row[4] + "|" + row[slot];
                if (t.Cell(key) >= 0) return true;
            }
            return false;
        }
    }
}
