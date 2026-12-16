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
        int sheetPage = -1;
        bool frameOnly;

        void ReleaseAnimalSheet()
        {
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
                var texture = animals.Sheet(trait).Decode(false);
                ReleaseAnimalSheet();
                animalTexture = texture;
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
            var img = animalLayers[7];
            img.enabled = false;
            if (trait.part != null || trait.texture == null) return;
            int index = trait.Cell(body);
            var point = trait.Shift(body);
            int x = point == null ? 0 : point.x, y = point == null ? 0 : point.y;
            if (animalTab == 0 && cellLabel)
            {
                int uses = poseUses[body];
                poseLabel.text = uses > 1 ? "This pose is shared by " + uses + " frames" : "Select a cell for this pose";
                cellLabel.text = index < 0 ? "Hidden" : "Cell " + (index + 1) + " / " + (trait.columns * trait.rows);
                shiftLabel.text = "X   " + (frameOnly ? x : trait.x) + "       Y   " + (frameOnly ? y : trait.y);
            }
            if (!animalTexture || index < 0) return;
            Sprite sprite;
            if (!animalCells.TryGetValue(index, out sprite))
            {
                var cell = new Rect(index % trait.columns * trait.width,
                    (trait.rows - 1 - index / trait.columns) * trait.height, trait.width, trait.height);
                sprite = Sprite.Create(animalTexture, cell, Vector2.one * .5f, 16, 0, SpriteMeshType.FullRect);
                animalCells[index] = sprite;
            }
            img.sprite = sprite;
            img.enabled = true;
            img.rectTransform.sizeDelta = sprite.rect.size * unit;
            img.rectTransform.anchoredPosition = animalPan + new Vector2(x + trait.x, y + trait.y) * unit;
        }

        void MoveAnimal(int dx, int dy)
        {
            if (frameOnly)
            {
                PauseAnimal();
                string body = CurrentAnimal.Body;
                if (trait.offsets == null) trait.offsets = new Dictionary<string,Offset>();
                var p = trait.Shift(body) ?? new Offset();
                p.x = Mathf.Clamp(p.x + dx, -256, 256);
                p.y = Mathf.Clamp(p.y + dy, -256, 256);
                if (p.x == 0 && p.y == 0) trait.offsets.Remove(body);
                else trait.offsets[body] = p;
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
            int count = trait.rows * trait.columns;
            SetCell((trait.Cell(CurrentAnimal.Body) + 1 + step + count+1) % (count+1) - 1);
        }

        void SetCell(int cell)
        {
            string body = CurrentAnimal.Body;
            if (cell < 0)
            {
                if (trait.frames.ContainsKey("*"))
                {
                    foreach (var frame in animalFrames)
                        if (!trait.frames.ContainsKey(frame.Body)) trait.frames[frame.Body] = trait.frames["*"];
                    trait.frames.Remove("*");
                }
                if (trait.frames.Count <= 1) { packNote.text = "Keep at least one frame visible."; return; }
                trait.frames.Remove(body);
            }
            else trait.frames[body] = cell;
            AnimalChange();
            DrawAnimal();
        }

        void PickCell()
        {
            PauseAnimal();
            if (!animalTexture) RefreshAnimalPng();
            if (animalTexture) CellPage(Math.Max(0, trait.Cell(CurrentAnimal.Body)) / 32);
        }

        void CellPage(int page)
        {
            int selected = trait.Cell(CurrentAnimal.Body);
            int total = trait.columns * trait.rows;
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
                float scale = Mathf.Min(63f / trait.width, 38f / trait.height);
                var art = Box(cell.transform, "Cell", 0, 6, trait.width * scale, trait.height * scale)
                    .gameObject.AddComponent<RawImage>();
                art.texture = animalTexture;
                art.uvRect = new Rect((float)(i % trait.columns)/trait.columns,
                    (float)(trait.rows-1-i/trait.columns)/trait.rows, 1f/trait.columns, 1f/trait.rows);
                art.raycastTarget = false;
            }
            if (page > 0) Key(fileCard, "Previous", -236, -136, 122, 26, cream, () => CellPage(page-1));
            if (total > (page+1)*32) Key(fileCard, "Next", 236, -136, 122, 26, cream, () => CellPage(page+1));
            Key(fileCard, "Hide on this pose", -82, -136, 158, 26, rose, () => {
                SetCell(-1);
                if (trait.Cell(CurrentAnimal.Body) < 0) AnimalDesk();
            });
            Key(fileCard, "Cancel", 82, -136, 144, 26, cream, AnimalDesk);
            packNote.text = "Poses that share this body sprite use the same artwork and offset.";
        }

        void ArtTab()
        {
            cellLabel = shiftLabel = null;
            if (trait.texture == null)
            {
                Text(fileCard, "Add your artwork", 163, 53, 301, 20);
                var body = CurrentAnimal.layers[0];
                if (body) Text(fileCard, "Body size   " + body.rect.width + " x " + body.rect.height + " pixels", 163, 17, 305, 17);
                Text(fileCard, "Use one image or a sheet of frames.", 163, -12, 306, 16);
                Key(fileCard, "Choose PNG", 163, -58, 249, 31, gold, ChooseAnimalPng);
                Key(fileCard, "Export guides", 163, -102, 249, 29, cream, AnimalGuides);
                return;
            }
            Text(fileCard, trait.texture, 164, 87, 297, 17);
            Key(fileCard, "Change PNG", 84, 57, 144, 25, cream, ChooseAnimalPng);
            Key(fileCard, "Sheet layout", 242, 57, 144, 25, cream, () => AnimalGrid(animals.Source(trait.texture)));
            poseLabel = Text(fileCard, "Select a cell for this pose", 164, 24, 304, 15);
            Key(fileCard, "<", 41, -3, 54, 25, cream, () => AssignCell(-1));
            cellLabel = Caption(Key(fileCard, "Choose cell", 164, -3, 174, 25, cream, PickCell));
            Key(fileCard, ">", 286, -3, 54, 25, cream, () => AssignCell(1));
            Text(fileCard, "Move artwork", 164, -35, 300, 16);
            Key(fileCard, "All poses", 85, -61, 145, 25, frameOnly ? cream : gold, () => { frameOnly = false; AnimalDesk(); });
            Key(fileCard, "This pose", 242, -61, 145, 25, frameOnly ? gold : cream, () => { frameOnly = true; AnimalDesk(); });
            shiftLabel = Text(fileCard, "", 164, -94, 291, 17);
            Key(fileCard, "X -", 46, -127, 66, 27, rose, () => MoveAnimal(-1,0));
            Key(fileCard, "X +", 124, -127, 66, 27, rose, () => MoveAnimal(1,0));
            Key(fileCard, "Y -", 202, -127, 66, 27, rose, () => MoveAnimal(0,-1));
            Key(fileCard, "Y +", 280, -127, 66, 27, rose, () => MoveAnimal(0,1));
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
            int cols = same ? trait.columns : w % bw == 0 && h % bh == 0 ? w / bw : 1;
            int rows = same ? trait.rows : w % bw == 0 && h % bh == 0 ? h / bh : 1;
            var grid = new GuideGrid(trait.species, animalFrames);
            if (!same && w == grid.width * grid.cols && h == grid.height * grid.rows)
            {
                cols = grid.cols;
                rows = grid.rows;
            }
            var across = Field("Columns", 70, cols.ToString());
            var down = Field("Rows", 32, rows.ToString());
            Text(fileCard, "One image uses 1 column and 1 row. Cells start at the top left.", 0, -9, 600, 17);
            Text(fileCard, "Four cells use front, back, right, left. Adjust individual poses on the Artwork tab.", 0, -40, 596, 16);
            var size = Text(fileCard, "", 0, -80, 567, 16);
            Action dimensions = () => {
                int c, r;
                size.text = int.TryParse(across.text, out c) && int.TryParse(down.text, out r) && c > 0 && r > 0 &&
                    w%c == 0 && h%r == 0 ? "Each cell is " + w/c + " x " + h/r + " pixels." : "Choose a grid that divides evenly into the image.";
            };
            across.onValueChanged.AddListener(_ => dimensions());
            down.onValueChanged.AddListener(_ => dimensions());
            dimensions();
            Key(fileCard, "Cancel", -139, -129, 230, 28, rose, AnimalDesk);
            Key(fileCard, "Apply layout", 139, -129, 230, 28, gold, () => {
                try
                {
                    int c, r;
                    if (!int.TryParse(across.text, out c) || !int.TryParse(down.text, out r) ||
                        c < 1 || c > 64 || r < 1 || r > 64 || w%c != 0 || h%r != 0 ||
                        w/c > 256 || h/r > 256 || w > 2048 || h > 2048 || w < c || h < r)
                        throw new IOException("Use an even grid up to 64 x 64, cells up to 256 px and a PNG up to 2048 x 2048.");
                    string name = animals.Import(png);
                    var next = SheetFile.Open(png, new Cosmetic { width = w/c, height = h/r }, c, r, true).Decode(false);
                    ReleaseAnimalSheet();
                    animalTexture = next;
                    if (trait.frames == null || c != trait.columns || r != trait.rows)
                        trait.frames = AnimalMapping(c*r, trait.species, animalFrames);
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

        static Dictionary<string,int> AnimalMapping(int count, string species, List<AnimalFrame> frames)
        {
            var map = new Dictionary<string,int>();
            if (count == 1) { map["*"] = 0; return map; }
            var used = new HashSet<int>();
            foreach (var f in frames.OrderBy(f => f.action == "Rest"))
            {
                if (map.ContainsKey(f.Body)) continue;
                if (count == 4)
                {
                    map[f.Body] = Array.IndexOf(labels, f.direction) - 1;
                    continue;
                }
                int n;
                if (!int.TryParse(f.Body.Substring(f.Body.LastIndexOf('_')+1), out n) || n < 0 || n >= count || used.Contains(n))
                    n = Enumerable.Range(0,count).FirstOrDefault(i => !used.Contains(i));
                if (species == "Rabbit" && f.action == "Rest" && count >= 26)
                    n = f.Body.EndsWith("_0") ? 24 : 25;
                map[f.Body] = n;
                used.Add(n);
            }
            return map;
        }

        void ColorTab()
        {
            var choices = new List<string> { "body", "back", "legs", "eyes" };
            if (!new[] { "Frog", "Fish", "Duck", "Goose" }.Contains(trait.species)) choices.Add("ears");
            Label(fileCard, "Body part", 15, 79, 97, 17);
            var parts = choices.Select(s => char.ToUpperInvariant(s[0]) + s.Substring(1)).ToArray();
            int selection = choices.IndexOf(trait.part);
            var part = Key(fileCard, parts[selection], 213, 79, 199, 26, cream, () =>
                ListAt(fileCard, 209, 79, 206, parts, selection, i => {
                    trait.part = choices[i];
                    trait.slot = "color." + trait.part;
                    AnimalChange();
                    AnimalDesk();
                }));
            Arrow(part.transform, 83, 0, 0);
            var swatch = Fill(fileCard, 54, 33, 77, 33, paper);
            Color chosen;
            ColorUtility.TryParseHtmlString(trait.color, out chosen);
            swatch.color = chosen;
            var hex = Input("Hex", trait.color, 212, 33, 198, 7);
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
                swatch.color = chosen;
                hex.text = trait.color;
                syncing = false;
                DrawAnimal();
            };
            for (int i = 0; i < 3; i++)
            {
                int n = i, y = -12-i*34;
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
                    trait.color = "#" + ColorUtility.ToHtmlStringRGB(chosen);
                    swatch.color = chosen;
                    hex.text = trait.color;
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
                { hex.text = trait.color; packNote.text = "Enter six hex digits, like #A893F1."; return; }
                chosen = pick;
                trait.color = s.ToUpperInvariant();
                AnimalChange();
                sync();
            });
            sync();
            Text(fileCard, "Drag the sliders or enter a hex color.", 161, -128, 300, 16);
        }
    }
}
