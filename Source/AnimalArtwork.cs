using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        Texture2D animalTexture;
        readonly Dictionary<int,Sprite> animalCells = new Dictionary<int,Sprite>();
        TMP_Text cellLabel, shiftLabel, poseLabel;
        readonly Button[] cellButtons = new Button[3];
        readonly Button[] moveButtons = new Button[6];
        int sheetPage = -1;
        bool frameOnly;

        void ReleaseAnimalSheet()
        {
            ClearPatternPreview();
            thumbnails = null;
            foreach (var cell in animalCells.Values) Destroy(cell);
            animalCells.Clear();
            if (animalTexture) Destroy(animalTexture);
            animalTexture = null;
        }

        void RefreshAnimalPng()
        {
            if (trait.texture == null) return;
            try
            {
                var texture = animals.Sheet(trait).Decode(trait.replace != null);
                ReleaseAnimalSheet();
                animalTexture = texture;
                if (compareArt) compareArt.interactable = true;
                if (sheetPage >= 0) { CellPage(sheetPage); return; }
                DrawAnimal();
            }
            catch (Exception ex)
            {
                ReleaseAnimalSheet();
                if (sheetPage >= 0) { AnimalDesk(); return; }
                DrawAnimal();
                packNote.text = "Can't reload " + trait.texture + ". Check the PNG and sheet layout.";
                Logger.LogWarning(ex.Message);
            }
        }

        void DrawAnimalArt(string body, float unit)
        {
            var img = animalLayers[animalParts.Length];
            img.enabled = false;
            if (trait.part != null || trait.texture == null) return;
            int index = trait.Cell(body);
            var point = trait.Shift(body);
            int x = point == null ? 0 : point.x, y = point == null ? 0 : point.y;
            if (animalTab == 0 && cellLabel && !showOriginal)
            {
                bool visible = HasLayer(CurrentAnimal);
                int uses;
                if (!poseUses.TryGetValue(body, out uses)) uses = 1;
                poseLabel.text = !visible ? PatternLabel(trait.replace) + " hidden in this view" :
                    uses > 1 ? "This pose is shared by " + uses + " frames" : "Select a cell for this pose";
                cellLabel.text = !visible ? "Hidden" : index < 0 ? (trait.replace == null ? "Hidden" : "Original") :
                    "Cell " + (index + 1) + " / " + trait.Cells;
                foreach (var b in cellButtons) b.interactable = visible;
                foreach (var b in moveButtons) b.interactable = visible && (trait.replace == null || index >= 0);
                shiftLabel.text = "X   " + (frameOnly ? x : trait.x) + "       Y   " + (frameOnly ? y : trait.y);
            }
            if (trait.replace != null || !animalTexture || index < 0) return;
            index += artStep * trait.Cells;
            Sprite sprite;
            if (!animalCells.TryGetValue(index, out sprite))
            {
                var cell = new Rect(index % trait.columns * trait.width,
                    (trait.rows - 1 - index / trait.columns) * trait.height, trait.width, trait.height);
                sprite = Sprite.Create(animalTexture, cell, Vector2.one * .5f, 16, 0, SpriteMeshType.FullRect);
                animalCells[index] = sprite;
            }
            img.sprite = sprite;
            img.color = trait.clothing != null && trait.clothing.dyeable && testDye != null ? Trait.Hex(testDye) : Color.white;
            img.enabled = true;
            img.rectTransform.sizeDelta = sprite.rect.size * unit;
            img.rectTransform.anchoredPosition = animalPan + new Vector2(x + trait.x, y + trait.y) * unit;
        }

        bool HasLayer(AnimalFrame frame)
        {
            return trait.replace == null || frame.layers[Array.IndexOf(animalParts, trait.replace)];
        }

        void MoveAnimal(int dx, int dy)
        {
            if (trait.replace != null && (!HasLayer(CurrentAnimal) || trait.Cell(CurrentAnimal.Key(trait)) < 0)) return;
            if (frameOnly)
            {
                PauseAnimal();
                string body = CurrentAnimal.Key(trait);
                if (trait.offsets == null) trait.offsets = new Dictionary<string,Offset>();
                var was = trait.Shift(body);
                var p = was == null ? new Offset() : new Offset { x = was.x, y = was.y };
                p.x = Mathf.Clamp(p.x + dx, -256, 256);
                p.y = Mathf.Clamp(p.y + dy, -256, 256);
                trait.offsets.Remove(body);
                if (p.x != 0 || p.y != 0 || trait.Shift(body) != null) trait.offsets[body] = p;
            }
            else
            {
                trait.x = Mathf.Clamp(trait.x + dx, -256, 256);
                trait.y = Mathf.Clamp(trait.y + dy, -256, 256);
            }
            AnimalChange();
            DrawAnimal();
        }

        void AssignCell(int step)
        {
            PauseAnimal();
            int count = trait.Cells;
            SetCell((trait.Cell(CurrentAnimal.Key(trait)) + 1 + step + count+1) % (count+1) - 1);
        }

        void SetCell(int cell)
        {
            string body = CurrentAnimal.Key(trait);
            if (cell < 0)
            {
                if (!animalFrames.Any(f => HasLayer(f) && f.Key(trait) != body && trait.Cell(f.Key(trait)) >= 0))
                {
                    packNote.text = trait.replace == null ? "Keep at least one pose visible." : "Keep at least one replacement pose.";
                    return;
                }
                if (trait.replace == null && trait.frames.ContainsKey("*"))
                {
                    foreach (var frame in animalFrames)
                        if (!trait.frames.ContainsKey(frame.Body)) trait.frames[frame.Body] = trait.frames["*"];
                    trait.frames.Remove("*");
                }
                trait.frames.Remove(body);
                // Keep an explicit exception when a shared body or * would take over.
                if (trait.replace != null && trait.Cell(CurrentAnimal.Key(trait)) >= 0) trait.frames[body] = -1;
            }
            else trait.frames[body] = cell;
            AnimalChange();
            DrawAnimal();
        }

        void PickCell()
        {
            PauseAnimal();
            if (!animalTexture) RefreshAnimalPng();
            if (animalTexture) CellPage(Math.Max(0, trait.Cell(CurrentAnimal.Key(trait))) / 32);
        }

        void CellPage(int page)
        {
            int selected = trait.Cell(CurrentAnimal.Key(trait));
            int total = trait.Cells;
            AnimalCard("Choose artwork for " + facing + " / " + animalPose + " " + (animalFrame + 1), AnimalDesk);
            sheetPage = page;
            int cols = Math.Min(8, total);
            int rows = Math.Min(4, (total + cols - 1) / cols);
            for (int i = page*32; i < Math.Min(total, page*32+32); i++)
            {
                int n = i;
                int x = (i % cols * 2 - cols + 1) * 38;
                int y = 10 + (rows - 1 - i % 32 / cols * 2) * 31;
                var cell = Key(fileCard, (n+1).ToString(), x, y, 69, 56, selected == i ? gold : paper,
                    () => { SetCell(n); AnimalDesk(); }, 13);
                Caption(cell).rectTransform.anchoredPosition = new Vector2(0,-19);
                if (trait.replace != null) Fill(cell.transform, 0, 6, 63, 38, 0x684250);
                var rect = Thumbnail(i + artStep * trait.Cells);
                if (rect.width == 0)
                {
                    Text(cell.transform, "Blank", 0, 6, 60, 14).color = Colour(0xffdfcf);
                    continue;
                }
                float scale = Mathf.Min(63 / rect.width, 38 / rect.height);
                if (trait.replace != null) scale = Mathf.Min(4, scale * .9f);
                var art = Box(cell.transform, "Cell", 0, 6, rect.width * scale, rect.height * scale)
                    .gameObject.AddComponent<RawImage>();
                art.texture = animalTexture;
                art.uvRect = new Rect(rect.x/animalTexture.width, rect.y/animalTexture.height,
                    rect.width/animalTexture.width, rect.height/animalTexture.height);
                art.raycastTarget = false;
            }
            if (page > 0) Key(fileCard, "Previous", -236, -136, 122, 26, cream, () => CellPage(page-1));
            if (total > (page+1)*32) Key(fileCard, "Next", 236, -136, 122, 26, cream, () => CellPage(page+1));
            Key(fileCard, trait.replace == null ? "Hide on this pose" : "Use original", -82, -136, 158, 26, rose, () => {
                SetCell(-1);
                if (trait.Cell(CurrentAnimal.Key(trait)) < 0) AnimalDesk();
            });
            Key(fileCard, "Cancel", 82, -136, 144, 26, cream, AnimalDesk);
            packNote.text = trait.loop > 0 ? "Art " + (artStep+1) + " / " + trait.loop + "   Changes apply to every grid for this pose." :
                trait.replace != null ? "Blank cells hide the pattern. Use original restores the game's artwork." :
                "Poses that share this body sprite use the same artwork and offset.";
        }

        void ArtTab()
        {
            cellLabel = shiftLabel = null;
            if (trait.texture == null)
            {
                Text(fileCard, "Add your artwork", 163, 53, 301, 20);
                var body = CurrentAnimal.layers[0];
                if (trait.replace != null)
                {
                    var grid = new GuideGrid(trait.species, animalFrames);
                    Text(fileCard, "Guide   " + grid.cols + " x " + grid.rows + " cells,   " + grid.width + " x " + grid.height + " px", 163, 17, 305, 17);
                }
                else if (body) Text(fileCard, "Body size   " + body.rect.width + " x " + body.rect.height + " pixels", 163, 17, 305, 17);
                Text(fileCard, trait.replace == null ? "Use one image or a sheet of frames." : "Draw in white on a transparent layer.", 163, -12, 306, 16);
                Key(fileCard, "Choose PNG", 163, -58, 249, 31, gold, ChooseAnimalPng);
                Key(fileCard, "Export guides", 163, -102, 249, 29, cream, AnimalGuides);
                return;
            }
            Text(fileCard, trait.texture, 164, 87, 297, 17);
            Key(fileCard, "Change PNG", 84, 57, 144, 25, cream, ChooseAnimalPng);
            Key(fileCard, "Sheet layout", 242, 57, 144, 25, cream, () => AnimalGrid(animals.Source(trait.texture)));
            poseLabel = Text(fileCard, "Select a cell for this pose", 164, 24, 304, 15);
            cellButtons[0] = Key(fileCard, "<", 41, -3, 54, 25, cream, () => AssignCell(-1));
            cellButtons[1] = Key(fileCard, "Choose cell", 164, -3, 174, 25, cream, PickCell);
            cellButtons[2] = Key(fileCard, ">", 286, -3, 54, 25, cream, () => AssignCell(1));
            cellLabel = Caption(cellButtons[1]);
            Text(fileCard, "Move artwork", 164, -35, 300, 16);
            moveButtons[0] = Key(fileCard, "All poses", 85, -61, 145, 25, frameOnly ? cream : gold, () => { frameOnly = false; AnimalDesk(); });
            moveButtons[1] = Key(fileCard, "This pose", 242, -61, 145, 25, frameOnly ? gold : cream, () => { frameOnly = true; AnimalDesk(); });
            shiftLabel = Text(fileCard, "", 164, -94, 291, 17);
            moveButtons[2] = Key(fileCard, "X -", 46, -127, 66, 27, rose, () => MoveAnimal(-1,0));
            moveButtons[3] = Key(fileCard, "X +", 124, -127, 66, 27, rose, () => MoveAnimal(1,0));
            moveButtons[4] = Key(fileCard, "Y -", 202, -127, 66, 27, rose, () => MoveAnimal(0,-1));
            moveButtons[5] = Key(fileCard, "Y +", 280, -127, 66, 27, rose, () => MoveAnimal(0,1));
        }

        void ChooseAnimalPng()
        {
            PauseAnimal();
            try
            {
                string png = PackFile.Choose(Directory.Exists(animals.folder) ? animals.folder : null, true);
                if (png != null) AnimalGrid(png);
            }
            catch (Exception ex) { packNote.text = ex.Message; }
        }

        void AnimalGrid(string png)
        {
            int w, h;
            try { PackTools.Dimensions(png, out w, out h); }
            catch (Exception ex) { packNote.text = ex.Message; return; }
            AnimalCard("PNG layout", AnimalDesk);
            Text(fileCard, Path.GetFileName(png) + "    /    " + w + " x " + h + " pixels", 0, 115, 580, 18);
            var body = CurrentAnimal.layers[0];
            int bw = body ? (int)body.rect.width : 32, bh = body ? (int)body.rect.height : 32;
            bool same = trait.texture != null && w == trait.width * trait.columns && h == trait.height * trait.rows;
            int steps = same ? Math.Max(1,trait.loop) : 1;
            int cols = same ? trait.columns : w % bw == 0 && h % bh == 0 ? w / bw : 1;
            int rows = same ? trait.rows : w % bw == 0 && h % bh == 0 ? h / bh : 1;
            var grid = new GuideGrid(trait.species, animalFrames);
            int blockHeight = trait.height * (trait.rows / Math.Max(1, trait.loop));
            bool guideWidth = w == grid.width * grid.cols;
            if (!same && trait.replace != null && guideWidth && h % grid.height == 0 &&
                (h <= grid.height * grid.rows || h % (grid.height * grid.rows) == 0))
            {
                cols = grid.cols;
                rows = h / grid.height;
                steps = Math.Max(1, rows / grid.rows);
            }
            else if (!same && trait.texture != null && (trait.Cells > 1 || trait.loop > 0) &&
                w == trait.width * trait.columns && h % blockHeight == 0)
            {
                cols = trait.columns;
                rows = h / trait.height;
                steps = h / blockHeight;
            }
            else if (!same && guideWidth && h % (grid.height * grid.rows) == 0)
            {
                cols = grid.cols;
                steps = h / (grid.height * grid.rows);
                rows = grid.rows * steps;
            }
            var across = Field("Columns", 78, cols.ToString());
            var down = Field("Total rows", 43, rows.ToString());
            var cycles = Field("Stacked grids", 8, steps.ToString());
            var speed = Field("Frames / second", -27, (trait.fps > 0 ? trait.fps : 8).ToString());
            Text(fileCard, "Use 1 grid for normal artwork. Stack copies vertically to animate each pose.", 0, -61, 625, 16);
            var size = Text(fileCard, "", 0, -89, 567, 16);
            bool resetConfirmed = false;
            var apply = Key(fileCard, "Apply layout", 139, -129, 230, 28, gold, null);
            Action dimensions = () => {
                resetConfirmed = false;
                Caption(apply).text = "Apply layout";
                int c, r;
                size.text = int.TryParse(across.text, out c) && int.TryParse(down.text, out r) && c > 0 && r > 0 &&
                    w%c == 0 && h%r == 0 ? "Each cell is " + w/c + " x " + h/r + " pixels." : "Choose a grid that divides evenly into the image.";
            };
            across.onValueChanged.AddListener(_ => dimensions());
            down.onValueChanged.AddListener(_ => dimensions());
            cycles.onValueChanged.AddListener(_ => dimensions());
            dimensions();
            Key(fileCard, "Cancel", -139, -129, 230, 28, rose, AnimalDesk);
            apply.onClick.AddListener(() => {
                try
                {
                    int c, r;
                    if (!int.TryParse(across.text, out c) || !int.TryParse(down.text, out r) ||
                        c < 1 || c > 64 || r < 1 || r > 64 || w%c != 0 || h%r != 0 ||
                        w/c > 256 || h/r > 256 || w > 2048 || h > 2048 || w < c || h < r)
                        throw new IOException("Use an even grid up to 64 x 64, cells up to 256 px and a PNG up to 2048 x 2048.");
                    int blocks, fps = 0;
                    if (!int.TryParse(cycles.text, out blocks) || blocks < 1 || r % blocks != 0)
                        throw new IOException("Total rows must divide evenly into the stacked grids.");
                    if (blocks > 1 && (!int.TryParse(speed.text, out fps) || fps < 1 || fps > 24))
                        throw new IOException("Choose 1 to 24 frames per second.");
                    int count = c*r/blocks;
                    bool remap = trait.frames == null || trait.frames.Values.Any(cell => cell >= count);
                    bool useDefaults = count != trait.Cells && UsesDefaultMapping();
                    if (remap && !useDefaults && trait.frames != null && !resetConfirmed)
                    {
                        resetConfirmed = true;
                        Caption(apply).text = "Reset and apply";
                        packNote.text = "Some cells won't fit. Resetting replaces your pose assignments, including hidden poses.";
                        return;
                    }
                    var next = SheetFile.Open(png, new Cosmetic { width = w/c, height = h/r }, c, r, true).Decode(trait.replace != null);
                    string name;
                    try { name = animals.Import(png); }
                    catch { Destroy(next); throw; }
                    ReleaseAnimalSheet();
                    animalTexture = next;
                    if (remap || useDefaults) trait.frames = AnimalMapping(count, trait.species, animalFrames);
                    trait.loop = blocks == 1 ? 0 : blocks;
                    trait.fps = fps;
                    trait.texture = name;
                    trait.width = w/c;
                    trait.height = h/r;
                    trait.columns = c;
                    trait.rows = r;
                    AnimalChange();
                    AnimalDesk();
                }
                catch (Exception ex) { packNote.text = ex.Message; }
            });
        }

        bool UsesDefaultMapping()
        {
            if (trait.frames == null) return false;
            var original = AnimalMapping(trait.Cells, trait.species, animalFrames);
            return original.Count == trait.frames.Count && original.All(pair => trait.frames.Contains(pair));
        }

        static Dictionary<string,int> AnimalMapping(int count, string species, List<AnimalFrame> frames)
        {
            var map = new Dictionary<string,int>();
            if (count == 1) { map["*"] = 0; return map; }
            var used = new HashSet<int>();
            // Keep the sleep cells where they were before we added portraits.
            foreach (var f in frames.OrderBy(f => f.action == "Portrait" ? 2 : f.action == "Rest" ? 1 : 0))
            {
                if (map.ContainsKey(f.Body)) continue;
                if (count == 4)
                {
                    map[f.Body] = Array.IndexOf(labels, f.direction) - 1;
                    continue;
                }
                int n;
                if (species == "Rabbit" && f.action == "Rest" && count >= 26)
                    n = f.names[0].EndsWith("_0") ? 24 : 25;
                else if (!int.TryParse(f.names[0].Substring(f.names[0].LastIndexOf('_')+1), out n)) n = -1;
                if (n < 0 || n >= count || used.Contains(n))
                {
                    if (used.Count == count && f.layers.Length == animalParts.Length) continue;
                    n = Enumerable.Range(0,count).FirstOrDefault(i => !used.Contains(i));
                }
                map[f.Body] = n;
                used.Add(n);
            }
            return map;
        }

        int shadeIndex, colorVariant;

        string Shade
        {
            get { return trait.colors == null ? trait.color : trait.colors[shadeIndex]; }
            set
            {
                if (trait.colors == null) trait.color = value;
                else trait.colors[shadeIndex] = value;
            }
        }

        void ChangePalette(bool add)
        {
            var shades = trait.colors == null ? new List<string> { trait.color } : trait.colors.ToList();
            if (add)
            {
                if (shades.Count >= 8) return;
                shades.Insert(shadeIndex + 1, Shade);
                shadeIndex++;
            }
            else
            {
                if (shades.Count < 2) return;
                shades.RemoveAt(shadeIndex);
                shadeIndex = Math.Min(shadeIndex, shades.Count-1);
            }
            trait.color = shades.Count == 1 ? shades[0] : null;
            trait.colors = shades.Count == 1 ? null : shades.ToArray();
            colorVariant = 0;
            if (trait.colors == null) trait.wholeCoat = trait.varyColors = false;
            AnimalChange();
            AnimalDesk();
        }

        void ApplyColorTo(string choice)
        {
            bool whole = choice == "whole animal";
            string part = whole ? "body" : choice;
            Action change = () => {
                trait.wholeCoat = whole;
                trait.part = part;
                trait.slot = "color." + part;
                AnimalChange();
                AnimalDesk();
            };
            if (!animals.SavedPartChanged(trait, part)) { change(); return; }
            AnimalCard("Change the body part?", AnimalDesk);
            Text(fileCard, "Animals in existing saves will lose this color.", 0, 40, 576, 20);
            Text(fileCard, "If you've shared this pack, add a new trait for the " + part + " instead.", 0, 1, 596, 18);
            Key(fileCard, "Cancel", -130, -92, 232, 28, cream, AnimalDesk);
            Key(fileCard, "Change part", 130, -92, 232, 28, rose, change);
        }

        void ColorTab()
        {
            var choices = new List<string> { "body", "back", "legs", "eyes" };
            if (!new[] { "Frog", "Fish", "Duck", "Goose" }.Contains(trait.species)) choices.Add("ears");
            if (trait.colors != null) choices.Add("whole animal");
            Label(fileCard, "Apply to", 15, 85, 97, 17);
            var parts = choices.Select(s => char.ToUpperInvariant(s[0]) + s.Substring(1)).ToArray();
            int selection = choices.IndexOf(trait.wholeCoat ? "whole animal" : trait.part);
            var part = Key(fileCard, parts[selection], 213, 85, 199, 26, cream, () =>
                ListAt(fileCard, 209, 85, 206, parts, selection, i => ApplyColorTo(choices[i])));
            Arrow(part.transform, 83, 0, 0);
            var shades = trait.colors ?? new[] { trait.color };
            shadeIndex = Mathf.Clamp(shadeIndex, 0, shades.Length-1);
            Image chip = null;
            for (int i=0; i<shades.Length; i++)
            {
                int n = i;
                var button = Key(fileCard, "Shade " + (i+1), 28+i*29, 47, 26, 27, i == shadeIndex ? 0x76353d : cream,
                    () => { shadeIndex = n; AnimalDesk(); });
                Caption(button).text = "";
                var sample = Fill(button.transform, 0, 0, 19, 20, paper);
                sample.color = Trait.Hex(shades[i]);
                sample.raycastTarget = false;
                if (i == shadeIndex) chip = sample;
            }
            if (shades.Length == 1)
                Key(fileCard, "+ Add color", 181, 47, 164, 26, cream, () => ChangePalette(true));
            else
            {
                Key(fileCard, "+", 263, 47, 30, 26, cream, () => ChangePalette(true)).interactable = shades.Length < 8;
                Key(fileCard, "-", 299, 47, 30, 26, rose, () => ChangePalette(false));
            }
            var swatch = Fill(fileCard, 54, 10, 77, 27, paper);
            Color chosen;
            ColorUtility.TryParseHtmlString(Shade, out chosen);
            chip.color = swatch.color = chosen;
            var hex = Input("Hex", Shade, 212, 10, 198, 7);
            var sliders = new Slider[3];
            var values = new TMP_Text[3];
            var names = new[] { "Red", "Green", "Blue" };
            bool syncing = false;
            Action sync = () => {
                syncing = true;
                for (int i = 0; i < 3; i++)
                {
                    sliders[i].value = Mathf.RoundToInt(chosen[i]*255);
                    values[i].text = sliders[i].value.ToString();
                }
                chip.color = swatch.color = chosen;
                hex.text = Shade;
                syncing = false;
                DrawAnimal();
            };
            for (int i = 0; i < 3; i++)
            {
                int n = i, y = -27-i*34;
                Label(fileCard, names[i], 14, y, 62, 16);
                var track = Box(fileCard, names[i], 168, y, 191, 24);
                track.gameObject.AddComponent<Image>().color = Colour(paper);
                Fill(track, 0,0,177,4,new[] { 0xe67773, 0x79b881, 0x729bd4 }[i]);
                var area = Box(track, "Track", 0,0,176,22);
                var handle = Fill(area, 0,0,13,0,0x844443);
                handle.raycastTarget = true;
                var slider = sliders[i] = track.gameObject.AddComponent<Slider>();
                slider.maxValue = 255;
                slider.wholeNumbers = true;
                slider.handleRect = handle.rectTransform;
                slider.targetGraphic = handle;
                slider.navigation = new Navigation { mode = Navigation.Mode.None };
                values[i] = Text(fileCard, "", 290, y, 47, 17);
                slider.onValueChanged.AddListener(v => {
                    if (syncing) return;
                    chosen[n] = v / 255f;
                    Shade = "#" + ColorUtility.ToHtmlStringRGB(chosen);
                    chip.color = swatch.color = chosen;
                    hex.text = Shade;
                    values[n].text = v.ToString();
                    var mouse = UnityEngine.InputSystem.Mouse.current;
                    if (mouse != null && mouse.leftButton.isPressed) pendingColor = true;
                    else AnimalChange();
                    DrawAnimal();
                });
            }
            hex.onEndEdit.AddListener(s => {
                Color pick;
                s = "#" + s.Trim().TrimStart('#');
                if (s.Length != 7 || !ColorUtility.TryParseHtmlString(s, out pick))
                { hex.text = Shade; packNote.text = "Enter six hex digits, like #A893F1."; return; }
                chosen = pick;
                Shade = s.ToUpperInvariant();
                AnimalChange();
                sync();
            });
            sync();
            if (shades.Length == 1)
            {
                Text(fileCard, "Add a color to blend two shades.", 164, -135, 303, 15);
                return;
            }
            Key(fileCard, trait.varyColors ? "Vary by animal" : "Fixed order", 89, -135, 149, 25,
                trait.varyColors ? gold : cream, () => {
                    trait.varyColors = !trait.varyColors;
                    colorVariant = 0;
                    AnimalChange();
                    AnimalDesk();
                }, 16);
            if (!trait.varyColors)
                Text(fileCard, "Top to bottom", 243, -135, 139, 16);
            else
            {
                Key(fileCard, "<", 193, -135, 33, 25, rose, () => NextCoat(-1));
                Text(fileCard, (colorVariant+1) + " / " + trait.Variants, 247, -135, 66, 16);
                Key(fileCard, ">", 299, -135, 33, 25, rose, () => NextCoat(1));
            }
        }

        void NextCoat(int step)
        {
            colorVariant = (colorVariant + step + trait.Variants) % trait.Variants;
            AnimalDesk();
        }
    }
}
