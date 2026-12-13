using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Keyboard = UnityEngine.InputSystem.Keyboard;

namespace Sniccup.Wardrobe
{
    [BepInPlugin("sniccup.llama.wardrobe.editor", "Wardrobe API Editor", "1.0.0")]
    [BepInDependency(Wardrobe.Guid)]
    [BepInProcess("Wish Upon A Llama.exe")]
    public sealed partial class Editor : BaseUnityPlugin
    {
        RectTransform canvas, sign, panel, overlay;
        Image frame, button;
        TMP_Text font, status, title, offsetX, offsetY, fileName;
        readonly Image[] cards = new Image[4];
        readonly TMP_Text[] viewNames = new TMP_Text[4];
        readonly Image[] tabs = new Image[5];
        readonly Image[,] layers = new Image[4, 10];
        readonly Sprite[,] sprites = new Sprite[6, 48];

        int pose, frameNumber;
        float tick;
        bool playing;
        TMP_Text playLabel, frameLabel;
        Button save, previous, nextItem, reset, reload, itemList;
        readonly List<Button> adjustments = new List<Button>();
        readonly Image[] modes = new Image[4];
        Vector2 lastSize;
        float zoom;
        Vector2 center;
        static readonly string[] parts = { "New Player (1)", "Eyewhite", "Eyes (1)", "Sweatpants clone", "t shirt", "Straight Hair", "" };
        static readonly int[] layerFor = { 5, 4, 3, 6 };
        static readonly string[] labels = { "All views", "Front", "Back", "Right", "Left" };
        static readonly Color[] tint = {
            new Color32(249,200,163,255), Color.white, new Color32(72,52,55,255),
            new Color32(104,141,195,255), new Color32(151,197,150,255), new Color32(142,85,56,255), Color.white
        };
        PackFile file;
        Cosmetic item;
        Piece preview;
        int index, view;
        bool dirty;
        bool? previousHighlight;
        ArrowButtonSet menuInput;
        Button launcher;

        void Start()
        {
            recent = Config.Bind("Editor", "LastPack", "", "Last working pack opened in the editor.");
            SceneManager.sceneLoaded += Loaded;
            if (SceneManager.GetActiveScene().name == "MainMenu") StartCoroutine(Attach());
        }

        void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "MainMenu") StartCoroutine(Attach());
            else if (mode == LoadSceneMode.Single) Clear();
        }

        void Clear()
        {
            HideFiles();
            edits.Clear();
            saved = null;
            CancelCheck();
            artworkHash = null;
            if (scan != null) StopCoroutine(scan);
            scan = null;
            messages.Clear();
            typing = null;
            beforeTyping = null;
            if (previousHighlight.HasValue)
            {
                HoverArrow.Suppressed = previousHighlight.Value;
                previousHighlight = null;
            }
            if (preview != null) preview.Dispose();
            preview = null;
            file = null;
            item = null;
            dirty = false;
            Array.Clear(sprites, 0, sprites.Length);
            ClearFit();
            ClearTools();
            expanded = false;
            adjustments.Clear();
        }

        void OnDisable()
        {
            if (!overlay) return;
            RestoreMenu();
            Destroy(overlay.gameObject);
            overlay = null;
            Clear();
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= Loaded;
            Clear();
        }

        IEnumerator Attach()
        {
            yield return new WaitForSecondsRealtime(.6f);
            var menu = GameObject.Find("Canvas");
            if (!menu) yield break;
            canvas = menu.transform as RectTransform;
            sign = canvas.Find("Sign") as RectTransform;
            if (!sign || sign.Find("Wardrobe Editor")) yield break;
            var notice = canvas.Find("Notification Background/Notification");
            var settings = sign.Find("Setting") as RectTransform;
            if (!notice || !settings) yield break;
            frame = notice.GetComponent<Image>();
            button = notice.Find("Cancel").GetComponent<Image>();
            font = notice.Find("Text").GetComponent<TMP_Text>();
            var original = settings.GetComponentInChildren<TMP_Text>(true);
            var launch = Button(sign, "Wardrobe Editor", 0, 0, settings.rect.width, Open);
            launcher = launch.GetComponent<Button>();
            var rect = launch.rectTransform;
            rect.anchorMin = settings.anchorMin;
            rect.anchorMax = settings.anchorMax;
            rect.pivot = settings.pivot;
            rect.sizeDelta = settings.sizeDelta;
            rect.localScale = settings.localScale;
            Copy(launch, settings.GetComponent<Image>());
            var caption = launch.GetComponentInChildren<TMP_Text>();
            caption.font = original.font;
            caption.fontSharedMaterial = original.fontSharedMaterial;
            caption.fontStyle = original.fontStyle | FontStyles.Bold;
            caption.fontSizeMax = caption.fontSize = original.fontSize;
            caption.color = original.color;
            caption.rectTransform.sizeDelta = settings.sizeDelta;
            var quit = sign.Find("Quit");
            var rows = new[] { sign.Find("Load"), settings, sign.Find("Mods"), rect, sign.Find("Wishlist"), sign.Find("Bug"), quit }.Where(r => r).ToArray();
            var start = rows[0].localPosition;
            // same spacing with or without Essentials
            var step = (quit.localPosition - start) / 5f;
            if (rows.Length > 6) start -= step * .32f;
            for (int i = 0; i < rows.Length; i++) rows[i].localPosition = start + step * i;
            var arrows = sign.GetComponent<ArrowButtonSet>();
            if (!arrows) yield break;
            foreach (var list in new[] { arrows.buttonList, arrows.defaultButtonList })
            {
                if (list == null || list.Contains(launcher)) continue;
                int i = list.IndexOf(sign.Find("Wishlist").GetComponent<Button>());
                if (i >= 0) list.Insert(i, launcher);
            }
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        static void Copy(Image dst, Image src)
        {
            dst.sprite = src.sprite;
            dst.type = src.type;
            dst.color = src.color;
            dst.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier;
        }

        TMP_Text Text(Transform parent, string value, float x, float y, float w, int size)
        {
            var label = Box(parent, "Label", x, y, w, size + 7).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font.font;
            label.fontSharedMaterial = font.fontSharedMaterial;
            label.color = font.color;
            label.richText = false;
            label.fontSizeMax = label.fontSize = size;
            label.fontSizeMin = 12;
            label.enableAutoSizing = true;
            label.alignment = TextAlignmentOptions.Center;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        Image Button(Transform parent, string name, float x, float y, float width, Action click)
        {
            var row = Box(parent, name, x, y, width, 29);
            var bg = row.gameObject.AddComponent<Image>();
            Copy(bg, button);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => click());
            Text(row, name, 0, 0, width - 6, 18);
            return bg;
        }

        void OffsetButton(string label, int x, int dx, int dy)
        {
            var arrow = Button(offsetRow, label, x, 0, 34, () => Move(dx, dy));
            adjustments.Add(arrow.GetComponent<Button>());
        }

        void Open()
        {
            if (overlay) return;
            menuInput = sign.GetComponent<ArrowButtonSet>();
            if (menuInput && menuInput.update) menuInput.Unsubscribe();
            previousHighlight = HoverArrow.Suppressed;
            HoverArrow.Suppressed = true;
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events) events.SetSelectedGameObject(null);
            sign.gameObject.SetActive(false);
            overlay = Box(canvas, "Wardrobe editor", 0, 0, canvas.rect.width, canvas.rect.height);
            overlay.gameObject.AddComponent<Image>().color = new Color(.09f, .10f, .19f, .67f);
            panel = Box(overlay, "Fitting room", 0, 0, 714, 440);
            Copy(panel.gameObject.AddComponent<Image>(), frame);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.sizeDelta = Vector2.zero;
            Resize();
            Button(panel, "File", -251, 164, 76, FileMenu);
            undo = Button(panel, "Undo", -169, 164, 76, () => History(-1)).GetComponent<Button>();
            redo = Button(panel, "Redo", -87, 164, 76, () => History(1)).GetComponent<Button>();
            Text(panel, "Wardrobe Editor", 37, 165, 156, 21);
            shopButton = Button(panel, "Shop", 162, 164, 80, OpenShop).GetComponent<Button>();
            Button(panel, "Close", 249, 164, 80, Close);
            itemList = Button(panel, "Items", -121, 135, 225, PickItem).GetComponent<Button>();
            title = itemList.GetComponentInChildren<TMP_Text>();
            fileName = Text(panel, "", 117, 135, 233, 15);
            previous = Button(panel, "<", -264, 135, 48, () => Cycle(-1)).GetComponent<Button>();
            nextItem = Button(panel, ">", 264, 135, 48, () => Cycle(1)).GetComponent<Button>();
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                var area = Box(panel, labels[i + 1], -216 + 144 * i, 28, 136, 126);
                cards[i] = area.gameObject.AddComponent<Image>();
                Copy(cards[i], button);
                var b = area.gameObject.AddComponent<Button>();
                b.targetGraphic = cards[i];
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => Face(n + 1));
                area.gameObject.AddComponent<RectMask2D>();
                for (int j = 0; j < 10; j++)
                {
                    var image = Box(area, "Layer", 0, 0, 0, 0).gameObject.AddComponent<Image>();
                    image.raycastTarget = false;
                    layers[i, j] = image;
                }
            }
            timeline = Box(panel, "Timeline", 0, 0, 580, 0);
            offsetRow = Box(panel, "Adjustment tools", 0, -114, 580, 0);
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                tabs[i + 1] = Button(timeline, labels[i + 1], -216 + 144 * i, -50, 136, () => Face(n + 1));
                viewNames[i] = tabs[i + 1].GetComponentInChildren<TMP_Text>();
                tabs[i + 1].rectTransform.sizeDelta = new Vector2(136, 24);
                modes[i] = Button(timeline, Motion.names[i], -254 + 75 * i, -81, 70, () => ChangePose(n));
            }
            playLabel = Button(timeline, "Play", 55, -81, 78, Toggle).GetComponentInChildren<TMP_Text>();
            Button(timeline, "<<", 120, -81, 40, () => Step(-1));
            frameLabel = Text(timeline, "", 194, -81, 104, 16);
            Button(timeline, ">>", 268, -81, 40, () => Step(1));
            adjustments.Clear();
            OffsetButton("X -", -15, -1, 0);
            offsetX = Text(offsetRow, "", 26, 0, 45, 18);
            OffsetButton("X +", 67, 1, 0);
            OffsetButton("Y -", 107, 0, -1);
            offsetY = Text(offsetRow, "", 148, 0, 45, 18);
            OffsetButton("Y +", 189, 0, 1);
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                scopes[i] = Button(offsetRow, scopeNames[i], -258 + i * 63, 0, 59, () => Scope(n));
            }
            tabs[0] = scopes[0];
            status = Text(panel, "", 0, -139, 576, 15);
            offsetButton = Button(panel, "Offsets", -245, -166, 90, ToggleOffsets);
            reset = Button(offsetRow, "Reset", 250, 0, 75, ResetView).GetComponent<Button>();
            reload = Button(panel, "Reload", -147, -166, 90, Reload).GetComponent<Button>();
            layerPage = Button(panel, "Layers", -49, -166, 90, ShowLayers);
            unlockButton = Button(panel, "Unlocks", 49, -166, 90, OpenUnlocks).GetComponent<Button>();
            Button(panel, "Validate", 147, -166, 90, ValidatePack);
            save = Button(panel, "Save", 245, -166, 90, Save).GetComponent<Button>();
            MakeTools();
            SetupFit();
            playing = false;
            Select(0);
            ChangePose(0);
            FileMenu();
        }

        void ConfirmDiscard(string action, Action proceed, bool conflict = false)
        {
            if (!dirty) { proceed(); return; }
            FileCard("Unsaved changes");
            Text(fileCard, item.name, 0, 70, 520, 23);
            Text(fileCard, conflict ? "The pack changed outside the editor. Discard your edits?" : "Save your changes before you " + action + "?", 0, 16, 550, 20);
            if (!conflict)
                Button(fileCard, "Save", 0, -75, 230, () =>
                {
                    HideFiles();
                    Save();
                    if (!dirty) proceed();
                });
            Button(fileCard, "Keep editing", -143, -134, 230, HideFiles);
            Button(fileCard, "Discard", 143, -134, 230, () => { HideFiles(); proceed(); });
        }

        void Close()
        {
            ConfirmDiscard("close the editor", CloseEditor);
        }

        void CloseEditor()
        {
            Destroy(overlay.gameObject);
            overlay = null;
            RestoreMenu();
            Clear();
        }

        void RestoreMenu()
        {
            if (!sign) return;
            sign.gameObject.SetActive(true);
            if (!menuInput || !launcher) return;
            if (!menuInput.update) menuInput.Subscribe();
            int row = menuInput.buttonList.IndexOf(launcher);
            if (row < 0) return;
            menuInput.selectedOption = row;
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events) events.SetSelectedGameObject(launcher.gameObject);
        }

        void Choose()
        {
            ConfirmDiscard("open another pack", ChooseFile);
        }

        void ChooseFile()
        {
            try
            {
                string path = PackFile.Choose(file == null ? null : Path.GetDirectoryName(file.path));
                if (string.IsNullOrEmpty(path)) return;
                HideFiles();
                OpenPath(path);
            }
            catch (Exception ex) { if (filePanel) packNote.text = ex.Message; else status.text = ex.Message; }
        }

        byte[] artworkHash;
        Coroutine focusCheck, formCheck;

        static byte[] Fingerprint(PackFile pack, Cosmetic entry)
        {
            var name = entry.texture;
            if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name || name.Contains(":") ||
                !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Use a PNG beside the manifest.");
            var info = new FileInfo(Path.Combine(Path.GetDirectoryName(pack.path), name));
            if (!info.Exists || info.Length > Wardrobe.maxPng || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Missing or invalid PNG: " + name);
            using (var stream = info.Open(FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var hash = System.Security.Cryptography.SHA256.Create())
                return hash.ComputeHash(stream);
        }

        void CancelCheck()
        {
            if (formCheck != null) StopCoroutine(formCheck);
            formCheck = null;
            if (focusCheck != null) StopCoroutine(focusCheck);
            focusCheck = null;
        }

        void OnApplicationFocus(bool focused)
        {
            CancelCheck();
            if (!focused || !overlay || !isActiveAndEnabled) return;
            if (filePanel && create && create.gameObject.activeInHierarchy && !string.IsNullOrEmpty(artPath))
                formCheck = StartCoroutine(CheckForm(create));
            if (preview != null) focusCheck = StartCoroutine(CheckArtwork(preview));
        }

        void Reload()
        {
            if (file == null) return;
            try
            {
                CancelCheck();
                if (file.Unchanged()) RefreshArtwork(true);
                else ConfirmDiscard("reload the pack", () => OpenPath(file.path), true);
            }
            catch (Exception ex) { status.text = ex.Message; }
        }

        void OpenPath(string path)
        {
            if (file == null) lastPath = path;
            try
            {
                var pack = new PackFile(path);
                int n = file != null && file.path == path ? pack.FindId(item.id) : 0;
                if (n < 0)
                {
                    OpenItem(pack, 0, 1);
                    if (file == pack) status.text = "Previous item removed. Showing " + item.id + ".";
                }
                else OpenItem(pack, n, 1);
            }
            catch (Exception ex) { status.text = ex.Message; }
        }

        void ClearSelection()
        {
            CancelCheck();
            ClearReferences();
            ReleaseSheet(ref maskSheet, masks);
            if (preview != null) preview.Dispose();
            preview = null;
            file = null;
            item = null;
            dirty = false;
            scope = 0;
            edits.Clear();
            saved = null;
            cursor = 0;
            Select(0);
        }

        void PickItem()
        {
            if (file == null || file.items.Count < 2) return;
            FileCard("Choose an item");
            var names = new string[file.items.Count];
            for (int i = 0; i < names.Length; i++)
            {
                var row = file.items[i];
                names[i] = (i + 1) + ".   " + (row["name"] ?? row["id"]) + "    " + row["texture"];
            }
            SearchRows(fileCard, names, i =>
            {
                HideFiles();
                if (i != index) ConfirmDiscard("switch items", () => OpenItem(file, i, 0));
            });
            Button(fileCard, "Back", 0, -149, 206, HideFiles);
        }

        void Cycle(int step)
        {
            if (file == null || file.items.Count < 2) return;
            ConfirmDiscard("switch items", () => OpenItem(file, (index + file.items.Count + step) % file.items.Count, step));
        }

        void OpenItem(PackFile next, int n, int step)
        {
            string warning = null;
            int count = next.items.Count;
            for (int tries = 0; tries < count; tries++, n = (n + count + step) % count)
            {
                if (next == file && n == index) break;
                Piece replacement;
                Cosmetic definition;
                byte[] hash;
                try
                {
                    definition = next.Read(n);
                    hash = Fingerprint(next, definition);
                    replacement = next.Preview(n, definition);
                }
                catch (Exception ex)
                {
                    if (step == 0)
                    {
                        SheetForm(next, n);
                        return;
                    }
                    if (warning == null) warning = "Entry " + (n + 1) + ": " + ex.Message;
                    continue;
                }
                bool same = item != null && next.path == file.path && definition.id == item.id;
                int tab = same ? view : 0;
                if (preview != null) preview.Dispose();
                ReleaseSheet(ref maskSheet, masks);
                if (next != file || n != index)
                {
                    pan = Vector2.zero;
                    ClearReferences();
                    colorIndex[2] = 0;
                    dye = Color.white;
                }
                CancelCheck();
                artworkHash = hash;
                bool opening = file != next;
                file = next;
                preview = replacement;
                item = definition;
                index = n;
                if (item.views == null) item.views = new Dictionary<string, Offset>();
                foreach (var key in Piece.facing) if (!item.views.ContainsKey(key)) item.views[key] = new Offset();
                InitOffsets();
                if (!same) scope = 0;
                else if (item.layout != "animated" && scope > 1) scope = tab > 0 ? 1 : 0;
                StartHistory();
                Select(tab);
                if (opening) RememberPack();
                var shop = Rules.ShopProblem(item);
                if (shop != null) status.text = shop;
                else if (warning != null) status.text = warning + "   File > Artwork to fix it.";
                return;
            }
            status.text = warning ?? "No items to preview.";
            if (next != file && warning != null && count > 0) SheetForm(next, 0);
        }

        void Save()
        {
            if (file == null || !dirty) return;
            try
            {
                file.Save(index, item);
                Remember();
                Select(view);
                status.text = item.shop != null && !preview.icon ? "Draft saved. Draw the first frame before exporting to a shop." :
                    installed ? "Saved. Restart the game to reload installed packs." : "Saved   " + item.name;
            }
            catch (Exception ex) { status.text = ex.Message; }
        }

        void Update()
        {
            if (!overlay) return;
            // the logo fade can subscribe the sign again
            if (menuInput && menuInput.update) menuInput.Unsubscribe();
            if (lastSize != canvas.rect.size) Resize();
            // let the field have the first Escape
            if ((filePanel || shopPanel) && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (leftField == Time.frameCount) return;
                if (typing && typing.isFocused)
                {
                    var field = typing;
                    field.text = beforeTyping;
                    field.DeactivateInputField();
                    var events = UnityEngine.EventSystems.EventSystem.current;
                    if (events && events.currentSelectedGameObject == field.gameObject) events.SetSelectedGameObject(null);
                    return;
                }
            }
            if (filePanel)
            {
                if (fileCard.name == "Files" && Keyboard.current != null && Keyboard.current.ctrlKey.isPressed &&
                    Keyboard.current.sKey.wasPressedThisFrame)
                {
                    HideFiles();
                    Save();
                    return;
                }
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame ||
                    UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonEast.wasPressedThisFrame)
                {
                    if (picker) ClosePicker();
                    else if (file == null && fileCard.name == "Welcome") CloseEditor();
                    else BackToPack();
                }
                return;
            }
            if (shopPanel)
            {
                var controller = UnityEngine.InputSystem.Gamepad.current;
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame ||
                    controller != null && controller.buttonEast.wasPressedThisFrame) FinishShop(false);
                else if (Keyboard.current != null && !priceField.isFocused)
                {
                    var keys = Keyboard.current;
                    if (keys.leftArrowKey.wasPressedThisFrame) Nudge(-1, 0);
                    else if (keys.rightArrowKey.wasPressedThisFrame) Nudge(1, 0);
                    else if (keys.upArrowKey.wasPressedThisFrame) Nudge(0, 1);
                    else if (keys.downArrowKey.wasPressedThisFrame) Nudge(0, -1);
                }
                return;
            }
            if (report)
            {
                var gamepad = UnityEngine.InputSystem.Gamepad.current;
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame ||
                    gamepad != null && gamepad.buttonEast.wasPressedThisFrame) HideReport();
                return;
            }
            ReadZoom();
            if (playing)
            {
                tick = Mathf.Repeat(tick + Time.unscaledDeltaTime * 60, Motion.ticks[pose][Motion.count[pose]]);
                int current = Motion.Frame(pose, tick);
                if (current != frameNumber) { frameNumber = current; Render(); }
            }
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null && pad.buttonEast.wasPressedThisFrame) { Close(); return; }
            if (Keyboard.current == null) return;
            var k = Keyboard.current;
            if (k.escapeKey.wasPressedThisFrame && showOptions) ShowLayers();
            else if (k.escapeKey.wasPressedThisFrame) Close();
            else if (k.spaceKey.wasPressedThisFrame) Toggle();
            else if (k.pageUpKey.wasPressedThisFrame) Cycle(-1);
            else if (k.pageDownKey.wasPressedThisFrame) Cycle(1);
            else if (k.commaKey.wasPressedThisFrame) Step(-1);
            else if (k.periodKey.wasPressedThisFrame) Step(1);
            else if (k.ctrlKey.isPressed && k.zKey.wasPressedThisFrame) History(k.shiftKey.isPressed ? 1 : -1);
            else if (k.ctrlKey.isPressed && k.yKey.wasPressedThisFrame) History(1);
            else if (k.ctrlKey.isPressed && k.rKey.wasPressedThisFrame) Reload();
            else if (k.ctrlKey.isPressed && k.sKey.wasPressedThisFrame) Save();
            else if (showOptions) return;
            else if (k.leftArrowKey.wasPressedThisFrame) Move(-1, 0);
            else if (k.rightArrowKey.wasPressedThisFrame) Move(1, 0);
            else if (k.upArrowKey.wasPressedThisFrame) Move(0, 1);
            else if (k.downArrowKey.wasPressedThisFrame) Move(0, -1);
        }

        void Resize()
        {
            lastSize = canvas.rect.size;
            panel.localScale = Vector3.one * Mathf.Min(1, lastSize.x / 728, lastSize.y / 448);
            if (fileCard) fileCard.localScale = panel.localScale;
            if (shopPanel) shopPanel.localScale = panel.localScale;
            if (reportCard) reportCard.localScale = panel.localScale;
        }

        void ChangePose(int n)
        {
            pose = n;
            tick = frameNumber = 0;
            for (int i = 0; i < 4; i++)
                modes[i].color = i == pose ? new Color(1, .83f, .48f) : Color.white;
            Select(view);
        }

        void Toggle()
        {
            playing = !playing;
            playLabel.text = playing ? "Pause" : "Play";
            if (scope == 3) Select(view);
            else Render();
        }

        void Step(int by)
        {
            if (playing) Toggle();
            int length = Motion.count[pose];
            frameNumber = (frameNumber + by + length) % length;
            tick = Motion.ticks[pose][frameNumber];
            Select(view);
        }

        void Select(int n)
        {
            view = n;
            bool ready = item != null;
            bool multiple = ready && file.items.Count > 1;
            itemList.interactable = multiple;
            itemList.image.enabled = multiple;
            title.text = ready ? item.name + (dirty ? " *" : "") + (multiple ? "   >" : "") : "File > Create New Pack";
            previous.gameObject.SetActive(multiple);
            nextItem.gameObject.SetActive(multiple);
            fileName.text = ready ? (multiple ? (index + 1) + " / " + file.items.Count + "    " : "") + (installed ? "Installed   " : Path.GetFileName(Path.GetDirectoryName(file.path)) + "/") + item.texture : "";
            var v = ActiveOffset();
            int x = !ready ? 0 : v == null ? item.x : v.x;
            int y = !ready ? 0 : v == null ? item.y : v.y;
            LayoutTools();
            status.text = ready ? Hint() : "Choose File to get started.";
            offsetX.text = "X   " + x;
            offsetY.text = "Y   " + y;
            save.interactable = dirty;
            undo.interactable = cursor > 0 && ready;
            redo.interactable = ready && cursor + 1 < edits.Count;
            shopButton.interactable = ready;
            unlockButton.interactable = ready;
            unlockButton.image.color = ready && item.unlock != null ? activeColor : Color.white;
            reset.interactable = !showOptions && !(scope == 3 && playing) && (x != 0 || y != 0);
            previous.interactable = nextItem.interactable = ready && file.items.Count > 1;
            reload.interactable = ready;
            foreach (var control in adjustments) control.interactable = ready;
            for (int i = 0; i < 4; i++)
            {
                scopes[i].color = i == scope ? activeColor : Color.white;
                scopes[i].GetComponent<Button>().interactable = ready && (i < 2 || item.layout == "animated");
                tabs[i + 1].color = i + 1 == n ? activeColor : Color.white;
                cards[i].color = n == 0 || n == i + 1 ? new Color(1, .96f, .80f) : new Color(.93f, .88f, .89f);
                trails[i].SetAsLastSibling();
                SetOrder(i);
            }
            UpdateFit();
            Vector2 min = new Vector2(-17, -1), max = new Vector2(17, 33);
            if (ready) FitBounds(preview, ref min, ref max);
            foreach (var other in references)
                if (other != null && !Replaced(other)) FitBounds(other, ref min, ref max);
            center = (min + max) * .5f;
            zoom = Mathf.Min(4.5f, 126 / (max.x - min.x), (cards[0].rectTransform.sizeDelta.y - 8) / (max.y - min.y));
            Render();
        }

        void Render()
        {
            bool showFigure = mannequin && !showOptions;
            figureToggle.interactable = !showOptions;
            mannequinButton.color = showFigure ? activeColor : Color.white;
            panHint.text = magnification == 0 ? "Scroll to zoom" : "Right-drag to pan";
            if (scope == 3 && playing && expanded)
            {
                var frameOffset = ActiveOffset();
                offsetX.text = "X   " + frameOffset.x;
                offsetY.text = "Y   " + frameOffset.y;
            }
            zoomLabel.text = amounts[magnification];
            less.interactable = magnification > 0;
            more.interactable = magnification < scales.Length - 1;
            frameLabel.text = (frameNumber + 1) + "/" + Motion.count[pose] +
                (view != 0 && item != null && item.layout == "animated" ? "  #" + Motion.Cell(pose, view - 1, frameNumber) : "");
            for (int i = 0; i < 4; i++)
            {
                int cell = Motion.Cell(pose, i, frameNumber);
                viewNames[i].text = item != null && item.layout == "animated" && !playing ?
                    labels[i + 1] + "  #" + Piece.numbers[cell] : labels[i + 1];
                for (int j = 0; j < 10; j++)
                {
                    var img = layers[i, j];
                    Piece piece = ForLayer(j);
                    Sprite sprite = piece != null ? piece.frames[piece.frames.Length == 4 ? i : cell] :
                        j < 6 ? sprites[j, cell] ?? sprites[j, i * 7] : null;
                    if (showFigure)
                        sprite = j == 0 ? figures[cell] : piece == preview && preview != null ? sprite : null;
                    img.enabled = sprite != null;
                    if (!sprite) continue;
                    img.sprite = sprite;
                    img.color = piece == null ? (showFigure ? Color.white : colors[j]) : piece.definition.dyeable &&
                        (piece == preview || item.dyeable && piece.slot == 3 && preview.slot == 3) ? dye : Color.white;
                    Vector2 shift = piece != null ? Piece.Shift(piece.definition, piece.slot, i, cell) : Vector2.zero;
                    Place(img, shift);
                }
            }
            DrawOnions();
        }
    }
}
