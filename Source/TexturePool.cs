using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal static class TexturePool
    {
        sealed class Shared
        {
            internal Texture2D texture;
            internal int users;
        }

        static readonly Dictionary<SheetFile, Shared> sheets = new Dictionary<SheetFile, Shared>();
        internal static readonly List<Piece> loaded = new List<Piece>();

        internal static void Load(Piece piece)
        {
            Shared entry;
            if (!sheets.TryGetValue(piece.sheet, out entry))
            {
                try
                {
                    entry = new Shared { texture = piece.sheet.Decode(false) };
                    entry.texture.name = piece.key;
                    sheets.Add(piece.sheet, entry);
                }
                catch (Exception ex) { piece.Failed(ex); return; }
            }
            try
            {
                piece.BuildFrames(entry.texture, 0, 1);
                piece.part.bodyPartSprite = piece.frames[0];
                Wardrobe.previews.Add(piece.frames[0], piece);
                loaded.Add(piece);
                entry.users++;
            }
            catch (Exception ex)
            {
                piece.Failed(ex);
                if (entry.users == 0) Release(piece.sheet, entry);
            }
        }

        static void Release(SheetFile sheet, Shared entry)
        {
            UnityEngine.Object.Destroy(entry.texture);
            sheets.Remove(sheet);
        }

        internal static void Unload(Piece piece)
        {
            if (piece.art != null) piece.art.Release();
            Wardrobe.previews.Remove(piece.frames[0]);
            piece.part.bodyPartSprite = null;
            for (int i = 0; i < piece.frames.Length; i++)
            {
                if (piece.frames[i]) UnityEngine.Object.Destroy(piece.frames[i]);
                piece.frames[i] = null;
            }
            var entry = sheets[piece.sheet];
            if (--entry.users == 0) Release(piece.sheet, entry);
        }

        internal static void ReleaseIcon(Piece piece)
        {
            if (!piece.icon) return;
            if (piece.stock) piece.stock.sprites.down = null;
            UnityEngine.Object.Destroy(piece.icon.texture);
            UnityEngine.Object.Destroy(piece.icon);
            piece.icon = null;
        }
    }
}
