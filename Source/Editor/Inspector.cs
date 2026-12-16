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
        readonly Button[] pages = new Button[4];
        readonly RectTransform[] sides = new RectTransform[4];
        int pageIndex;
        Button draw, hair, shopKey, unlockKey, directionKey, framesKey, wearKey;
        TMP_Text moveTarget, moveDetail;
        Image hairTick, dyeTick;
        TMP_InputField sidebarPrice;
        static readonly string[] drawModes = { "Automatic", "Behind body", "Under hair", "Over hair" };
        static readonly int[] priorities = { 100, -1, 3, 9 };

        void Sidebars()
        {
            var names = new[] { "Fit", "Layers", "Shop", "NPCs" };
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                pages[i] = Key(panel, names[i], 106+i*53, 99, 50, 26, rose, () => SwitchTab(n));
                pages[i].transform.GetChild(0).gameObject.SetActive(false);
                var r = sides[i] = Box(panel, names[i], 186, -25, 212, 224);
                Fill(r, 0, 0, 212, 224, paper);
            }
            var fit = sides[0];
            Label(fit, "Move artwork", -94, 88, 188, 20);
            Label(fit, "Direction", -94, 62, 65, 16);
            directionKey = Key(fit, "All views", 33, 63, 122, 22, rose,
                () => ListAt(panel, 219, 38, 122, labels, view, Face), 16);
            Label(fit, "Frames", -94, 33, 65, 16);
            framesKey = Key(fit, "All frames", 33, 34, 122, 22, rose, ChooseFrames, 16);
            foreach (var key in new[] { directionKey, framesKey })
            {
                Arrow(key.transform, 50, 0, 0);
                Caption(key).rectTransform.anchoredPosition = new Vector2(-6,0);
            }
            MoveKey(fit, -50, 5, 0, 1);
            MoveKey(fit, -83, -22, -1, 0);
            MoveKey(fit, -17, -22, 1, 0);
            MoveKey(fit, -50, -49, 0, -1);
            Text(fit, "Adjustment", 48, 7, 90, 16);
            offsetX = Text(fit, "", 48, -12, 87, 15);
            offsetY = Text(fit, "", 48, -30, 87, 15);
            reset = Key(fit, "Reset", 48, -52, 91, 19, cream, ResetView, 15);
            Fill(fit, 0, -86, 191, 35, 0xffe4b6);
            moveTarget = Text(fit, "", 0, -78, 182, 16);
            moveDetail = Text(fit, "", 0, -94, 182, 14);
            var order = sides[1];
            Label(order, "Layer order", -94, 88, 188, 20);
            Label(order, "Choose what sits in front when pieces overlap.", -94, 60, 188, 14).rectTransform.sizeDelta = new Vector2(188,36);
            Label(order, "Draw", -94, 28, 66, 16);
            draw = Key(order, "Automatic", 42, 29, 104, 22, rose, () =>
                ListAt(panel, 221, 4, 133, drawModes, Array.IndexOf(priorities, Order()), i => { if (Order() != priorities[i]) ChangeLayers(l => l.order = priorities[i]); }));
            Rule(order, 8, 188);
            Arrow(draw.transform, 42, 0, 0);
            Caption(draw).rectTransform.anchoredPosition = new Vector2(-5,0);
            hair = CheckKey(order, "Hide hair under this piece", -10, () => HideSlot("HairStyle"), out hairTick);
            CheckKey(order, "Let players dye this piece", -35, () => { item.dyeable = !item.dyeable; Changed(); }, out dyeTick);
            wearKey = Key(order, "Slot", 0, -60, 188, 20, rose, ChooseLayer, 16);
            Arrow(wearKey.transform, 83, 0, 0);
            Key(order, "More layer options >", 0, -89, 188, 22, cream, LayerOptions);

            var shop = sides[2];
            Label(shop, "Where to find it", -94, 88, 188, 20);
            shopKey = Key(shop, "No shop", 0, 62, 188, 22, rose, () =>
            {
                merchant = Array.IndexOf(Rules.shops, item.shop);
                PickShop();
            });
            Arrow(shopKey.transform, 84, 0, 0);
            Label(shop, "Price", -94, 31, 81, 16);
            Text(shop, "$", 23, 31, 18, 17);
            sidebarPrice = Input("Price", "0", 63, 32, 62, 9, shop);
            sidebarPrice.contentType = TMP_InputField.ContentType.IntegerNumber;
            sidebarPrice.onValueChanged.AddListener(value =>
            {
                int price;
                save.interactable = dirty || (item != null && ReadCost(value, out price) && price != item.price);
            });
            sidebarPrice.onEndEdit.AddListener(SetPrice);
            Rule(shop, 12, 188);
            Label(shop, "When to unlock", -94, -6, 188, 16);
            unlockKey = Key(shop, "Right away", 0, -28, 188, 22, rose, OpenUnlocks);
            Arrow(unlockKey.transform, 84, 0, 0);
            Key(shop, "Preview shop icon >", 0, -89, 188, 22, cream, OpenShop);
            MakeTownPanel();
        }

        Button CheckKey(RectTransform parent, string name, int y, Action action, out Image tick)
        {
            var b = Key(parent, name, 0, y, 188, 20, paper, action, 16);
            b.transform.GetChild(0).gameObject.SetActive(false);
            var caption = Caption(b);
            caption.rectTransform.sizeDelta = new Vector2(163,20);
            caption.rectTransform.anchoredPosition = new Vector2(10,0);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            Fill(b.transform,-86,0,16,16,0xac5a4c);
            Fill(b.transform,-86,0,13,13,cream);
            tick = Fill(b.transform,-86,0,9,9,0x568365);
            return b;
        }

        static bool ReadCost(string value, out int price)
        {
            return int.TryParse(value, out price) && price >= 0 && price <= Rules.maxPrice;
        }

        void SetPrice(string value)
        {
            if (item == null || item.shop == null) return;
            int cost;
            if (ReadCost(value, out cost))
            {
                sidebarPrice.SetTextWithoutNotify(cost.ToString());
                if (item.price == cost) return;
                item.price = cost;
                Changed();
            }
            else
            {
                sidebarPrice.SetTextWithoutNotify(item.price.ToString());
                status.text = "Use a price from 0 to " + Rules.maxPrice + ".";
            }
        }

        void MoveKey(RectTransform parent, int x, int y, int dx, int dy)
        {
            var key = Key(parent, "", x, y, 27, 23, rose, () => Move(dx, dy));
            key.name = dx == 0 ? dy > 0 ? "Up" : "Down" : dx > 0 ? "Right" : "Left";
            var arrow = Box(key.transform, "Move", 0, 0, 0, 0);
            arrow.localRotation = Quaternion.Euler(0, 0, dx != 0 ? 90*dx : dy > 0 ? 180 : 0);
            Arrow(arrow, 0, -2, 0);
            Fill(arrow, 0, 2, 2.5f, 5, 0x793e40);
            adjustments.Add(key);
        }

        static readonly string[] frameOptions = { "All frames", "This animation", "Only this frame" };

        void ChooseLayer()
        {
            if (item.type != "Accessory")
            {
                ListAt(panel, 186, -85, 188, new[] { "Lower layer", "Upper layer" }, item.sortTop ? 1 : 0, i =>
                {
                    item.sortTop = i == 1;
                    Changed();
                });
                return;
            }
            var slots = new[] { "Other" }.Concat(Rules.extras).ToArray();
            ListAt(panel, 186, -85, 188, slots, Array.IndexOf(slots, item.slot ?? "Other"), i =>
            {
                string slot = i == 0 ? null : slots[i];
                if (slot == item.slot) return;
                if (item.npcs != null && item.npcs.Any(a => a.set != null && Together(a).Any()))
                {
                    status.text = "Separate matching pieces before changing slots.";
                    return;
                }
                if (Hidden(item, slot ?? item.type) || item.layers != null && item.layers.mask != null && item.layers.maskSlot == (slot ?? item.type))
                {
                    status.text = "A piece can't hide its own slot.";
                    return;
                }
                item.slot = slot;
                ClearReferences();
                Changed();
            });
        }

        void ChooseFrames()
        {
            ListAt(panel, 219, 9, 139, frameOptions, (int)scope, n =>
            {
                if (playing && n == (int)Frames.Current) Toggle();
                scope = (Frames)n;
                Select(view);
            });
        }

        void DescribeMove()
        {
            string direction = view == 0 ? "All views" : labels[view] + " view";
            if (item.layout != "animated")
            {
                moveTarget.text = direction;
                moveDetail.text = "Same placement in every animation";
            }
            else if (scope == Frames.Current)
            {
                moveTarget.text = direction + " / " + Motion.names[pose] + " frame " + (frameNumber + 1);
                int cell = Motion.Cell(pose, view-1, frameNumber);
                moveDetail.text = view == 0 ? "One frame in each of the four views" :
                    "Cell " + cell + "  /  Row " + (cell/8 + 1) + ", column " + (cell%8 + 1);
            }
            else
            {
                moveTarget.text = direction + " / " + (scope == Frames.All ? "All animations" : Motion.names[pose]);
                int count = scope == Frames.All ? 12 : Motion.count[pose];
                moveDetail.text = (view == 0 ? 4*count : count) + " frames move together";
            }
        }

        void SwitchTab(int n)
        {
            showOptions = false;
            options.gameObject.SetActive(false);
            pageIndex = n;
            Select(view);
        }

        void ResetTabs()
        {
            showOptions = false;
            options.gameObject.SetActive(false);
            pageIndex = 0;
            ClearTown();
            person = item.npcs != null && item.npcs.Length > 0 ? item.npcs[0].characterId : 5;
        }

        void RefreshSide()
        {
            for (int i = 0; i < sides.Length; i++)
            {
                sides[i].gameObject.SetActive(i == pageIndex && !showOptions);
                Paint(pages[i], i == pageIndex ? paper : 0xeaa78a);
            }
            stage.gameObject.SetActive(pageIndex != 3);
            town.gameObject.SetActive(pageIndex == 3);
            if (item == null) return;
            if (pageIndex == 3) { DrawTown(); return; }
            ReleaseTownArt();
            Caption(directionKey).text = labels[view];
            framesKey.interactable = item.layout == "animated";
            Caption(framesKey).text = frameOptions[(int)scope];
            int n = Array.IndexOf(priorities, Order());
            Caption(draw).text = n < 0 ? "Order " + Order() : drawModes[n];
            bool hidden = Hidden(item, "HairStyle");
            hair.interactable = item.type != "HairStyle";
            hairTick.enabled = hidden;
            dyeTick.enabled = item.dyeable;
            wearKey.gameObject.SetActive(item.type != "HairStyle");
            Caption(wearKey).text = item.type == "Accessory" ? "Slot: " + (item.slot ?? "Other") :
                item.sortTop ? "Upper layer" : "Lower layer";
            Caption(shopKey).text = ShopName(item.shop);
            Caption(unlockKey).text = item.unlock == null ? "Right away" : "Unlock conditions";
            sidebarPrice.interactable = item.shop != null;
            if (!sidebarPrice.isFocused) sidebarPrice.SetTextWithoutNotify(item.price.ToString());
        }

        int Order() { return item.layers == null ? 100 : item.layers.order; }

        static bool Hidden(Cosmetic c, string name)
        {
            return c.layers != null && c.layers.hide != null && Array.IndexOf(c.layers.hide, name) >= 0;
        }

        static readonly string[] worn = { "", "", "", "Bottoms", "Tops", "HairStyle", "Accessory", "Glasses", "Earrings", "Hat" };

        bool Concealed(int layer)
        {
            if (layer < 3 || item == null || mannequin && !showOptions) return false;
            if (Hidden(item, worn[layer])) return true;
            foreach (var other in references)
                if (other != null && !Replaced(other) && Hidden(other.definition, worn[layer])) return true;
            return false;
        }

        readonly float[] depth = new float[10];
        readonly int[] stack = new int[10];

        void PreviewOrder(int direction, bool upper)
        {
            // Sort the art first. Onion skins share the same parent.
            for (int j = 0; j < stack.Length; j++)
            {
                float order = j < 3 ? 0 : j == 5 ? 3.5f : j - 2;
                if (!upper && (j == 3 || j == 4)) order = 5 - j;
                var p = ForLayer(j);
                if (p != null && p.definition.layers != null)
                {
                    int custom = p.definition.layers.Order(direction);
                    if (custom != 100) order = custom;
                }
                depth[j] = order;
                int n = j;
                while (n > 0 && depth[stack[n-1]] > order)
                {
                    stack[n] = stack[n-1];
                    n--;
                }
                stack[n] = j;
            }
            for (int i = 0; i < stack.Length; i++)
                layers[direction,stack[i]].transform.SetSiblingIndex(i);
        }

        void ChangeLayers(Action<ClothingLayers> change)
        {
            var old = item.layers;
            var copy = old == null ? new ClothingLayers() : new ClothingLayers {
                order = old.order, directions = old.directions, hide = old.hide, back = old.back,
                mask = old.mask, maskSlot = old.maskSlot, dyeMask = old.dyeMask
            };
            change(copy);
            if (copy.order == 100 && copy.directions == null && copy.hide == null && copy.back == null &&
                copy.mask == null && copy.dyeMask == null) copy = null;
            if (copy == old) return;
            item.layers = copy;
            Changed();
        }

        void HideSlot(string name)
        {
            ChangeLayers(l =>
            {
                var slots = new List<string>(l.hide ?? new string[0]);
                if (!slots.Remove(name)) slots.Add(name);
                l.hide = slots.Count == 0 ? null : slots.ToArray();
            });
        }

        void LayerOptions()
        {
            FileCard("More layer options");
            var hidden = new List<string>(item.layers == null || item.layers.hide == null ? new string[0] : item.layers.hide);
            Text(fileCard, "Hide these pieces while wearing " + item.name, 0, 120, 545, 19);
            for (int i = 3; i < worn.Length; i++)
            {
                string slot = worn[i];
                var b = Button(fileCard, slot == "HairStyle" ? "Hair" : slot, -207 + ((i-3)%4)*138, 84 - ((i-3)/4)*33, 132, null);
                var key = b.GetComponent<Button>();
                key.onClick.AddListener(() =>
                {
                    if (!hidden.Remove(slot)) hidden.Add(slot);
                    b.color = hidden.Contains(slot) ? activeColor : Color.white;
                });
                key.interactable = i != LayerIndex(item);
                if (hidden.Contains(slot)) b.color = activeColor;
            }
            Text(fileCard, "Set a different draw order for each view. Leave blank to follow Draw.", 0, 8, 543, 17);
            var fields = new TMP_InputField[4];
            for (int i = 0; i < 4; i++)
            {
                int v;
                string value = item.layers != null && item.layers.directions != null &&
                    item.layers.directions.TryGetValue(Piece.facing[i], out v) ? v.ToString() : "";
                Text(fileCard, labels[i+1], -208+138*i, -24, 116, 18);
                fields[i] = Input(labels[i+1], value, -208+138*i, -55, 116, 2);
            }
            var note = Text(fileCard, "Use -9 to 9. Higher numbers draw in front.", 0, -97, 545, 16);
            Button(fileCard, "Cancel", -120, -146, 180, HideFiles);
            Button(fileCard, "Apply", 120, -146, 180, () =>
            {
                var values = new Dictionary<string,int>();
                for (int i = 0; i < 4; i++)
                {
                    if (fields[i].text == "") continue;
                    int n;
                    if (!int.TryParse(fields[i].text, out n) || n < -9 || n > 9) { note.text = "Choose a number from -9 to 9."; return; }
                    values[Piece.facing[i]] = n;
                }
                HideFiles();
                var old = item.layers ?? new ClothingLayers();
                if ((old.hide ?? new string[0]).SequenceEqual(hidden) &&
                    values.Count == (old.directions == null ? 0 : old.directions.Count) &&
                    values.All(pair => old.directions.Contains(pair))) return;
                ChangeLayers(l =>
                {
                    l.directions = values.Count == 0 ? null : values;
                    l.hide = hidden.Count == 0 ? null : hidden.ToArray();
                });
            });
        }
    }
}
