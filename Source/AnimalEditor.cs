using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Gamepad = UnityEngine.InputSystem.Gamepad;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        AnimalFiles animals;
        int animalIndex, animalTab;
        Trait trait { get { return animals.pack.traits[animalIndex]; } }
        Action animalBack;
        Button animalSelect, animalUndo, animalRedo, animalSave;
        TMP_Text animalTitle;
        bool animalDesk, pendingColor;

        void RememberAnimals()
        {
            if (InstalledPack(animals.Manifest) || recent.Value == animals.Manifest) return;
            try { recent.Value = animals.Manifest; }
            catch (Exception e) { Logger.LogWarning("Couldn't remember the pack. " + e.Message); }
        }

        void ClearAnimalEditor()
        {
            artStep = 0;
            artTime = 0;
            sheetPage = -1;
            ReleaseAnimalSheet();
            animalFrames = null;
            sequence = null;
            poseUses = null;
            animalSprites = null;
            pendingColor = false;
            animalDesk = false;
            animals = null;
            animalBack = null;
            animalPlaying = false;
        }

        void AnimalCard(string heading, Action back)
        {
            sheetPage = -1;
            animalDesk = false;
            animalPlaying = false;
            animalBack = back;
            HideFiles();
            panel.gameObject.SetActive(false);
            filePanel = Box(overlay, "Animal editor", 0, 0, 0, 0);
            filePanel.anchorMin = Vector2.zero;
            filePanel.anchorMax = Vector2.one;
            fileCard = Board(filePanel, "Animal traits", 708, 438);
            fileCard.localScale = CardScale;
            if (heading != null) Text(fileCard, heading, 0, 171, 516, 23);
            Rule(fileCard, 148, 639);
            Key(fileCard, "X", 302, 171, 28, 23, rose, back);
            packNote = Text(fileCard, "", 0, -175, 628, 16);
        }

        void OpenAnimals(string path)
        {
            try
            {
                var next = new AnimalFiles(path);
                animals = next;
                StartTrait(0);
                RememberAnimals();
            }
            catch (Exception e)
            {
                ClearAnimalEditor();
                BackToPack();
                if (file == null) packNote.text = e.Message;
                else status.text = e.Message;
            }
        }

        void NewAnimal(bool adding)
        {
            Action back = () => { if (adding) AnimalDesk(); else { ClearAnimalEditor(); BackToPack(); } };
            AnimalCard(adding ? "Add to animal pack" : "Create an animal pack", back);
            TMP_InputField name = null, id = null;
            if (!adding)
            {
                name = Field("Pack name", 116, "");
                id = Field("Pack ID", 78, "");
                string generated = "";
                name.onValueChanged.AddListener(s => {
                    if (id.text == generated) id.text = generated = s.Length == 0 ? "" : Slug(s);
                });
            }
            else Text(fileCard, animals.pack.name, 0, 98, 480, 21);
            var title = Field("Name", 40, "");
            string kind = adding ? trait.species : "Rabbit";
            string part = "face", breed = null;
            bool png = false, replace = false, clothing = false;
            Text(fileCard, "Animal", -190, 1, 165, 18);
            Button choose = null, target = null, scope = null;
            Action<string, string> change = (species, layer) => {
                KeepBreed(species, layer, replace ? breed : null, b => {
                    kind = species;
                    part = layer;
                    breed = b;
                    Caption(choose).text = DisplaySpecies(kind);
                    Caption(target).text = PatternLabel(part);
                    Caption(scope).text = b ?? "Any breed";
                });
            };
            choose = Key(fileCard, DisplaySpecies(kind), 81, 1, 374, 28, cream,
                () => PickSpecies(kind, s => {
                    if (s == kind) return;
                    change(s, Wardrobe.GetPatternParts(s).Contains(part) ? part : "face");
                }));
            Arrow(choose.transform, 171, 0, 0);
            var tip = Text(fileCard, "", 0, -81, 595, 17);
            var labelPart = Text(fileCard, "Pattern", -190, -81, 165, 18);
            target = Key(fileCard, PatternLabel(part), -28, -81, 157, 28, cream, () =>
                PickPattern(kind, part, -81, s => {
                    if (s == part) return;
                    change(kind, s);
                }));
            Arrow(target.transform, 63, 0, 0);
            scope = Key(fileCard, "Any breed", 164, -81, 209, 28, cream, () =>
                PickBreed(kind, part, breed, s => { breed = s; Caption(scope).text = s ?? "Any breed"; }), 16);
            Arrow(scope.transform, 89, 0, 0);
            Caption(scope).rectTransform.sizeDelta = new Vector2(175, 24);
            Button color = null, art = null, swap = null, wear = null;
            Action<int> select = type => {
                png = type == 1;
                replace = type == 2;
                clothing = type == 3;
                Paint(wear, clothing ? gold : cream);
                Paint(color, type == 0 ? gold : cream);
                Paint(art, png ? gold : cream);
                Paint(swap, replace ? gold : cream);
                tip.gameObject.SetActive(!replace);
                tip.text = clothing ? "Add clothing or an accessory that the player can put on an animal." : png ? "Add a new layer, like horns or wings." : "Add a color for one part or a palette for the whole coat.";
                labelPart.gameObject.SetActive(replace);
                target.gameObject.SetActive(replace);
                scope.gameObject.SetActive(replace);
            };
            color = Key(fileCard, "New color", -223, -40, 118, 28, gold, () => select(0));
            art = Key(fileCard, "PNG trait", -90, -40, 127, 28, cream, () => select(1));
            swap = Key(fileCard, "Replace pattern", 64, -40, 159, 28, cream, () => select(2));
            wear = Key(fileCard, "Clothing", 220, -40, 133, 28, cream, () => select(3));
            select(0);
            Key(fileCard, "Cancel", -141, -131, 247, 29, rose, back);
            Key(fileCard, adding ? "Add entry" : "Create pack", 141, -131, 247, 29, gold, () => {
                try
                {
                    string label = title.text.Trim();
                    if (replace && label.Length == 0) label = DisplaySpecies(kind) + " " + PatternLabel(part);
                    if (!Genes.Label(label) || !adding && !Genes.Label(name.text.Trim()))
                        throw new IOException("Use 1 to 36 characters for each name.");
                    var project = adding ? animals : new AnimalFiles(name.text.Trim(), id.text.Trim());
                    var entry = new Trait { name = label, species = kind };
                    if (replace)
                    {
                        entry.replace = part;
                        entry.breed = breed;
                    }
                    else if (clothing) entry.clothing = new AnimalClothing();
                    else if (!png)
                    {
                        entry.part = "body";
                        entry.color = "#C59BE0";
                    }
                    AddTrait(project, entry);
                }
                catch (Exception e) { packNote.text = e.Message; }
            });
            packNote.text = adding ? "Save the pack when you're done." : "Your pack will be saved in Documents / Wardrobe Packs.";
        }

        void AddTrait(AnimalFiles project, Trait entry)
        {
            var others = project.pack.traits;
            string id = Slug(entry.name);
            entry.id = id;
            for (int n = 2; others.Any(t => t.id == entry.id); n++) entry.id = id + "-" + n;
            if (entry.Inherited)
            {
                entry.slot = entry.part == null ? entry.id : "color.body";
                entry.value = 10;
                entry.shop = entry.wild = entry.request = 1;
            }
            else if (entry.replace != null && others.Any(t => Patterns.Overlap(t, entry)))
                throw new IOException("This pack already replaces " + Patterns.Target(entry) + ".");
            project.pack.traits = others.Concat(new[] { entry }).ToArray();
            animals = project;
            animals.Mark();
            StartTrait(others.Length);
        }

        static string DisplaySpecies(string s) { return s == "GuineaPig" ? "Guinea Pig" : s; }

        void StartTrait(int i)
        {
            animalIndex = i;
            artStep = 0;
            artTime = 0;
            shadeIndex = colorVariant = 0;
            animalTab = 0;
            testDye = null;
            pairPage = 0;
            animalPose = "Idle";
            facing = trait.replace == null || trait.replace == "face" || trait.replace == "eyes" ? "Front" : "Left";
            sampleColor = 0;
            showOriginal = false;
            animalZoom = 1;
            animalPan = Vector2.zero;
            frameOnly = false;
            LoadAnimalFrames();
            AnimalDesk();
        }

        void AnimalDesk()
        {
            AnimalCard(null, LeaveAnimals);
            if (artStep >= trait.loop) { artStep = 0; artTime = 0; }
            animalDesk = true;
            Key(fileCard, "File", -288, 171, 59, 24, rose, AnimalMenu);
            animalUndo = Key(fileCard, "Undo", -222, 171, 58, 24, cream, () => AnimalHistory(-1));
            animalRedo = Key(fileCard, "Redo", -158, 171, 58, 24, cream, () => AnimalHistory(1));
            animalTitle = Text(fileCard, "", 22, 171, 235, 21);
            animalSave = Key(fileCard, "Save pack", 220, 171, 115, 24, gold, () => SaveAnimals(false));
            var select = animalSelect = Key(fileCard, TraitLabel(trait), -199, 123, 234, 28, cream, () => AnimalList(animalIndex / 7));
            Caption(select).rectTransform.sizeDelta = new Vector2(199, 24);
            Arrow(select.transform, 104, 0, 0);
            Key(fileCard, "+ Add", -44, 123, 64, 28, rose, () => NewAnimal(true));
            var tabs = trait.Inherited ? new[] { trait.part == null ? "Artwork" : "Color", "Details", "Chances", "Pairs" } :
                new[] { "Artwork", trait.clothing == null ? "Pattern" : "Clothing" };
            if (trait.replace != null) ComparePattern();
            for (int i = 0; i < tabs.Length; i++)
            {
                int n = i;
                int x = trait.Inherited ? 44 + 78*i : 55 + 104*i;
                Key(fileCard, tabs[i], x, 123, trait.Inherited ? 74 : 97, 28, n == animalTab ? gold : paper,
                    () => { animalTab = n; AnimalDesk(); }, trait.Inherited ? 15 : 17);
            }
            Fill(fileCard, -1, -23, 2, 278, 0xd9947f);
            AnimalStage();
            if (animalTab == 0)
            {
                if (trait.replace != null && showOriginal) PatternInfo();
                else if (trait.part == null) ArtTab(); else ColorTab();
            }
            else if (trait.replace != null) PatternTab();
            else if (trait.clothing != null) AnimalClothingTab();
            else if (animalTab == 1) AnimalDetails();
            else if (animalTab == 2) Chances();
            else BreedingTab();
            DrawAnimal();
            AnimalStatus();
            if (trait.texture != null && !animalTexture) RefreshAnimalPng();
        }

        void AnimalStatus()
        {
            animalTitle.text = (animals.Dirty ? "* " : "") + animals.pack.name;
            if (InstalledPack(animals.Manifest)) animalTitle.text = "Editing an installed copy";
            animalUndo.interactable = animals.CanMove(-1);
            animalRedo.interactable = animals.CanMove(1);
            animalSave.interactable = animals.Dirty;
            packNote.text = trait.replace != null && showOriginal ? "Viewing the original pattern. Choose Show edit to continue adjusting it." :
                trait.replace != null && trait.texture == null ? "Replacing " + Patterns.Target(trait) + ". Choose a grayscale PNG." :
                trait.part == null && trait.texture == null ? "Choose a PNG on the Artwork tab before saving." :
                animals.Dirty ? "Unsaved changes   /   Ctrl + S to save" :
                trait.loop > 0 ? "Click the Pose or Art arrows. Space plays both." :
                animalTab == 0 && trait.replace != null ? "Choose a pose to check the marking. Space plays or pauses the preview." :
                animalTab == 0 && trait.texture != null ? "Arrow keys move the artwork. Space plays or pauses the preview." :
                "File  >  Open folder to find your pack.";
        }

        void AnimalChange()
        {
            pendingColor = false;
            animals.Mark();
            if (animalDesk) AnimalStatus();
        }

        void AnimalHistory(int delta)
        {
            if (pendingColor) AnimalChange();
            if (!animals.CanMove(delta)) return;
            string id = trait.id;
            string part = trait.replace;
            animals.Move(delta);
            int i = Array.FindIndex(animals.pack.traits, t => t.id == id);
            if (i < 0) StartTrait(Math.Min(animalIndex, animals.pack.traits.Length - 1));
            else
            {
                animalIndex = i;
                shadeIndex = colorVariant = 0;
                showOriginal = false;
                if (part != trait.replace) LoadAnimalFrames(); else ReleaseAnimalSheet();
                AnimalDesk();
            }
        }

        static string TraitLabel(Trait t)
        {
            return t.breed == null ? t.name : t.name + " (" + t.breed + ")";
        }

        void AnimalList(int page)
        {
            AnimalCard("Animal pack", AnimalDesk);
            var all = animals.pack.traits;
            for (int i = page*7; i < all.Length && i < page*7+7; i++)
            {
                int n = i;
                var t = all[n];
                string target = t.clothing != null ? t.clothing.slot + " clothing" : t.replace == null ? t.part ?? "PNG" : PatternLabel(t.replace) + "   /   " + (t.breed ?? "Any breed");
                Key(fileCard, t.name + "   /   " + DisplaySpecies(t.species) + "   /   " + target,
                    0, 116 - 35*(i%7), 514, 29, n == animalIndex ? gold : cream, () => StartTrait(n));
            }
            if (page > 0) Key(fileCard, "Previous", -170, -140, 144, 27, rose, () => AnimalList(page-1));
            Key(fileCard, "Add entry", 0, -140, 144, 27, gold, () => NewAnimal(true));
            if (all.Length > (page+1)*7) Key(fileCard, "Next", 170, -140, 144, 27, rose, () => AnimalList(page+1));
        }

        void AnimalMenu()
        {
            AnimalCard("Animal pack", AnimalDesk);
            Text(fileCard, InstalledPack(animals.Manifest) ? "Editing an installed copy" : animals.pack.name, 0, 113, 505, 22);
            Text(fileCard, animals.folder, 0, 83, 587, 16);
            Key(fileCard, "Save pack", -130, 38, 242, 30, gold, () => SaveAnimals(false, true));
            Key(fileCard, "Export ZIP", 130, 38, 242, 30, gold, () => SaveAnimals(true, true));
            Key(fileCard, "Add entry", -130, -2, 242, 30, cream, () => NewAnimal(true));
            if (Directory.Exists(animals.folder)) FolderButton(animals.folder, 130, -2, 242);
            else Text(fileCard, "Save to create folder", 130, -2, 242, 17);
            Key(fileCard, "Remove entry", -130, -42, 242, 30, rose, RemoveAnimal).interactable = animals.pack.traits.Length > 1;
            Key(fileCard, "Close pack", 130, -42, 242, 30, rose, LeaveAnimals);
            Key(fileCard, "Export guides", 0, -84, 246, 29, cream, AnimalGuides);
            Key(fileCard, "Back", 0, -132, 246, 29, cream, AnimalDesk);
            packNote.text = "Export saves your changes first. The ZIP goes in your pack folder.";
        }

        void RemoveAnimal()
        {
            AnimalCard("Remove " + TraitLabel(trait) + "?", AnimalDesk);
            string full = animals.pack.id + "/" + trait.id;
            var dependent = animals.pack.traits.FirstOrDefault(t => t != trait && t.combinations != null &&
                t.combinations.Any(p => p.first == full || p.second == full || p.first == trait.id || p.second == trait.id));
            if (dependent != null)
            {
                Text(fileCard, "This is a parent trait for " + dependent.name + ".", 0, 34, 583, 19);
                Text(fileCard, "Change or remove its breeding pair first.", 0, -3, 580, 18);
                Key(fileCard, "Back", -126, -92, 231, 28, rose, AnimalDesk);
                Key(fileCard, "Show pairs", 126, -92, 231, 28, gold, () => {
                    StartTrait(Array.IndexOf(animals.pack.traits, dependent));
                    animalTab = 3;
                    AnimalDesk();
                });
                return;
            }
            string note = trait.clothing != null ? "Game saves using this item will lose it. Your PNG stays in the folder." :
                trait.replace != null ? "The original pattern returns. Your PNG stays in the folder." :
                "The PNG stays in the folder. Saves that use this trait will lose it.";
            Text(fileCard, note, 0, 30, 585, 18);
            Key(fileCard, "Cancel", -130, -92, 232, 28, cream, AnimalDesk);
            Key(fileCard, "Remove", 130, -92, 232, 28, rose, () => {
                animals.pack.traits = animals.pack.traits.Where((t,i) => i != animalIndex).ToArray();
                animals.Mark();
                StartTrait(Math.Min(animalIndex, animals.pack.traits.Length - 1));
            });
        }

        bool SaveAnimals(bool zip, bool fromMenu = false)
        {
            try
            {
                if (pendingColor) AnimalChange();
                if (animals.Dirty) animals.Save();
                else if (!zip)
                {
                    animals.Check();
                    packNote.text = "No changes to save.";
                    return true;
                }
                RememberAnimals();
                if (animalDesk) AnimalStatus();
                else if (fromMenu) AnimalMenu();
                packNote.text = zip ? "Exported " + animals.Export() + " in the pack folder." :
                    trait.texture == null ? "Pack saved. File > Open folder shows your files." :
                    "Saved. Edit the PNG in File > Open folder to see changes when you switch back.";
                return true;
            }
            catch (Exception ex) { packNote.text = ex.Message; return false; }
        }

        void LeaveAnimals()
        {
            if (pendingColor) AnimalChange();
            Action close = () => { ClearAnimalEditor(); BackToPack(); };
            if (!animals.Dirty) { close(); return; }
            AnimalCard("Unsaved changes", AnimalDesk);
            Text(fileCard, "Save changes to " + animals.pack.name + " before closing?", 0, 31, 538, 20);
            Key(fileCard, "Keep editing", -192, -81, 176, 28, cream, AnimalDesk);
            Key(fileCard, "Discard", 0, -81, 176, 28, rose, close);
            Key(fileCard, "Save and close", 192, -81, 176, 28, gold, () => { if (SaveAnimals(false)) close(); });
        }

        void AnimalKeys()
        {
            var k = Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (pendingColor && (mouse == null || !mouse.leftButton.isPressed)) AnimalChange();
            if ((k != null && k.escapeKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))
            {
                if (leftField != Time.frameCount) animalBack();
                return;
            }
            if (!animalDesk) return;
            if (k != null && k.ctrlKey.isPressed && k.sKey.wasPressedThisFrame)
            {
                if (typing && typing.isFocused) typing.DeactivateInputField();
                SaveAnimals(false);
                return;
            }
            if (animalPlaying) AnimateAnimal();
            PanAnimal();
            if (k == null || typing && typing.isFocused || leftField == Time.frameCount) return;
            if (k.ctrlKey.isPressed)
            {
                if (k.zKey.wasPressedThisFrame) AnimalHistory(k.shiftKey.isPressed ? 1 : -1);
                else if (k.yKey.wasPressedThisFrame) AnimalHistory(1);
                return;
            }
            if (k.spaceKey.wasPressedThisFrame) PlayAnimal();
            else if (k.commaKey.wasPressedThisFrame || k.periodKey.wasPressedThisFrame)
            {
                int by = k.commaKey.wasPressedThisFrame ? -1 : 1;
                if (trait.loop > 0 && (k.shiftKey.isPressed || sequence.Length == 1)) StepArt(by);
                else StepAnimal(by);
            }
            else if (animalTab == 0 && trait.texture != null && !showOriginal)
            {
                if (k.leftArrowKey.wasPressedThisFrame) MoveAnimal(-1,0);
                else if (k.rightArrowKey.wasPressedThisFrame) MoveAnimal(1,0);
                else if (k.upArrowKey.wasPressedThisFrame) MoveAnimal(0,1);
                else if (k.downArrowKey.wasPressedThisFrame) MoveAnimal(0,-1);
            }
        }

        void TraitName()
        {
            string caption = trait.clothing == null ? "Trait name" : "Item name";
            Label(fileCard, caption, 14, 78, 100, 17);
            var label = Input(caption, trait.name, 213, 78, 204, 36);
            label.onEndEdit.AddListener(s => {
                if (!Genes.Label(s)) { label.text = trait.name; packNote.text = "Enter a name."; return; }
                trait.name = s.Trim();
                AnimalChange();
                Caption(animalSelect).text = TraitLabel(trait);
            });
        }

        void AnimalDetails()
        {
            TraitName();
            Label(fileCard, "Rarity", 14, 39, 98, 17);
            string[] rarities = { "Common", "Uncommon", "Rare", "Epic", "Legendary", "Mystical" };
            Key(fileCard, trait.rarity, 213, 39, 204, 27, cream,
                () => ListAt(fileCard, 207, 39, 201, rarities, Array.IndexOf(rarities, trait.rarity), i => {
                    trait.rarity = rarities[i];
                    AnimalChange();
                    AnimalDesk();
                })).interactable = trait.benchmark == null;
            if (trait.benchmark == null)
                TraitNumber("Base value ($)", 0, trait.value, n => trait.value = (int)n, true);
            else
                Text(fileCard, "Base value    $" + StarValue(), 164, 0, 300, 18);
            if (trait.part == null)
            {
                Label(fileCard, "Slot", 14, -39, 98, 17);
                var slot = Input("Slot", trait.slot, 213, -39, 204, 64);
                slot.onEndEdit.AddListener(s => {
                    s = s.Trim().ToLowerInvariant();
                    if (!Registration.valid.IsMatch(s) || s.EndsWith(".") || s.StartsWith("color."))
                    { slot.text = trait.slot; packNote.text = "Use lowercase letters, digits, hyphens or underscores for the slot."; return; }
                    trait.slot = s;
                    slot.text = s;
                    AnimalChange();
                });
                Text(fileCard, "Only one trait per slot can appear at a time.", 164, -69, 300, 15);
                BalanceButton(-101);
                Text(fileCard, trait.benchmark == null ? "Set your own odds on the Chances tab." : "The game sets value and chances.", 164, -135, 300, 15);
            }
            else
            {
                Text(fileCard, "Replaces the value of the selected part.", 164, -41, 302, 16);
                BalanceButton(-87);
                Text(fileCard, trait.benchmark == null ? "Set your own odds on the Chances tab." : "The game sets value and chances.", 164, -126, 302, 15);
            }
        }

        static int StarValue()
        {
            return LegendaryStar.Ready(true) ? LegendaryStar.Price : 0;
        }

        readonly TMP_Text[] actual = new TMP_Text[6];

        static string Percent(double value)
        {
            return value > 0 && value < .0001 ? "Under 0.0001%" : value.ToString("0.####") + "%";
        }

        void UpdateOdds()
        {
            var table = TraitOdds.Preview(animals.pack, trait);
            actual[0].text = Percent(table.shop.Percent(trait));
            actual[1].text = Percent(table.wild.Percent(trait));
            actual[2].text = Percent(table.mutation.Percent(trait));
            actual[3].text = Percent(table.anyBreed.Percent(trait));
            if (trait.benchmark != null) return;
            actual[4].text = Percent(trait.oneParent);
            actual[5].text = Percent(trait.bothParents);
        }

        void ExplainOdds()
        {
            AnimalCard("How traits roll", AnimalDesk);
            string[] lines = {
                "Base is the chance you enter. Now includes this pack and installed packs.",
                "Shop, wild and new mutations each share " + TraitOdds.EncounterBudget + "% per species. Requests share " + TraitOdds.RequestBudget + "%.",
                "A higher individual chance raises its pool. Larger totals scale to fit.",
                "A 100% slot always rolls separately on animals. Only one trait wins per slot.",
                "Inheritance rolls first. Different traits in the same slot compete.",
                "Neither parent is the chance of a new trait in a free slot.",
                "NPCs ask for one trait at most. Named breeds skip custom colors."
            };
            for (int i = 0; i < lines.Length; i++) Text(fileCard, lines[i], 0, 112-33*i, 616, 17);
            Key(fileCard, "Back", 0, -132, 220, 28, gold, AnimalDesk);
        }

        void BalanceButton(int y)
        {
            bool auto = trait.benchmark != null;
            Key(fileCard, auto ? "Use custom values" : "Match Legendary star", 164, y, 284, 26, auto ? rose : cream, () => {
                if (!auto) trait.rarity = "Mystical";
                trait.benchmark = auto ? null : "legendaryStar";
                AnimalChange();
                AnimalDesk();
            });
        }

        void TraitNumber(string caption, int y, float value, Action<float> set, bool money = false)
        {
            Label(fileCard, caption, 15, y, money ? 173 : 137, 17);
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var field = Input(caption, value.ToString(culture), money ? 250 : 190, y, money ? 113 : 68, 18);
            field.textComponent.alignment = TextAlignmentOptions.Center;
            field.onEndEdit.AddListener(s => {
                float n;
                if (!float.TryParse(s.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, culture, out n)
                    || !(n >= 0 && n <= (money ? 1000 : 100)) || money && n != (int)n)
                {
                    field.text = value.ToString(culture);
                    packNote.text = money ? "Use a whole number from 0 to 1000." : "Enter a percentage from 0 to 100.";
                    return;
                }
                value = n;
                field.text = n.ToString(culture);
                set(n);
                AnimalChange();
                if (!money) UpdateOdds();
                if (!money && trait.shop == 0 && trait.wild == 0 && trait.mutation == 0 && trait.request > 0)
                    packNote.text = "Requests need a way to get the trait. Raise shop, wild or mutation above zero.";
            });
        }

        void Chances()
        {
            Key(fileCard, "How it works", 79, 87, 126, 23, cream, ExplainOdds, 15);
            Text(fileCard, "Base %", 190, 87, 68, 16);
            Text(fileCard, "Now", 273, 87, 82, 16);
            for (int i=0; i<6; i++) actual[i] = Text(fileCard, "", 273, 54-33*i, 82, 16);
            if (trait.benchmark == null)
            {
                TraitNumber("Shop", 54, trait.shop, n => trait.shop = n);
                TraitNumber("Wild", 21, trait.wild, n => trait.wild = n);
                TraitNumber("Neither parent", -12, trait.mutation, n => trait.mutation = n);
                TraitNumber("Adoption request", -45, trait.request, n => trait.request = n);
                TraitNumber("One parent", -78, trait.oneParent, n => trait.oneParent = n);
                TraitNumber("Both parents", -111, trait.bothParents, n => trait.bothParents = n);
                Text(fileCard, "Parent odds assume no competing trait.", 164,-143,304,15);
            }
            else if (LegendaryStar.Ready(true))
            {
                var labels = new[] { "Shop", "Wild", "Neither parent", "Adoption request" };
                var odds = new[] { LegendaryStar.ShopChance, LegendaryStar.ShopChance,
                    LegendaryStar.MutationChance, LegendaryStar.RequestChance };
                for (int i=0; i<4; i++)
                {
                    Label(fileCard, labels[i], 15, 54-i*33, 137, 17);
                    Text(fileCard, Percent(100*odds[i]), 190, 54-i*33, 68, 16);
                }
                Text(fileCard,"Inheritance follows the Legendary star.",164,-81,304,16);
                BalanceButton(-126);
            }
            else
            {
                Text(fileCard,"Legendary star data unavailable.",164,0,300,17);
                BalanceButton(-126);
                return;
            }
            UpdateOdds();
        }
    }
}
