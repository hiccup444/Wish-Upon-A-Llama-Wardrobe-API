using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal static class Rules
    {
        internal const int maxPrice = 9999999;
        internal static readonly string[] shops = { "ClothingStoreInventory", "ConvenienceInv", "CrystalInv", "DessertInv",
            "DimSumInv", "FairInv", "FrogGamesInv", "FunFriesInv", "FurnitureInv", "GardenInv",
            "GroceryInv", "IcecreamInv", "JewelryInv", "JuiceBarInv", "SeafoodInv", "SouvenirInv", "VetShop" };
        internal static readonly string[] seasons = { "Spring", "Summer", "Fall", "Winter" };
        internal static readonly string[] extras = { "Glasses", "Earrings", "Hat" };

        internal static string ShopName(string shop)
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

        internal static bool UnknownShop(Cosmetic item)
        {
            return item.shop != null && Array.IndexOf(shops, item.shop) < 0;
        }

        internal static string ShopProblem(Cosmetic item)
        {
            if (UnknownShop(item)) return "Choose a replacement for " + item.shop + " under Shop.";
            if (item.price < 0 || item.price > maxPrice || (item.price != 0 && item.shop == null))
                return "Choose a shop and a price from 0 to 9999999.";
            return null;
        }

        internal static void Validate(Cosmetic item, bool preview = false)
        {
            if (item.jewelryBox != null && Array.IndexOf(JewelryBox.styles, item.jewelryBox) < 0)
                throw new InvalidDataException("Use Ring, Bracelet, Earrings or Necklace for jewelryBox.");
            if (item.slot != null && (item.type != "Accessory" || Array.IndexOf(extras, item.slot) < 0))
                throw new InvalidDataException("Use Hat, Glasses or Earrings on an Accessory.");
            string shop = preview ? null : ShopProblem(item);
            if (shop != null) throw new InvalidDataException(shop);
            if (item.iconOffset == null || item.iconOffset.x < -16 || item.iconOffset.x > 16 ||
                item.iconOffset.y < -16 || item.iconOffset.y > 16)
                throw new InvalidDataException("Use an iconOffset with x and y between -16 and 16.");
            if (!(item.iconScale >= .25f && item.iconScale <= 1f))
                throw new InvalidDataException("Use an iconScale from 0.25 to 1.");
            if (item.description != null && (item.description.Length > 512 || item.description.Contains("<")))
                throw new InvalidDataException("Use a plain description up to 512 characters.");
            Check(item.poses, Piece.poses, item.layout);
            Check(item.frames, Piece.numbers, item.layout);
            var u = item.unlock;
            if (u == null) return;
            if (u.condition != null && !Registration.valid.IsMatch(u.condition)) throw new InvalidDataException("Use a lowercase condition ID.");
            if (u.day < 0 || u.day > 20 || u.year < 0 || u.adoptions < 0 || u.earned < 0)
                throw new InvalidDataException("Use a day from 1 to 20 and positive year, adoptions and earned values.");
            if (u.hearts < 0 || u.hearts > 10 || u.characterId < -1 || u.characterId > 40 ||
                (u.characterId >= 0) != (u.hearts > 0))
                throw new InvalidDataException("Use characterId (0 to 40) together with hearts (1 to 10).");
            if (u.seasons != null)
            {
                if (u.seasons.Length == 0) throw new InvalidDataException("Choose at least one season.");
                foreach (var season in u.seasons)
                    if (Array.IndexOf(seasons, season) < 0) throw new InvalidDataException("Unknown season " + season);
            }
            if (u.status != null && string.IsNullOrWhiteSpace(u.status) || u.status == null && u.value)
                throw new InvalidDataException("Set a status ID for the required value.");
        }

        static void Check(Dictionary<string, Offset> offsets, string[] keys, string layout)
        {
            if (offsets == null) return;
            foreach (var pair in offsets)
            {
                var v = pair.Value;
                if (layout != "animated" || Array.IndexOf(keys, pair.Key) < 0 || v == null ||
                    v.x < -32 || v.x > 32 || v.y < -32 || v.y > 32)
                    throw new InvalidDataException("Check animation offset " + pair.Key + ". Use animated layout and -32 to 32.");
            }
        }
    }

    public sealed partial class Plugin
    {
        static GameSaveManager saves;
        static T Data<T>() where T : ScriptableObject
        {
            if (!saves) saves = UnityEngine.Object.FindFirstObjectByType<GameSaveManager>();
            if (saves)
                foreach (var obj in saves.objects)
                    if (obj is T && obj) return (T)obj;
            return null;
        }

        static bool Eligible(Piece piece, Player player)
        {
            if (piece.unavailable) return false;
            var rule = piece.definition.unlock;
            if (rule == null) return true;
            if (!player || loadedSlot < 0 || player.totalAdoption < rule.adoptions || player.totalEarnedMoney < rule.earned) return false;
            if (rule.year > 0 || rule.day > 0 || rule.seasons != null)
            {
                var clock = Data<CurTime>();
                if (!clock || clock.days < 0 || clock.days / 80 + 1 < rule.year || clock.days % 20 + 1 < rule.day ||
                    rule.seasons != null && Array.IndexOf(rule.seasons, Rules.seasons[clock.days / 20 % 4]) < 0) return false;
            }
            if (rule.status != null)
            {
                var flags = Data<ObjectRetrievalStatuses>();
                if (!flags || !flags.HasStatus(rule.status) || flags.GetStatus(rule.status) != rule.value) return false;
            }
            if (rule.condition != null && !Wardrobe.Passes(rule.condition)) return false;
            if (rule.hearts > 0)
            {
                if (!saves) saves = UnityEngine.Object.FindFirstObjectByType<GameSaveManager>();
                if (!saves) return false;
                foreach (var obj in saves.objects)
                {
                    var person = obj as CharacterInfo;
                    if (!person || person.id != rule.characterId) continue;
                    var level = person.GetFriendshipLevel();
                    return level != null && level.id != FriendshipLevelId.None &&
                        level.IsGreaterEqualThan((FriendshipLevelId)((int)FriendshipLevelId.OneHeart + rule.hearts - 1));
                }
                return false;
            }
            return true;
        }

        internal static bool Available(Piece piece)
        {
            if (piece.clothing != null) return AnimalCloset.Available(piece.clothing);
            return piece.definition.shop == null && piece.definition.unlock == null || owned.Contains(piece.key);
        }

        static void Grant(string key, Player player, bool purchase = false)
        {
            if (!player || loadedSlot < 0 || !owned.Add(key)) return;
            if (string.IsNullOrEmpty(outfit.owner))
            {
                outfit.owner = player.playerName;
                outfit.original = Vanilla(player.appearance);
            }
            outfit.owned.Add(key);
            changed = true;
            revision++;
            Wardrobe.Events.Unlocked(key, purchase);
        }

        static void Rewards(Player player)
        {
            if (!player || loadedSlot < 0 || string.IsNullOrEmpty(player.playerName)) return;
            foreach (var piece in Wardrobe.rewards)
                if (!owned.Contains(piece.key) && Eligible(piece, player))
                    Grant(piece.key, player);
        }

        static void BeforeSave()
        {
            if (Wardrobe.Count == 0 || GameSaveManager.SelectedAccountId < 0) return;
            var player = Data<Player>();
            if (!player || string.IsNullOrEmpty(player.playerName)) return;
            Load(player);
            Rewards(player);
        }

        static void StandReady(ShopStand __instance)
        {
            QueueShop(__instance, __instance.shop, __instance.items);
        }

        static void KeeperReady(Shopkeeper __instance)
        {
            QueueShop(__instance, __instance.shop, __instance.items);
        }

        static void QueueShop(Component seller, GameObject menu, Inventory inventory)
        {
            List<Piece> stock;
            if (!inventory || !menu || !Wardrobe.stores.TryGetValue(inventory.name, out stock) || stock.Count == 0) return;
            var info = menu.GetComponent<ShopInformation>();
            if (!info || !info.buyListView) return;
            var list = info.buyListView.GetComponent<ListCreator>();
            if (list) instance.StartCoroutine(PrepareShop(seller, list, inventory));
        }

        static readonly List<Piece> icons = new List<Piece>();
        static readonly List<ShoppingCart> carts = new List<ShoppingCart>();

        internal static void Icon(Piece piece)
        {
            if (piece.icon || piece.failed) return;
            piece.stock.sprites.down = piece.ShopIcon();
            if (!piece.icon) return;
            icons.Add(piece);
        }

        internal static void TrimIcons(bool overflowOnly = false)
        {
            if (overflowOnly && icons.Count <= 64) return;
            for (int i = carts.Count - 1; i >= 0; i--)
                if (!carts[i]) carts.RemoveAt(i);
            for (int i = icons.Count - 1; i >= 0; i--)
            {
                var piece = icons[i];
                if (piece.visible > 0) continue;
                bool keep = false;
                foreach (var cart in carts)
                    if (cart.shoppingCart && cart.shoppingCart.items != null && cart.shoppingCart.items.ContainsKey(piece.stock))
                    {
                        keep = true;
                        break;
                    }
                if (keep) continue;
                TexturePool.ReleaseIcon(piece);
                icons.RemoveAt(i);
            }
        }

        static System.Collections.IEnumerator PrepareShop(Component seller, ListCreator list, Inventory inventory)
        {
            yield return null;
            if (!seller || !list || !inventory || !list.item || !list.SpawnPoint || inventory.items == null) yield break;
            var player = Data<Player>();
            if (!player) yield break;
            Load(player);
            if (loadedSlot < 0 || list.numberOfItemsInRow <= 0) yield break;
            var stock = Wardrobe.stores[inventory.name];
            int count = inventory.items.Count;
            int capacity = ShopWindow.Capacity(list);
            int next = 0, warmed = 0;
            var timer = new System.Diagnostics.Stopwatch();
            while (seller && seller.gameObject.activeInHierarchy && list && !list.gameObject.activeInHierarchy &&
                list.SpawnPoint && list.item && player && inventory)
            {
                timer.Restart();
                bool cropped = false;
                do
                {
                    if (next < stock.Count)
                    {
                        var piece = stock[next++];
                        if (piece.failed || Available(piece) || !Eligible(piece, player)) continue;
                        Listing(piece);
                        count++;
                        if (warmed < 12)
                        {
                            if (!piece.sheet.HasCrop)
                            {
                                piece.WarmIcon();
                                cropped = true;
                            }
                            if (!piece.failed) warmed++;
                        }
                    }
                    else if (list.SpawnPoint.childCount >= count) yield break;
                    // SpawnPoint holds the pool
                    int i = list.SpawnPoint.childCount;
                    if (i >= capacity)
                    {
                        if (warmed >= 12 || next >= stock.Count) yield break;
                        continue;
                    }
                    if (i >= count) continue;
                    var row = UnityEngine.Object.Instantiate(list.item, list.SpawnPoint, false);
                    row.SetActive(false);
                    var rect = (RectTransform)row.transform;
                    rect.anchoredPosition = new Vector2(i % list.numberOfItemsInRow, -(i / list.numberOfItemsInRow)) * list.cellPitch;
                }
                while (!cropped && timer.Elapsed.TotalMilliseconds < 1.25);
                yield return null;
            }
        }

        static readonly HashSet<ListCreator> buildingStock = new HashSet<ListCreator>();

        // limit the first draw, keep the full scrollbar
        static void FirstPage(ListCreator __instance, ref int ___numberOfItems, out int __state)
        {
            __state = 0;
            var grid = __instance;
            if (!grid.isShop || !grid.isItem || grid.isSell) return;
            var window = grid.GetComponent<ShopWindow>();
            int count = ___numberOfItems;
            if (!buildingStock.Contains(grid) || count <= 12 || grid.building ||
                !grid.shop || !grid.item || !grid.SpawnPoint || !grid.content || grid.numberOfItemsInRow < 1 ||
                grid.cellPitch <= 0 || grid.selectedItems == null || grid.selectedItems.Length != ___numberOfItems ||
                grid.selectedItemId == null || grid.selectedItemId.Count != count || !ShopWindow.CanStage || !Wardrobe.stores.ContainsKey(grid.shop.name))
            {
                if (window) window.ResetPool();
                return;
            }

            int page = Math.Min(count, ShopWindow.Capacity(grid));
            if (window) window.ResetPool();
            if (page == count) return;
            __state = count;
            ___numberOfItems = page;
        }

        static void FullSize(ListCreator __instance, ref int ___numberOfItems, int __state, Exception __exception)
        {
            if (__state == 0) return;
            ___numberOfItems = __state;
            if (__exception != null) return;
            var grid = __instance;
            var window = grid.GetComponent<ShopWindow>();
            if (!window) window = grid.gameObject.AddComponent<ShopWindow>();
            window.Stage(grid, __state);
        }

        static bool ClearShopFocus(ListCreator __instance)
        {
            if (!__instance.isShop || __instance.isSell) return true;
            var window = __instance.GetComponent<ShopWindow>();
            return !window || !window.isActiveAndEnabled || !window.ClearOtherTiles();
        }

        static void FocusRow(ListCreator __instance, int __0)
        {
            if (!__instance.isShop || __instance.isSell) return;
            var window = __instance.GetComponent<ShopWindow>();
            if (window && window.isActiveAndEnabled) window.Focus(__0);
        }

        void HookShop()
        {
            HookJewelry();
            var alert = AccessTools.DeclaredMethod(typeof(ItemAlert), "Show");
            if (alert != null) hooks.Patch(alert, prefix: new HarmonyMethod(typeof(AnimalShop), "Receipt"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(ListCreator), "TurnOffAllItemsNotSelected"), prefix: Patch("ClearShopFocus"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(ListCreator), "TurnOnItem"), prefix: Patch("FocusRow"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(ListCreator), "PopulateList"),
                prefix: Patch("FirstPage"), finalizer: Patch("FullSize"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(ListCreator), "GetShopItems"),
                prefix: Patch("AddStock"), postfix: Patch("Window"), finalizer: Patch("RemoveStock"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(BuySellBodyPart), "IsUnlocked"), prefix: Patch("Owned"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(BuySellBodyPart), "BuyClothingItem"), prefix: Patch("Purchase"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(BuySellAnimal), "Checkout"), prefix: Patch("CheckCart"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(BuySellAnimal), "buyItem"), prefix: Patch("CheckSingle"));
            hooks.Patch(AccessTools.DeclaredMethod(typeof(GameSaveManager), "SaveScriptables"), prefix: Patch("BeforeSave"));
            Post(typeof(Item), "ApplyLoc", "StockName");
            Post(typeof(ShopStand), "Start", "StandReady");
            Post(typeof(Shopkeeper), "Start", "KeeperReady");
            hooks.Patch(AccessTools.DeclaredMethod(typeof(ShoppingCart), "AddItemToShoppingCart"), prefix: Patch("CartIcon"));
        }

        static void StockName(Item __instance)
        {
            Piece piece;
            if (Custom(__instance, out piece))
            {
                __instance.locItemName = piece.Name;
                __instance.locItemDescription = piece.definition.description ?? "";
            }
        }

        static ClothingItem Listing(Piece piece)
        {
            if (!piece.stock)
            {
                var item = ScriptableObject.CreateInstance<ClothingItem>();
                item.hideFlags = HideFlags.HideAndDontSave;
                item.name = item.itemName = item.bodyPartName = piece.key;
                item.itemCategory = ItemCategory.ClothingHair;
                item.bodyPartType = (BodyPartManager.Type)Enum.Parse(typeof(BodyPartManager.Type), slots[piece.slot]);
                item.cost = piece.definition.price;
                item.energyBonus = 0;
                item.itemDescription = piece.definition.description ?? "";
                piece.stock = item;
            }
            StockName(piece.stock);
            return piece.stock;
        }

        sealed class Stock
        {
            internal Inventory shop;
            internal GameObject hidden;
            internal readonly List<ClothingItem> added = new List<ClothingItem>();
        }

        // temporary stock until GetShopItems copies it
        static void AddStock(ListCreator __instance, out Stock __state)
        {
            __state = null;
            var shop = __instance.shop;
            if (!shop || shop.items == null) return;
            List<Piece> stock;
            if (!Wardrobe.stores.TryGetValue(shop.name, out stock)) return;
            var player = Data<Player>();
            if (!player) return;
            Load(player);
            if (loadedSlot < 0) return;
            foreach (var piece in stock)
            {
                if (piece.failed || Available(piece) || !Eligible(piece, player)) continue;
                var row = Listing(piece);
                if (shop.items.ContainsKey(row)) continue;
                if (__state == null) __state = new Stock { shop = shop };
                __state.added.Add(row);
                shop.items.Add(row, new AdditionalItemInfo { count = 1, individualId = new List<string>() });
            }
            if (__state != null) buildingStock.Add(__instance);
            // avoid waking the whole pool
            if (__state != null && shop.items.Count > 48 && __instance.SpawnPoint &&
                __instance.SpawnPoint.gameObject.activeInHierarchy && __instance.SpawnPoint != __instance.transform)
            {
                __state.hidden = __instance.SpawnPoint.gameObject;
                __state.hidden.SetActive(false);
            }
        }

        static void CartIcon(ShoppingCart __instance, Item __0)
        {
            Piece piece;
            if (!Custom(__0, out piece)) return;
            if (!carts.Contains(__instance)) carts.Add(__instance);
            Icon(piece);
        }

        static void Window(ListCreator __instance, Stock __state)
        {
            var window = __instance.GetComponent<ShopWindow>();
            if (__state == null)
            {
                if (window) { window.enabled = false; }
                return;
            }
            if (!window) window = __instance.gameObject.AddComponent<ShopWindow>();
            window.Bind(__instance);
            window.enabled = true;
        }

        static void RemoveStock(ListCreator __instance, Stock __state)
        {
            if (__state == null) return;
            buildingStock.Remove(__instance);
            if (__state.hidden) __state.hidden.SetActive(true);
            if (!__state.shop) return;
            // dictionary reuses freed slots in reverse
            for (int i = __state.added.Count - 1; i >= 0; i--)
                __state.shop.items.Remove(__state.added[i]);
        }

        internal static bool Custom(Item item, out Piece piece)
        {
            return AnimalShop.Listing(item, out piece);
        }

        static bool Owned(ClothingItem clothingItem, ref bool __result)
        {
            Piece piece;
            if (!Custom(clothingItem, out piece)) return true;
            __result = Available(piece);
            return false;
        }

        static bool CanSell(Piece piece)
        {
            var player = Data<Player>();
            if (!player) return false;
            Load(player);
            if (loadedSlot < 0 || Available(piece) || !Eligible(piece, player)) return false;
            piece.WarmIcon();
            if (piece.clothing != null) return !piece.failed && AnimalChanges.Herd;
            return !piece.failed && piece.Front();
        }

        static bool CheckCart(Inventory inventory, ref bool __result)
        {
            foreach (var row in inventory.items)
            {
                Piece piece;
                if (Custom(row.Key, out piece) && (row.Value.count != 1 || !CanSell(piece)))
                {
                    __result = false;
                    return false;
                }
            }
            return true;
        }

        static bool CheckSingle(Item item, ref bool __result)
        {
            Piece piece;
            if (!Custom(item, out piece) || CanSell(piece)) return true;
            __result = false;
            return false;
        }

        static bool Purchase(ClothingItem clothingItem)
        {
            Piece piece;
            if (!Custom(clothingItem, out piece)) return true;
            if (!CanSell(piece)) return false;
            GrantPurchase(piece);
            return false;
        }

        static void GrantPurchase(Piece piece)
        {
            if (piece.clothing != null) AnimalShop.Buy(piece);
            else Grant(piece.key, Data<Player>(), true);
        }
    }
    [DefaultExecutionOrder(500)]
    internal sealed class ShopWindow : MonoBehaviour
    {
        ListCreator list;
        int first, last;
        int selected;
        readonly List<Piece> shown = new List<Piece>();

        static readonly System.Reflection.MethodInfo hover = AccessTools.DeclaredMethod(typeof(ListCreator), "AddHoverEntry", new[] { typeof(GameObject) });
        internal static bool CanStage { get { return hover != null; } }
        Action<GameObject> addHover;
        GameObject pending;
        List<GameObject> batch, bound;
        readonly Stack<GameObject> spare = new Stack<GameObject>();
        int seed;
        ShoppingCart cart;

        internal static int Capacity(ListCreator grid)
        {
            float height = grid.scrollRect && grid.scrollRect.viewport ? grid.scrollRect.viewport.rect.height : 0;
            int visible = grid.cellPitch > 0 ? Math.Max(3, Mathf.CeilToInt(height / grid.cellPitch)) : 3;
            // overscan, focus and two measuring tiles
            return (visible + 3) * grid.numberOfItemsInRow + 3;
        }

        internal void ResetPool()
        {
            spare.Clear();
            if (!list || !list.SpawnPoint || list.numberOfItemsInRow <= 0) return;
            for (int i = 0; i < list.SpawnPoint.childCount; i++)
                Position((RectTransform)list.SpawnPoint.GetChild(i), i);
        }

        void Position(RectTransform rect, int index)
        {
            int columns = list.numberOfItemsInRow;
            rect.anchoredPosition = new Vector2(index % columns, -(index / columns)) * list.cellPitch;
        }

        internal void Stage(ListCreator grid, int count)
        {
            if (addHover == null) addHover = (Action<GameObject>)Delegate.CreateDelegate(typeof(Action<GameObject>), grid, hover);
            if (!pending)
            {
                // cart expects ItemDetails even off screen
                pending = UnityEngine.Object.Instantiate(grid.item, grid.SpawnPoint, false);
                pending.SetActive(false);
                pending.transform.SetParent(grid.transform, false);
                pending.name = "Offscreen wardrobe item";
                pending.GetComponent<UnityEngine.UI.Button>().enabled = false;
                pending.GetComponent<ItemDetails>().SetItem(null);
            }
            batch = grid.listObjects;
            seed = batch.Count;
            spare.Clear();
            for (int i = seed; i < grid.SpawnPoint.childCount; i++)
            {
                var extra = grid.SpawnPoint.GetChild(i).gameObject;
                extra.SetActive(false);
                addHover(extra);
                spare.Push(extra);
            }
            var info = grid.shopInformation ? grid.shopInformation.GetComponent<ShopInformation>() : null;
            cart = info ? info.shopCart : null;
            while (batch.Count < count) batch.Add(pending);
            var size = grid.content.sizeDelta;
            size.y = Mathf.Max(grid.scrollRect.viewport.rect.height, Mathf.Ceil((float)count / grid.numberOfItemsInRow) * grid.cellPitch);
            grid.content.sizeDelta = size;
            grid.SetScrollbar();
        }

        internal bool ClearOtherTiles()
        {
            if (!list || batch == null || list.listObjects != batch || batch != bound || !list.SpawnPoint) return false;
            // one placeholder for all offscreen entries
            int index = list.curHighlightedItem;
            var keep = index >= 0 && index < batch.Count ? batch[index] : null;
            var grid = list.SpawnPoint;
            for (int i = 0; i < grid.childCount; i++)
            {
                var tile = grid.GetChild(i).gameObject;
                if (tile == keep || !tile.activeSelf) continue;
                var details = tile.GetComponent<ItemDetails>();
                if (details) details.TurnOffItemDescription();
            }
            return true;
        }

        internal void Focus(int index)
        {
            if (!list || list.listObjects != bound || index < 0 || index >= list.listObjects.Count || list.curHighlightedItem != index) return;
            Refresh(false);
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events && pending && events.currentSelectedGameObject == pending && bound[index] != pending)
                events.SetSelectedGameObject(bound[index]);
        }

        void Recycle(int index)
        {
            var row = bound[index];
            if (row == pending) return;
            row.SetActive(false);
            // MeasureRowHeight still needs these two
            if (batch == null || index == 0 || index == list.numberOfItemsInRow) return;
            var details = row.GetComponent<ItemDetails>();
            details.TurnOffItemDescription();
            details.SetItem(null);
            bound[index] = pending;
            spare.Push(row);
        }

        void Fill(int index)
        {
            if (batch == null || batch != list.listObjects || batch[index] != pending) return;
            GameObject row;
            if (spare.Count > 0) row = spare.Pop();
            else
            {
                row = UnityEngine.Object.Instantiate(list.item, pending.transform, false);
                row.SetActive(false);
                row.transform.SetParent(list.SpawnPoint, false);
                addHover(row);
            }
            Position((RectTransform)row.transform, index);
            var item = list.selectedItems[index];
            var details = row.GetComponent<ItemDetails>();
            details.listCreator = list;
            details.shop = list.shopInformation;
            details.shopAnimals = list.curAnimals;
            details.buySellAnimal = list.buySellAnimal;
            details.animalInformation = list.animalInformation;
            details.playerInformation = list.playerInformation;
            details.SetItem(item, list.selectedItemId[index]);
            details.itemName.text = item.DisplayName;
            details.price.text = "$" + item.cost;
            if (details.quantity && cart && cart.shoppingCart && cart.shoppingCart.items != null)
                details.SetQuantity(cart.GetNumberOfItem(item, list.selectedItemId[index]));
            details.SetItemImage(item.ItemSprite);
            batch[index] = row;
        }

        internal void Bind(ListCreator target)
        {
            ClearIcons();
            list = target;
            bound = target.listObjects;
            if (batch != list.listObjects) batch = null;
            first = 0;
            last = batch == null ? list.listObjects.Count : seed;
            selected = -1;
            Refresh(true);
            if (!isActiveAndEnabled) ClearIcons();
        }

        void LateUpdate()
        {
            if (!list || list.listObjects != bound) return;
            Refresh(false);
        }

        void ClearIcons()
        {
            foreach (var piece in shown) piece.visible--;
            shown.Clear();
        }

        void OnDisable()
        {
            ClearIcons();
        }

        void OnEnable()
        {
            if (list && list.listObjects == bound) Refresh(true);
        }

        // keep the focused tile when scrolling
        void Refresh(bool force)
        {
            var rows = list.listObjects;
            int columns = list.numberOfItemsInRow;
            if (columns <= 0 || !list.content || !list.scrollRect || list.cellPitch <= 0 ||
                list.selectedItems == null || rows.Count != list.selectedItems.Length) return;
            float y = list.content.anchoredPosition.y;
            int a = Mathf.Clamp((Mathf.FloorToInt(y / list.cellPitch) - 1) * columns, 0, rows.Count);
            float height = Mathf.Max(list.scrollRect.viewport.rect.height, 3 * list.cellPitch);
            int b = Mathf.Clamp((Mathf.CeilToInt((y + height) / list.cellPitch) + 1) * columns, 0, rows.Count);
            int current = list.curHighlightedItem;
            if (!force && a == first && b == last && selected == current) return;
            ClearIcons();
            for (int i = first; i < last && i < rows.Count; i++)
                if ((i < a || i >= b) && i != current) Recycle(i);
            if (selected >= 0 && selected < rows.Count && selected != current && (selected < a || selected >= b))
                Recycle(selected);
            first = a;
            last = b;
            selected = current;
            for (int i = a; i < b; i++) Show(i);
            if (current >= 0 && current < rows.Count && (current < a || current >= b)) Show(current);
            Plugin.TrimIcons(true);
        }

        void Show(int i)
        {
            Fill(i);
            var row = list.listObjects[i];
            if (!row.activeSelf) row.SetActive(true);
            Piece piece;
            var item = list.selectedItems[i];
            // hidden bed tiles keep their bedding
            if (list.shop && list.shop.name == "FurnitureInv" && !(item is FurnitureItem))
            {
                var tile = row.GetComponent<ItemDetails>();
                if (tile.pillowImage) tile.pillowImage.gameObject.SetActive(false);
                if (tile.sheetImage) tile.sheetImage.gameObject.SetActive(false);
                if (tile.bedBackImage) tile.bedBackImage.gameObject.SetActive(false);
            }
            if (!Plugin.Custom(item, out piece)) return;
            piece.visible++;
            shown.Add(piece);
            if (!piece.icon) Plugin.Icon(piece);
            var details = row.GetComponent<ItemDetails>();
            if (!piece.icon) details.itemImage.sprite = null;
            else if (details.itemImage.sprite != piece.icon) details.SetItemImage(piece.icon);
        }
    }

}
