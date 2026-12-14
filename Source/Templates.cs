using System;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        TMP_InputField newName, newId, frameWidth, frameHeight;
        Button blankKey, pngKey, layoutKey, makeKey, typeKey;
        string firstPng;
        bool adding, pickedSize, pickedLayout, pickedType;
        int blankWidth, blankHeight, blankLayout;

        void NewPack()
        {
            TemplateForm(false);
        }

        void ChooseArt()
        {
            SaveFirst(() => TemplateForm(true));
        }

        void TemplateForm(bool append)
        {
            string heading = append ? "Add piece" : "New pack";
            StartCard(heading, heading, 450, 376);
            adding = append;
            firstPng = null;
            pickedSize = pickedLayout = pickedType = false;
            blankWidth = 20;
            blankHeight = 32;
            blankLayout = newLayout = 1;
            newType = 0;
            string name = append ? "Piece name" : "Pack name";
            Label(fileCard, name, -189, 100, 108, 17);
            newName = Input(name, "", 57, 101, 264, 64);
            HintField(newName, append ? "e.g. Sun Hat" : "e.g. Spring Wardrobe");
            Label(fileCard, append ? "Piece type" : "First piece", -189, 68, 108, 17);
            typeKey = Key(fileCard, "Hat", 57, 69, 264, 24, rose, null);
            typeKey.onClick.AddListener(() => ListAt(fileCard, 57, 69, 255, PackTools.types, newType, i =>
            {
                pickedType = true;
                newType = i;
                Caption(typeKey).text = PackTools.types[i];
                if (!pickedSize) blankWidth = i == 0 ? 20 : 16;
                if (!pickedLayout) blankLayout = i >= 4 ? 2 : 1;
                if (firstPng == null) newLayout = blankLayout;
                ShowTemplate();
            }));
            Arrow(typeKey.transform, 116, 0, 0);
            Label(fileCard, "Start with", -189, 37, 108, 17);
            blankKey = Key(fileCard, "Blank template", -11, 38, 128, 23, gold, () =>
            {
                firstPng = null;
                newLayout = blankLayout;
                ShowTemplate();
            });
            pngKey = Key(fileCard, "My own PNG", 125, 38, 128, 23, cream, () =>
            {
                try
                {
                    var path = PackFile.Choose(adding ? Path.GetDirectoryName(file.path) : null, true);
                    if (!string.IsNullOrEmpty(path)) AddForm(path);
                }
                catch (Exception ex) { packNote.text = ex.Message; }
            });
            Label(fileCard, "Layout", -189, 6, 108, 17);
            layoutKey = Key(fileCard, "Layout", 57, 7, 264, 23, rose, () =>
                ListAt(fileCard, 57, 7, 255, layouts, newLayout, i =>
                {
                    newLayout = i;
                    if (firstPng == null) { pickedLayout = true; blankLayout = i; }
                    ShowTemplate();
                }));
            Arrow(layoutKey.transform, 116, 0, 0);
            Label(fileCard, "Frame size", -189, -26, 108, 17);
            frameWidth = Input("Width", "20", -37, -25, 76, 2);
            frameHeight = Input("Height", "32", 66, -25, 76, 2);
            Text(fileCard, "x", 14, -25, 20, 18);
            Label(fileCard, "pixels", 116, -26, 72, 16);
            foreach (var field in new[] { frameWidth, frameHeight })
            {
                field.contentType = TMP_InputField.ContentType.IntegerNumber;
                field.onValueChanged.AddListener(value =>
                {
                    if (firstPng != null) return;
                    int w,h;
                    if (ReadSize(out w,out h))
                    {
                        pickedSize = true;
                        blankWidth = w;
                        blankHeight = h;
                    }
                    DescribeTemplate();
                });
            }
            if (append)
            {
                Label(fileCard, "Piece ID", -189, -60, 108, 17);
                newId = Input("Item ID (auto)", "", 57, -59, 264, 64);
                HintField(newId, "Leave blank to generate an ID");
            }
            int y = append ? -102 : -84;
            Fill(fileCard, 0, y, 378, 42, 0xfff4d6);
            packNote = Text(fileCard, "", 0, y, 362, 15);
            packNote.rectTransform.sizeDelta = new Vector2(362, 40);
            Key(fileCard, "Back", -151, -143, 76, 24, cream, BackToPack);
            makeKey = Key(fileCard, append ? "Add piece" : "Create pack", 131, -143, 116, 24, gold, MakeFirst);
            ShowTemplate();
        }

        void HintField(TMP_InputField field, string value)
        {
            var hint = Label(field.transform, value, -124, 0, 247, 16);
            hint.color = inkLight;
            field.placeholder = hint;
        }

        void AddForm(string png)
        {
            int w,h;
            PackTools.Dimensions(png, out w, out h);
            firstPng = Path.GetFullPath(png);
            pngWidth = w;
            pngHeight = h;
            GuessLayout();
            var name = Path.GetFileNameWithoutExtension(png);
            if (adding && string.IsNullOrWhiteSpace(newName.text))
                newName.text = name.Substring(0, Math.Min(64, name.Length));
            if (!pickedType && (name == "sunhat" || name == "beads" || name == "raincoat"))
            {
                newType = name == "sunhat" ? 0 : name == "beads" ? 2 : 5;
                Caption(typeKey).text = PackTools.types[newType];
            }
            ShowTemplate();
        }

        void ShowTemplate()
        {
            bool blank = firstPng == null;
            Paint(blankKey, blank ? gold : cream);
            Paint(pngKey, blank ? cream : gold);
            frameWidth.interactable = frameHeight.interactable = blank;
            int w = blankWidth, h = blankHeight;
            if (!blank && !PackTools.FrameSize(newLayout, pngWidth, pngHeight, out w, out h)) w = h = 0;
            frameWidth.SetTextWithoutNotify(w == 0 ? "" : w.ToString());
            frameHeight.SetTextWithoutNotify(h == 0 ? "" : h.ToString());
            Caption(layoutKey).text = layouts[newLayout] + (newLayout == 0 ? "  /  One image" :
                newLayout == 1 ? "  /  Stacked vertically" : "  /  8 across, 6 down");
            DescribeTemplate();
        }

        bool ReadSize(out int w, out int h)
        {
            int.TryParse(frameWidth.text, out w);
            int.TryParse(frameHeight.text, out h);
            return w > 0 && h > 0 && w <= 64 && h <= 64;
        }

        void DescribeTemplate()
        {
            int w,h;
            makeKey.interactable = ReadSize(out w, out h);
            if (!makeKey.interactable)
            {
                packNote.text = firstPng == null ? "Use 1 to 64 pixels for each side of a frame." :
                    "This layout doesn't fit " + Path.GetFileName(firstPng) + ". Choose another layout.";
                return;
            }
            string canvasSize = w * PackTools.Columns(newLayout) + " x " + h * PackTools.Rows(newLayout);
            if (firstPng == null)
                packNote.text = "Canvas   " + canvasSize + " pixels\nYou'll get a blank PNG and a separate drawing guide.";
            else
                packNote.text = Path.GetFileName(firstPng) + "   /   " + canvasSize + " pixels\nFrame size comes from your PNG and the selected layout.";
        }

        static string Slug(string title)
        {
            string slug = Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (slug.Length == 0) return "piece";
            return slug.Length > 44 ? slug.Substring(0, 44) : slug;
        }

        void MakeFirst()
        {
            try
            {
                var title = newName.text.Trim();
                if (title == "") { packNote.text = adding ? "Name your piece first." : "Give your pack a name first."; return; }
                if (adding && (file == null || dirty || !file.Unchanged()))
                    throw new IOException("The pack changed. Reload it before adding a piece.");
                if (firstPng != null)
                {
                    int width, height;
                    PackTools.Dimensions(firstPng, out width, out height);
                    if (width != pngWidth || height != pngHeight)
                    {
                        pngWidth = width;
                        pngHeight = height;
                        ShowTemplate();
                        packNote.text = "PNG resized. Check the layout and frame size before saving.";
                        return;
                    }
                }
                int w,h;
                if (!ReadSize(out w,out h)) { DescribeTemplate(); return; }
                string slug = Slug(title);
                string guide = null;
                string path;
                if (adding)
                {
                    string id = newId.text.Trim();
                    if (id.Length == 0) id = PackTools.ItemId(file, slug);
                    if (firstPng == null) guide = AddBlank(title, id, w, h);
                    else PackTools.Add(file, firstPng, PackTools.ArtworkName(file, firstPng), title, id, newType, newLayout);
                    path = file.path;
                    HideFiles();
                    OpenItem(file, file.items.Count-1, 1);
                    if (item == null || item.id != id) return;
                }
                else
                {
                    string id = slug + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    if (firstPng == null)
                    {
                        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Wardrobe Packs");
                        string folder = Path.Combine(root, slug);
                        if (File.Exists(folder) || Directory.Exists(folder)) folder = Path.Combine(root, id);
                        path = BlankPack(title, id, folder, w, h);
                        guide = "guide.png";
                    }
                    else
                    {
                        string folder = Path.GetDirectoryName(firstPng);
                        string copy = File.Exists(Path.Combine(folder, "manifest.json")) ? Path.Combine(folder, id) : null;
                        string piece = Path.GetFileNameWithoutExtension(firstPng);
                        path = PackTools.Create(firstPng, title, piece.Substring(0, Math.Min(64, piece.Length)), id, "", newType, newLayout, copy);
                    }
                    HideFiles();
                    OpenPath(path);
                    if (file == null || file.path != path) return;
                }
                if (firstPng == null && !mannequin) ToggleFigure();
                var output = Path.Combine(Path.GetDirectoryName(path), item.texture);
                if (string.Equals(output, firstPng, StringComparison.OrdinalIgnoreCase)) return;
                FileCard(adding ? "Piece added" : "Pack created");
                Text(fileCard, guide != null ? "Use " + guide + " as a separate layer." : "Your original PNG is unchanged.", 0, 80, 548, 19);
                Text(fileCard, "Save your artwork as " + item.texture + ".", 0, 45, 548, 19);
                packNote = Text(fileCard, Path.GetDirectoryName(path), 0, 8, 540, 16);
                FolderButton(Path.GetDirectoryName(path), 0, -47, 242);
                Button(fileCard, "Done", 0, -137, 180, HideFiles);
            }
            catch (Exception ex) { if (filePanel) packNote.text = ex.Message; else status.text = ex.Message; }
        }

        void DrawBlank(string png, int w, int h)
        {
            FinishDesk();
            int columns = PackTools.Columns(newLayout), rows = PackTools.Rows(newLayout);
            WriteGuide(Path.GetDirectoryName(png), GuideFrames(), "guide", w, h, columns * rows, null, newType < 5);
            var blank = new Texture2D(w*columns, h*rows, TextureFormat.RGBA32, false);
            try
            {
                blank.SetPixels32(new Color32[blank.width * blank.height]);
                File.WriteAllBytes(png, blank.EncodeToPNG());
            }
            finally { Destroy(blank); }
        }

        string AddBlank(string title, string id, int w, int h)
        {
            string folder = Path.GetDirectoryName(file.path);
            string staging = Path.Combine(folder, ".template-" + Guid.NewGuid().ToString("N"));
            string png = Path.Combine(staging, PackTools.types[newType].ToLowerInvariant() + ".png");
            Directory.CreateDirectory(staging);
            try
            {
                DrawBlank(png, w, h);
                string name = PackTools.ArtworkName(file, png);
                string guide = PackTools.ArtworkName(file, Path.Combine(staging, Path.GetFileNameWithoutExtension(name) + "-guide.png"));
                string target = Path.Combine(folder, guide);
                File.Copy(Path.Combine(staging, "guide.png"), target);
                try { PackTools.Add(file, png, name, title, id, newType, newLayout); }
                catch { File.Delete(target); throw; }
                return guide;
            }
            finally { ClearTemplate(png); }
        }

        string BlankPack(string title, string id, string folder, int w, int h)
        {
            string staging = folder + "." + Guid.NewGuid().ToString("N");
            string png = Path.Combine(staging, PackTools.types[newType].ToLowerInvariant() + ".png");
            Directory.CreateDirectory(staging);
            try
            {
                DrawBlank(png, w, h);
                PackTools.Create(png, title, PackTools.types[newType], id, "", newType, newLayout);
                Directory.Move(staging, folder);
                return Path.Combine(folder, "manifest.json");
            }
            finally { ClearTemplate(png); }
        }

        static void ClearTemplate(string png)
        {
            string folder = Path.GetDirectoryName(png);
            if (!Directory.Exists(folder)) return;
            File.Delete(png);
            File.Delete(Path.Combine(folder, "guide.png"));
            File.Delete(Path.Combine(folder, "manifest.json"));
            Directory.Delete(folder);
        }
    }
}
