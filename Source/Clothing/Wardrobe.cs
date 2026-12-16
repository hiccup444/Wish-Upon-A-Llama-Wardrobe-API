using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

[assembly: System.Reflection.AssemblyFileVersion(Sniccup.Wardrobe.Wardrobe.Version + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(Sniccup.Wardrobe.Wardrobe.Version)]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("WardrobeAPIEditor")]

namespace Sniccup.Wardrobe
{
    public sealed class Pack
    {
        public string id, name, author, version;
        public Cosmetic[] cosmetics;
    }

    public sealed class Offset
    {
        public int x, y;
    }

    public sealed class Unlock
    {
        public string[] seasons;
        public int year, day, adoptions, earned, hearts, characterId = -1;
        public string status, condition;
        public bool value;
    }

    public class NpcFit
    {
        public int x, y;
        public int scale = 100;

        internal bool Same(NpcFit other)
        {
            return x == other.x && y == other.y && scale == other.scale;
        }

        internal void Check()
        {
            if (x < -32 || x > 32 || y < -32 || y > 32)
                throw new InvalidDataException("Use NPC offsets from -32 to 32.");
            if (scale < 50 || scale > 150)
                throw new InvalidDataException("NPC size must be between 50 and 150 percent.");
        }
    }

    public sealed class NpcOutfit : NpcFit
    {
        public int characterId = -1;
        public string texture, set;
        public string[] seasons;
        public Dictionary<string, NpcFit> views;

        internal NpcFit View(int direction)
        {
            NpcFit fit;
            return views != null && views.TryGetValue(Piece.facing[direction], out fit) ? fit : this;
        }
    }

    public sealed class Cosmetic
    {
        internal Cosmetic Fitting(string png)
        {
            var copy = (Cosmetic)MemberwiseClone();
            copy.texture = png;
            copy.npcs = null;
            return copy;
        }

        public string id, name, type, texture;
        public string layout = "directions";
        public int width = 16, height = 32, x, y;
        public Dictionary<string, Offset> views;
        public bool dyeable, sortTop;
        public ClothingLayers layers;
        public AnimationCycle cycle;
        public string shop, description, slot;
        public int price;
        public string jewelryBox;
        public float iconScale = .35f;
        public Offset iconOffset = new Offset();
        public Unlock unlock;
        public NpcOutfit[] npcs;
        public Dictionary<string, Offset> poses, frames;
        public Dictionary<string, string> names;
    }

    public static partial class Wardrobe
    {
        internal static readonly Dictionary<string, Piece> pieces = new Dictionary<string, Piece>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<Sprite, Piece> previews = new Dictionary<Sprite, Piece>();
        internal static readonly List<Piece> rewards = new List<Piece>();
        internal static readonly Dictionary<string, List<Piece>> stores = new Dictionary<string, List<Piece>>();
        public static int Count { get { return ClothingReady ? pieces.Count : 0; } }

        internal const int maxPng = 2 * 1024 * 1024;
        internal const int maxManifest = 256 * 1024;

        public static bool Register(string packId, Cosmetic item, string folder, out string error)
        {
            if (!Main || Events.busy) { error = "Register on the game thread outside a wardrobe callback."; return false; }
            if (!ClothingReady) { error = "Clothing didn't start. Check LogOutput.log."; return false; }
            try { return Registration.Add(packId, item, folder, true, out error); }
            finally { SheetFile.FinishScan(); }
        }
    }
}
