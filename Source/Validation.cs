using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        RectTransform report, reportCard;
        TMP_Text summary, page;
        Button previousPage, nextPage;
        class Finding
        {
            internal string text, action;
            internal int index, cell;

            internal Finding(string text, int index = -1, string action = null, int cell = -1)
            {
                this.text = text;
                this.index = index;
                this.action = action;
                this.cell = cell;
            }
        }

        readonly List<Finding> messages = new List<Finding>();
        readonly Image[] shortcuts = new Image[7];
        readonly TMP_Text[] lines = new TMP_Text[7];
        string lastPath;
        int offset;
        Coroutine scan;

        void ValidatePack()
        {
            if (report) return;
            report = Box(overlay, "Validation", 0, 0, 0, 0);
            report.anchorMin = Vector2.zero;
            report.anchorMax = Vector2.one;
            report.gameObject.AddComponent<Image>().color = new Color(.08f, .08f, .12f, .84f);
            var card = reportCard = Box(report, "Pack check", 0, 0, 714, 440);
            Copy(card.gameObject.AddComponent<Image>(), frame);
            card.localScale = CardScale;
            Text(card, file == null ? "Check pack" : "Check pack   " + (file.document["name"] ?? file.document["id"]), 0, 158, 544, 26);
            summary = Text(card, "Checking files...", 0, 122, 560, 20);
            messages.Clear();
            offset = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = Text(card, "", 0, 84 - i * 32, 552, 17);
                lines[i].alignment = TextAlignmentOptions.Left;
                shortcuts[i] = null;
            }
            previousPage = Button(card, "Previous", -218, -161, 134, () => ShowPage(-1)).GetComponent<Button>();
            nextPage = Button(card, "Next", -68, -161, 134, () => ShowPage(1)).GetComponent<Button>();
            page = Text(card, "", 65, -161, 118, 18);
            Button(card, "Done", 218, -161, 134, HideReport);
            ShowPage(0);
            scan = StartCoroutine(Inspect());
        }

        void HideReport()
        {
            if (scan != null) StopCoroutine(scan);
            scan = null;
            Destroy(report.gameObject);
            report = null;
        }

        void ShowPage(int step)
        {
            int pages = Math.Max(1, (messages.Count + lines.Length - 1) / lines.Length);
            offset = Mathf.Clamp(offset + step, 0, pages - 1);
            for (int i = 0; i < lines.Length; i++)
            {
                int n = offset * lines.Length + i;
                var result = n < messages.Count ? messages[n] : null;
                bool show = result != null && result.action != null && file != null && !dirty;
                lines[i].text = result == null ? "" : result.text;
                var area = lines[i].rectTransform;
                area.sizeDelta = new Vector2(show ? 452 : 552, 31);
                area.anchoredPosition = new Vector2(show ? -50 : 0, 84 - i * 32);
                if (show && !shortcuts[i])
                {
                    int row = i;
                    shortcuts[i] = Button(reportCard, "Show " + i, 230, 84 - i * 32, 90, () => ShowFinding(row));
                }
                if (shortcuts[i]) shortcuts[i].gameObject.SetActive(show);
                if (show) shortcuts[i].GetComponentInChildren<TMP_Text>().text = result.action;
            }
            previousPage.gameObject.SetActive(pages > 1);
            nextPage.gameObject.SetActive(pages > 1);
            previousPage.interactable = offset > 0;
            nextPage.interactable = offset + 1 < pages;
            page.text = pages > 1 ? (offset + 1) + " / " + pages : "";
        }

        void ShowFinding(int row)
        {
            var result = messages[offset * lines.Length + row];
            try
            {
                if (!file.Unchanged())
                {
                    summary.text = "The pack changed. Reload it and check again.";
                    return;
                }
                HideReport();
                if (result.action == "Artwork") { SheetForm(file, result.index); return; }
                if (index != result.index) OpenItem(file, result.index, 0);
                if (filePanel || index != result.index) return;
                if (result.action == "Shop") { OpenShop(); return; }
                if (result.cell < 0) return;

                if (playing) Toggle();
                SwitchTab(0);
                int cell = result.cell;
                if (item.layout == "animated")
                {
                    int facing = Piece.Direction(cell);
                    int anim = PoseFor(cell);
                    ChangePose(anim);
                    Step(cell - Motion.Cell(anim, facing, 0));
                    scope = Frames.Current;
                    Select(facing + 1);
                }
                else if (item.layout == "directions") { scope = Frames.All; Select(cell + 1); }
                status.text = "Draw this frame in " + item.texture + " and switch back to the game.";
            }
            catch (Exception ex)
            {
                if (report) summary.text = ex.Message;
                else status.text = ex.Message;
            }
        }

        void CheckInstalled(PackFile pack, List<Finding> errors, List<Finding> warnings)
        {
            string root = Path.Combine(Paths.PluginPath, "WardrobePacks");
            if (!Directory.Exists(root)) return;
            string id = (string)pack.document["id"];
            var installed = new Dictionary<string, string>();
            var folders = Directory.GetDirectories(root);
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            foreach (var folder in folders)
            {
                string path = Path.Combine(folder, "manifest.json");
                if (!File.Exists(path)) continue;
                string name = Path.GetFileName(folder);
                bool editing = string.Equals(path, pack.path, StringComparison.OrdinalIgnoreCase);
                bool target = string.Equals(name, "Wardrobe-" + id, StringComparison.OrdinalIgnoreCase);
                PackFile other;
                try { other = editing ? pack : new PackFile(path); }
                catch (Exception)
                {
                    if (target) warnings.Add(new Finding("Could not read " + name + ". Check the folder before installing."));
                    continue;
                }
                if ((string)other.document["id"] != id)
                {
                    if (target) warnings.Add(new Finding("Installing the ZIP would overwrite a different pack in " + name + "."));
                    continue;
                }

                // only installed copies can clash with one another
                string conflict = null;
                foreach (var row in other.items)
                {
                    string key = PackReader.Entry(row);
                    if (pack.FindId(key) < 0) continue;
                    if (!installed.ContainsKey(key)) installed.Add(key, name);
                    else conflict = installed[key];
                }
                if (conflict != null) errors.Add(new Finding("Duplicate items installed. Keep just one copy in " + conflict + " or " + name + "."));
                if (editing) messages.Add(new Finding("You're editing the installed copy in " + name + "."));
                else if (target) messages.Add(new Finding("Installing the ZIP will update the copy in " + name + "."));
                else if (conflict == null) warnings.Add(new Finding("Already installed in " + name + ". Keep one copy when testing the ZIP."));
            }
        }

        static int PoseFor(int cell)
        {
            return cell >= 40 ? 3 : cell >= 28 ? 2 : cell % 7 < 3 ? 0 : 1;
        }

        static string BlankFrame(Cosmetic entry, int first)
        {
            if (entry.layout == "directions") return labels[first + 1] + " view";
            int facing = Piece.Direction(first);
            int motion = PoseFor(first);
            return "#" + first + " (" + labels[facing + 1] + ", " + Motion.names[motion] + ")";
        }

        IEnumerator Inspect()
        {
            yield return null;
            PackFile pack = null;
            var errors = new List<Finding>();
            var warnings = new List<Finding>();
            try
            {
                var pathOnDisk = file == null ? lastPath : file.path;
                if (pathOnDisk == null) throw new IOException("Use File > Open Pack to select a pack.");
                pack = new PackFile(pathOnDisk);
                if (dirty) warnings.Add(new Finding("Only saved changes were checked. Save your edits and check again."));
                CheckInstalled(pack, errors, warnings);
            }
            catch (Exception ex) { errors.Add(new Finding(ex.Message)); }
            if (pack != null)
            {
                var checks = new PackTools.SetChecks();
                for (int i = 0; i < pack.items.Count; i++)
                {
                    string label = "Item " + (i + 1);
                    Cosmetic entry = null;
                    int blank = 0, first = -1;
                    try
                    {
                        entry = pack.Read(i);
                        if (!string.IsNullOrWhiteSpace(entry.name)) label = entry.name;
                        if (label.Length > 34) label = label.Substring(0, 31) + "...";
                        if (!string.IsNullOrWhiteSpace(entry.texture) && label.Length + entry.texture.Length < 40)
                            label += " (" + entry.texture + ")";
                        else label = (i + 1) + ". " + label;
                        checks.Add(entry);
                        PackTools.Check(entry, Path.GetDirectoryName(pack.path), (string)pack.document["id"], true, out blank, out first);
                        if (blank > 0)
                        {
                            warnings.Add(new Finding(label + (blank == 1 ? "   Blank frame at " : "   " + blank + " blank frames, first at ") +
                                BlankFrame(entry, first) + ".", i, "Show", first));
                        }
                        else
                        {
                            string where = entry.shop == null ? "Free" : ShopName(entry.shop) + " $" + entry.price;
                            messages.Add(new Finding(label + "   " + entry.layout + "   " + where + (entry.unlock == null ? "" : "   Unlocks") +
                                (entry.npcs == null || entry.npcs.Length == 0 ? "" : "   NPCs " + entry.npcs.Length)));
                        }
                    }
                    catch (Exception ex)
                    {
                        string id = PackReader.Entry(pack.items[i]);
                        string detail = ex.Message;
                        if (detail == id + " has no artwork yet.") detail = "Draw at least one frame.";
                        if (detail == id + " needs a nonempty first frame for the shop.") detail = "Draw the first frame for the shop icon.";
                        bool shop = entry != null && Rules.ShopProblem(entry) != null;
                        string action = shop ? "Shop" : blank > 0 ? "Show" : "Artwork";
                        errors.Add(new Finding(label + "   " + detail, i, action, blank > 0 ? 0 : -1));
                    }
                    if ((i + 1) % 4 == 0)
                    {
                        summary.text = "Checking " + (i + 1) + " / " + pack.items.Count;
                        yield return null;
                    }
                }
            }
            foreach (var line in warnings) line.text = "Check   " + line.text;
            foreach (var line in errors) line.text = "Fix   " + line.text;
            messages.InsertRange(0, warnings);
            messages.InsertRange(0, errors);
            summary.text = errors.Count + (errors.Count == 1 ? " error" : " errors") + ", " + warnings.Count +
                (warnings.Count == 1 ? " warning" : " warnings");
            ShowPage(0);
            scan = null;
        }
    }
}
