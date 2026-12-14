using System;
using System.Linq;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {

        Action npcKeys, npcRefresh;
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
                    if (match == null || fit.set != match.set || fit.texture != match.texture || fit.x != match.x || fit.y != match.y || Seasons(fit) != Seasons(match))
                        return false;
                }
            return true;
        }

        void OpenNpcs()
        {
            if (item == null || filePanel) return;
            FileCard("NPC outfits   " + item.name);
            var order = Enumerable.Range(0, people.Length).OrderBy(i => people[i], StringComparer.OrdinalIgnoreCase).ToArray();
            var matches = order;
            bool assignedOnly = false;
            var portraits = new Sprite[people.Length];
            foreach (var actor in Resources.FindObjectsOfTypeAll<CharacterInfo>())
                if (actor && actor.id >= 0 && actor.id < portraits.Length && actor.image)
                    portraits[actor.id] = actor.image;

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
            var position = Text(controls, "", 175, -18, 210, 16);
            Action refresh = null;
            Action<bool> filter = null;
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
                seasons[n] = Button(controls, Rules.seasons[n], 118 + i % 2 * 113, 89 - 34 * (i / 2), 107,
                    () => { mask[selected] ^= 1 << n; refresh(); });
            }
            var all = Button(controls, "All year", 118, 21, 107, () => { mask[selected] = 15; refresh(); });
            var removed = new bool[people.Length];
            var remove = Button(controls, "Remove", 231, 21, 107, () =>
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
            Action<int, int> shift = (dx, dy) =>
            {
                var fit = fits[selected];
                fit.x = Mathf.Clamp(fit.x + dx, -32, 32);
                fit.y = Mathf.Clamp(fit.y + dy, -32, 32);
                refresh();
            };
            Button(controls, "X -", 89, -50, 50, () => shift(-1, 0));
            Button(controls, "X +", 146, -50, 50, () => shift(1, 0));
            Button(controls, "Y -", 203, -50, 50, () => shift(0, -1));
            Button(controls, "Y +", 260, -50, 50, () => shift(0, 1));
            Button(controls, "Reset fit", 118, -85, 107, () =>
            {
                fits[selected].x = fits[selected].y = 0;
                refresh();
            });
            var note = Text(fileCard, "Pick seasons to add an NPC.", -3, -147, 239, 16);
            var png = Button(controls, "Use PNG", 231, -85, 107, () =>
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
                remove.interactable = bits != 0 || draft.x != 0 || draft.y != 0 || draft.texture != null ||
                    (!removed[selected] && FindFit(item.npcs, selected) != null);
                if (bits != 0) note.text = draft.set == null ? "Apply to keep this fit." : "Seasons apply to the whole set.";
                else if (remove.interactable) note.text = "Pick a season or select Remove.";
                for (int i = 0; i < seasons.Length; i++)
                    seasons[i].color = (bits & 1 << i) == 0 ? Color.white : activeColor;
                all.color = bits == 15 ? activeColor : Color.white;
                heading.text = people[selected];
                var fit = fits[selected];
                position.text = "NPC fit     X  " + fit.x + "      Y  " + fit.y;
                hint.text = bits == 0 ? "Preview only" : bits == 15 ? "All year" : "Seasonal";
                body.enabled = clothing.enabled = portraits[selected] != null;
                if (!body.enabled) { hint.text = "Preview unavailable"; return; }
                art.text = fit.texture ?? "Player artwork";
                png.GetComponentInChildren<TMP_Text>().text = fit.texture == null ? "Use PNG" : "Unlink PNG";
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
                var front = TownFrame.Front(selected);
                body.sprite = portraits[selected];
                if (TownOrder(item, null) < 0) clothing.transform.SetAsFirstSibling();
                else clothing.transform.SetAsLastSibling();
                clothing.sprite = sheet.frames[front.Index(sheet)];
                var origin = new Vector2(0, -55);
                const float zoom = 4f;
                body.rectTransform.sizeDelta = body.sprite.rect.size * zoom;
                body.rectTransform.anchoredPosition = origin + (.5f * body.sprite.rect.size - body.sprite.pivot) * zoom;
                var offset = Piece.Shift(item, preview.slot, 0, front.cell) + front.Adjust(sheet, fit, body.sprite);
                clothing.rectTransform.sizeDelta = clothing.sprite.rect.size * zoom;
                clothing.rectTransform.anchoredPosition = origin + (offset + new Vector2(0, item.height * .5f - 3.2f)) * zoom;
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
                else if (keys.leftArrowKey.wasPressedThisFrame) shift(-1, 0);
                else if (keys.rightArrowKey.wasPressedThisFrame) shift(1, 0);
                else if (keys.upArrowKey.wasPressedThisFrame) shift(0, 1);
                else if (keys.downArrowKey.wasPressedThisFrame) shift(0, -1);
            };
            refresh();
            Button(fileCard, "Cancel", -207, -148, 155, HideFiles);
            Button(fileCard, "Apply", 207, -148, 155, () =>
            {
                for (int i = 0; i < fits.Length; i++)
                {
                    if (mask[i] != 0) continue;
                    var draft = fits[i];
                    if (draft.x == 0 && draft.y == 0 && draft.texture == null &&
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
