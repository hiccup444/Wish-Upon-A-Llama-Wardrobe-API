using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        Button unlockButton;
        static readonly string[] people = {
            "Lily", "Lorrie", "Dandy", "Shea", "Ruby", "Andrew", "Tristan", "Declan",
            "Grandma", "James", "Mei", "Clara", "Sweetie", "Sammy", "Oliver", "Ryder",
            "Tracy", "Jessalyn", "Tiger", "Andy", "Grandpa", "Jason", "Crystal", "Taralynn",
            "Logan", "Teddy", "Willow", "Richard", "Joshie", "Daisy", "Colin", "Aliyah",
            "Prisha", "Violet", "Scott", "Henry", "Natasha", "Jake", "Judy", "Annie", "Robert"
        };

        static bool SameUnlock(Unlock a, Unlock b)
        {
            if (a == b) return true;
            if (a == null || b == null) return false;
            return a.year == b.year && a.day == b.day && a.adoptions == b.adoptions && a.earned == b.earned &&
                a.characterId == b.characterId && a.hearts == b.hearts && a.status == b.status && a.value == b.value &&
                (a.seasons == b.seasons || a.seasons != null && b.seasons != null && a.seasons.SequenceEqual(b.seasons));
        }

        static bool SameNames(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            if (a == b) return true;
            if (a == null || b == null || a.Count != b.Count) return false;
            foreach (var pair in a)
            {
                string value;
                if (!b.TryGetValue(pair.Key, out value) || pair.Value != value) return false;
            }
            return true;
        }

        TMP_InputField Minimum(string label, int x, int y, int value)
        {
            Text(fileCard, label, x - 131, y, 148, 17);
            var field = Input(label, value == 0 ? "" : value.ToString(), x, y, 118, 10);
            field.characterValidation = TMP_InputField.CharacterValidation.Digit;
            return field;
        }

        static int ReadMinimum(TMP_InputField field, int max = int.MaxValue)
        {
            int value;
            if (field.text.Length == 0) return 0;
            if (!int.TryParse(field.text, out value) || value < 0 || value > max)
                throw new ArgumentException(field.name + " must be between 0 and " + max + ".");
            return value;
        }

        RectTransform picker;

        void OpenPicker(string heading)
        {
            picker = Box(fileCard, heading, 0, 0, 714, 440);
            Copy(picker.gameObject.AddComponent<Image>(), frame);
            Text(picker, heading, 0, 157, 500, 24);
        }

        void ClosePicker()
        {
            picker.gameObject.SetActive(false);
            Destroy(picker.gameObject);
            picker = null;
        }

        void PickFlag(TMP_InputField flag)
        {
            OpenPicker("Story flags");
            var ids = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var data in Resources.FindObjectsOfTypeAll<ObjectRetrievalStatuses>())
            {
                if (!data || data.status == null) continue;
                foreach (var entry in data.status)
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.id)) ids.Add(entry.id);
            }
            var flags = ids.ToArray();
            SearchRows(picker, flags, i => { flag.text = flags[i]; ClosePicker(); });
            Button(picker, "Back", -135, -149, 230, ClosePicker);
            Button(picker, "No flag", 135, -149, 230, () => { flag.text = ""; ClosePicker(); });
        }

        void SearchRows(RectTransform card, string[] entries, Action<int> select)
        {
            Text(card, "Search", -225, 116, 100, 18);
            var search = Input("Search", "", 50, 116, 435, 80, card);
            var matches = new List<int>();
            var rows = new TMP_Text[6];
            int page = 0;
            var count = Text(card, "", 0, -104, 220, 17);
            Action<int> show = null;
            var back = Button(card, "Previous", -193, -104, 140, () => show(-1));
            var next = Button(card, "Next", 193, -104, 140, () => show(1));
            show = step =>
            {
                int pages = Math.Max(1, (matches.Count + rows.Length - 1) / rows.Length);
                page = (page + pages + step) % pages;
                for (int i = 0; i < rows.Length; i++)
                {
                    int n = page * rows.Length + i;
                    rows[i].transform.parent.gameObject.SetActive(n < matches.Count);
                    if (n < matches.Count) rows[i].text = entries[matches[n]];
                }
                back.gameObject.SetActive(pages > 1);
                next.gameObject.SetActive(pages > 1);
                count.text = matches.Count == 0 ? "No matches" : pages > 1 ? (page + 1) + " / " + pages : "";
            };
            for (int i = 0; i < rows.Length; i++)
            {
                int row = i;
                rows[i] = Button(card, "Result " + i, 0, 82 - i * 31, 530, () =>
                {
                    int n = page * rows.Length + row;
                    if (n < matches.Count) select(matches[n]);
                }).GetComponentInChildren<TMP_Text>();
            }
            search.onValueChanged.AddListener(value =>
            {
                matches.Clear();
                value = value.Trim();
                for (int i = 0; i < entries.Length; i++)
                    if (entries[i].IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0) matches.Add(i);
                page = 0;
                show(0);
            });
            search.onValueChanged.Invoke("");
        }

        void PickPerson(Action<int> pick)
        {
            OpenPicker("Friendship");
            var order = Enumerable.Range(0, people.Length).OrderBy(i => people[i], StringComparer.OrdinalIgnoreCase).ToArray();
            for (int i = 0; i < order.Length; i++)
            {
                int id = order[i];
                Button(picker, people[id], (i % 5 - 2) * 111, 120 - i / 5 * 32, 105, () =>
                {
                    pick(id);
                    ClosePicker();
                });
            }
            Button(picker, "No requirement", 0, -136, 214, () => { pick(-1); ClosePicker(); });
            Button(picker, "Back", 219, -136, 105, ClosePicker);
        }

        void OpenUnlocks()
        {
            if (item == null || filePanel) return;
            FileCard("Unlocks   " + item.name);
            var rule = item.unlock ?? new Unlock();
            string hint = item.shop == null ? "Free when all conditions are met." : "Available to buy when all conditions are met.";
            Text(fileCard, hint, 0, 124, 548, 18);
            var seasons = new HashSet<string>(rule.seasons ?? new string[0]);
            var buttons = new Image[4];
            Image any = null;
            Action paint = () =>
            {
                any.color = seasons.Count == 0 ? activeColor : Color.white;
                for (int i = 0; i < buttons.Length; i++)
                    buttons[i].color = seasons.Contains(Rules.seasons[i]) ? activeColor : Color.white;
            };
            any = Button(fileCard, "Any season", -220, 88, 110, () => { seasons.Clear(); paint(); });
            for (int i = 0; i < buttons.Length; i++)
            {
                string season = Rules.seasons[i];
                buttons[i] = Button(fileCard, season, -106 + i * 109, 88, 102, () =>
                {
                    if (!seasons.Add(season)) seasons.Remove(season);
                    paint();
                });
            }
            paint();

            var year = Minimum("Year", -76, 50, rule.year);
            var day = Minimum("Day of season", 210, 50, rule.day);
            var adoptions = Minimum("Adoptions", -76, 16, rule.adoptions);
            var earned = Minimum("Lifetime earnings", 210, 16, rule.earned);

            int person = rule.characterId;
            var hearts = Minimum("Hearts", 210, -18, rule.hearts);
            TMP_Text friend = null;
            Action<int> select = id =>
            {
                person = id;
                friend.text = (id < 0 ? "Choose a friend" : people[id]) + "  >";
                if (id < 0) hearts.text = "";
                else if (hearts.text.Length == 0) hearts.text = "1";
                hearts.interactable = id >= 0;
            };
            friend = Button(fileCard, "Friend", -144, -18, 252, () => PickPerson(select)).GetComponentInChildren<TMP_Text>();
            select(person);

            var flag = Input("Story flag", rule.status ?? "", -8, -54, 262, 0);
            Button(fileCard, "Story flags", -206, -54, 128, () => PickFlag(flag));
            bool required = rule.value;
            Button toggle = null;
            TMP_Text state = null;
            Action showValue = () =>
            {
                toggle.interactable = !string.IsNullOrWhiteSpace(flag.text);
                if (!toggle.interactable) required = false;
                state.text = toggle.interactable ? (required ? "True" : "False") : "Off";
            };
            toggle = Button(fileCard, "Flag value", 205, -54, 128, () => { required = !required; showValue(); }).GetComponent<Button>();
            state = toggle.GetComponentInChildren<TMP_Text>();
            flag.onValueChanged.AddListener(value => showValue());
            showValue();
            Button(fileCard, "After intro", -204, -88, 134, () => { flag.text = "startingScene"; required = false; showValue(); });
            Text(fileCard, "Leave unused fields blank.", 68, -88, 403, 17);

            var note = Text(fileCard, "Day 1 to 20 each season. Select Apply, then Save.", 0, -120, 554, 17);
            Button(fileCard, "Cancel", -185, -156, 168, HideFiles);
            Button(fileCard, "Clear all", 0, -156, 168, () =>
            {
                seasons.Clear();
                paint();
                year.text = day.text = adoptions.text = earned.text = flag.text = "";
                select(-1);
                required = false;
                showValue();
                note.text = "Select Apply to remove all conditions.";
            });
            Button(fileCard, "Apply", 185, -156, 168, () =>
            {
                try
                {
                    var next = new Unlock {
                        year = ReadMinimum(year), day = ReadMinimum(day, 20),
                        adoptions = ReadMinimum(adoptions), earned = ReadMinimum(earned),
                        characterId = person, hearts = ReadMinimum(hearts, 10),
                        seasons = seasons.Count == 0 ? null : Rules.seasons.Where(seasons.Contains).ToArray(),
                        status = string.IsNullOrWhiteSpace(flag.text) ? null : flag.text.Trim()
                    };
                    if (person >= 0 && next.hearts == 0) throw new ArgumentException("Enter 1 to 10 hearts or choose No requirement.");
                    next.value = next.status != null && required;
                    item.unlock = SameUnlock(next, new Unlock()) ? null : next;
                    HideFiles();
                    Changed();
                }
                catch (ArgumentException ex) { note.text = ex.Message; }
            });
        }

        void OpenDetails()
        {
            if (item == null) return;
            HideFiles();
            FileCard("Item details");
            var name = Field("Item name", 104, item.name);
            var description = Field("Shop description", 62, "");
            description.characterLimit = 512;
            description.text = item.description ?? "";
            Text(fileCard, "Translated names", 0, 12, 510, 21);

            var names = item.names == null ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) :
                new Dictionary<string, string>(item.names, StringComparer.OrdinalIgnoreCase);
            var locales = LocaleExtensions.Pickable;
            int language = 0;
            var heading = Text(fileCard, "", 0, -24, 360, 19);
            var translation = Field("Translation", -62, "");
            Action remember = () =>
            {
                string code = locales[language].ToCsvColumn();
                if (string.IsNullOrWhiteSpace(translation.text)) names.Remove(code);
                else names[code] = translation.text.Trim();
            };
            Action<int> switchTo = step =>
            {
                if (step != 0) remember();
                language = (language + step + locales.Length) % locales.Length;
                string code = locales[language].ToCsvColumn();
                string value;
                heading.text = LanguageName(code);
                translation.text = names.TryGetValue(code, out value) ? value : "";
            };
            Button(fileCard, "<", -224, -24, 82, () => switchTo(-1)).name = "Previous language";
            Button(fileCard, ">", 224, -24, 82, () => switchTo(1)).name = "Next language";
            switchTo(0);
            var note = Text(fileCard, "Leave a translation blank to use the item name.", 0, -103, 548, 17);
            Button(fileCard, "Cancel", -142, -152, 222, HideFiles);
            Button(fileCard, "Apply", 142, -152, 222, () =>
            {
                remember();
                if (string.IsNullOrWhiteSpace(name.text)) { note.text = "Enter an item name."; return; }
                if (name.text.Contains("<") || description.text.Contains("<") || names.Values.Any(v => v.Contains("<")))
                {
                    note.text = "Remove < from names and descriptions.";
                    return;
                }
                item.name = name.text.Trim();
                item.description = string.IsNullOrWhiteSpace(description.text) ? null : description.text.Trim();
                item.names = names.Count == 0 ? null : names;
                HideFiles();
                Changed();
            });
        }

        static string LanguageName(string code)
        {
            switch (code)
            {
                case "en": return "English";
                case "fr": return "French";
                case "zh": return "Chinese (Simplified)";
                case "zh-Hant": return "Chinese (Traditional)";
                case "es": return "Spanish";
                case "ja": return "Japanese";
                default: return code;
            }
        }
    }
}
