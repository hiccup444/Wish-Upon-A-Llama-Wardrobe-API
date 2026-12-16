using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Sniccup.Items
{
    internal static class ItemRegistry
    {
        static readonly Dictionary<string, Item> items = new Dictionary<string, Item>();
        static readonly Dictionary<Item, string> labels = new Dictionary<Item, string>();
        static Harmony hooks;

        internal static Item Find(string id)
        {
            Item item;
            return items.TryGetValue(id, out item) ? item : null;
        }

        internal static void Register(List<Item> stock)
        {
            if (stock.Count == 0) return;
            foreach (var item in stock)
                if (items.ContainsKey(item.Id)) throw new InvalidOperationException("Duplicate item: " + item.Id);

            if (hooks == null) Install();
            foreach (var item in stock)
            {
                items.Add(item.Id, item);
                labels.Add(item, item.locItemName);
            }
        }

        internal static void Remove(List<Item> stock)
        {
            foreach (var item in stock)
            {
                if (Find(item.Id) != item) continue;
                items.Remove(item.Id);
                labels.Remove(item);
            }
            if (items.Count == 0 && hooks != null)
            {
                hooks.UnpatchSelf();
                hooks = null;
            }
        }

        static void Install()
        {
            var h = new Harmony("sniccup.llama.items");
            try
            {
                h.Patch(AccessTools.DeclaredMethod(typeof(ItemDictionary), "UpdateItemDict"),
                    postfix: new HarmonyMethod(typeof(ItemRegistry), "RegisterStock"));
                hooks = h;
            }
            catch
            {
                h.UnpatchSelf();
                throw;
            }

            try
            {
                var localize = AccessTools.DeclaredMethod(typeof(Item), "ApplyLoc");
                if (localize == null) throw new MissingMethodException("Item.ApplyLoc");
                h.Patch(localize, postfix: new HarmonyMethod(typeof(ItemRegistry), "ItemLabel"));
            }
            catch (Exception e) { Wardrobe.Plugin.Warn("Item names may change when switching languages. " + e.Message); }
        }

        static void RegisterStock(ItemDictionary __instance, ref int ___registeredExtras)
        {
            if (__instance.GetType() != typeof(ItemDictionary)) return;
            foreach (var pair in items)
            {
                if (__instance.itemDict.ContainsKey(pair.Key)) continue;
                __instance.itemDict[pair.Key] = pair.Value;
                // LooksStale counts these separately from the game's item array
                ___registeredExtras++;
            }
        }

        static void ItemLabel(Item __instance)
        {
            string label;
            if (labels.TryGetValue(__instance, out label)) __instance.locItemName = label;
        }
    }

    internal sealed class Stock
    {
        readonly List<Item> items = new List<Item>();
        readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Sprite> shared = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        internal void ShareIcons()
        {
            foreach (var icon in icons) shared[icon.Key] = icon.Value;
        }

        internal static void Finish() { shared.Clear(); }

        internal Item Add(string id, string name, string description, int sell, PngFile file, int pixelsPerUnit)
        {
            Sprite sprite;
            string icon = System.IO.Path.GetFullPath(file.path) + ":" + pixelsPerUnit;
            if (!icons.TryGetValue(icon, out sprite) && !shared.TryGetValue(icon, out sprite))
            {
                var texture = file.Decode(false);
                try
                {
                    texture.name = id;
                    sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(.5f, 0), pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    if (!sprite) throw new InvalidOperationException("Couldn't create icon for " + id);
                    icons.Add(icon, sprite);
                }
                catch
                {
                    UnityEngine.Object.Destroy(texture);
                    throw;
                }
            }
            var item = ScriptableObject.CreateInstance<Item>();
            item.hideFlags = HideFlags.HideAndDontSave;
            item.name = item.itemName = id;
            items.Add(item);
            item.locItemName = name;
            item.itemDescription = item.locItemDescription = description ?? "";
            item.itemCategory = ItemCategory.Generic;
            item.energyBonus = 0;
            item.cost = item.sellCost = sell;
            item.sprites = new Item.Sprites { up = sprite, down = sprite, left = sprite, right = sprite };
            return item;
        }

        internal void Register() { ItemRegistry.Register(items); }

        internal void Discard()
        {
            ItemRegistry.Remove(items);
            foreach (var item in items) UnityEngine.Object.Destroy(item);
            items.Clear();
            foreach (var icon in icons.Values)
            {
                UnityEngine.Object.Destroy(icon.texture);
                UnityEngine.Object.Destroy(icon);
            }
            icons.Clear();
        }
    }
}
