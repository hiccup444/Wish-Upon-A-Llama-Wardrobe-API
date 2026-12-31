using System;
using UnityEngine;
using UnityEngine.UI;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    internal sealed partial class AnimalDresser
    {
        internal static readonly string[] dyes = { "#FF829E", "#FB956C", "#FFDF7D", "#8FE6A5", "#58D3DF",
            "#81ABFF", "#C69BF8", "#BA927C", "#646277" };

        void Draw()
        {
            if (panel)
            {
                panel.gameObject.SetActive(false);
                Destroy(panel.gameObject);
            }
            controls.Clear();
            panel = Box(info.transform, "Animal wardrobe", 0, 0, 662, 360, Color.clear);
            Label(panel, animal.animalName, -226, 110, 132, 30, 19);
            string type = Loc.AnimalType(animal.type) + TraitRules.Extras(Genes.Get(preview.coloring));
            Label(panel, type, -226, 84, 130, 26, 14);
            var border = Box(panel, "Frame", 78, 1, 453, 319, edge);
            card = Box(border, "Wardrobe", 0, 0, 449, 315, paper);
            var title = editing ? "Edit traits" : "Animal wardrobe";
            bool change = Dirty();
            bool switchable = genetics && clothes;
            Label(card, title, switchable ? -90 : 0, 132, 230, 30, 19);
            if (switchable)
            {
                if (!change)
                    Key(editing ? "Outfits" : "Edit traits", 140, 132, 126, 25, () => Show(!editing));
                else Label(card, "Unsaved changes", 138, 132, 158, 24, 13);
            }
            if (confirm)
            {
                Review();
                return;
            }

            int start = page * pageSize;
            int target = 0;
            for (int i = start; i < Math.Min(choices.Count, start + pageSize); i++)
            {
                var item = choices[i];
                bool current = selected == item;
                if (current) target = i - start;
                int y = 94 - 29 * (i - start);
                string slot = editing ? (item.part == null ? item.slot : item.part + " color") : item.clothing.slot;
                string state = Has(item) ? (editing ? "Active" : "Wearing") :
                    editing ? "$" + item.Price + " base" : AnimalCloset.Available(item) ? "Owned" : "$" + item.clothing.Cost;
                var row = Key("", 0, y, 414, 26, () => Choose(item), current ? gold : Color.white);
                row.name = item.name;
                Label(row.transform, ItemName(item), -100, 0, 198, 24, 14);
                Label(row.transform, slot, 57, 0, 106, 24, 13);
                Label(row.transform, state, 157, 0, 91, 24, 13);
            }
            if (choices.Count > pageSize)
            {
                int last = (choices.Count - 1) / pageSize;
                Key("<", -62, -50, 42, 21, () => Turn(page == 0 ? last : page - 1));
                Label(card, (page + 1) + " / " + (last + 1), 0, -50, 77, 21, 13);
                Key(">", 62, -50, 42, 21, () => Turn(page == last ? 0 : page + 1));
            }
            Details();
            Key("Cancel", -138, -130, 115, 27, () => Hide(true));
            if (Has(selected))
                Key(editing ? "Remove" : "Take off", 0, -130, 112, 27, Remove);
            if (change)
                Key(editing ? "Review" : "Apply", 138, -130, 115, 27, Apply, gold);
            Focus(target + (switchable && !change ? 1 : 0));
        }

        string ItemName(Trait item)
        {
            bool duplicate = false;
            foreach (var other in choices)
            {
                if (other == item || !string.Equals(other.name, item.name, StringComparison.OrdinalIgnoreCase)) continue;
                if (other.packName == item.packName) return item.name + " (" + item.key + ")";
                duplicate = true;
            }
            return duplicate ? item.name + " (" + item.packName + ")" : item.name;
        }

        static string Summary(string action, string[] names)
        {
            if (names.Length == 1) return action + "   " + names[0];
            return action + " " + names.Length + " traits   " + string.Join(", ", names);
        }

        void Review()
        {
            var added = traits.FindAll(t => Array.IndexOf(inherited, t) < 0);
            var removed = Array.FindAll(inherited, t => !traits.Contains(t));
            Label(card, "Change " + animal.animalName + "'s traits?", 0, 91, 418, 30, 17);
            if (added.Count > 0)
                Label(card, Summary("Add", added.ConvertAll(ItemName).ToArray()), 0, 57, 408, 30, 15);
            if (removed.Length > 0)
                Label(card, Summary("Remove", Array.ConvertAll<Trait, string>(removed, ItemName)),
                    0, added.Count > 0 ? 25 : 57, 408, 30, 15);
            int price = animal.GetSaleValue(), next = preview.GetSaleValue();
            string sale = price == next ? "Sale price stays at $" + price : "Sale price   $" + price + "  to  $" + next;
            if (animal.breed != preview.breed)
                Label(card, animal.breed + "  to  " + preview.breed, 0, -6, 405, 26, 15);
            Label(card, sale, 0, -34, 405, 24, 16);
            Label(card, "Existing offspring keep their traits.", 0, -63, 411, 24, 14);
            Key("Back", -94, -111, 130, 29, () => { confirm = false; Draw(); });
            Key("Confirm", 94, -111, 130, 29, Apply, gold);
            Focus(0);
        }

        void Turn(int next)
        {
            page = next;
            selected = choices[next * pageSize];
            warning = null;
            Draw();
        }

        void Details()
        {
            if (warning != null)
            {
                Label(card, warning, 0, -86, 404, 39, 14);
                return;
            }
            if (editing)
            {
                Label(card, selected.packName + "  /  " + selected.rarity, 0, -75, 410, 20, 14);
                Label(card, "Pick a trait to replace the one in its slot.", 0, -96, 415, 19, 13);
                return;
            }
            if (!AnimalCloset.Available(selected))
            {
                Label(card, "Available at " + Rules.ShopName(selected.clothing.shop), 0, -86, 404, 29, 15);
                return;
            }
            if (!Has(selected) || !selected.clothing.dyeable)
            {
                Label(card, Has(selected) ? selected.name + " can't be dyed." : "Choose an item to try it on.",
                    0, -86, 403, 31, 14);
                return;
            }
            Label(card, "Dye", -180, -86, 55, 28, 15);
            var worn = Array.Find(outfit, i => i.item == selected);
            for (int i = 0; i < dyes.Length; i++)
            {
                string color = dyes[i];
                var button = Key("", -138 + i * 30, -86, 26, 26, () => Dye(color),
                    string.Equals(color, worn.Dye, StringComparison.OrdinalIgnoreCase) ? edge : Color.white);
                button.name = "Dye " + color;
                Box(button.transform, "Color", 0, 0, 18, 18, Trait.Hex(color)).GetComponent<Image>().raycastTarget = false;
            }
            Key("Original", 167, -86, 79, 25, () => Dye(null));
        }
    }
}
