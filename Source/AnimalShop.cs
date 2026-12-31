using System;
using System.Collections.Generic;
using UnityEngine;
using WishUponALlama.Localization;

namespace Sniccup.Wardrobe
{
    internal static class AnimalShop
    {
        static readonly Dictionary<string, Piece> listings = new Dictionary<string, Piece>();

        static readonly Dictionary<string, string> receipts = new Dictionary<string, string>();
        static int checkout = -1;

        internal static string Notice(Piece piece)
        {
            return piece.Name + " - Animal Info > Wardrobe";
        }

        internal static void Buy(Piece piece)
        {
            if (!AnimalCloset.Grant(piece.clothing)) return;
            // The cart sends every clothing purchase to the upstairs changing room.
            if (checkout != Time.frameCount) receipts.Clear();
            checkout = Time.frameCount;
            receipts[Loc.Format("ui.clothing_unlocked", piece.Name)] = Notice(piece);
        }

        internal static void Receipt(ref string __0)
        {
            if (receipts.Count == 0 || checkout != Time.frameCount || __0 == null) return;
            string text;
            if (!receipts.TryGetValue(__0, out text)) return;
            receipts.Remove(__0);
            __0 = text;
        }

        internal static void Add(Trait t)
        {
            var piece = new Piece(t);
            List<Piece> stock;
            var shop = t.clothing.shop;
            if (!Wardrobe.stores.TryGetValue(shop, out stock))
                Wardrobe.stores.Add(shop, stock = new List<Piece>());
            stock.Add(piece);
            listings.Add(piece.key, piece);
        }

        internal static bool Listing(Item item, out Piece piece)
        {
            piece = null;
            if (!item || item.itemName == null) return false;
            return (Wardrobe.pieces.TryGetValue(item.itemName, out piece) || listings.TryGetValue(item.itemName, out piece))
                && piece.stock == item;
        }
    }

    internal sealed partial class Piece
    {
        internal readonly Trait clothing;

        // Share the cart and thumbnail cache without adding a rabbit collar to the player's closet.
        internal Piece(Trait t)
        {
            clothing = t;
            key = "animalwear:" + t.key;
            title = t.name + " (" + (t.species == "GuineaPig" ? "Guinea Pig" : t.species) + ")";
            slot = Array.IndexOf(Plugin.slots, "Accessory");
            sheet = t.sheet;
            definition = new Cosmetic {
                shop = t.clothing.shop, price = t.clothing.price, iconScale = .48f,
                description = "Animal clothing  /  " + t.clothing.slot + "\nEquip from Animal Info. One purchase covers the farm."
            };
        }
    }
}
