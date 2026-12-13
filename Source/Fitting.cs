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
        static readonly Color activeColor = new Color(1, .83f, .48f);
        static readonly string[] scopeNames = { "All", "View", "Pose", "Cell" };
        readonly Image[] scopes = new Image[4];
        int scope;
        string boxStyle;
        Image layerPage;
        RectTransform options;
        readonly TMP_Text[] captions = new TMP_Text[9];
        readonly Color[] colors = new Color[7];
        Color dye;
        readonly Dictionary<string, Sprite[]> sets = new Dictionary<string, Sprite[]>();
        readonly Piece[] references = new Piece[10];
        readonly byte[][] pairedHashes = new byte[10][];

        void PairItem(int layer, int source, Cosmetic def)
        {
            var hash = Fingerprint(file, def);
            references[layer] = file.Preview(source, def);
            pairedHashes[layer] = hash;
        }
        readonly List<BodyPart>[] outfits = new List<BodyPart>[6];
        readonly int[] styles = new int[6];
        readonly int[] colorIndex = new int[3];
        AnimalColors palette;
        int companion = -1;
        bool showOptions;

        void InitOffsets()
        {
            if (item.layout != "animated") return;
            if (item.poses == null) item.poses = new Dictionary<string, Offset>();
            if (item.frames == null) item.frames = new Dictionary<string, Offset>();
            foreach (string key in Piece.poses) if (!item.poses.ContainsKey(key)) item.poses[key] = new Offset();
            foreach (string key in Piece.numbers) if (!item.frames.ContainsKey(key)) item.frames[key] = new Offset();
        }

        void Face(int n)
        {
            if (scope != 3) scope = 1;
            Select(n);
        }

        void Scope(int n)
        {
            if (n > 1 && (item == null || item.layout != "animated")) return;
            if (n == 3 && playing) Toggle();
            scope = n;
            Select(scope == 0 || scope == 2 ? 0 : Mathf.Max(1, view));
        }

        Offset ActiveOffset()
        {
            if (item == null || scope == 0) return null;
            if (scope == 1) return item.views[Piece.facing[Mathf.Max(0, view - 1)]];
            if (scope == 2) return item.poses[Piece.poses[pose]];
            return item.frames[Piece.numbers[Motion.Cell(pose, Mathf.Max(0, view - 1), frameNumber)]];
        }

        string Hint()
        {
            if (showOptions) return "Style and color previews stay here. Slot, order and dye settings save to the item.";
            if (!expanded && preview.emptyCells == preview.frames.Length)
                return "Blank sheet. Draw on the PNG in File > Open folder, then switch back here.";
            if (scope == 3 && playing) return "Pause to adjust the current cell. Space pauses. Comma and period step.";
            string target = scope == 0 ? "All directions" : scope == 1 ? labels[view] + " view" :
                scope == 2 ? Motion.names[pose] + " pose" : "Cell #" + Motion.Cell(pose, view - 1, frameNumber);
            var offset = ActiveOffset();
            int x = offset == null ? item.x : offset.x;
            int y = offset == null ? item.y : offset.y;
            return target + (expanded ? "" : "   X " + x + "   Y " + y) +
                "     Arrows move   Space plays   Ctrl+R reloads   Ctrl+S saves";
        }

        void ResetView()
        {
            if (item == null) return;
            var v = ActiveOffset();
            Move(-(v == null ? item.x : v.x), -(v == null ? item.y : v.y));
        }

        void Move(int dx, int dy)
        {
            if (item == null) return;
            if (scope == 3 && playing) Toggle();
            var v = ActiveOffset();
            int x = Mathf.Clamp((v == null ? item.x : v.x) + dx, -32, 32);
            int y = Mathf.Clamp((v == null ? item.y : v.y) + dy, -32, 32);
            if (v == null) { item.x = x; item.y = y; }
            else { v.x = x; v.y = y; }
            Changed();
        }

        static void FitBounds(Piece piece, ref Vector2 min, ref Vector2 max)
        {
            var def = piece.definition;
            for (int i = 0; i < piece.frames.Length; i++)
            {
                int dir = piece.frames.Length == 4 ? i : Piece.Direction(i);
                Vector2 corner = Piece.Shift(def, piece.slot, dir, i) - Vector2.right * (def.width * .5f);
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner + new Vector2(def.width, def.height));
            }
        }

        static int LayerIndex(Piece piece)
        {
            return piece.definition.slot == null ? layerFor[piece.slot] : 7 + Array.IndexOf(Rules.extras, piece.definition.slot);
        }

        Piece ForLayer(int layer)
        {
            return preview != null && layer == LayerIndex(preview) ? preview : references[layer];
        }

        bool Replaced(Piece other)
        {
            return preview != null && LayerIndex(preview) == LayerIndex(other);
        }

        static int LayerIndex(Cosmetic item)
        {
            int slot = Array.IndexOf(Plugin.slots, item.type);
            if (slot < 0) return -1;
            if (item.slot == null) return layerFor[slot];
            int extra = Array.IndexOf(Rules.extras, item.slot);
            return extra < 0 ? -1 : 7 + extra;
        }

        void SetOrder(int i)
        {
            var top = ForLayer(4);
            var bottom = ForLayer(3);
            bool above = top != null ? top.definition.sortTop : NativeOrder(4);
            bool overalls = bottom != null ? bottom.definition.sortTop : NativeOrder(3);
            layers[i, 4].transform.SetSiblingIndex(above && !overalls ? 4 : 3);
        }

        bool NativeOrder(int j)
        {
            var pick = outfits[j][styles[j]];
            return pick && pick.sortTop;
        }

        void ClearReferences()
        {
            for (int i = 0; i < references.Length; i++)
            {
                if (references[i] != null) references[i].Dispose();
                references[i] = null;
                pairedHashes[i] = null;
            }
            companion = -1;
        }

        void ClearFit()
        {
            ReleaseCase();
            ClearReferences();
            sets.Clear();
            Array.Clear(outfits, 0, outfits.Length);
            scope = 0;
            showOptions = false;
            lastPath = null;
        }

        static string Sheet(BodyPart part)
        {
            var name = part.bodyPartSprite.name;
            int suffix = name.LastIndexOf('_');
            return suffix < 0 ? name : name.Substring(0, suffix);
        }

        void SetupFit()
        {
            var manager = Resources.FindObjectsOfTypeAll<BodyPartManager>().FirstOrDefault(o => o.name == "BodyPartManager");
            palette = Resources.FindObjectsOfTypeAll<AnimalColors>().FirstOrDefault(o => o.name == "AnimalColors");
            Array.Copy(tint, colors, colors.Length);
            dye = Color.white;
            Array.Clear(colorIndex, 0, colorIndex.Length);
            for (int j = 0; j < 6; j++)
            {
                sets[parts[j]] = new Sprite[48];
                outfits[j] = new List<BodyPart>();
                styles[j] = 0;
                if (manager && j >= 3)
                {
                    var group = j == 3 ? manager.bottoms : j == 4 ? manager.tops : manager.hairStyles;
                    foreach (var candidate in group)
                    {
                        if (!candidate || !candidate.bodyPartSprite || !candidate.bodyPartSprite.name.EndsWith("_0")) continue;
                        string sheet = Sheet(candidate);
                        if (!sets.ContainsKey(sheet)) sets[sheet] = new Sprite[48];
                        outfits[j].Add(candidate);
                    }
                }
            }
            foreach (var sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (!sprite) continue;
                string name = sprite.name;
                int split = name.LastIndexOf('_'), cell;
                if (split < 1 || !int.TryParse(name.Substring(split + 1), out cell) || cell < 0 || cell >= 48) continue;
                Sprite[] set;
                if (sets.TryGetValue(name.Substring(0, split), out set)) set[cell] = sprite;
            }
            for (int j = 0; j < 6; j++)
            {
                outfits[j].RemoveAll(part => sets[Sheet(part)].Any(sprite => !sprite));
                int initial = outfits[j].FindIndex(part => Sheet(part) == parts[j]);
                if (initial < 0) outfits[j].Insert(0, null);
                styles[j] = Math.Max(0, initial);
                if (j >= 3) outfits[j].Add(null);
                SetSprites(j);
            }

            options = Box(panel, "Layer settings", 0, -86, 584, 94);
            Copy(options.gameObject.AddComponent<Image>(), button);
            options.GetComponent<Image>().color = new Color(1, .94f, .89f);
            for (int i = 0; i < 9; i++)
            {
                int k = i;
                var control = Button(options, "Fit " + i, (i % 3 - 1) * 192, 31 - (i / 3) * 31, 187, () => Adjust(k));
                captions[i] = control.GetComponentInChildren<TMP_Text>();
            }
            options.gameObject.SetActive(false);
        }

        void SetSprites(int j)
        {
            var part = outfits[j][styles[j]];
            var set = sets[part ? Sheet(part) : parts[j]];
            bool hide = j >= 3 && styles[j] == outfits[j].Count - 1;
            for (int i = 0; i < 48; i++) sprites[j, i] = hide ? null : set[i];
        }

        void ShowLayers()
        {
            showOptions = !showOptions;
            options.gameObject.SetActive(showOptions);
            layerPage.color = showOptions ? activeColor : Color.white;
            layerPage.GetComponentInChildren<TMP_Text>().text = showOptions ? "Done" : "Layers";
            Select(view);
        }

        string Style(int j)
        {
            var custom = ForLayer(j);
            if (custom != null) return custom.definition.name;
            var part = outfits[j][styles[j]];
            return part ? part.name : sprites[j, 0] ? parts[j] : "Off";
        }

        void UpdateFit()
        {
            if (!showOptions) return;
            captions[0].text = "Skin " + (colorIndex[0] == 0 ? "Default" : colorIndex[0].ToString());
            captions[1].text = "Hair " + Style(5);
            captions[2].text = "Hair color " + (colorIndex[1] == 0 ? "Default" : colorIndex[1].ToString());
            captions[3].text = "Top " + Style(4);
            captions[4].text = "Bottom " + Style(3);
            captions[5].text = "Dye preview " + (colorIndex[2] == 0 ? "Off" : colorIndex[2].ToString());
            captions[6].text = item == null ? "Layer" : item.type == "Accessory" ? "Slot " + (item.slot ?? "Other") :
                item.type == "HairStyle" ? "Hair layer" : item.sortTop ? "Order: upper" : "Order: lower";
            captions[7].text = item != null && item.dyeable ? "Dyeable: yes" : "Dyeable: no";
            captions[8].text = "Pair " + (companion == -2 ? "Outfit" : companion < 0 ? "Off" : file.items[companion]["name"].ToString());
            for (int i = 0; i < 9; i++)
            {
                bool enable = i < 6 || item != null;
                if (i == 1 || i == 3 || i == 4) enable = ForLayer(i == 1 ? 5 : i == 3 ? 4 : 3) == null;
                if (i == 6) enable = item != null && item.type != "HairStyle";
                if (i == 8) enable = file != null && file.items.Count > 1;
                if (i == 5) enable = item != null && item.dyeable;
                if (i == 2 && ForLayer(5) != null) enable = false;
                captions[i].GetComponentInParent<Button>().interactable = enable;
            }
        }

        void Adjust(int i)
        {
            if (i == 0 || i == 2 || i == 5)
            {
                if (!palette) return;
                int n = i == 0 ? 0 : i == 2 ? 1 : 2;
                var group = n == 0 ? palette.skinColors : n == 1 ? palette.hairColors :
                    item.type == "Tops" ? palette.topColors : item.type == "Bottoms" ? palette.bottomColors :
                    item.type == "HairStyle" ? palette.hairColors : palette.accessoryColors;
                if (!group) return;
                var keys = group.colorDictKeys;
                int next = colorIndex[n] = (colorIndex[n] + 1) % (keys.Count + 1);
                Color color = next == 0 ? Color.white : palette.GetColor(keys[next - 1]);
                if (n == 2) dye = color;
                else colors[n == 0 ? 0 : 5] = next == 0 ? tint[n == 0 ? 0 : 5] : color;
            }
            else if (i == 1 || i == 3 || i == 4)
            {
                int j = i == 1 ? 5 : i == 3 ? 4 : 3;
                styles[j] = (styles[j] + 1) % outfits[j].Count;
                SetSprites(j);
            }
            else if (i == 6)
            {
                if (item.type == "Accessory")
                {
                    int n = Array.IndexOf(Rules.extras, item.slot) + 1;
                    item.slot = n == Rules.extras.Length ? null : Rules.extras[n];
                    ClearReferences();
                }
                else item.sortTop = !item.sortTop;
            }
            else if (i == 7) item.dyeable = !item.dyeable;
            else if (i == 8) { Pair(); return; }
            if (item != null) Changed();
            else Select(view);
        }

        void Pair()
        {
            var choices = new List<int>();
            var labels = new List<string>();
            for (int i = 0; i < file.items.Count; i++)
            {
                if (i == index) continue;
                var row = file.items[i];
                int layer = LayerIndex(new Cosmetic {
                    type = row["type"] == null ? null : row["type"].ToString(),
                    slot = row["slot"] == null ? null : row["slot"].ToString()
                });
                if (layer < 0) continue;
                if (layer == LayerIndex(preview)) continue;
                choices.Add(i);
                labels.Add((i + 1) + ".   " + row["name"] + "    " + row["texture"]);
            }
            if (choices.Count == 0)
            {
                status.text = "Pair needs another item in a different slot.";
                return;
            }
            if (choices.Count == 1) { WearPair(companion == -1 ? choices[0] : -1); return; }
            FileCard("Pair with " + item.name);
            SearchRows(fileCard, labels.ToArray(), i => { HideFiles(); WearPair(choices[i]); });
            Button(fileCard, "Back", -184, -149, 164, HideFiles);
            Button(fileCard, "Off", 0, -149, 164, () => { HideFiles(); WearPair(-1); });
            Button(fileCard, "Outfit", 184, -149, 164, () => { HideFiles(); WearPair(-2); });
        }

        void WearPair(int choice)
        {
            ClearReferences();
            string error = null;
            if (choice != -1)
            {
                int start = choice < 0 ? 0 : choice;
                int end = choice < 0 ? file.items.Count : choice + 1;
                for (int i = start; i < end; i++)
                {
                    if (i == index) continue;
                    try
                    {
                        var def = file.Read(i);
                        int layer = LayerIndex(def);
                        if (layer < 0 || ForLayer(layer) != null) continue;
                        PairItem(layer, i, def);
                        companion = choice;
                    }
                    catch (Exception ex) { error = ex.Message; }
                }
            }
            Select(view);
            if (error != null) status.text = error;
        }

        Button shopButton;
        RectTransform shopPanel;
        TMP_Text seller, currency, priceHint, percent, previewText, shopX, shopY;
        TMP_InputField priceField;
        int iconX, iconY;
        Image shopImage, caseImage, comparison;
        Sprite caseSprite;
        string comparisonItem;
        int merchant;
        float scale;
        readonly List<Button> pricing = new List<Button>();

        void OpenShop()
        {
            if (item == null || shopPanel) return;
            merchant = Rules.UnknownShop(item) ? -2 : Array.IndexOf(Rules.shops, item.shop);
            boxStyle = item.jewelryBox;
            scale = item.iconScale;
            iconX = item.iconOffset.x;
            iconY = item.iconOffset.y;
            var shade = Box(overlay, "Shop settings", 0, 0, 0, 0);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.gameObject.AddComponent<Image>().color = new Color(.08f, .08f, .12f, .84f);
            shopPanel = Box(shade, "Shop card", 0, 0, 714, 440);
            shopPanel.localScale = panel.localScale;
            Copy(shopPanel.gameObject.AddComponent<Image>(), frame);
            Text(shopPanel, "Shop settings", 0, 160, 510, 26);
            shopImage = Sample(-215, 68, preview.icon ? item.name : "Empty frame", preview.icon);
            comparison = Sample(-82, 68, "", null);
            comparisonItem = null;
            var paper = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            paper.filterMode = FilterMode.Point;
            paper.wrapMode = TextureWrapMode.Clamp;
            caseSprite = Sprite.Create(paper, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 16, 0, SpriteMeshType.FullRect);
            caseImage = Box(shopImage.transform.parent, "Case", 0, 12, 56, 56).gameObject.AddComponent<Image>();
            caseImage.transform.SetAsFirstSibling();
            caseImage.sprite = caseSprite;
            Button(shopPanel, "<", -260, 0, 48, () => ChangeBox(-1)).name = "Previous box";
            previewText = Text(shopPanel, "", -148, 0, 174, 18);
            Button(shopPanel, ">", -36, 0, 48, () => ChangeBox(1)).name = "Next box";
            DrawBox();
            Button(shopPanel, "-5%", 56, 108, 64, () => ResizeIcon(-5));
            percent = Text(shopPanel, "", 152, 108, 110, 20);
            Button(shopPanel, "+5%", 248, 108, 64, () => ResizeIcon(5));
            Button(shopPanel, "X -", 56, 72, 64, () => Nudge(-1, 0)).name = "Icon left";
            shopX = Text(shopPanel, "", 152, 72, 110, 20);
            Button(shopPanel, "X +", 248, 72, 64, () => Nudge(1, 0)).name = "Icon right";
            Button(shopPanel, "Y -", 56, 36, 64, () => Nudge(0, -1)).name = "Icon down";
            shopY = Text(shopPanel, "", 152, 36, 110, 20);
            Button(shopPanel, "Y +", 248, 36, 64, () => Nudge(0, 1)).name = "Icon up";
            Button(shopPanel, "Reset icon", 152, 0, 190, () => { scale = .35f; iconX = iconY = 0; PaintShop(); });
            Button(shopPanel, "<", -249, -51, 65, () => Seller(-1)).name = "Previous shop";
            Button(shopPanel, ">", 249, -51, 65, () => Seller(1)).name = "Next shop";
            seller = Button(shopPanel, "Choose shop", 0, -51, 420, PickShop).GetComponentInChildren<TMP_Text>();
            pricing.Clear();
            foreach (int delta in new[] { -100, -10, -1, 1, 10, 100 })
            {
                int change = delta;
                int pos = Math.Abs(delta) == 1 ? 112 : Math.Abs(delta) == 10 ? 180 : 248;
                pricing.Add(Button(shopPanel, (delta > 0 ? "+" : "") + delta, Math.Sign(delta) * pos, -94, 64,
                    () => AddPrice(change)).GetComponent<Button>());
            }
            currency = Text(shopPanel, "", 0, -94, 88, 20);
            priceField = Input("Price", item.price.ToString(), 12, -94, 116, 10, shopPanel);
            priceField.characterValidation = TMP_InputField.CharacterValidation.Digit;
            priceField.textComponent.alignment = TextAlignmentOptions.Center;
            priceHint = Text(shopPanel, "", 0, -130, 560, 16);
            priceField.onValueChanged.AddListener(value => PriceHint());
            Button(shopPanel, "Cancel", -143, -163, 204, () => FinishShop(false));
            Button(shopPanel, "Apply", 143, -163, 204, () => FinishShop(true));
            PaintShop();
        }

        Image Sample(float x, float y, string caption, Sprite sprite)
        {
            var area = Box(shopPanel, "Thumbnail", x, y, 120, 104);
            var bg = area.gameObject.AddComponent<Image>();
            Copy(bg, button);
            bg.color = new Color(1, .97f, .94f);
            var icon = Box(area, "Icon", 0, 12, 56, 56).gameObject.AddComponent<Image>();
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            icon.preserveAspect = true;
            Text(area, caption, 0, -32, 114, 16);
            return icon;
        }

        void Nudge(int dx, int dy)
        {
            if (!preview.icon) return;
            iconX += dx;
            iconY += dy;
            PaintShop();
        }

        void ResizeIcon(int delta)
        {
            scale = Mathf.Clamp(Mathf.RoundToInt(scale * 100) + delta, 25, 100) / 100f;
            PaintShop();
        }

        void Seller(int delta)
        {
            int count = Rules.shops.Length + 1;
            merchant = (Math.Max(-1, merchant) + 1 + delta + count) % count - 1;
            PaintShop();
        }

        void PickShop()
        {
            FileCard("Choose a shop");
            for (int i = 0; i <= Rules.shops.Length; i++)
            {
                int shop = i - 1;
                var name = ShopName(shop < 0 ? null : Rules.shops[shop]);
                var choice = Button(fileCard, name, i % 2 == 0 ? -140 : 140, 119 - i / 2 * 32, 271, () =>
                {
                    merchant = shop;
                    HideFiles();
                    PaintShop();
                });
                if (shop == merchant) choice.color = activeColor;
            }
            Button(fileCard, "Back", 0, -170, 152, HideFiles);
        }

        static string ShopName(string shop)
        {
            switch (shop)
            {
                case null: return "No shop";
                case "ClothingStoreInventory": return "Taralynn's Clothing Shop";
                case "ConvenienceInv": return "Convenience Store";
                case "CrystalInv": return "Crystal's Essential Oils";
                case "DessertInv": return "Mei's Dessert Shop";
                case "DimSumInv": return "The Lantern (Dim Sum)";
                case "FairInv": return "Fair";
                case "JuiceBarInv": return "Juice Bar";
                case "FrogGamesInv": return "Frog Games";
                case "FunFriesInv": return "Fun Fries";
                case "FurnitureInv": return "Furniture Shop";
                case "GardenInv": return "Oliver's Flower Shop";
                case "GroceryInv": return "Fresh Fresh Groceries";
                case "IcecreamInv": return "Ice Cream";
                case "JewelryInv": return "Jewelry Van";
                case "SeafoodInv": return "Goosey's Seafood";
                case "SouvenirInv": return "Sunshine Souvenirs";
                case "VetShop": return "Happy Pets Vet Clinic";
                default: return shop;
            }
        }

        bool ReadPrice(out int price)
        {
            price = 0;
            return merchant < 0 || int.TryParse(priceField.text, out price) && price >= 0 && price <= Rules.maxPrice;
        }

        void PriceHint()
        {
            int price;
            priceHint.text = merchant == -2 ? "Select a new seller or choose No shop." :
                merchant < 0 ? "Free in the wardrobe once any unlock conditions are met." :
                !ReadPrice(out price) ? "Enter a price from 0 to " + Rules.maxPrice + "." :
                "Type a price or use the buttons. Select Apply, then Save.";
        }

        void AddPrice(int change)
        {
            int price;
            if (!ReadPrice(out price) && priceField.text.Length != 0) return;
            priceField.text = Mathf.Clamp(price + change, 0, Rules.maxPrice).ToString();
        }

        void ChangeBox(int step)
        {
            int count = JewelryBox.styles.Length + 1;
            int next = (Array.IndexOf(JewelryBox.styles, boxStyle) + 1 + step + count) % count;
            boxStyle = next == 0 ? null : JewelryBox.styles[next - 1];
            DrawBox();
            PaintShop();
        }

        void DrawBox()
        {
            previewText.text = "Box: " + (boxStyle ?? "Off");
            caseImage.enabled = boxStyle != null && preview.icon;
            if (!caseImage.enabled) return;
            caseSprite.texture.SetPixels32(JewelryBox.Draw(16, boxStyle));
            caseSprite.texture.Apply(false, false);
        }

        void CompareWith(bool jewelry)
        {
            string reference = !jewelry ? (item.slot ?? item.type) : boxStyle == "Ring" ? "DiamondRing" :
                boxStyle == "Bracelet" ? "GoldBracelet" : boxStyle == "Necklace" ? "PearlNecklace" : "PearlEarrings";
            if (comparisonItem == reference) return;
            comparisonItem = reference;
            string store = jewelry ? "JewelryInv" : "ClothingStoreInventory";
            var shop = Resources.FindObjectsOfTypeAll<Inventory>().FirstOrDefault(x => x.name == store);
            var native = shop && shop.items != null ? shop.items.Keys
                .Where(x => x && x.ItemSprite && !string.IsNullOrEmpty(x.itemName) && !x.itemName.StartsWith("wardrobe:"))
                .OrderByDescending(x =>
                {
                    if (jewelry) return x.name == reference ? 1 : 0;
                    var clothing = x as ClothingItem;
                    if (!clothing) return 0;
                    if (clothing.bodyPartType.ToString() == item.type &&
                        (item.type != "Accessory" || item.slot == "Hat" && clothing.bodyPartName == "BucketHat" ||
                         item.slot != "Hat" && clothing.bodyPartName != "BucketHat")) return 2;
                    return clothing.bodyPartName == "BucketHat" ? 1 : 0;
                })
                .FirstOrDefault() : null;
            comparison.enabled = native;
            comparison.sprite = native ? native.ItemSprite : null;
            comparison.transform.parent.GetComponentInChildren<TMP_Text>().text = native ? native.DisplayName : "";
        }

        void PaintShop()
        {
            bool sold = merchant >= 0;
            string shop = sold ? Rules.shops[merchant] : null;
            seller.text = (merchant == -2 ? "Replace " + item.shop : ShopName(shop)) + "    >";
            currency.text = sold ? "$" : merchant == -2 ? "" : "Free";
            currency.rectTransform.anchoredPosition = new Vector2(sold ? -61 : 0, -94);
            priceField.gameObject.SetActive(sold);
            PriceHint();
            percent.text = (scale * 100).ToString("0.#") + "%";
            foreach (var b in pricing) b.interactable = sold;
            CompareWith(boxStyle != null || shop == "JewelryInv");
            if (preview.icon)
            {
                var r = preview.icon.rect;
                var tile = new Thumbnail((int)r.width, (int)r.height, scale, iconX, iconY);
                iconX = Mathf.Clamp(iconX, -tile.limitX, tile.limitX);
                iconY = Mathf.Clamp(iconY, -tile.limitY, tile.limitY);
                var extent = r.size * tile.repeat;
                var shift = new Vector2(tile.x, tile.y) + (extent - Vector2.one * tile.size) * .5f;
                shopImage.rectTransform.sizeDelta = extent * (56f / tile.size);
                shopImage.rectTransform.anchoredPosition = new Vector2(0, 12) + shift * (56f / tile.size);
            }
            shopX.text = "X   " + iconX;
            shopY.text = "Y   " + iconY;
        }

        void ReleaseCase()
        {
            if (!caseSprite) return;
            Destroy(caseSprite.texture);
            Destroy(caseSprite);
            caseSprite = null;
        }

        void FinishShop(bool apply)
        {
            int price = 0;
            if (apply && merchant == -2) { PickShop(); return; }
            if (apply && !ReadPrice(out price)) { priceField.ActivateInputField(); return; }
            ReleaseCase();
            Destroy(shopPanel.parent.gameObject);
            shopPanel = null;
            pricing.Clear();
            if (!apply) return;
            item.shop = merchant < 0 ? null : Rules.shops[merchant];
            item.price = price;
            item.jewelryBox = boxStyle;
            item.iconScale = scale;
            item.iconOffset.x = iconX;
            item.iconOffset.y = iconY;
            Changed();
        }
    }
}
