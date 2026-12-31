using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        const int pairsPerPage = 3;
        int pairPage;
        AnimalColors parentColors;

        AnimalColors ParentColors
        {
            get
            {
                if (!parentColors)
                    parentColors = Resources.FindObjectsOfTypeAll<AnimalColors>().FirstOrDefault(c => c.name == "AnimalColors");
                return parentColors;
            }
        }

        void BreedingTab()
        {
            var pairs = trait.combinations ?? new BreedingPair[0];
            pairPage = Mathf.Clamp(pairPage, 0, Math.Max(0, (pairs.Length - 1) / pairsPerPage));
            Text(fileCard, "Breed for " + trait.name, 164, 82, 298, 18);
            if (pairs.Length == 0)
            {
                Text(fileCard, "Choose a trait or color on each parent.", 164, 38, 302, 16);
                Text(fileCard, "Either parent can pass either one.", 164, 12, 302, 16);
                Text(fileCard, "Set the chance per baby.", 164, -14, 302, 16);
            }
            int start = pairPage * pairsPerPage;
            for (int i = start; i < pairs.Length && i < start + pairsPerPage; i++)
            {
                int index = i;
                var pair = pairs[i];
                string label = ParentName(pair.first) + "  +  " + ParentName(pair.second);
                Key(fileCard, label + "   " + Percent(pair.chance), 164, 45 - 36*(i-start), 300, 30, cream,
                    () => EditPair(index, pair.Copy()), 16);
            }
            if (pairs.Length > pairsPerPage)
            {
                Key(fileCard, "<", 62, -62, 62, 23, rose, () => { pairPage--; AnimalDesk(); }).interactable = pairPage > 0;
                Text(fileCard, (pairPage + 1) + " / " + (1 + (pairs.Length - 1)/pairsPerPage), 164, -62, 104, 17);
                Key(fileCard, ">", 266, -62, 62, 23, rose, () => { pairPage++; AnimalDesk(); })
                    .interactable = start + pairsPerPage < pairs.Length;
            }
            Key(fileCard, "+ Add pair", 164, -100, 296, 27, gold, () => EditPair(-1, new BreedingPair()));
            if (pairs.Length > 0 && (trait.benchmark != null || trait.shop + trait.wild + trait.mutation > 0))
                Key(fileCard, "Only from breeding", 164, -135, 296, 25, rose, () => {
                    AnimalCard("Only from breeding?", AnimalDesk);
                    Text(fileCard, "Turn off shop, wild and random mutations for " + trait.name + "?", 0, 62, 566, 19);
                    Text(fileCard, "Pairs and normal inheritance still work. Adoption requests turn off.", 0, 21, 585, 17);
                    if (trait.benchmark != null) Text(fileCard, "This also turns off the Legendary preset.", 0, -18, 570, 16);
                    Key(fileCard, "Cancel", -130, -102, 237, 29, cream, AnimalDesk);
                    Key(fileCard, "Breeding only", 130, -102, 237, 29, gold, () => {
                        if (trait.benchmark != null) trait.value = StarValue();
                        trait.benchmark = null;
                        trait.shop = trait.wild = trait.mutation = trait.request = 0;
                        AnimalChange();
                        AnimalDesk();
                    });
                }, 16);
            else if (trait.benchmark == null && trait.shop + trait.wild + trait.mutation == 0)
            {
                string key = animals.pack.id + "/" + trait.id;
                bool needsResult = pairs.All(p => p.first == trait.id || p.first == key || p.second == trait.id || p.second == key);
                string hint = pairs.Length == 0 ? "No starting source. Add a pair or set chances." :
                    needsResult ? "Every pair needs a parent with this trait." : "Breeding only";
                Text(fileCard, hint, 164, -136, 301, 16);
            }
        }

        string ParentName(string key)
        {
            if (string.IsNullOrEmpty(key)) return "Choose a trait or color";
            int colon = key.IndexOf(':');
            if (colon > 0)
            {
                int id;
                if (int.TryParse(key.Substring(colon + 1), out id) && ParentColors && ParentColors.colorDictionary.ContainsKey(id))
                    return PatternLabel(key.Substring(0, colon)) + " / " + ParentColors.colorDictionary[id].ColorName;
                return key;
            }
            var local = animals.pack.traits.FirstOrDefault(t => t.id == key || animals.pack.id + "/" + t.id == key);
            if (local != null) return local.name;
            var other = Wardrobe.FindTrait(key);
            return other == null ? key : other.name + " (" + other.packName + ")";
        }

        void EditPair(int index, BreedingPair pair)
        {
            AnimalCard("Breed for " + trait.name, AnimalDesk);
            Text(fileCard, "Choose one trait or color on each parent, in either order.", 0, 117, 565, 18);
            for (int n = 0; n < 2; n++)
            {
                bool first = n == 0;
                int y = first ? 72 : 31;
                Text(fileCard, first ? "Parent 1" : "Parent 2", -207, y, 130, 18);
                Key(fileCard, ParentName(first ? pair.first : pair.second), 67, y, 420, 30, cream, () =>
                    ChooseParent(0, key => {
                        if (first) pair.first = key; else pair.second = key;
                        EditPair(index, pair);
                    }, () => EditPair(index, pair)));
            }
            var culture = CultureInfo.InvariantCulture;
            var field = Field("Chance per baby (%)", -10, pair.chance.ToString(culture));
            field.onValueChanged.AddListener(s => {
                float value;
                pair.chance = float.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, culture, out value) ? value : 0;
            });
            Text(fileCard, "If the roll misses, normal inheritance applies.", 0, -54, 601, 16);
            var pairs = new List<BreedingPair>(trait.combinations ?? new BreedingPair[0]);
            Action save = () => {
                trait.combinations = pairs.Count > 0 ? pairs.ToArray() : null;
                AnimalChange();
                AnimalDesk();
            };
            Key(fileCard, "Cancel", -190, -125, 165, 29, cream, AnimalDesk);
            if (index >= 0)
                Key(fileCard, "Remove pair", 0, -125, 165, 29, rose, () => { pairs.RemoveAt(index); save(); });
            Key(fileCard, index < 0 ? "Add pair" : "Save pair", 190, -125, 165, 29, gold, () => {
                int at = index < 0 ? pairs.Count : index;
                if (index < 0) pairs.Add(pair); else pairs[index] = pair;
                try
                {
                    BreedingPairs.Check(pairs, trait.species, animals.pack.id);
                    pairPage = at / pairsPerPage;
                    save();
                }
                catch (System.IO.InvalidDataException e)
                {
                    if (index < 0) pairs.RemoveAt(at);
                    packNote.text = e.Message;
                }
            });
            if ((pair.first ?? "").Contains("/") || (pair.second ?? "").Contains("/"))
                packNote.text = "A parent from another pack requires that pack to be installed.";
        }

        void ChooseParent(int page, Action<string> choose, Action back)
        {
            AnimalCard(DisplaySpecies(trait.species) + " parent", back);
            var local = animals.pack.traits.Where(t => t.species == trait.species && t.Inherited).ToList();
            var all = new List<Trait>(local);
            all.AddRange(Genes.catalog.Values.Where(t => t.species == trait.species &&
                !t.key.StartsWith(animals.pack.id + "/", StringComparison.Ordinal)).OrderBy(t => t.name));
            Key(fileCard, "Choose a vanilla color", 0, 118, 407, 28, gold,
                () => ParentPart(choose, () => ChooseParent(page, choose, back)));
            for (int i = page*6; i < all.Count && i < page*6+6; i++)
            {
                var t = all[i];
                bool here = i < local.Count;
                string name = t.name + "   /   " + (here ? "This pack" : t.packName);
                Key(fileCard, name, 0, 78 - i%6*33, 511, 27, cream, () => choose(here ? t.id : t.key));
            }
            if (page > 0) Key(fileCard, "Previous", -175, -139, 144, 27, rose, () => ChooseParent(page-1, choose, back));
            Key(fileCard, "Back", 0, -139, 144, 27, cream, back);
            if (all.Count > (page+1)*6) Key(fileCard, "Next", 175, -139, 144, 27, rose, () => ChooseParent(page+1, choose, back));
            packNote.text = "Other packs must be installed for their traits to work.";
        }

        void ParentPart(Action<string> choose, Action back)
        {
            AnimalCard("Which part?", back);
            int i = 0;
            foreach (string part in Wardrobe.GetPatternParts(trait.species))
            {
                string use = part;
                Key(fileCard, PatternLabel(use), -176 + 176*(i%3), 85 - 63*(i/3), 163, 37, cream,
                    () => ChooseColor(use, choose, () => ParentPart(choose, back)));
                i++;
            }
            Key(fileCard, "Cancel", 0, -139, 150, 27, rose, back);
        }

        void ChooseColor(string part, Action<string> choose, Action back)
        {
            AnimalCard(PatternLabel(part) + " color", back);
            if (ParentColors)
            {
                int i = 0;
                foreach (var color in ParentColors.colorDictionary.Values.Where(c => BreedingPairs.ValidColor(c.id)).OrderBy(c => c.ColorName))
                {
                    string key = part + ":" + color.id;
                    var button = Key(fileCard, color.ColorName, -230 + 153*(i%4), 122 - 31*(i/4), 145, 26, cream, () => choose(key), 15);
                    var text = Caption(button).rectTransform;
                    text.sizeDelta = new Vector2(115, 23);
                    text.anchoredPosition = new Vector2(11, 0);
                    Fill(button.transform, -59, 0, 16, 16, 0x804140);
                    Fill(button.transform, -59, 0, 14, 14, 0xffffff).color = color.color;
                    i++;
                }
            }
            else packNote.text = "Couldn't load the game's animal colors.";
            Key(fileCard, "Back", 0, -139, 150, 27, rose, back);
        }
    }
}
