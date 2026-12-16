using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Api = Sniccup.Wardrobe.Wardrobe;

namespace Sniccup.Items
{
    public sealed class ItemDefinition
    {
        public string id, name, icon, description;
        public ItemCategory category = ItemCategory.Generic;
        public int price, sell, energy;
        public int pixelsPerUnit = 16;
        public Wardrobe.Unlock unlock;
        public string[] shops = new string[0];
    }

    public static class ItemCatalog
    {
        sealed class Pack
        {
            public string id { get; set; }
            public ItemDefinition[] items { get; set; }
        }

        static readonly Regex valid = new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,63}\z");
        static readonly HashSet<string> packs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool accepting;
        public static bool Ready { get; private set; }

        internal static void Start(ManualLogSource log)
        {
            var root = Path.Combine(Paths.PluginPath, "ItemPacks");
            if (Directory.Exists(root))
                foreach (var folder in Directory.GetDirectories(root).OrderBy(f => f, StringComparer.Ordinal))
                {
                    string path = Path.Combine(folder, "items.json");
                    if (!File.Exists(path)) continue;
                    try
                    {
                        if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException("items.json exceeds 1 MiB.");
                        var settings = new JsonSerializerSettings {
                            MissingMemberHandling = MissingMemberHandling.Error, MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                            MaxDepth = 12, CheckAdditionalContent = true
                        };
                        settings.Converters.Add(new StringEnumConverter { AllowIntegerValues = false });
                        var pack = JsonConvert.DeserializeObject<Pack>(File.ReadAllText(path), settings);
                        if (pack == null || !Valid(pack.id) || packs.Contains(pack.id))
                            throw new InvalidDataException("Invalid or duplicate pack ID.");
                        Add(pack.id, pack.items, folder);
                        packs.Add(pack.id);
                    }
                    catch (Exception e) { log.LogWarning(path + ": " + e.Message); }
                }
            Ready = accepting = true;
            log.LogInfo("Standalone items: " + entries.Count);
        }

        internal static void Finish()
        {
            accepting = false;
            Stock.Finish();
        }

        public static bool Register(string pack, ItemDefinition item, string folder, out string error)
        {
            return RegisterMany(pack, new[] { item }, folder, out error);
        }

        public static bool RegisterMany(string pack, ItemDefinition[] items, string folder, out string error)
        {
            error = null;
            if (!Api.Main || !accepting) error = "Register items in Awake after Wardrobe API loads.";
            else if (!Valid(pack) || packs.Contains(pack)) error = "Invalid pack ID or already loaded from disk.";
            else
            {
                try { Add(pack, items, folder); }
                catch (Exception e) { error = e.Message; }
            }
            return error == null;
        }

        public static Item Find(string pack, string id)
        {
            if (!Ready || !Api.Main) return null;
            return Valid(pack) && Valid(id) ? ItemRegistry.Find(Key(pack, id)) : null;
        }

        public static Item Find(string key)
        {
            return Ready && Api.Main && key != null && entries.Contains(key) ? ItemRegistry.Find(key) : null;
        }

        public static bool MeetsRequirements(string key)
        {
            var item = Find(key);
            return item && TownShops.Unlocked(item);
        }

        internal static bool IsKey(string key)
        {
            var parts = key.Split('/');
            return parts.Length == 3 && parts[0] == "item" && Valid(parts[1]) && Valid(parts[2]);
        }

        public static string[] Shops { get { return TownShops.Names; } }

        public static string[] All
        {
            get { return Api.Main && Ready ? entries.OrderBy(id => id, StringComparer.Ordinal).ToArray() : new string[0]; }
        }

        static string Key(string pack, string id) { return "item/" + pack + "/" + id; }
        static bool Valid(string id) { return id != null && valid.IsMatch(id); }

        static void Add(string pack, ItemDefinition[] items, string folder)
        {
            if (items == null || items.Length == 0 || items.Length > 256) throw new InvalidDataException("Use 1 to 256 items.");
            var stock = new Stock();
            var files = new Dictionary<string, PngFile>(StringComparer.OrdinalIgnoreCase);
            string where = pack;
            var added = new List<Item>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var row in items)
                {
                    where = pack + " items[" + added.Count + "]";
                    if (row == null || !Valid(row.id)) throw new InvalidDataException("Use an item ID up to 64 characters.");
                    where += " (" + row.id + ")";
                    if (!ids.Add(row.id) || entries.Contains(Key(pack, row.id)))
                        throw new InvalidDataException("Duplicate item ID: " + row.id);
                    Check(row);
                    PngFile file;
                    if (!files.TryGetValue(row.icon, out file))
                    {
                        file = new PngFile(Path.Combine(folder, row.icon), 2 * 1024 * 1024);
                        if (file.width > 256 || file.height > 256) throw new InvalidDataException(row.icon + " exceeds 256x256.");
                        files.Add(row.icon, file);
                    }
                    var item = stock.Add(Key(pack, row.id), row.name, row.description, row.sell, file, row.pixelsPerUnit);
                    item.itemCategory = row.category;
                    item.cost = row.price;
                    item.energyBonus = row.energy;
                    added.Add(item);
                }
                where = pack;
                stock.Register();
                for (int i = 0; i < added.Count; i++)
                {
                    where = added[i].Id;
                    TownShops.Add(added[i], items[i]);
                    entries.Add(added[i].Id);
                }
                stock.ShareIcons();
            }
            catch (Exception e)
            {
                foreach (var item in added)
                {
                    TownShops.Remove(item);
                    entries.Remove(item.Id);
                }
                stock.Discard();
                throw new InvalidDataException(where + ": " + e.Message, e);
            }
        }

        static void Check(ItemDefinition row)
        {
            if (string.IsNullOrWhiteSpace(row.name) || row.name.Length > 48 || row.name.IndexOfAny(new[] { '<', '\r', '\n' }) >= 0)
                throw new InvalidDataException("Use a plain name up to 48 characters.");
            if (row.description != null && (row.description.Length > 420 || row.description.Contains("<")))
                throw new InvalidDataException("Use a plain description up to 420 characters.");
            if (!Valid(row.icon) || !row.icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Set icon to a PNG filename beside items.json.");
            if (row.pixelsPerUnit < 8 || row.pixelsPerUnit > 128)
                throw new InvalidDataException("Use pixelsPerUnit from 8 to 128.");
            if (row.shops == null) throw new InvalidDataException("Use a list for shops.");
            if (row.price < 0 || row.price > 999999 || row.shops.Length > 0 && row.price == 0)
                throw new InvalidDataException("Use a price from 1 to 999999 for shop items, or 0 outside shops.");
            if (row.sell < 0 || row.sell > 999999) throw new InvalidDataException("Use sell from 0 to 999999.");
            if (row.energy < 0 || row.energy > 100 || row.energy > 0 && row.category != ItemCategory.Food)
                throw new InvalidDataException("Energy is for Food. Use 0 to 100.");
            switch (row.category)
            {
                case ItemCategory.Generic:
                case ItemCategory.Food:
                case ItemCategory.Fruits:
                case ItemCategory.Vegetables:
                case ItemCategory.Mushrooms:
                case ItemCategory.Shells:
                case ItemCategory.Gems:
                case ItemCategory.Plants:
                    break;
                default: throw new InvalidDataException("Unsupported category " + row.category);
            }
            Wardrobe.Unlock.Validate(row.unlock);
            TownShops.Check(row.shops);
        }
    }
}
