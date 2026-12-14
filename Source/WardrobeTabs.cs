using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        RectTransform town;
        int person;
        Button who, pairKey, adjustFit, removeFit;
        bool replacingSeason;
        TMP_Text personName, pieceName, partnerName, townNote;
        readonly Button[] months = new Button[4];
        Image portrait, firstLayer, secondLayer, firstIcon, otherIcon;
        Sprite[] portraits;
        Piece fitted, matching;
        int partner;
        readonly Dictionary<int,NpcOutfit[]> npcRows = new Dictionary<int,NpcOutfit[]>();
        readonly Dictionary<int,NpcOutfit[]> originals = new Dictionary<int,NpcOutfit[]>();
        Dictionary<int,NpcOutfit[]> partners = new Dictionary<int,NpcOutfit[]>();

        void MakeTownPanel()
        {
            town = Box(panel, "Matching outfit", 0, 0, 0, 0);
            var card = Box(town, "Town preview", -212, -31, 157, 210);
            card.gameObject.AddComponent<Image>().color = Colour(0xfff6cb);
            card.gameObject.AddComponent<RectMask2D>();
            portrait = Fill(card, 0, 0, 0, 0, 0xffffff);
            firstLayer = Fill(card, 0, 0, 0, 0, 0xffffff);
            secondLayer = Fill(card, 0, 0, 0, 0, 0xffffff);
            personName = Text(card, "", 0, -91, 150, 19);
            Label(town, "Matching outfit", -126, 62, 191, 20);
            Label(town, "These pieces are worn together.", -126, 41, 192, 14);
            Fill(town, -29, 9, 193, 36, paper);
            Fill(town, -29, -33, 193, 36, paper);
            firstIcon = Fill(town, -106, 9, 23, 23, 0xffffff);
            otherIcon = Fill(town, -106, -33, 23, 23, 0xffffff);
            firstIcon.preserveAspect = otherIcon.preserveAspect = true;
            pieceName = Label(town, "", -88, 9, 147, 16);
            partnerName = Label(town, "", -88, -33, 145, 16);
            pairKey = Key(town, "Add matching piece", -29, -70, 193, 22, cream, PickPartner);
            Fill(town, -29, -122, 193, 28, 0xffe4b6);
            townNote = Text(town, "", -29, -122, 182, 14);
            var side = sides[3];
            Label(side, "Who wears it?", -94, 88, 180, 20);
            who = Key(side, "NPC", 0, 62, 188, 22, rose, ChooseNpc);
            Arrow(who.transform, 84, 0, 0);
            Rule(side, 42, 188);
            Label(side, "When to wear it", -94, 24, 188, 17);
            for (int i = 0; i < months.Length; i++)
            {
                int n = i;
                months[i] = Key(side, Rules.seasons[i], -48+96*(i%2), 0-29*(i/2), 91, 22, cream, () => Season(n));
            }
            removeFit = Key(side, "Remove assignment", 0, -58, 188, 21, rose, RemoveFit, 16);
            adjustFit = Key(side, "Adjust fit >", 0, -89, 188, 22, cream, OpenNpcs);
        }

        void ReleaseTownArt()
        {
            if (fitted != null) fitted.Dispose();
            if (matching != null) matching.Dispose();
            fitted = matching = null;
        }

        void ClearTown()
        {
            ReleaseTownArt();
            portraits = null;
            partner = -1;
            originals.Clear();
            npcRows.Clear();
            partners = new Dictionary<int,NpcOutfit[]>();
        }

        void ChooseNpc()
        {
            FileCard("Who wears it?");
            var order = Enumerable.Range(0, people.Length).OrderBy(i => people[i]).ToArray();
            SearchRows(fileCard, order.Select(i => people[i] + (FindFit(item.npcs,i) == null ? "" : "    *")).ToArray(), i =>
            {
                person = order[i];
                HideFiles();
                Select(view);
            });
            Button(fileCard, "Back", 0, -149, 165, HideFiles);
        }

        static NpcOutfit FindFit(NpcOutfit[] list, int id)
        {
            return list == null ? null : list.FirstOrDefault(f => f.characterId == id);
        }

        NpcOutfit[] Assignments(int i)
        {
            NpcOutfit[] fits;
            if (partners.TryGetValue(i, out fits) || originals.TryGetValue(i, out fits)) return fits;
            if (!npcRows.TryGetValue(i, out fits))
            {
                fits = file.items[i]["npcs"] == null ? null : file.Read(i).npcs;
                npcRows[i] = fits;
            }
            return fits;
        }

        IEnumerable<int> Together(NpcOutfit fit)
        {
            if (fit == null || fit.set == null) yield break;
            for (int i = 0; i < file.items.Count; i++)
            {
                if (i == index) continue;
                var other = FindFit(Assignments(i), fit.characterId);
                if (other != null && other.set == fit.set) yield return i;
            }
        }

        static NpcOutfit WithSet(NpcOutfit fit, string set, int bits)
        {
            return new NpcOutfit {
                characterId = fit.characterId, set = set, texture = fit.texture, x = fit.x, y = fit.y,
                seasons = bits == 15 ? null : Rules.seasons.Where((s,n) => (bits & (1 << n)) != 0).ToArray()
            };
        }

        static NpcOutfit[] ReplaceFit(NpcOutfit[] list, int id, NpcOutfit replacement)
        {
            var next = new List<NpcOutfit>(list ?? new NpcOutfit[0]);
            int i = next.FindIndex(f => f.characterId == id);
            if (replacement == null) { if (i >= 0) next.RemoveAt(i); }
            else if (i >= 0) next[i] = replacement;
            else next.Add(replacement);
            return next.Count == 0 ? null : next.ToArray();
        }

        void SetPartner(int i, int id, NpcOutfit fit)
        {
            var current = Assignments(i);
            if (!originals.ContainsKey(i)) originals.Add(i, current);
            partners = new Dictionary<int,NpcOutfit[]>(partners);
            partners[i] = ReplaceFit(current, id, fit);
        }

        void UpdateSets(NpcOutfit[] next)
        {
            if (item.npcs == null) return;
            foreach (var old in item.npcs)
            {
                if (old.set == null) continue;
                var fit = FindFit(next, old.characterId);
                if (fit != null && fit.set != old.set) fit = null;
                if (Seasons(old) == Seasons(fit)) continue;
                foreach (int i in Together(old).ToArray())
                {
                    var other = FindFit(Assignments(i), old.characterId);
                    SetPartner(i, old.characterId, fit == null ? null : WithSet(other, old.set, Seasons(fit)));
                }
            }
        }

        void ConfirmRemoval(int id, bool linked, Action remove)
        {
            bool nested = fileCard;
            if (nested) OpenPicker("Remove assignment?");
            else FileCard("Remove assignment?");
            var card = nested ? picker : fileCard;
            Text(card, "Remove " + (linked ? "this matching outfit" : "this piece") + " from " + people[id] + "?", 0, 62, 535, 22);
            Text(card, "This clears the fit and any custom PNG links for this character.", 0, 14, 540, 18);
            Text(card, "The artwork stays in your folder.", 0, -16, 540, 18);
            Action back = () => { if (nested) ClosePicker(); else HideFiles(); };
            Button(card, "Cancel", -120, -123, 205, back);
            Button(card, "Remove", 120, -123, 205, () => { back(); remove(); });
        }

        void RemoveFit()
        {
            var fit = FindFit(item.npcs, person);
            if (fit == null) return;
            int id = person;
            ConfirmRemoval(id, fit.set != null, () =>
            {
                var next = ReplaceFit(item.npcs, id, null);
                UpdateSets(next);
                item.npcs = next;
                Changed();
            });
        }

        void Season(int n)
        {
            var current = FindFit(item.npcs, person);
            int bits = replacingSeason ? 1 << n : Seasons(current) ^ (1 << n);
            if (bits == 0)
            {
                // Keep the fit until the replacement season is picked.
                replacingSeason = true;
                Paint(months[n], cream);
                townNote.text = "Choose a replacement for " + Rules.seasons[n] + ".";
                status.text = Rules.seasons[n] + " stays assigned until you choose another season.";
                return;
            }
            var fit = current ?? new NpcOutfit { characterId = person };
            var next = ReplaceFit(item.npcs, person, WithSet(fit, fit.set, bits));
            UpdateSets(next);
            item.npcs = next;
            Changed();
        }

        void PickPartner()
        {
            var options = new List<int>();
            for (int i = 0; i < file.items.Count; i++)
            {
                if (i == index || i == partner) continue;
                var row = file.items[i];
                int layer = LayerIndex(new Cosmetic { type = (string)row["type"], slot = (string)row["slot"] });
                if (layer < 0 || layer == LayerIndex(item)) continue;
                try
                {
                    var npc = FindFit(Assignments(i), person);
                    if (npc == null || npc.set == null) options.Add(i);
                }
                catch (System.IO.IOException) { continue; }
            }
            if (options.Count == 0 && partner < 0)
            {
                townNote.text = "Add a different slot in File > Add piece.";
                return;
            }
            FileCard("Wear together on " + people[person]);
            if (options.Count > 0)
                SearchRows(fileCard, options.Select(i => (string)file.items[i]["name"]).ToArray(), n => MatchPiece(options[n]));
            else Text(fileCard, "No other pieces fit this outfit.", 0, 0, 460, 20);
            Button(fileCard, "Back", -136, -149, 240, HideFiles);
            if (partner >= 0) Button(fileCard, "Wear separately", 136, -149, 240, () => MatchPiece(-1));
        }

        void MatchPiece(int choice)
        {
            HideFiles();
            ApplyMatch(choice, false);
        }

        void ApplyMatch(int choice, bool confirmed)
        {
            try
            {
                var fit = FindFit(item.npcs, person);
                if (fit == null) return;
                var previous = Together(fit).ToArray();
                if (previous.Length > 1) { townNote.text = "Edit larger sets in the pack file."; return; }
                NpcOutfit other = null;
                if (choice >= 0)
                {
                    other = FindFit(Assignments(choice), person) ?? new NpcOutfit { characterId = person };
                    if (other.set != null) { townNote.text = "Already in another matching outfit."; return; }
                    if (!confirmed && FindFit(Assignments(choice), person) != null && Seasons(other) != Seasons(fit))
                    {
                        FileCard("Change seasons?");
                        Text(fileCard, (string)file.items[choice]["name"] + " already has different seasons for " + people[person] + ".", 0, 54, 540, 20);
                        Text(fileCard, "Use the same seasons as " + item.name + " for both pieces?", 0, 14, 540, 20);
                        Button(fileCard, "Cancel", -122, -115, 200, HideFiles);
                        Button(fileCard, "Use these seasons", 122, -115, 200, () => { HideFiles(); ApplyMatch(choice,true); });
                        return;
                    }
                    var check = file.Read(choice);
                    if (LayerIndex(check) == LayerIndex(item)) return;
                    file.Preview(choice, other.texture == null ? check : check.Fitting(other.texture)).Dispose();
                }
                if (previous.Length > 0)
                {
                    var old = FindFit(Assignments(previous[0]), person);
                    SetPartner(previous[0], person, WithSet(old, null, Seasons(old)));
                }
                string set = choice < 0 ? null : fit.set ?? "pair-" + Guid.NewGuid().ToString("N").Substring(0,10);
                if (choice >= 0) SetPartner(choice, person, WithSet(other, set, Seasons(fit)));
                item.npcs = ReplaceFit(item.npcs, person, WithSet(fit, set, Seasons(fit)));
                Changed();
            }
            catch (Exception e) { status.text = e.Message; }
        }

        void DrawTown()
        {
            replacingSeason = false;
            ReleaseTownArt();
            var fit = FindFit(item.npcs, person);
            int bits = Seasons(fit);
            personName.text = Caption(who).text = people[person];
            Caption(adjustFit).text = "Adjust fit on " + people[person] + " >";
            for (int i = 0; i < 4; i++) Paint(months[i], (bits & (1 << i)) != 0 ? gold : cream);
            if (portraits == null)
            {
                portraits = new Sprite[people.Length];
                foreach (var npc in Resources.FindObjectsOfTypeAll<CharacterInfo>())
                    if (npc && npc.id >= 0 && npc.id < people.Length && npc.image) portraits[npc.id] = npc.image;
            }
            pieceName.text = item.name;
            firstIcon.sprite = preview.icon;
            firstIcon.enabled = preview.icon;
            secondLayer.enabled = otherIcon.enabled = firstLayer.enabled = false;
            partnerName.text = "No matching piece";
            removeFit.interactable = bits != 0;
            pairKey.interactable = bits != 0;
            portrait.sprite = portraits[person];
            portrait.enabled = portrait.sprite;
            try
            {
                var linked = Together(fit).ToList();
                if (linked.Count > 1) pairKey.interactable = false;
                partner = linked.Count == 0 ? -1 : linked[0];
                Caption(pairKey).text = partner == -1 ? "Add matching piece" : "Change matching piece";
                townNote.text = bits == 0 ? "Preview only. Pick a season to assign." : linked.Count > 1 ?
                    "Showing two pieces of a larger set." : partner < 0 ? "Worn on its own." : "Seasons apply to both pieces.";
                if (!portrait.enabled) { townNote.text = "Preview unavailable."; return; }
                var origin = new Vector2(0,-58);
                const float scale = 4.6f;
                portrait.rectTransform.sizeDelta = portrait.sprite.rect.size * scale;
                portrait.rectTransform.anchoredPosition = origin + (.5f*portrait.sprite.rect.size - portrait.sprite.pivot)*scale;
                if (fit == null) fit = new NpcOutfit { characterId = person };
                if (fit.texture != null) fitted = file.Preview(index, item.Fitting(fit.texture));
                Dress(firstLayer, fitted ?? preview, fit, origin, scale);
                if (partner == -1)
                {
                    if (TownOrder(item, null) < 0) firstLayer.transform.SetAsFirstSibling();
                    else firstLayer.transform.SetAsLastSibling();
                    personName.transform.SetAsLastSibling();
                    return;
                }
                var other = file.Read(partner);
                var match = FindFit(Assignments(partner), person);
                matching = file.Preview(partner, match.texture == null ? other : other.Fitting(match.texture));
                partnerName.text = other.name;
                otherIcon.sprite = matching.icon;
                otherIcon.enabled = matching.icon;
                Dress(secondLayer, matching, match, origin, scale);
                int first = TownOrder(item, other);
                int second = TownOrder(other, item);
                personName.transform.SetAsLastSibling();
                if (first > second) firstLayer.transform.SetSiblingIndex(2);
                else secondLayer.transform.SetSiblingIndex(2);
                portrait.transform.SetSiblingIndex((first < 0 ? 1 : 0) + (second < 0 ? 1 : 0));
                firstLayer.enabled &= !Hidden(other, item.slot ?? item.type);
                secondLayer.enabled &= !Hidden(item, other.slot ?? other.type);
                if (!firstLayer.enabled || !secondLayer.enabled) townNote.text = "One piece hides the other. Check Layers.";
            }
            catch (Exception e) { townNote.text = e.Message; }
        }

        static int TownOrder(Cosmetic piece, Cosmetic other)
        {
            int order = piece.layers == null ? 100 : piece.layers.Order(0);
            if (order != 100) return order;
            int layer = LayerIndex(piece);
            if (layer >= 5) return layer - 2;
            var top = piece.type == "Tops" ? piece : other;
            var bottom = piece.type == "Bottoms" ? piece : other;
            bool above = top != null && top.type == "Tops" && top.sortTop &&
                !(bottom != null && bottom.type == "Bottoms" && bottom.sortTop);
            return (piece.type == "Tops") == above ? 2 : 1;
        }

        void Dress(Image image, Piece piece, NpcOutfit fit, Vector2 origin, float scale)
        {
            var front = TownFrame.Front(person);
            image.sprite = piece.frames[front.Index(piece)];
            image.enabled = image.sprite;
            if (!image.enabled) return;
            var shift = Piece.Shift(piece.definition, piece.slot, 0, front.cell) + front.Adjust(piece, fit, portrait.sprite);
            image.rectTransform.sizeDelta = image.sprite.rect.size * scale;
            image.rectTransform.anchoredPosition = origin + (shift + new Vector2(0,piece.definition.height*.5f-3.2f))*scale;
        }
    }
}
