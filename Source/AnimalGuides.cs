using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        static readonly Color32[] guideColors = { head, rightLeg, leftArm, rightArm, chest, leftLeg, new Color32(48,44,82,255),
            new Color32(211,53,121,255), new Color32(255,214,60,255) };

        sealed class GuideGrid
        {
            internal readonly int width, height, cols, rows;
            internal readonly Dictionary<string,int> cells;

            internal GuideGrid(string species, List<AnimalFrame> frames)
            {
                int count = frames.Select(f => f.Body).Distinct().Count();
                // Keep Jackalope's two sleep cells in the last row.
                cols = species == "Rabbit" ? 6 : 8;
                rows = (Math.Max(species == "Rabbit" ? 26 : 1, count) + cols - 1) / cols;
                cells = AnimalMapping(cols*rows, species, frames);
                foreach (var f in frames)
                {
                    if (!f.layers[0]) continue;
                    width = Math.Max(width, (int)f.layers[0].rect.width);
                    height = Math.Max(height, (int)f.layers[0].rect.height);
                }
            }
        }

        void AnimalGuides()
        {
            if (animals == null) GuideOptions("Rabbit", null);
            else GuideOptions(trait.species, trait.replace);
        }

        void GuideOptions(string species, string part)
        {
            bool home = animals == null;
            Action back = () => {
                if (home) { ClearAnimalEditor(); Welcome(); }
                else AnimalDesk();
            };
            AnimalCard("Animal drawing guides", back);
            Text(fileCard, part == null ? "Draw on a separate layer in Aseprite. Hide the mannequin before exporting." :
                "Draw the new " + PatternLabel(part).ToLowerInvariant() + " in white. Use gray for shading.", 0, 115, 594, 17);
            var shown = GuideLayers(species, part);
            for (int n = 0; n < shown.Length; n++)
            {
                int i = shown[n];
                int x = (n*2-shown.Length+1)*39;
                Fill(fileCard,x,71,33,22,cream).color = guideColors[i];
                Text(fileCard, PatternLabel(animalParts[i]), x, 44, 78, 16);
            }
            var choose = Key(fileCard, DisplaySpecies(species), -129, -5, 241, 29, cream, () =>
                PickSpecies(species, s => GuideOptions(s, Wardrobe.GetPatternParts(s).Contains(part) ? part : null)));
            Arrow(choose.transform, 103, 0, 0);
            var guide = Key(fileCard, GuideLabel(part), 129, -5, 241, 29, cream, () => {
                var parts = new[] { (string)null }.Concat(Wardrobe.GetPatternParts(species)).ToArray();
                ListAt(fileCard, 129, -5, 241, parts.Select(GuideLabel).ToArray(), Array.IndexOf(parts, part),
                    i => GuideOptions(species, parts[i]));
            });
            Arrow(guide.transform, 103, 0, 0);
            string[] all = SpeciesList();
            string[] available = part == null ? all : all.Where(s => Wardrobe.GetPatternParts(s).Contains(part)).ToArray();
            string export = available.Length == all.Length ? "Export all animals" : "Export all with " + PatternLabel(part).ToLowerInvariant();
            Key(fileCard, "Export selected", -129, -61, 241, 31, gold, () => StartGuides(new[] { species }, part));
            Key(fileCard, export, 129, -61, 241, 31, gold, () => StartGuides(available, part));
            Key(fileCard, "Back", 0, -132, 204, 26, rose, back);
            packNote.text = "Includes a PNG, a layered drawing sheet and a timed animation reference.";
        }

        static int[] GuideLayers(string species, string part)
        {
            var available = Wardrobe.GetPatternParts(species);
            return Enumerable.Range(0, animalParts.Length).Where(i =>
                (i < 7 || animalParts[i] == part) && available.Contains(animalParts[i])).ToArray();
        }

        static string GuideLabel(string part)
        {
            return part == null ? "New artwork" : "Replace " + PatternLabel(part).ToLowerInvariant();
        }

        static string[] SpeciesList()
        {
            return Enum.GetNames(typeof(global::Type)).Where(s => s != "Any").OrderBy(s => s).ToArray();
        }

        void PickSpecies(string species, Action<string> pick)
        {
            var options = SpeciesList();
            var choices = Drop(fileCard, 0, 120, 470, 256);
            for (int i = 0; i < options.Length; i++)
            {
                string s = options[i];
                Key(choices, DisplaySpecies(s), i % 2 == 0 ? -115 : 115, 108 - i / 2 * 31, 222, 27,
                    s == species ? gold : cream, () => { Dismiss(); pick(s); });
            }
        }

        void StartGuides(string[] species, string part)
        {
            try
            {
                string root = Path.Combine(Paths.BepInExRootPath, "WardrobeGuides", "Animals");
                string folder = root;
                for (int i = 2; Directory.Exists(folder) || File.Exists(folder); i++) folder = root + "-" + i;
                Directory.CreateDirectory(folder);
                AnimalCard("Exporting guides", AnimalGuides);
                var progress = Text(fileCard, "", 0, 38, 527, 21);
                Key(fileCard, "Cancel", 0, -111, 211, 29, rose, AnimalGuides);
                writing = StartCoroutine(WriteAnimals(species, part, folder, progress));
            }
            catch (Exception ex) { packNote.text = ex.Message; }
        }

        IEnumerator WriteAnimals(string[] names, string part, string folder, TMPro.TMP_Text progress)
        {
            int failed = 0;
            string message = "";
            for (int i = 0; i < names.Length; i++)
            {
                progress.text = DisplaySpecies(names[i]) + "    " + (i+1) + " / " + names.Length;
                yield return null;
                try
                {
                    ExportAnimal(names[i], part, folder, ReadAnimalFrames(names[i], part));
                }
                catch (Exception ex)
                {
                    failed++;
                    message = names[i] + " - " + ex.Message;
                    Logger.LogWarning(message);
                }
            }
            writing = null;
            Action done = () => {
                if (animals != null) AnimalDesk();
                else { ClearAnimalEditor(); Welcome(); }
            };
            AnimalCard("Animal drawing guides", done);
            Text(fileCard, "Exported " + (names.Length - failed) + " / " + names.Length + " animals", 0, 105, 540, 20);
            Text(fileCard, "Open Draw.aseprite and select the Artwork layer.", 0, 60, 567, 18);
            Text(fileCard, "Use Motion.aseprite to check the order and timing of each pose.", 0, 25, 594, 17);
            Text(fileCard, "Hide Mannequin, then export your artwork as a PNG at 100% size.", 0, -10, 594, 17);
            FolderButton(folder, 0, -69, 240);
            Key(fileCard, "Done", 0, -126, 240, 27, gold, done);
            packNote.text = failed == 0 ? "Saved in BepInEx / WardrobeGuides / " + Path.GetFileName(folder) : message;
        }

        // Use the same mesh and pivot as the preview. Atlas entries can be trimmed or rotated.
        static Color32[][] Masks(List<AnimalFrame> frames, GuideGrid grid)
        {
            int w = grid.width, h = grid.height, layers = frames[0].layers.Length;
            var result = new Color32[frames.Count][];
            if (frames.Any(f => !f.layers[0])) throw new IOException("Missing a body sprite on the title screen.");
            int batch = Math.Min(20, frames.Count);
            var previous = RenderTexture.active;
            RenderTexture rt = null;
            Texture2D copy = null;
            Material mat = null;
            try
            {
                rt = RenderTexture.GetTemporary(w*layers, batch*h, 0, RenderTextureFormat.ARGB32);
                copy = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                mat = new Material(UnityEngine.UI.Graphic.defaultGraphicMaterial);
                for (int first = 0; first < frames.Count; first += batch)
                {
                    int end = Math.Min(first+batch, frames.Count);
                    RenderTexture.active = rt;
                    GL.Clear(false, true, Color.clear);
                    GL.PushMatrix();
                    bool drawing = false;
                    try
                    {
                        GL.LoadPixelMatrix(0, rt.width, 0, rt.height);
                        Texture texture = null;
                        for (int i = first; i < end; i++)
                        {
                            var parts = frames[i].layers;
                            var body = parts[0];
                            Vector2 center = body.pivot - body.rect.size * .5f + new Vector2(w*.5f, h*.5f);
                            for (int j = 0; j < layers; j++)
                            {
                                var s = parts[j];
                                if (!s) continue;
                                if (s.texture != texture)
                                {
                                    if (drawing) { GL.End(); drawing = false; }
                                    texture = s.texture;
                                    mat.mainTexture = texture;
                                    if (!mat.SetPass(0)) throw new IOException("Couldn't draw the guide.");
                                    GL.Begin(GL.TRIANGLES);
                                    GL.Color(Color.white);
                                    drawing = true;
                                }
                                var uv = s.uv;
                                var vertices = s.vertices;
                                foreach (int k in s.triangles)
                                {
                                    var p = center + vertices[k] * body.pixelsPerUnit;
                                    GL.TexCoord2(uv[k].x, uv[k].y);
                                    GL.Vertex3(j * w + p.x, (i-first)*h + p.y, 0);
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (drawing) GL.End();
                        GL.PopMatrix();
                    }
                    copy.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                    var pixels = copy.GetPixels32();
                    for (int i = first; i < end; i++)
                    {
                        var cell = new Color32[w*h];
                        for (int n = 0; n < layers; n++)
                        for (int y = 0; y < h; y++)
                        {
                            int j = layers == socketOrder.Length ? socketOrder[n] : n;
                            int line = ((i-first)*h+y) * rt.width + j*w;
                            for (int x = 0; x < w; x++)
                                if (pixels[line+x].a > 128) cell[y*w+x] = guideColors[j];
                        }
                        if (!Array.Exists(cell, p => p.a != 0)) throw new IOException("Empty pose " + (i+1));
                        result[i] = cell;
                    }
                }
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                if (rt) RenderTexture.ReleaseTemporary(rt);
                if (mat) Destroy(mat);
                if (copy) Destroy(copy);
            }
        }

        static void ExportAnimal(string species, string part, string folder, List<AnimalFrame> frames)
        {
            var grid = new GuideGrid(species, frames);
            var poses = Masks(frames, grid);
            int width = grid.width * grid.cols, height = grid.height * grid.rows;
            var sheet = new Color32[width*height];
            var filled = new bool[grid.cols*grid.rows];
            var tags = new string[frames.Count];
            var notes = new StringBuilder();
            notes.AppendLine(DisplaySpecies(species) + " - " + grid.cols + " columns, " + grid.rows + " rows. Each cell is " +
                grid.width + " x " + grid.height + " pixels.");
            if (part != null) notes.AppendLine("Choose Replace pattern > " + PatternLabel(part) + " in the editor. Draw in white and shade with gray.");
            notes.AppendLine("Draw on Artwork in Draw.aseprite. Hide Mannequin and export the full canvas as a new PNG at 100%.");
            notes.AppendLine("Use the same grid when importing your PNG. Leave any unused cells blank.");
            notes.AppendLine("Motion.aseprite shows the animations. Frames sharing a cell also share your artwork.");
            notes.AppendLine();
            for (int i = 0; i < frames[0].layers.Length; i++)
                if (frames.Any(f => f.layers[i])) notes.AppendLine("#" + ColorUtility.ToHtmlStringRGB(guideColors[i]) + "  " + animalParts[i]);
            notes.AppendLine("\nMotion frame    Sheet cell    Duration    Animation    Body sprite");
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                tags[i] = f.action + " " + f.direction;
                int cell = grid.cells[f.Body];
                notes.AppendLine(string.Format("{0,6}          {1,4}        {2,4} ms     {3}    {4}", i+1, cell+1,
                    Mathf.RoundToInt(f.duration*1000), tags[i], f.Body));
                if (filled[cell]) continue;
                filled[cell] = true;
                int start = (grid.rows-1-cell/grid.cols)*grid.height*width + cell%grid.cols*grid.width;
                for (int y = 0; y < grid.height; y++)
                    Array.Copy(poses[i], y*grid.width, sheet, start+y*width, grid.width);
            }
            string path = Path.Combine(folder,species);
            Directory.CreateDirectory(path);
            using (var art = new AsepriteFile(Path.Combine(path,"Draw.aseprite"),width,height,1,grid.width,grid.height))
                art.Frame(sheet,100);
            using (var motion = new AsepriteFile(Path.Combine(path,"Motion.aseprite"),grid.width,grid.height,poses.Length,1,1))
                for (int i = 0; i < poses.Length; i++)
                    motion.Frame(poses[i],Mathf.RoundToInt(frames[i].duration*1000),i == 0 ? tags : null);
            var png = new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                png.SetPixels32(sheet);
                File.WriteAllBytes(Path.Combine(path,"Mannequin.png"),png.EncodeToPNG());
            }
            finally { Destroy(png); }
            File.WriteAllText(Path.Combine(path,"Frames.txt"),notes.ToString());
        }
    }
}
