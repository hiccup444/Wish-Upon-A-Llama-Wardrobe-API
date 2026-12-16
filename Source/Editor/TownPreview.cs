using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    // Most side views aren't loaded on the title screen.
    internal sealed class TownPreviews : IDisposable
    {
        readonly Dictionary<string, string[]> rows = new Dictionary<string, string[]>();
        readonly Dictionary<string, Sprite> loaded = new Dictionary<string, Sprite>();
        readonly List<Sprite> copies = new List<Sprite>();

        internal TownPreviews()
        {
            using (var data = typeof(Editor).Assembly.GetManifestResourceStream("TownPreviews"))
            using (var reader = new StreamReader(data))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var fields = line.Split('|');
                    rows.Add(fields[0], fields);
                }
            }
        }

        internal Sprite Get(TownFrame frame, Sprite front)
        {
            if (frame.direction == 0 && front && front.name == frame.sprite) return front;
            if (frame.sprite == null) return frame.direction == 0 ? front : null;
            Sprite sprite;
            if (loaded.TryGetValue(frame.sprite, out sprite)) return sprite;
            string[] row;
            if (rows.TryGetValue(frame.sprite, out row))
            {
                try { sprite = Read(row); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            if (sprite) copies.Add(sprite);
            else
            {
                foreach (var other in Resources.FindObjectsOfTypeAll<Sprite>())
                    if (other && other.name == frame.sprite) { sprite = other; break; }
                if (!sprite && frame.direction == 0) sprite = front;
            }
            loaded[frame.sprite] = sprite;
            return sprite;
        }

        static Sprite Read(string[] row)
        {
            int start = int.Parse(row[2]), stride = int.Parse(row[3]) * 4;
            int width = int.Parse(row[4]), height = int.Parse(row[5]);
            byte[] pixels = new byte[width * height * 4];
            string path = Path.Combine(Application.dataPath, row[1]);
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                for (int y = 0; y < height; y++)
                {
                    stream.Position = start + y * stride;
                    if (stream.Read(pixels, y * width * 4, width * 4) != width * 4) return null;
                }
            }
            // Don't show the wrong character after a patch.
            using (var sha = SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(pixels), 0, 12).Replace("-", "");
                if (!hash.Equals(row[6], StringComparison.OrdinalIgnoreCase)) return null;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.LoadRawTextureData(pixels);
            texture.Apply(false, true);
            var view = Sprite.Create(texture, new Rect(0, 0, width, height),
                new Vector2(.5f, .1f), 16, 0, SpriteMeshType.FullRect);
            view.name = row[0];
            return view;
        }

        public void Dispose()
        {
            foreach (var view in copies)
            {
                UnityEngine.Object.Destroy(view.texture);
                UnityEngine.Object.Destroy(view);
            }
            copies.Clear();
            loaded.Clear();
        }
    }

    public sealed partial class Editor
    {
        TownPreviews townViews;

        static void FitImage(Image image, Piece piece, NpcOutfit fit, Sprite body, TownFrame frame, Vector2 origin, float zoom)
        {
            var sprite = piece.frames[frame.Index(piece)];
            image.sprite = sprite;
            image.enabled = sprite;
            if (!sprite) return;
            float scale = fit.View(frame.direction).scale * .01f;
            // The player offsets can change without reloading the sheet.
            int cell = frame.Index(piece);
            int facing = piece.frames.Length == 4 ? frame.direction : Piece.Direction(cell);
            var shift = Piece.Shift(piece.definition, piece.slot, facing, cell);
            var center = (shift + new Vector2(0, sprite.rect.height * .5f - 3.2f)) * scale;
            image.rectTransform.sizeDelta = sprite.rect.size * (zoom * scale);
            image.rectTransform.anchoredPosition = origin + (frame.Adjust(piece, fit, body) + center) * zoom;
        }
    }
}
