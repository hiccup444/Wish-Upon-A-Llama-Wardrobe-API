using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {

        Action npcKeys, npcRefresh;
        static readonly int[] turn = { 0, 2, 1, 3 };
        static readonly string[] angle = { "Front", "Back", "Right", "Left" };

        static NpcFit CopyView(NpcFit src)
        {
            return new NpcFit { x = src.x, y = src.y, scale = src.scale };
        }

        static void Nudge(NpcFit fit, int x, int y, int size)
        {
            fit.x = Mathf.Clamp(fit.x + x, -32, 32);
            fit.y = Mathf.Clamp(fit.y + y, -32, 32);
            fit.scale = Mathf.Clamp(fit.scale + size, 50, 150);
        }

        static void ChangeFit(NpcOutfit fit, int direction, bool single, int x, int y, int size)
        {
            if (single)
            {
                var view = CopyView(fit.View(direction));
                Nudge(view, x, y, size);
                if (fit.views == null) fit.views = new Dictionary<string, NpcFit>();
                fit.views[Piece.facing[direction]] = view;
            }
            else
            {
                Nudge(fit, x, y, size);
                if (fit.views != null)
                    foreach (var view in fit.views.Values) Nudge(view, x, y, size);
            }
            if (fit.views == null) return;
            foreach (string name in Piece.facing)
            {
                NpcFit view;
                if (fit.views.TryGetValue(name, out view) && view.Same(fit)) fit.views.Remove(name);
            }
            if (fit.views.Count == 0) fit.views = null;
        }

        static bool HasFit(NpcOutfit fit)
        {
            return fit.x != 0 || fit.y != 0 || fit.scale != 100 || fit.views != null || fit.texture != null;
        }

        Image FitKey(Transform parent, string title, int x, int y, int width, Action click)
        {
            var key = Button(parent, title, x, y, width, click);
            key.rectTransform.sizeDelta = new Vector2(width, 24);
            return key;
        }
        Piece npcSheet;

        void ClearNpcSheet()
        {
            if (npcSheet != null) npcSheet.Dispose();
            npcSheet = null;
        }

        void FitPng(string name)
        {
            if (name == null) { ClearNpcSheet(); return; }
            if (npcSheet != null && name == npcSheet.definition.texture) return;
            var next = file.Preview(index, item.Fitting(name));
            ClearNpcSheet();
            npcSheet = next;
        }

        internal static int Seasons(NpcOutfit fit)
        {
            if (fit == null) return 0;
            if (fit.seasons == null) return 15;
            int result = 0;
            for (int i = 0; i < Rules.seasons.Length; i++)
                if (Array.IndexOf(fit.seasons, Rules.seasons[i]) >= 0) result |= 1 << i;
            return result;
        }

        static bool SameNpcs(NpcOutfit[] a, NpcOutfit[] b)
        {
            if (a == b) return true;
            if ((a == null ? 0 : a.Length) != (b == null ? 0 : b.Length)) return false;
            if (a != null)
                foreach (var fit in a)
                {
                    var match = b.FirstOrDefault(n => n.characterId == fit.characterId);
                    if (match == null || fit.set != match.set || fit.texture != match.texture || !fit.Same(match) || Seasons(fit) != Seasons(match))
                        return false;
                    for (int d = 0; d < 4; d++)
                        if (!fit.View(d).Same(match.View(d))) return false;
                }
            return true;
        }

        void OpenNpcs()
        {
            if (item == null || filePanel) return;
            FileCard("NPC outfits   " + item.name);
            fileCard.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 149);
            var order = Enumerable.Range(0, people.Length).OrderBy(i => people[i], StringComparer.OrdinalIgnoreCase).ToArray();
            var matches = order;
            bool assignedOnly = false;
            var portraits = new Sprite[people.Length];
            foreach (var actor in Resources.FindObjectsOfTypeAll<CharacterInfo>())
                if (actor && actor.id >= 0 && actor.id < portraits.Length && actor.image)
                    portraits[actor.id] = actor.image;

            townViews = new TownPreviews();
            int rotation = 0;
            bool single = true;
            var fits = new NpcOutfit[people.Length];
            var mask = new int[people.Length];
            int selected = person;
            for (int i = 0; i < fits.Length; i++) fits[i] = new NpcOutfit { characterId = i };
            if (item.npcs != null && item.npcs.Length > 0)
            {
                foreach (var fit in item.npcs)
                {
                    fits[fit.characterId].set = fit.set;
                    fits[fit.characterId].texture = fit.texture;
                    fits[fit.characterId].x = fit.x;
                    fits[fit.characterId].y = fit.y;
                    fits[fit.characterId].scale = fit.scale;
                    if (fit.views != null)
                        fits[fit.characterId].views = fit.views.ToDictionary(p => p.Key, p => CopyView(p.Value));
                    mask[fit.characterId] = Seasons(fit);
                }
            }

            Text(fileCard, "Find an NPC", -207, 120, 156, 18);
            var search = Input("NPC name", "", -207, 90, 155, 32);
            var heading = Text(fileCard, "", -32, 120, 168, 20);
            var card = Box(fileCard, "Fitting", -32, 19, 156, 168);
            Copy(card.gameObject.AddComponent<Image>(), button);
            card.gameObject.AddComponent<RectMask2D>();
            var body = Box(card, "Character", 0, 0, 0, 0).gameObject.AddComponent<Image>();
            var clothing = Box(card, "Cosmetic", 0, 0, 0, 0).gameObject.AddComponent<Image>();
            var hint = Text(fileCard, "", -32, -85, 168, 16);
            Image total = null;
            var controls = Box(fileCard, "NPC settings", 0, 0, 0, 0);
            Text(controls, "When to wear it", 175, 120, 213, 18);
            var empty = Text(fileCard, "No matching townsfolk", 70, 18, 388, 19);
            var seasons = new Image[4];
            var rows = new Image[5];
            int page = Array.IndexOf(order, selected) / rows.Length;
            var number = Text(fileCard, "", -207, -111, 71, 16);
            var xLabel = Text(controls, "", 118, -25, 52, 16);
            var yLabel = Text(controls, "", 231, -25, 52, 16);
            var sizeLabel = Text(controls, "", 175, -54, 132, 18);
            Action refresh = null;
            Action<bool> filter = null;
            Action<int> rotate = step => { rotation = (rotation + step + 4) % 4; refresh(); };
            var left = FitKey(card, "<", -59, -65, 31, () => rotate(-1));
            var right = FitKey(card, ">", 59, -65, 31, () => rotate(1));
            left.color = right.color = Colour(cream);
            left.GetComponentInChildren<TMP_Text>().enabled = right.GetComponentInChildren<TMP_Text>().enabled = false;
            Arrow(left.transform, 0, 0, -90);
            Arrow(right.transform, 0, 0, 90);
            Action<int> browse = delta =>
            {
                int pages = Math.Max(1, (matches.Length + rows.Length - 1) / rows.Length);
                page = (page + pages + delta) % pages;
                if (matches.Length != 0) selected = matches[page * rows.Length];
                refresh();
            };
            var previousPage = Button(fileCard, "<", -263, -111, 43, () => browse(-1));
            var nextPage = Button(fileCard, ">", -151, -111, 43, () => browse(1));
            for (int i = 0; i < rows.Length; i++)
            {
                int n = i;
                rows[n] = Button(fileCard, "NPC " + i, -207, 55 - n * 33, 155, () =>
                {
                    selected = matches[page * rows.Length + n];
                    refresh();
                });
            }
            for (int i = 0; i < seasons.Length; i++)
            {
                int n = i;
                seasons[n] = FitKey(controls, Rules.seasons[n], 118 + i % 2 * 113, 93 - 28 * (i / 2), 107,
                    () => { mask[selected] ^= 1 << n; refresh(); });
            }
            var all = FitKey(controls, "All year", 118, 37, 107, () => { mask[selected] = 15; refresh(); });
            var removed = new bool[people.Length];
            var remove = FitKey(controls, "Remove", 231, 37, 107, () =>
            {
                int id = selected;
                ConfirmRemoval(id, fits[id].set != null, () =>
                {
                    removed[id] = true;
                    mask[id] = 0;
                    fits[id] = new NpcOutfit { characterId = id };
                    if (assignedOnly) filter(true);
                    else refresh();
                });
            }).GetComponent<Button>();
            var every = FitKey(controls, "All views", 118, 4, 107, () => { single = false; refresh(); });
            var only = FitKey(controls, "Front only", 231, 4, 107, () => { single = true; refresh(); });
            Action<int, int, int> change = (x,y,size) =>
            {
                ChangeFit(fits[selected], turn[rotation], single, x, y, size);
                refresh();
            };
            FitKey(controls, "-", 78, -25, 27, () => change(-1, 0, 0));
            FitKey(controls, "+", 158, -25, 27, () => change(1, 0, 0));
            FitKey(controls, "-", 191, -25, 27, () => change(0, -1, 0));
            FitKey(controls, "+", 271, -25, 27, () => change(0, 1, 0));
            FitKey(controls, "-", 85, -54, 41, () => change(0, 0, -5));
            FitKey(controls, "+", 264, -54, 41, () => change(0, 0, 5));
            var reset = FitKey(controls, "Reset view", 118, -85, 107, () =>
            {
                var fit = fits[selected];
                if (!single)
                {
                    fit.x = fit.y = 0;
                    fit.scale = 100;
                    fit.views = null;
                }
                else if (fit.views != null)
                {
                    fit.views.Remove(Piece.facing[turn[rotation]]);
                    if (fit.views.Count == 0) fit.views = null;
                }
                refresh();
            });
            var note = Text(fileCard, "Pick seasons to add an NPC.", -3, -141, 239, 16);
            var png = FitKey(controls, "Use PNG", 231, -85, 107, () =>
            {
                var fit = fits[selected];
                try
                {
                    if (fit.texture != null) fit.texture = null;
                    else
                    {
                        string folder = Path.GetDirectoryName(file.path);
                        string path = PackFile.Choose(folder, true);
                        if (string.IsNullOrEmpty(path)) return;
                        if (!string.Equals(Path.GetDirectoryName(path), folder, StringComparison.OrdinalIgnoreCase))
                        {
                            note.text = "Put the PNG beside manifest.json.";
                            return;
                        }
                        FitPng(Path.GetFileName(path));
                        fit.texture = Path.GetFileName(path);
                    }
                    refresh();
                }
                catch (Exception ex)
                {
                    note.text = "Check PNG size and format.";
                    status.text = ex.Message;
                }
            });
            var art = Text(controls, "", 175, -113, 218, 15);
            refresh = () =>
            {
                int pages = (matches.Length + rows.Length - 1) / rows.Length;
                number.text = pages == 0 ? "No match" : (page + 1) + " / " + pages;
                previousPage.gameObject.SetActive(pages > 1);
                nextPage.gameObject.SetActive(pages > 1);
                for (int i = 0; i < rows.Length; i++)
                {
                    int row = page * rows.Length + i;
                    rows[i].gameObject.SetActive(row < matches.Length);
                    if (row >= matches.Length) continue;
                    int id = matches[row];
                    rows[i].GetComponentInChildren<TMP_Text>().text = people[id] + (mask[id] == 0 ? "" : "  *");
                    rows[i].color = selected == id ? activeColor : Color.white;
                }
                bool found = matches.Length != 0;
                card.gameObject.SetActive(found);
                heading.gameObject.SetActive(found);
                hint.gameObject.SetActive(found);
                controls.gameObject.SetActive(found);
                empty.gameObject.SetActive(!found);
                total.color = assignedOnly ? activeColor : Color.white;
                total.GetComponentInChildren<TMP_Text>().text = assignedOnly ? "Show everyone" : "Assigned (" + mask.Count(v => v != 0) + ")";
                note.text = "Pick seasons to add an NPC.";
                if (!found)
                {
                    empty.text = assignedOnly && !mask.Any(v => v != 0) ? "No NPCs assigned" : "No matching townsfolk";
                    note.text = search.text.Length > 0 ? "Try another name." : "Select Show everyone to add one.";
                    return;
                }
                int bits = mask[selected];
                var draft = fits[selected];
                remove.interactable = bits != 0 || HasFit(draft) ||
                    (!removed[selected] && FindFit(item.npcs, selected) != null);
                if (bits != 0) note.text = draft.set == null ? "Apply to keep this fit." : "Seasons apply to the whole set.";
                else if (remove.interactable) note.text = "Pick a season or select Remove.";
                for (int i = 0; i < seasons.Length; i++)
                    seasons[i].color = (bits & 1 << i) == 0 ? Color.white : activeColor;
                all.color = bits == 15 ? activeColor : Color.white;
                heading.text = people[selected];
                var fit = fits[selected];
                int direction = turn[rotation];
                var view = fit.View(direction);
                xLabel.text = "X " + view.x;
                yLabel.text = "Y " + view.y;
                sizeLabel.text = "Size " + view.scale + "%";
                every.color = single ? Color.white : activeColor;
                only.color = single ? activeColor : Color.white;
                only.GetComponentInChildren<TMP_Text>().text = angle[direction] + " only";
                reset.GetComponentInChildren<TMP_Text>().text = single ? "Reset view" : "Reset all";
                hint.text = angle[direction] + (bits == 0 ? " (preview)" : " view");
                art.text = fit.texture ?? "Player artwork";
                png.GetComponentInChildren<TMP_Text>().text = fit.texture == null ? "Use PNG" : "Unlink PNG";
                var frame = TownFrame.Facing(selected, direction);
                body.sprite = townViews.Get(frame, portraits[selected]);
                body.enabled = body.sprite;
                clothing.enabled = false;
                if (!body.enabled) { hint.text = angle[direction] + " unavailable"; return; }
                try { FitPng(fit.texture); }
                catch (Exception ex)
                {
                    clothing.enabled = false;
                    hint.text = "Check PNG";
                    note.text = "Unlink or fix the NPC sheet.";
                    status.text = ex.Message;
                    return;
                }
                var sheet = npcSheet ?? preview;
                if (TownOrder(item, null, direction) < 0) clothing.transform.SetAsFirstSibling();
                else clothing.transform.SetSiblingIndex(1);
                var origin = new Vector2(0, -55);
                const float zoom = 4f;
                body.rectTransform.sizeDelta = body.sprite.rect.size * zoom;
                body.rectTransform.anchoredPosition = origin + (.5f * body.sprite.rect.size - body.sprite.pivot) * zoom;
                FitImage(clothing, sheet, fit, body.sprite, frame, origin, zoom);
            };
            npcRefresh = () => { ClearNpcSheet(); refresh(); };
            filter = keepRow =>
            {
                int oldRow = Array.IndexOf(matches, selected);
                string term = search.text.Trim();
                matches = order.Where(i => (!assignedOnly || mask[i] != 0) &&
                    people[i].IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                int row = keepRow ? Array.IndexOf(matches, selected) : 0;
                if (row < 0) row = Math.Max(0, Math.Min(oldRow, matches.Length - 1));
                if (matches.Length != 0) selected = matches[row];
                page = row / rows.Length;
                refresh();
            };
            search.onValueChanged.AddListener(_ => filter(false));
            total = Button(fileCard, "Assigned", -32, -112, 156, () =>
            {
                assignedOnly = !assignedOnly;
                filter(true);
            });
            npcKeys = () =>
            {
                var keys = UnityEngine.InputSystem.Keyboard.current;
                if (picker || keys == null || search.isFocused || matches.Length == 0) return;
                if (keys.pageUpKey.wasPressedThisFrame) browse(-1);
                else if (keys.pageDownKey.wasPressedThisFrame) browse(1);
                else if (keys.leftArrowKey.wasPressedThisFrame) change(-1, 0, 0);
                else if (keys.rightArrowKey.wasPressedThisFrame) change(1, 0, 0);
                else if (keys.upArrowKey.wasPressedThisFrame) change(0, 1, 0);
                else if (keys.downArrowKey.wasPressedThisFrame) change(0, -1, 0);
                else if (keys.qKey.wasPressedThisFrame) rotate(-1);
                else if (keys.eKey.wasPressedThisFrame) rotate(1);
            };
            refresh();
            FitKey(fileCard, "Cancel", -207, -141, 155, HideFiles);
            FitKey(fileCard, "Apply", 207, -141, 155, () =>
            {
                for (int i = 0; i < fits.Length; i++)
                {
                    if (mask[i] != 0) continue;
                    var draft = fits[i];
                    if (!HasFit(draft) &&
                        (removed[i] || FindFit(item.npcs, i) == null)) continue;
                    assignedOnly = false;
                    search.SetTextWithoutNotify("");
                    matches = order;
                    selected = i;
                    page = Array.IndexOf(order, i) / rows.Length;
                    refresh();
                    note.text = "Pick a season for " + people[i] + " or select Remove.";
                    return;
                }
                var next = fits.Where(n => mask[n.characterId] != 0).ToArray();
                foreach (var fit in next)
                {
                    int bits = mask[fit.characterId];
                    if (bits != 15) fit.seasons = Rules.seasons.Where((s, n) => (bits & 1 << n) != 0).ToArray();
                }
                UpdateSets(next);
                person = selected;
                item.npcs = next.Length == 0 ? null : next;
                HideFiles();
                Changed();
            });
        }
    }
}
