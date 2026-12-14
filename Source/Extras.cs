using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    public sealed partial class Plugin
    {
        static CharacterCreation editing;
        static string[] pendingExtras;
        static AnimalColors palette;
        static Color previewDye;
        static readonly string[] layerNames = { "Wardrobe Glasses", "Wardrobe Earrings", "Wardrobe Hat" };

        static readonly List<ButtonGroup> extraRows = new List<ButtonGroup>();

        static readonly Dictionary<RectTransform, Vector2> rowPositions = new Dictionary<RectTransform, Vector2>();

        static void RemoveRows()
        {
            foreach (var entry in rowPositions)
                if (entry.Key) entry.Key.anchoredPosition = entry.Value;
            rowPositions.Clear();
            if (editing && extraRows.Count > 0)
            {
                foreach (var row in extraRows) editing.buttons.Remove(row);
                if (editing.rowId >= editing.buttons.Count)
                {
                    editing.rowId = Math.Max(0, editing.buttons.Count - 1);
                    editing.buttonId = 0;
                }
            }
            extraRows.Clear();
        }

        static void ClampColumn(CharacterCreation __instance)
        {
            if (__instance != editing || extraRows.Count == 0) return;
            var row = __instance.buttons[__instance.rowId];
            __instance.buttonId = Mathf.Clamp(__instance.buttonId, 0, row.buttons.Count - 1);
        }

        static void EnterGrid(CharacterCreation __instance)
        {
            if (__instance != editing || extraRows.Count == 0) return;
            // name and pronouns jump to the last two rows
            if (__instance.curSection == 0 || __instance.curSection == 1)
                __instance.buttonId = 0;
        }

        static bool LeaveGrid(CharacterCreation __instance)
        {
            // no pronoun field in the changing room
            return __instance != editing || extraRows.Count == 0 || !__instance.clothingShop ||
                __instance.curSection != 4 || __instance.buttonId != 0 || __instance.rowId < __instance.buttons.Count - extraRows.Count;
        }

        void HookExtras()
        {
            hooks.Patch(AccessTools.DeclaredMethod(typeof(CharacterCreation), "ShowButtonSelected"), prefix: Patch("ClampColumn"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(CharacterCreation), "ClickRight"), prefix: Patch("EnterGrid"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(CharacterCreation), "ClickLeft"), prefix: Patch("LeaveGrid"));
            Post(typeof(CharacterCreation), "AppearanceChanged", "CheckExtras");
            Post(typeof(CharacterCreation), "RenderAccessories", "RefreshExtras");
            Post(typeof(CharacterCreation), "OnDisable", "EndExtras");
        }

        static Color AccessoryColor(Player player)
        {
            if (!palette) palette = Array.Find(Resources.FindObjectsOfTypeAll<AnimalColors>(), p => p.name == "AnimalColors");
            if (player && player.appearance != null && palette && palette.colorDictionary.ContainsKey(player.appearance.accessoryColorId))
                return palette.GetColor(player.appearance.accessoryColorId);
            return Color.white;
        }

        static Piece Extra(string key, int index)
        {
            Piece p;
            if (string.IsNullOrEmpty(key) || !Wardrobe.pieces.TryGetValue(key, out p) ||
                p.definition.slot != Rules.extras[index] || !Available(p)) return null;
            return p;
        }

        static void StartExtras(CharacterCreation cc)
        {
            if (!cc.accessoryName || !cc.playerDesign || !cc.playerDesign.accessory) return;
            RemoveRows();
            editing = cc;
            pendingExtras = (string[])outfit.extra.Clone();
            previewDye = AccessoryColor(cc.player);
            var options = new List<string>[] { new List<string>(), new List<string>(), new List<string>() };
            for (int i = 0; i < options.Length; i++)
                foreach (var piece in Registration.categories[i + 4])
                    if (!piece.failed && Available(piece)) options[i].Add(piece.key);
            var selector = cc.accessoryName.transform.parent;
            var old = selector.Find("Wardrobe Slots");
            if (old) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            int slot = Array.FindIndex(options, choices => choices.Count != 0);
            if (slot < 0 || cc.outfitGO && !cc.outfitGO.activeSelf || !selector.gameObject.activeInHierarchy) return;
            var arrows = selector.GetComponentsInChildren<Button>(true);
            if (arrows.Length < 2) return;
            var group = Rect(selector, "Wardrobe Slots", 0, 0, 1);
            if (cc.clothingShop)
            {
                int rowIndex = 0;
                for (int i = 0; i < options.Length; i++)
                    if (options[i].Count > 0)
                        AddRow(cc, group, arrows, options, i, ++rowIndex);
            }
            else
            {
                // make room above Save without moving the name or pronoun fields
                var field = selector.parent;
                var parent = field.parent;
                var hair = parent.Find("HairField") as RectTransform;
                if (hair)
                {
                    float pitch = (hair.anchoredPosition.y - ((RectTransform)field).anchoredPosition.y) / 5;
                    var fields = new[] { "EyesField", "SkinField", "TopsField", "BottomsField", "AccessoryField" };
                    for (int i = 0; i < fields.Length; i++)
                    {
                        var line = parent.Find(fields[i]) as RectTransform;
                        if (!line) continue;
                        rowPositions[line] = line.anchoredPosition;
                        line.anchoredPosition += Vector2.up * (pitch - 33.5f * field.localScale.y) * (i + 1);
                    }
                }
                AddRow(cc, group, arrows, options, slot, 0);
            }
        }

        static void AddRow(CharacterCreation cc, RectTransform group, Button[] arrows, List<string>[] options, int slot, int rowIndex)
        {
            var controls = new ButtonGroup { buttons = new List<Button>() };
            int rowNumber = cc.buttons.Count;
            cc.buttons.Add(controls);
            extraRows.Add(controls);
            bool compact = rowIndex == 0;
            var row = Rect(group, compact ? "More" : Rules.extras[slot], 0, compact ? -33.5f : -43.75f * rowIndex, 1);
            var category = Rect(row, "Slot", -87, 0, 54);
            var sample = cc.accessoryName;
            var label = Caption(category, sample, 0, 54);
            label.alignment = TextAlignmentOptions.Left;
            var name = Caption(row, sample, 9.32f, sample.rectTransform.rect.width);
            bool cycle = compact && Array.FindAll(options, list => list.Count > 0).Length > 1;
            string none;
            if (!Loc.TryGet("item.None.name", out none) && !Loc.TryGet("bodypart.None", out none)) none = "None";
            Action paint = () =>
            {
                if (editing != cc) return;
                label.text = Rules.extras[slot];
                var selected = Extra(pendingExtras[slot], slot);
                name.text = selected == null ? none : selected.Name;
                ExtraImages(cc.playerDesign, pendingExtras, previewDye);
            };
            if (cycle)
            {
                label.rectTransform.sizeDelta = new Vector2(44, 18.5f);
                label.rectTransform.anchoredPosition = Vector2.left * 5;
                label.raycastTarget = true;
                var marker = Rect(category, "Change slot", 21, 0, 9);
                marker.sizeDelta = new Vector2(9, 9);
                var icon = marker.gameObject.AddComponent<Image>();
                var dropdown = cc.pronounInput ? cc.pronounInput.transform.Find("Arrow") : null;
                var chevron = dropdown ? dropdown.GetComponent<Image>() : null;
                if (chevron && chevron.sprite)
                {
                    icon.sprite = chevron.sprite;
                    icon.color = chevron.color;
                }
                else
                {
                    marker.localRotation = Quaternion.Euler(0, 0, -90);
                    var right = Array.Find(arrows, b => b.name.EndsWith("Right"));
                    icon.sprite = (right ? right : arrows[1]).GetComponent<Image>().sprite;
                }
                var button = category.gameObject.AddComponent<Button>();
                button.targetGraphic = icon;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                RegisterControl(cc, controls, button, rowNumber);
                button.onClick.AddListener(() =>
                {
                    if (editing != cc) return;
                    do { slot = (slot + 1) % options.Length; } while (options[slot].Count == 0);
                    paint();
                });
            }
            for (int i = 0; i < 2; i++)
            {
                int step = i == 0 ? -1 : 1;
                var btn = Rect(row, (i == 0 ? "Previous " : "Next ") + (compact ? "extra" : Rules.extras[slot]), 10 + step * 60, 0, 20);
                btn.sizeDelta = new Vector2(20, 20);
                var icon = btn.gameObject.AddComponent<Image>();
                var source = Array.Find(arrows, b => b.name.EndsWith(step < 0 ? "Left" : "Right"));
                if (!source) source = arrows[i];
                icon.sprite = source.GetComponent<Image>().sprite;
                icon.preserveAspect = true;
                var arrow = btn.gameObject.AddComponent<Button>();
                arrow.targetGraphic = icon;
                arrow.navigation = new Navigation { mode = Navigation.Mode.None };
                RegisterControl(cc, controls, arrow, rowNumber);
                arrow.onClick.AddListener(() =>
                {
                    if (editing != cc) return;
                    var list = options[slot];
                    int count = list.Count + 1; // zero takes it off
                    int current = list.IndexOf(pendingExtras[slot]) + 1;
                    int n = (current + step + count) % count;
                    pendingExtras[slot] = n == 0 ? "" : list[n - 1];
                    paint();
                });
            }
            paint();
        }

        static void RegisterControl(CharacterCreation cc, ButtonGroup row, Button control, int rowNumber)
        {
            int column = row.buttons.Count;
            row.buttons.Add(control);
            var colors = control.colors;
            colors.selectedColor = new Color(1, .62f, .16f);
            control.colors = colors;
            control.onClick.AddListener(() =>
            {
                if (editing != cc) return;
                cc.curSection = 4;
                cc.rowId = rowNumber;
                cc.buttonId = column;
            });
        }

        static RectTransform Rect(Transform parent, string name, float x, float y, float w)
        {
            var box = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            box.SetParent(parent, false);
            box.anchoredPosition = new Vector2(x, y);
            box.sizeDelta = new Vector2(w, 21);
            return box;
        }

        static TMP_Text Caption(Transform parent, TMP_Text sample, float x, float width)
        {
            var t = Rect(parent, "Label", x, 0, width).gameObject.AddComponent<TextMeshProUGUI>();
            t.rectTransform.sizeDelta = new Vector2(width, sample.rectTransform.rect.height);
            t.font = sample.font;
            t.fontSharedMaterial = sample.fontSharedMaterial;
            t.fontStyle = sample.fontStyle | FontStyles.Bold;
            t.color = sample.color;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMax = sample.fontSize;
            t.fontSizeMin = 9;
            t.richText = t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        static void RefreshExtras(CharacterCreation __instance, List<int> ___accessoryKeys, int ___currAccessoryColorIdx, AnimalColors ___colors)
        {
            if (__instance != editing || pendingExtras == null) return;
            previewDye = ___colors.GetColor(___accessoryKeys[___currAccessoryColorIdx]);
            ExtraImages(__instance.playerDesign, pendingExtras, previewDye);
        }

        static void EndExtras(CharacterCreation __instance)
        {
            if (__instance == editing) { RemoveRows(); editing = null; pendingExtras = null; }
        }

        static void CheckExtras(CharacterCreation __instance, ref bool __result)
        {
            if (__result || __instance != editing || pendingExtras == null) return;
            for (int i = 0; i < 3; i++)
                if ((pendingExtras[i] ?? "") != (outfit.extra[i] ?? "")) __result = true;
        }

        static void CommitExtras(Player player)
        {
            if (!editing || editing.player != player || pendingExtras == null) return;
            for (int i = 0; i < 3; i++)
            {
                if ((pendingExtras[i] ?? "") == (outfit.extra[i] ?? "")) continue;
                outfit.extra[i] = pendingExtras[i];
                changed = true;
            }
        }

        static void ExtraImages(PlayerDesign design, string[] keys, Color dye)
        {
            if (!design || !design.accessory) return;
            PortraitLayers.Refresh(design);
            var baseRect = design.accessory.rectTransform;
            var sizing = baseRect.GetComponent<PreviewSize>();
            var origin = sizing ? sizing.Origin(baseRect) : baseRect.anchoredPosition;
            for (int i = 0; i < 3; i++)
            {
                var piece = Extra(keys[i], i);
                var rect = baseRect.parent.Find(layerNames[i]) as RectTransform;
                if (piece == null)
                {
                    if (rect) rect.gameObject.SetActive(false);
                    continue;
                }
                if (!rect)
                {
                    rect = Rect(baseRect.parent, layerNames[i], 0, 0, 1);
                    rect.gameObject.AddComponent<Image>().raycastTarget = false;
                }
                rect.gameObject.SetActive(true);
                rect.SetAsLastSibling();
                rect.anchorMin = baseRect.anchorMin;
                rect.anchorMax = baseRect.anchorMax;
                rect.localScale = baseRect.localScale;
                var sprite = piece.Front();
                if (!sprite) { rect.gameObject.SetActive(false); continue; }
                var image = rect.GetComponent<Image>();
                image.sprite = sprite;
                image.color = Layer.Tint(piece, dye);
                rect.sizeDelta = sprite.rect.size * 1.875f;
                rect.anchoredPosition = origin + (sprite.rect.size * .5f - sprite.pivot - Vector2.up * 12.8f) * 1.875f;
            }
        }

        static void ExtraGear(PlayerGearSocket socket)
        {
            var source = socket.GetComponent<SpriteRenderer>();
            for (int i = 0; i < 3; i++)
            {
                var piece = Extra(outfit.extra[i], i);
                var child = socket.transform.Find(layerNames[i]);
                if (piece == null)
                {
                    if (child)
                    {
                        child.GetComponent<Layer>().Wear(socket, null);
                        child.gameObject.SetActive(false);
                    }
                    continue;
                }
                if (!child)
                {
                    child = new GameObject(layerNames[i], typeof(SpriteRenderer), typeof(Layer)).transform;
                    child.SetParent(socket.transform, false);
                    child.gameObject.layer = socket.gameObject.layer;
                }
                child.gameObject.SetActive(true);
                var sprite = child.GetComponent<SpriteRenderer>();
                sprite.sharedMaterial = source.sharedMaterial;
                sprite.sortingLayerID = source.sortingLayerID;
                sprite.sortingOrder = source.sortingOrder + 1 + i;
                child.GetComponent<Layer>().Wear(socket, piece, sprite, AccessoryColor(socket.player));
            }
        }
    }
}
