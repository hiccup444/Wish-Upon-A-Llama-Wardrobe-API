using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sniccup.Wardrobe
{
    internal static class Registration
    {
        internal static bool hasLayers;
        internal static readonly Dictionary<string, Pack> packs = new Dictionary<string, Pack>(StringComparer.OrdinalIgnoreCase);
        internal static readonly List<Piece>[] categories = {
            new List<Piece>(), new List<Piece>(), new List<Piece>(), new List<Piece>(),
            new List<Piece>(), new List<Piece>(), new List<Piece>()
        };
        internal static readonly Regex valid = new Regex(@"\A[a-z0-9][a-z0-9._-]{0,63}\z");

        internal static void CheckPackId(string id)
        {
            if (!valid.IsMatch(id ?? "") || id.EndsWith(".", StringComparison.Ordinal))
                throw new InvalidDataException("Use a lowercase pack ID. Start with a letter or digit and leave off any final dot.");
        }

        internal static Piece Create(string packId, Cosmetic item, string folder, bool preview = false)
        {
            CheckPackId(packId);
            if (item == null || !valid.IsMatch(item.id ?? ""))
                throw new ArgumentException("Use lowercase IDs with letters, digits, dots, underscores or hyphens.");
            string key = "wardrobe:" + packId + "/" + item.id;
            if (string.IsNullOrWhiteSpace(item.name) || item.name.Length > 64 || item.name.Contains("<"))
                throw new ArgumentException("Check the display name for " + key);
            if (item.names != null)
                foreach (string name in item.names.Values)
                    if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Contains("<"))
                        throw new ArgumentException("Check the translations for " + key);
            int slot = Array.IndexOf(Plugin.slots, item.type);
            if (slot < 0) throw new ArgumentException("Unknown slot: " + item.type);
            if (string.IsNullOrEmpty(item.texture) || Path.GetFileName(item.texture) != item.texture ||
                !item.texture.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Put the PNG beside manifest.json.");
            return new Piece(key, slot, item, Path.Combine(folder, item.texture), preview);
        }

        internal static bool Add(string packId, Cosmetic item, string folder, bool copy, out string error)
        {
            error = null;
            try
            {
                if (item == null) throw new ArgumentNullException("item");
                string key = "wardrobe:" + packId + "/" + item.id;
                if (Wardrobe.pieces.ContainsKey(key)) throw new ArgumentException("Duplicate ID " + key);
                // the caller may reuse the definition
                if (copy)
                {
                    var serializer = new JsonSerializer();
                    item = JObject.FromObject(item, serializer).ToObject<Cosmetic>(serializer);
                }
                var piece = Create(packId, item, folder);
                TownWardrobe.CheckSet(piece);
                Wardrobe.pieces.Add(key, piece);
                hasLayers |= piece.art != null;
                var category = item.slot == null ? piece.slot : 4 + Array.IndexOf(Rules.extras, item.slot);
                categories[category].Add(piece);
                TownWardrobe.Add(piece, folder);
                if (copy && item.npcs != null && item.npcs.Length > 0) Plugin.RefreshNpcs();
                if (item.shop != null)
                {
                    List<Piece> stock;
                    if (!Wardrobe.stores.TryGetValue(item.shop, out stock))
                        Wardrobe.stores.Add(item.shop, stock = new List<Piece>());
                    stock.Add(piece);
                }
                else if (item.unlock != null) Wardrobe.rewards.Add(piece);
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        internal static void Scan()
        {
            string root = Path.Combine(Paths.PluginPath, "WardrobePacks");
            Directory.CreateDirectory(root);
            var folders = Directory.GetDirectories(root);
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            foreach (string folder in folders)
            {
                var file = new FileInfo(Path.Combine(folder, "manifest.json"));
                if (!file.Exists) continue;
                try
                {
                    var pack = PackReader.Read(file);
                    if (!packs.ContainsKey(pack.id)) packs.Add(pack.id, pack);
                    foreach (var item in pack.cosmetics)
                    {
                        string error;
                        if (!Add(pack.id, item, folder, false, out error))
                            Plugin.Warn(file.Directory.Name + "/" + item.id + ": " + error);
                    }
                }
                catch (Exception ex) { Plugin.Warn(file.Directory.Name + ": " + ex.Message); }
            }
        }
    }
}
