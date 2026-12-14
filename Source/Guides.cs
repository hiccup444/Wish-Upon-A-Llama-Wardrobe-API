using System;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        static readonly Color32 head = new Color32(93, 219, 235, 255);
        static readonly Color32 chest = new Color32(240, 146, 52, 255);
        static readonly Color32 waist = new Color32(176, 79, 49, 255);
        static readonly Color32 rightArm = new Color32(166, 71, 204, 255);
        static readonly Color32 leftArm = new Color32(108, 202, 92, 255);
        static readonly Color32 rightLeg = new Color32(255, 218, 88, 255);
        static readonly Color32 leftLeg = new Color32(233, 72, 95, 255);

        static Color32 Limb(Color32 color, bool lower)
        {
            if (!lower) return color;
            return new Color32((byte)(color.r * .75f), (byte)(color.g * .75f), (byte)(color.b * .75f), 255);
        }

        static Color32 Region(int cell, int x, int y, int row)
        {
            if (y < 9) return head;
            bool sit = cell >= 28 && cell < 40;
            int dir = cell < 28 ? cell / 7 : sit ? (cell - 28) / 3 : (cell - 40) / 2;
            if (dir < 2)
            {
                bool right = (x < 8) == (dir == 0);
                int edge = Math.Abs(x - 8);
                int swing = cell < 28 ? cell % 7 : 0;
                bool forward = dir == 0 && (swing == 4 && x > 8 || swing == 6 && x < 8);
                if (cell == 41 && x >= 8 && row >= 19 && row <= 22 && x <= 11)
                    return Limb(leftArm, true);
                int shoulder = y == 10 ? 4 : 3;
                if (y >= 17) shoulder = forward ? 2 : 4;
                if (dir == 1 && (swing == 4 || swing == 6) && y >= 19) shoulder = 5;
                if (y >= 10 && y <= 19 && edge >= shoulder)
                    return Limb(right ? rightArm : leftArm, y >= 15);
                if ((sit && dir == 1) || y < 19) return y < 16 ? chest : waist;
                return Limb(right ? rightLeg : leftLeg, row >= (sit ? 26 : 25));
            }

            // mirror left poses before picking the near arm
            if (dir == 3) x = 15 - x;
            Color32 near = dir == 2 ? rightArm : leftArm;
            Color32 far = dir == 2 ? leftArm : rightArm;
            Color32 leg = dir == 2 ? rightLeg : leftLeg;
            Color32 other = dir == 2 ? leftLeg : rightLeg;
            int stride = cell < 28 ? cell % 7 : 0;
            bool reach = cell == 45 || cell == 47;
            if (y >= 10 && y <= 19)
            {
                int start = sit ? 0 : stride == 4 ? 4 + Math.Min(3, (y - 10) / 2) :
                    stride == 6 ? Math.Max(0, 4 - (y - 10) / 2) : 2;
                if (x >= start && x < start + 4 && (stride != 4 || y < 19) && (stride != 6 || y < 19))
                    return Limb(near, y >= 15);
                if (x >= (sit ? 9 : 11) && y <= (reach ? 17 : 16) && (stride != 6 || y <= 15)) return Limb(far, y >= 14);
            }
            if (sit)
            {
                if (y < 18) return y < 16 ? chest : waist;
                if (x < 5) return waist;
                return Limb(row < 22 + (x - 6) / 2 ? other : leg, x >= 10);
            }
            if (row < 22 && !(stride == 4 && row >= 20)) return y < 16 ? chest : waist;
            bool nearLeg = x < 8;
            if (stride == 6) nearLeg = x >= 8 - (row - 22) / 2;
            return Limb(nearLeg ? leg : other, row >= 25);
        }

        Color32[][] GuideFrames()
        {
            var body = sets[parts[0]];
            var result = new Color32[48][];
            var previous = RenderTexture.active;
            RenderTexture rt = null;
            Texture2D source = null, copy = null;
            try
            {
                for (int cell = 0; cell < body.Length; cell++)
                {
                    var s = body[cell];
                    if (!s || s.rect.width != 16 || s.rect.height != 32 ||
                        s.packed && s.packingRotation != SpritePackingRotation.None)
                        throw new InvalidDataException("Check the game's body sheet at cell " + cell + ".");
                    if (source != s.texture)
                    {
                        source = s.texture;
                        if (!copy) copy = new Texture2D(16, 32, TextureFormat.RGBA32, false);
                        RenderTexture.active = previous;
                        if (rt) RenderTexture.ReleaseTemporary(rt);
                        rt = null;
                        rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
                        Graphics.Blit(source, rt);
                        RenderTexture.active = rt;
                    }
                    var r = s.textureRect;
                    if (r.size != s.rect.size) throw new InvalidDataException("The body sheet has been trimmed.");
                    copy.ReadPixels(r, 0, 0, false);
                    var pixels = copy.GetPixels32();
                    int top = 32;
                    for (int row = 0; row < 32; row++)
                        for (int x = 0; x < 16; x++)
                        {
                            int i = (31 - row) * 16 + x;
                            // skip the foot shadow
                            if (pixels[i].a <= 128) { pixels[i] = default(Color32); continue; }
                            top = Math.Min(top, row);
                            pixels[i] = Region(cell, x, row - top, row);
                        }
                    if (top == 32) throw new InvalidDataException("Empty body frame at " + cell + ".");
                    result[cell] = pixels;
                }
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                if (rt) RenderTexture.ReleaseTemporary(rt);
                if (copy) Destroy(copy);
            }
        }

        static void WriteGuide(string folder, Color32[][] frames, string name, int w, int h, int cells, Piece piece = null, bool alignTop = false)
        {
            int columns = cells == 48 ? 8 : 1;
            int width = w * columns, height = h * (cells / columns);
            var pixels = new Color32[width * height];
            for (int i = 0; i < cells; i++)
            {
                int body = cells == 48 ? i : i * 7;
                var shift = piece == null ? Vector2.up * (alignTop ? 32 - h : 0) : Piece.Shift(piece.definition, piece.slot, Piece.Direction(body), body);
                // map the body back into this frame's drawing space
                int left = Mathf.FloorToInt((w - 16) * .5f - shift.x);
                int bottom = -(int)shift.y;
                int start = (height - h * (1 + i / columns)) * width + i % columns * w;
                for (int y = Math.Max(0, -bottom); y < Math.Min(32, h - bottom); y++)
                    for (int x = Math.Max(0, -left); x < Math.Min(16, w - left); x++)
                        pixels[start + (bottom + y) * width + left + x] = frames[body][y * 16 + x];
            }
            var sheet = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                sheet.SetPixels32(pixels);
                using (var file = File.Open(Path.Combine(folder, name + ".png"), FileMode.CreateNew))
                {
                    byte[] png = sheet.EncodeToPNG();
                    file.Write(png, 0, png.Length);
                }
            }
            finally { Destroy(sheet); }
        }

        void ExportGuides()
        {
            try
            {
                var frames = GuideFrames();
                string root = Path.Combine(Paths.BepInExRootPath, "WardrobeGuides");
                string folder = root;
                for (int n = 2; Directory.Exists(folder) || File.Exists(folder); n++) folder = root + "-" + n;
                Directory.CreateDirectory(folder);
                foreach (int width in new[] { 16, 20, 32 })
                {
                    WriteGuide(folder, frames, "Animated-" + width + "x32", width, 32, 48);
                    WriteGuide(folder, frames, "Directions-" + width + "x32", width, 32, 4);
                }
                WriteGuide(folder, frames, "Static-16x32", 16, 32, 1);
                if (preview != null)
                {
                    int cells = item.layout == "animated" ? 48 : item.layout == "directions" ? 4 : 1;
                    WriteGuide(folder, frames, "Current-item", item.width, item.height, cells, preview);
                }
                status.text = "Saved in BepInEx/" + Path.GetFileName(folder);
                FileCard("Drawing guides");
                packNote = Text(fileCard, status.text, 0, 92, 548, 19);
                if (preview != null)
                    Text(fileCard, "Current-item.png uses your canvas size and offsets.", 0, 54, 554, 18);
                else
                    Text(fileCard, "For beads.png, use Static-16x32.png.", 0, 54, 544, 18);
                Text(fileCard, "For sunhat.png, use Directions-20x32.png.", 0, 23, 544, 18);
                Text(fileCard, "For raincoat.png, use Animated-16x32.png.", 0, -8, 544, 18);
                Text(fileCard, "Hide the guide before you export your PNG.", 0, -44, 544, 17);
                FolderButton(folder, 0, -84, 240);
                Button(fileCard, "Done", 0, -150, 164, () => { HideFiles(); if (file == null) FileMenu(); });
                Logger.LogInfo("Drawing guides saved to " + folder);
            }
            catch (Exception e) { status.text = "Could not export guides. " + e.Message; Logger.LogWarning(e); }
        }
    }
}
