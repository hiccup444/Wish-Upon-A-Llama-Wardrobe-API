using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    public sealed partial class Plugin
    {
        static Action<JewelryCrafting> populateVan;
        static Action<JewelryCrafting, int> selectVan;
        static Action<JewelryCrafting, Recipe> chooseJewelry;
        static Action<JewelryCrafting, GameObject, Recipe> fillJewelry;
        internal static bool vanPaging;
        internal static Color vanSelected, vanNormal;

        void HookJewelry()
        {
            var van = typeof(JewelryCrafting);
            try
            {
                var populate = AccessTools.DeclaredMethod(van, "Populate");
                try
                {
                    vanSelected = (Color)AccessTools.Field(van, "rowSelected").GetValue(null);
                    vanNormal = (Color)AccessTools.Field(van, "rowUnselected").GetValue(null);
                    Post(van, "SelectRow", "VanSelection");
                    vanPaging = true;
                }
                catch (Exception ex) { Warn("Using the full jewelry list: " + ex.Message); }
                selectVan = (Action<JewelryCrafting, int>)Delegate.CreateDelegate(
                    typeof(Action<JewelryCrafting, int>), AccessTools.DeclaredMethod(van, "SelectRow"));
                hooks.Patch(AccessTools.DeclaredMethod(van, "Choose"), prefix: Patch("AnimalJewelry"));
                chooseJewelry = (Action<JewelryCrafting, Recipe>)Delegate.CreateDelegate(
                    typeof(Action<JewelryCrafting, Recipe>), AccessTools.DeclaredMethod(van, "Choose"));
                fillJewelry = (Action<JewelryCrafting, GameObject, Recipe>)Delegate.CreateDelegate(
                    typeof(Action<JewelryCrafting, GameObject, Recipe>), AccessTools.DeclaredMethod(van, "FillRow"));
                // never let a wardrobe item reach the native AddItem
                hooks.Patch(AccessTools.DeclaredMethod(van, "Make"), prefix: Patch("BuyJewelry"));
                hooks.Patch(populate, postfix: Patch("VanRows"));
                populateVan = (Action<JewelryCrafting>)Delegate.CreateDelegate(typeof(Action<JewelryCrafting>), populate);
            }
            catch (Exception ex) { Warn("Jewelry van unavailable: " + ex.Message); }
        }

        static void VanSelection(JewelryCrafting __instance, int __0)
        {
            var icons = __instance.GetComponent<VanIcons>();
            if (icons) icons.Focus(__0);
        }

        internal static void JewelryRow(JewelryCrafting van, GameObject row, Recipe recipe, int index)
        {
            var button = row.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                selectVan(van, index);
                chooseJewelry(van, recipe);
            });
            fillJewelry(van, row, recipe);
            row.SetActive(true);
        }

        static void VanRows(JewelryCrafting __instance, List<GameObject> ___rows, List<Recipe> ___rowRecipes)
        {
            var van = __instance;
            List<Piece> stock;
            if (populateVan == null || !Wardrobe.stores.TryGetValue("JewelryInv", out stock)) return;
            var icons = van.GetComponent<VanIcons>();
            if (icons) icons.Clear();
            var player = Data<Player>();
            if (!player || !van.recipeRowTemplate || !van.recipesContent) return;
            Load(player);
            if (loadedSlot < 0) return;

            // append to the menu only, keep the recipe book intact
            int start = ___rowRecipes.Count;
            try
            {
                foreach (var piece in stock)
                {
                    if (piece.failed || Available(piece) || !Eligible(piece, player)) continue;
                    ___rowRecipes.Add(new Recipe {
                        result = Listing(piece), fee = piece.definition.price,
                        ingredients = new List<Item>(), category = new List<bool>()
                    });
                }
                if (start == ___rowRecipes.Count) return;
                if (!icons) icons = van.gameObject.AddComponent<VanIcons>();
                icons.Bind(van, ___rows, ___rowRecipes, start);
            }
            catch (Exception ex)
            {
                if (icons) icons.Clear();
                for (int i = start; i < ___rows.Count; i++)
                    if (___rows[i]) ___rows[i].SetActive(false);
                ___rowRecipes.RemoveRange(start, ___rowRecipes.Count - start);
                Warn("Couldn't list jewelry: " + ex.Message);
            }
        }

        static bool AnimalJewelry(JewelryCrafting __instance, Recipe __0, BuySellAnimal ___buySellAnimal,
            List<Recipe> ___rowRecipes, int ___curRow)
        {
            Piece piece;
            if (__0 == null || !Custom(__0.result, out piece) || piece.clothing == null) return true;
            // The usual confirmation says it'll take gems from your inventory.
            string prompt = "Buy " + piece.Name + " for $" + GameWideSettings.Earned(__0.fee) + "?";
            __instance.canvasController.InitiateConfirmation(prompt, true, null,
                () => BuyJewelry(__instance, __0, ___buySellAnimal, ___rowRecipes, ___curRow), true);
            return false;
        }

        static bool BuyJewelry(JewelryCrafting __instance, Recipe __0, BuySellAnimal ___buySellAnimal,
            List<Recipe> ___rowRecipes, int ___curRow)
        {
            Piece piece;
            if (__0 == null || !Custom(__0.result, out piece)) return true;
            var van = __instance;
            if (!van.isActiveAndEnabled || !___buySellAnimal || !van.canvasController ||
                !___rowRecipes.Contains(__0) || !CanSell(piece)) return false;
            if (!___buySellAnimal.payForService(GameWideSettings.Earned(__0.fee)))
            {
                van.canvasController.initiateNotification(Loc.Get("ui.not_enough_short"), _onlyCloseSelf: true);
                return false;
            }
            if (piece.clothing == null) GrantPurchase(piece);
            else AnimalCloset.Grant(piece.clothing);
            if (van.canvasController.alert)
                van.canvasController.alert.StartAlert(piece.clothing != null ? AnimalShop.Notice(piece) :
                    Loc.Format("ui.clothing_unlocked", piece.Name));
            populateVan(van);
            selectVan(van, ___rowRecipes.Count == 0 ? -1 : Mathf.Clamp(___curRow, 0, ___rowRecipes.Count - 1));
            return false;
        }
    }

    internal sealed class VanIcons : MonoBehaviour
    {
        JewelryCrafting van;
        ScrollRect scroll;
        List<GameObject> rows;
        List<Recipe> recipes;
        readonly List<Piece> shown = new List<Piece>();
        float pitch, padding;
        int start, first, last;
        RectTransform window;
        readonly Dictionary<int, GameObject> visible = new Dictionary<int, GameObject>();
        readonly Stack<GameObject> spare = new Stack<GameObject>();
        readonly List<int> recycle = new List<int>();
        int selected;
        bool paged;

        internal void Bind(JewelryCrafting menu, List<GameObject> buttons, List<Recipe> entries, int offset)
        {
            van = menu;
            scroll = van.recipesScroll;
            rows = buttons;
            recipes = entries;
            start = offset;
            var layout = van.recipesContent.GetComponent<VerticalLayoutGroup>();
            pitch = ((RectTransform)van.recipeRowTemplate.transform).rect.height + (layout ? layout.spacing : 0);
            padding = layout ? layout.padding.top : 0;
            int count = recipes.Count - start;
            paged = Plugin.vanPaging && count > 24 && scroll && scroll.viewport &&
                scroll.content == van.recipesContent && pitch > 0 && layout && !layout.childControlHeight &&
                !layout.childForceExpandHeight && layout.childControlWidth && layout.childForceExpandWidth &&
                !layout.reverseArrangement && scroll.viewport.rect.height > 0;
            if (paged)
            {
                // the layout group measures the whole run as one child
                if (!window)
                {
                    window = (RectTransform)new GameObject("Wardrobe rows", typeof(RectTransform)).transform;
                    window.SetParent(van.recipesContent, false);
                }
                window.SetAsLastSibling();
                window.sizeDelta = new Vector2(0, count * pitch - layout.spacing);
                window.gameObject.SetActive(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            }
            else
                for (int i = start; i < recipes.Count; i++)
                {
                    if (i == rows.Count) rows.Add(Instantiate(van.recipeRowTemplate, van.recipesContent));
                    Plugin.JewelryRow(van, rows[i], recipes[i], i);
                }
            if (scroll) scroll.onValueChanged.AddListener(Refresh);
            first = selected = -1;
            Refresh(Vector2.zero);
        }

        void Release()
        {
            foreach (var piece in shown) piece.visible--;
            shown.Clear();
        }

        internal void Clear()
        {
            if (scroll) scroll.onValueChanged.RemoveListener(Refresh);
            paged = false;
            if (window) window.gameObject.SetActive(false);
            foreach (var row in visible.Values) Recycle(row);
            visible.Clear();
            scroll = null;
            rows = null;
            recipes = null;
            Release();
        }

        void OnDisable() { Clear(); }

        void Recycle(GameObject row)
        {
            if (!row) return;
            row.SetActive(false);
            row.name = "Spare jewelry row";
            row.GetComponent<Button>().onClick.RemoveAllListeners();
            spare.Push(row);
        }

        internal void Focus(int index)
        {
            if (!paged) return;
            selected = index;
            first = -1;
            Refresh(Vector2.zero);
            GameObject row;
            var events = EventSystem.current;
            if (events && !events.alreadySelecting && visible.TryGetValue(index, out row))
                events.SetSelectedGameObject(row);
        }

        GameObject PooledRow(int index)
        {
            GameObject row;
            if (!visible.TryGetValue(index, out row))
            {
                row = spare.Count > 0 ? spare.Pop() : Instantiate(van.recipeRowTemplate, window);
                row.name = "Van row " + index;
                var rect = (RectTransform)row.transform;
                rect.anchorMin = new Vector2(0, 1);
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(.5f, 1);
                rect.sizeDelta = new Vector2(0, rect.sizeDelta.y);
                rect.anchoredPosition = new Vector2(0, -(index - start) * pitch);
                Plugin.JewelryRow(van, row, recipes[index], index);
                visible.Add(index, row);
            }
            var button = row.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = index == selected ? Plugin.vanSelected : Plugin.vanNormal;
            button.colors = colors;
            return row;
        }

        void Show(int index)
        {
            Piece piece;
            if (!Plugin.Custom(recipes[index].result, out piece)) return;
            Plugin.Icon(piece);
            var row = paged ? PooledRow(index) : rows[index];
            var image = row.transform.Find("Dish").GetComponent<Image>();
            if (image.sprite != piece.icon) image.sprite = piece.icon;
            shown.Add(piece);
            piece.visible++;
        }

        void Refresh(Vector2 position)
        {
            if (recipes == null) return;
            int from = start, to = recipes.Count;
            if (scroll && scroll.content && scroll.viewport && pitch > 0)
            {
                float y = scroll.content.anchoredPosition.y - padding;
                from = Math.Max(start, Mathf.FloorToInt(y / pitch) - 1);
                to = Math.Min(to, Mathf.CeilToInt((y + scroll.viewport.rect.height) / pitch) + 1);
            }
            if (first == from && last == to) return;
            first = from;
            last = to;
            Release();
            if (paged)
            {
                // keep the focused button alive when the mouse scrolls past it
                recycle.Clear();
                foreach (int i in visible.Keys)
                    if ((i < first || i >= last) && i != selected) recycle.Add(i);
                foreach (int i in recycle)
                {
                    Recycle(visible[i]);
                    visible.Remove(i);
                }
                if (selected >= start && selected < recipes.Count && (selected < first || selected >= last))
                    Show(selected);
            }
            for (int i = first; i < last; i++) Show(i);
            Plugin.TrimIcons(true);
        }
    }
}
