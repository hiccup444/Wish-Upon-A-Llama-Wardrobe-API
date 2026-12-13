using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        RectTransform filePanel, fileCard;
        TMP_InputField typing;
        int leftField = -1;
        string beforeTyping;
        TMP_InputField packName, packId, packAuthor, itemName;
        bool adding;
        string artworkName, copyFolder;
        TMP_Text packNote, sizeLabel, typeLabel, layoutLabel;
        int newType, newLayout, pngWidth, pngHeight;
        string artPath;
        Button create;
        PackTools.Export export;
        Coroutine writing;

        void FileCard(string heading)
        {
            filePanel = Box(overlay, "Pack files", 0, 0, 0, 0);
            filePanel.anchorMin = Vector2.zero;
            filePanel.anchorMax = Vector2.one;
            filePanel.gameObject.AddComponent<Image>().color = new Color(.08f, .08f, .12f, .84f);
            fileCard = Box(filePanel, "File menu", 0, 0, 714, 440);
            Copy(fileCard.gameObject.AddComponent<Image>(), frame);
            fileCard.localScale = panel.localScale;
            Text(fileCard, heading, 0, 157, 540, 26);
        }

        BepInEx.Configuration.ConfigEntry<string> recent;
        bool installed;

        void RememberPack()
        {
            var root = Path.GetFullPath(Path.Combine(BepInEx.Paths.PluginPath, "WardrobePacks")) + Path.DirectorySeparatorChar;
            installed = Path.GetFullPath(file.path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
            if (installed || recent.Value == file.path) return;
            try { recent.Value = file.path; }
            catch (Exception e) { Logger.LogWarning("Couldn't remember the pack. " + e.Message); }
        }

        void FolderButton(string folder, int x, int y, int width)
        {
            Button(fileCard, "Open folder", x, y, width, () =>
            {
                try
                {
                    if (!Directory.Exists(folder)) throw new IOException("Can't find that folder.");
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + Path.GetFullPath(folder) + "\"");
                }
                catch (Exception e) { packNote.text = e.Message; }
            });
        }

        void FileMenu()
        {
            if (file == null)
            {
                FileCard("Wardrobe Editor");
                fileCard.name = "Welcome";
                Button(fileCard, "Create New Pack", 0, 107, 302, () => ChooseArt(false));
                Text(fileCard, "Start with your own PNG or a blank template.", 0, 76, 536, 17);
                Button(fileCard, "Open Pack", 0, 35, 302, ChooseFile);
                Text(fileCard, "Choose manifest.json beside your artwork.", 0, 4, 536, 17);
                bool resume = File.Exists(recent.Value);
                if (resume)
                {
                    string folder = Path.GetFileName(Path.GetDirectoryName(recent.Value));
                    Button(fileCard, "Resume   " + folder, 0, -34, 302, () => { HideFiles(); OpenPath(recent.Value); });
                }
                Button(fileCard, "Export guides", 0, resume ? -75 : -52, 302, () => { HideFiles(); ExportGuides(); });
                packNote = Text(fileCard, "Use a mannequin as a drawing guide in Aseprite.", 0, resume ? -108 : -84, 544, 17);
                Button(fileCard, "Back", 0, -150, 164, () => { HideFiles(); CloseEditor(); });
                return;
            }
            FileCard("File");
            fileCard.name = "Files";
            Text(fileCard, installed ? "Editing an installed copy" : (string)(file.document["name"] ?? file.document["id"]),
                0, 123, 544, 19);
            Button(fileCard, "Create New Pack", -135, 86, 246, () => ChooseArt(false));
            Button(fileCard, "Open Pack", 135, 86, 246, () => { HideFiles(); Choose(); });
            Button(fileCard, "Pack details", -135, 47, 246, PackDetails);
            FolderButton(Path.GetDirectoryName(file.path), 135, 47, 246);
            Button(fileCard, "Add Cosmetic", -135, 1, 246, () => ChooseArt(true));
            Button(fileCard, "Item details", 135, 1, 246, OpenDetails);
            Button(fileCard, "Artwork", -135, -38, 246, () =>
            {
                SaveFirst(() => SheetForm(file, index));
            });
            Button(fileCard, "Export guides", 135, -38, 246, () => { HideFiles(); ExportGuides(); });
            Button(fileCard, "Export ZIP", 135, -145, 246, BeginExport);
            packNote = Text(fileCard, dirty ? "Unsaved changes to " + item.name :
                "Editing   " + item.texture, 0, -91, 544, 17);
            Button(fileCard, "Back", -135, -145, 246, HideFiles);
        }

        void SaveFirst(Action proceed)
        {
            if (!dirty) { proceed(); return; }
            HideFiles();
            FileCard("Unsaved changes");
            Text(fileCard, "Save changes to " + item.name + " first?", 0, 35, 530, 20);
            Button(fileCard, "Back", -140, -122, 237, () => { HideFiles(); FileMenu(); });
            Button(fileCard, "Save and continue", 140, -122, 237, () =>
            {
                HideFiles();
                Save();
                if (dirty) return;
                FileMenu();
                proceed();
            });
        }

        void PackDetails()
        {
            HideFiles();
            FileCard("Pack details");
            var title = Field("Pack name", 91, (string)file.document["name"] ?? "");
            var author = Field("Author", 45, (string)file.document["author"] ?? "");
            var version = Field("Version", -1, (string)file.document["version"] ?? "");
            Text(fileCard, "Pack ID    " + file.document["id"], 0, -56, 536, 18);
            packNote = Text(fileCard, "The pack ID stays the same so players keep their items.", 0, -92, 544, 17);
            Button(fileCard, "Cancel", -143, -148, 220, HideFiles);
            Button(fileCard, "Save details", 143, -148, 220, () =>
            {
                try
                {
                    file.Details(title.text.Trim(), author.text.Trim(), version.text.Trim());
                    HideFiles();
                    status.text = dirty ? "Pack saved. You still have unsaved changes to this item." : "Pack details saved.";
                }
                catch (Exception ex) { packNote.text = ex.Message; }
            });
        }

        void CloseExport()
        {
            if (export == null) return;
            try { export.Dispose(); }
            catch (Exception ex) { Logger.LogWarning(ex.Message); }
            export = null;
        }

        void BackToPack()
        {
            HideFiles();
            if (file == null) FileMenu();
        }

        void HideFiles()
        {
            if (writing != null) StopCoroutine(writing);
            writing = null;
            CloseExport();
            if (filePanel)
            {
                filePanel.gameObject.SetActive(false);
                Destroy(filePanel.gameObject);
            }
            sheetPack = null;
            create = null;
            filePanel = fileCard = picker = null;
        }

        TMP_InputField Field(string caption, int y, string value)
        {
            Text(fileCard, caption, -190, y, 165, 18);
            return Input(caption, value, 81, y, 374, 64);
        }

        TMP_InputField Input(string caption, string value, int x, int y, int width, int limit, RectTransform parent = null)
        {
            var row = Box(parent ? parent : fileCard, caption, x, y, width, 29);
            var bg = row.gameObject.AddComponent<Image>();
            bg.color = new Color(1, .96f, .91f);
            var viewport = Box(row, "Viewport", 0, 0, width - 16, 26);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = Text(viewport, "", 0, 0, width - 16, 25);
            text.fontSize = 18;
            text.enableAutoSizing = false;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.overflowMode = TextOverflowModes.Overflow;
            var field = row.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = bg;
            field.textViewport = viewport;
            field.textComponent = text;
            field.richText = false;
            field.characterLimit = limit;
            field.onSelect.AddListener(_ => { typing = field; beforeTyping = field.text; });
            field.onEndEdit.AddListener(_ => leftField = Time.frameCount);
            field.onDeselect.AddListener(_ =>
            {
                if (typing == field) typing = null;
                leftField = Time.frameCount;
            });
            field.text = value;
            return field;
        }

        void ChooseArt(bool append)
        {
            if (dirty) { SaveFirst(() => ChooseArt(append)); return; }
            try
            {
                string png = PackFile.Choose(file == null ? null : Path.GetDirectoryName(file.path), true);
                if (!string.IsNullOrEmpty(png)) NewForm(png, append);
            }
            catch (Exception ex) { packNote.text = ex.Message; }
        }

        void GuessLayout()
        {
            int x, y;
            newLayout = 0;
            if (pngHeight > 64 || pngWidth > 64)
            {
                bool directions = PackTools.FrameSize(1, pngWidth, pngHeight, out x, out y);
                bool animated = PackTools.FrameSize(2, pngWidth, pngHeight, out x, out y);
                newLayout = directions && (!animated || pngHeight > pngWidth * 2) ? 1 : 2;
            }
        }

        void NewForm(string png, bool append)
        {
            if (append && (file == null || dirty || !file.Unchanged())) throw new IOException("Save or reload the pack first.");
            PackTools.Dimensions(png, out pngWidth, out pngHeight);
            adding = append;
            artPath = Path.GetFullPath(png);
            artworkName = adding ? PackTools.ArtworkName(file, artPath) : Path.GetFileName(png);
            GuessLayout();
            string stem = Path.GetFileNameWithoutExtension(png).ToLowerInvariant();
            newType = stem == "raincoat" ? 5 : stem == "beads" ? 2 : stem == "sunhat" ? 0 : -1;
            HideFiles();
            FileCard(adding ? "Add Cosmetic" : "Create New Pack");
            string name = Path.GetFileNameWithoutExtension(png);
            string slug = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (slug.Length == 0) slug = "pack";
            if (slug.Length > 48) slug = slug.Substring(0, 48);
            copyFolder = null;
            var folder = Path.GetDirectoryName(artPath);
            if (!adding && File.Exists(Path.Combine(folder, "manifest.json")))
            {
                string stemName = Path.Combine(folder, slug + "-pack");
                copyFolder = stemName;
                for (int n = 2; Directory.Exists(copyFolder) || File.Exists(copyFolder); n++)
                    copyFolder = stemName + "-" + n;
            }
            sheetSource = Text(fileCard, Path.GetFileName(png) + "   " + pngWidth + " x " + pngHeight, 0, 123, 550, 17);
            string suggested = name.Substring(0, Math.Min(64, name.Length));
            if (adding)
            {
                Text(fileCard, "Adding to   " + (file.document["name"] ?? file.document["id"]), 0, 86, 542, 18);
                itemName = Field("Item name", 50, suggested);
                packId = Field("Item ID (auto)", 14, PackTools.ItemId(file, slug));
            }
            else
            {
                packName = Field("Pack name", 92, suggested);
                itemName = Field("First item", 59, suggested);
                packAuthor = Field("Author (optional)", 26, "");
                packId = Field("Pack ID (auto)", -7, slug + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            }
            SheetControls();
            string note = copyFolder == null ? "The editor makes a pack beside your PNG. You can leave the ID as is." :
                "A pack already exists here. Copy the PNG into a new folder: " + Path.GetFileName(copyFolder);
            if (adding)
            {
                string target = Path.Combine(Path.GetDirectoryName(file.path), artworkName);
                note = string.Equals(target, artPath, StringComparison.OrdinalIgnoreCase) ?
                    "Uses the PNG already in the pack folder." : "Copies the PNG into the pack as " + artworkName;
            }
            packNote = Text(fileCard, note, 0, -107, 548, 16);
            Button(fileCard, "Cancel", -143, -153, 228, () => { HideFiles(); FileMenu(); });
            create = Button(fileCard, adding ? "Add" : copyFolder == null ? "Create" : "Create copy", 143, -153, 228, CreatePack).GetComponent<Button>();
            Describe();
        }

        static readonly string[] layouts = { "Static", "Four views", "Animated" };

        void PickType()
        {
            OpenPicker("Where do you wear it?");
            for (int i = 0; i < PackTools.types.Length; i++)
            {
                int choice = i;
                var b = Button(picker, PackTools.types[i], i == 6 ? 0 : i % 2 == 0 ? -130 : 130,
                    93 - 49 * (i / 2), 236, () =>
                    {
                        newType = choice;
                        ClosePicker();
                        Describe();
                    });
                if (i == newType) b.color = activeColor;
            }
            Text(picker, "Use Other for scarves, necklaces and similar accessories.", 0, -94, 545, 17);
            Button(picker, "Back", 0, -147, 200, ClosePicker);
        }

        void PickLayout()
        {
            if (!string.IsNullOrEmpty(artPath))
            {
                try { SameSize(); }
                catch (Exception ex) { packNote.text = ex.Message; return; }
            }
            OpenPicker("How is the PNG arranged?");
            var hints = new[] { "One image for every direction", "Front, back, right and left, stacked vertically",
                "48 frames in 8 columns and 6 rows" };
            for (int i = 0; i < layouts.Length; i++)
            {
                int w, h;
                bool fits = PackTools.FrameSize(i, pngWidth, pngHeight, out w, out h);
                int choice = i;
                int y = 109 - i * 77;
                var b = Button(picker, layouts[i], 0, y, 314, () =>
                {
                    newLayout = choice;
                    ClosePicker();
                    Describe();
                });
                b.GetComponent<Button>().interactable = fits;
                if (fits && newLayout == i) b.color = activeColor;
                Text(picker, hints[i] + (fits ? "    (" + w + " x " + h + ")" : ""), 0, y - 31, 542, 17);
            }
            Text(picker, "Only layouts that fit your PNG are available. Frames can be up to 64 x 64.", 0, -110, 556, 16);
            Button(picker, "Back", 0, -153, 200, ClosePicker);
        }

        void SheetControls()
        {
            typeLabel = Button(fileCard, "Type", -135, -43, 256, PickType).GetComponentInChildren<TMP_Text>();
            layoutLabel = Button(fileCard, "Layout", 135, -43, 256, PickLayout).GetComponentInChildren<TMP_Text>();
            sizeLabel = Text(fileCard, "", 0, -74, 550, 17);
        }

        void Describe()
        {
            typeLabel.text = newType < 0 ? "Choose type  >" : "Type   " + PackTools.types[newType] + "  >";
            layoutLabel.text = "Layout   " + layouts[newLayout] + "  >";
            int w, h;
            bool fits = PackTools.FrameSize(newLayout, pngWidth, pngHeight, out w, out h);
            create.interactable = fits && newType >= 0;
            string grid = newLayout == 2 ? "8 across, 6 down" : newLayout == 1 ? "4 views stacked" : "One image";
            sizeLabel.text = fits ? grid + "    " + w + " x " + h + " pixels per frame" :
                grid + " doesn't fit. Check Layout or export the full canvas without trimming.";
            if (sheetPack != null) SheetNote();
        }

        bool SameSize()
        {
            int w, h;
            PackTools.Dimensions(artPath, out w, out h);
            if (w == pngWidth && h == pngHeight) return true;
            pngWidth = w;
            pngHeight = h;
            int width, height;
            if (!PackTools.FrameSize(newLayout, w, h, out width, out height)) GuessLayout();
            if (picker) ClosePicker();
            sheetSource.text = artworkName + "    " + w + " x " + h;
            Describe();
            packNote.text = "PNG resized. Check the layout and frame size before saving.";
            return false;
        }

        void CreatePack()
        {
            try
            {
                if (!SameSize()) return;
                if (adding)
                {
                    PackTools.Add(file, artPath, artworkName, itemName.text, packId.text, newType, newLayout);
                    HideFiles();
                    OpenItem(file, file.items.Count - 1, 1);
                    return;
                }
                var path = PackTools.Create(artPath, packName.text, itemName.text, packId.text, packAuthor.text, newType, newLayout, copyFolder);
                HideFiles();
                OpenPath(path);
                if (copyFolder != null && file != null && file.path == path)
                    status.text = "New copy created. Use File > Open folder and draw on the PNG there.";
            }
            catch (Exception ex) { if (filePanel) packNote.text = ex.Message; else status.text = ex.Message; }
        }

        void BeginExport()
        {
            if (dirty) { SaveFirst(BeginExport); return; }
            if (file == null || writing != null) return;
            HideFiles();
            FileCard("Export ZIP");
            packNote = Text(fileCard, "Checking the pack...", 0, 20, 560, 18);
            Button(fileCard, "Back", 0, -150, 164, HideFiles);
            writing = StartCoroutine(WriteZip());
        }

        IEnumerator WriteZip()
        {
            yield return null;
            for (int i = 0; i <= file.items.Count; i++)
            {
                try
                {
                    if (export == null) export = new PackTools.Export(file);
                    if (i == file.items.Count)
                    {
                        string path = export.Finish();
                        packNote.text = "Saved   " + Path.GetFileName(path);
                        FolderButton(Path.GetDirectoryName(path), 0, -44, 234);
                        Logger.LogInfo("Exported " + path);
                        break;
                    }
                    export.Include(i);
                    packNote.text = "Packing " + (i + 1) + " / " + file.items.Count;
                }
                catch (Exception ex)
                {
                    packNote.text = "Export failed. " + ex.Message;
                    break;
                }
                if (i % 4 == 3) yield return null;
            }
            CloseExport();
            writing = null;
        }
    }
}
