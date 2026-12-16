using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;
using Sniccup.Items;

namespace Sniccup.Maps
{
    internal sealed class Route
    {
        internal Destination data;
        internal readonly Dictionary<string, Area> rooms = new Dictionary<string, Area>();
        internal readonly Stock stock = new Stock();
        internal readonly Dictionary<string, PngFile> pictures = new Dictionary<string, PngFile>();
        internal PngFile sheet;
        internal string folder;
        internal string vanilla;
    }

    internal static class Packs
    {
        const int maxMapBytes = 1024 * 1024;
        const int maxPngBytes = 8 * 1024 * 1024;
        static readonly Regex valid = new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,63}\z");

        internal static string Key(string pack, string item) { return "map/" + pack + "/" + item; }

        internal static void Read(List<Route> pending)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var root = Path.Combine(Paths.PluginPath, "MapPacks");
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal))
            {
                var file = Path.Combine(dir, "map.json");
                if (!File.Exists(file)) continue;
                var route = new Route { folder = dir };
                try
                {
                    Check(new FileInfo(file).Length <= maxMapBytes, "map.json exceeds 1 MiB");
                    var data = route.data = JsonConvert.DeserializeObject<Destination>(File.ReadAllText(file),
                        new JsonSerializerSettings {
                            MaxDepth = 16, CheckAdditionalContent = true,
                            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                            MissingMemberHandling = MissingMemberHandling.Error });
                    Check(data != null && Valid(data.id) && !ids.Contains(data.id), "Invalid or duplicate map ID");
                    Check(Text(data.name) && data.name.Length <= 42, "Check the destination name");
                    switch ((data.transport ?? "").ToLowerInvariant())
                    {
                        case "train": route.vanilla = "Beach"; break;
                        case "ferry": route.vanilla = "Island"; break;
                        case "llamaboat": route.vanilla = "WaterfallCove"; break;
                        default: throw new InvalidDataException("Use Train, Ferry or Llamaboat");
                    }
                    Check(data.fare >= 0 && data.fare <= 999999 && data.adoptions >= 0, "Invalid fare or adoption count");
                    Check(data.tileSize >= 8 && data.tileSize <= 64 && data.solid != null, "Check tileSize and solid");
                    Check(data.tiles != null && data.tiles.Count > 0 && data.tiles.Count <= 256, "Missing or invalid tile legend");
                    foreach (char c in data.solid)
                        Check(data.tiles.ContainsKey(c.ToString()), "Unknown solid tile " + c);
                    Check(data.areas != null && data.areas.Length > 0 && data.areas.Length <= 64, "Expected 1 to 64 areas");
                    Check(data.items != null && data.items.Length <= 256, "Expected up to 256 items");
                    var items = new Dictionary<string, Goods>(StringComparer.OrdinalIgnoreCase);
                    foreach (var item in data.items)
                    {
                        Check(item != null && Valid(item.id), "items[" + items.Count + "] needs an ID up to 64 characters");
                        Check(!items.ContainsKey(item.id), "Duplicate item ID " + item.id);
                        Check(Text(item.name) && item.name.Length <= 48, item.id + ": use a plain name up to 48 characters");
                        Check(item.sell >= 0 && item.sell <= 999999, item.id + ": use sell from 0 to 999999");
                        Check(item.description == null || item.description.Length <= 420 && !item.description.Contains("<"),
                            item.id + ": use a plain description up to 420 characters");
                        Check(Valid(item.icon) && item.icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase),
                            item.id + ": choose a PNG for icon");
                        items.Add(item.id, item);
                    }
                    foreach (var area in data.areas) Validate(route, area, items);
                    Check(data.entry != null && route.rooms.ContainsKey(data.entry) && route.rooms[data.entry].stops.Count(s => s.to == "town") == 1,
                        "The entry area needs a return to town");
                    CheckRoutes(route);
                    CheckArt(route);
                    foreach (var item in data.items)
                        route.stock.Add(Key(data.id, item.id), item.name, item.description, item.sell,
                            Picture(route, item.icon), data.tileSize);
                    pending.Add(route);
                    ids.Add(data.id);
                }
                catch (Exception e)
                {
                    route.stock.Discard();
                    Travel.Warn(file + ": " + e.Message);
                }
            }
        }

        static bool Valid(string id) { return id != null && valid.IsMatch(id); }
        static bool Text(string s) { return !string.IsNullOrWhiteSpace(s) && !s.Contains("<") && !s.Contains("\n") && !s.Contains("\r"); }
        static void Check(bool ok, string error) { if (!ok) throw new InvalidDataException(error); }

        static void Validate(Route route, Area area, Dictionary<string, Goods> items)
        {
            var map = route.data;
            Check(area != null && Valid(area.id) && area.id != "town", "Invalid area ID");
            Check(!route.rooms.ContainsKey(area.id), "Duplicate area ID " + area.id);
            route.rooms.Add(area.id, area);
            Check(area.rows != null && area.rows.Length >= 5 && area.rows.Length <= 160, area.id + ": use 5 to 160 rows");
            int width = area.rows[0] == null ? 0 : area.rows[0].Length;
            Check(width >= 5 && width <= 160, area.id + ": use 5 to 160 tiles per row");
            var tiles = new HashSet<char>(map.tiles.Keys.Where(key => key.Length == 1).Select(key => key[0]));
            for (int y = 0; y < area.rows.Length; y++)
            {
                string row = area.rows[y];
                if (row == null || row.Length != width)
                    throw new InvalidDataException(area.id + ": Row " + y + " needs " + width + " tiles. Found " + (row == null ? 0 : row.Length));
                for (int x = 0; x < width; x++)
                    if (!tiles.Contains(row[x]))
                        throw new InvalidDataException(area.id + ": Unknown tile " + row[x] + " at " + x + ", " + y);
            }
            var occupied = new HashSet<Vector2Int>();
            Check(area.stops != null && area.stops.Length > 0 && area.stops.Length <= 128, area.id + ": missing or too many stops");
            var names = new HashSet<string>();
            foreach (var stop in area.stops)
            {
                Check(stop != null && Valid(stop.id) && names.Add(stop.id), area.id + ": missing or duplicate stop ID at index " + names.Count);
                string where = area.id + "/" + stop.id;
                Check(Text(stop.name) && stop.name.Length <= 42, where + ": use a plain name up to 42 characters");
                string position = where + " at " + stop.x + ", " + stop.y;
                Check(stop.x > 0 && stop.y > 0 && stop.x < width-1 && stop.y < area.rows.Length-1, position + " needs a tile on each side");
                Check(occupied.Add(new Vector2Int(stop.x, stop.y)), position + " overlaps another stop");
                Check(!map.solid.Contains(area.rows[stop.y][stop.x]), position + " is on a solid tile");
                if (stop.to != null)
                    Check(stop.dialogue == null && stop.item == null, where + ": remove dialogue and item from this door");
                else
                {
                    Check(Valid(stop.sprite), where + ": choose a PNG for sprite");
                    Check(Text(stop.dialogue) && stop.dialogue.Length <= 160, where + ": use one line of dialogue up to 160 characters");
                }
                if (stop.greetings != null)
                {
                    Check(stop.to == null && stop.greetings.Length > 0 && stop.greetings.Length <= 32,
                        where + ": use 1 to 32 greetings on an NPC");
                    foreach (var line in stop.greetings)
                    {
                        Check(line != null && Text(line.text) && line.text.Length <= 160 && line.talks >= 0 && line.purchases >= 0 &&
                            (line.talks > 0 || line.purchases > 0 || line.unlock != null),
                            where + ": each greeting needs up to 160 characters and a requirement");
                        CheckRule(line.unlock, where + " greeting");
                    }
                }
                CheckStock(stop, items, where);
            }
            // doors and NPCs both need the tile below them
            foreach (var stop in area.stops)
                Check(stop.arrivalX >= -1 && stop.arrivalX <= 1 &&
                    !occupied.Contains(new Vector2Int(stop.x+stop.arrivalX, stop.y+1)) && !map.solid.Contains(area.rows[stop.y+1][stop.x+stop.arrivalX]) &&
                    !occupied.Contains(new Vector2Int(stop.x, stop.y+1)) && !map.solid.Contains(area.rows[stop.y+1][stop.x]),
                    area.id + ": blocked approach to " + stop.id);
            CheckPaths(area, occupied, map.solid);
        }

        static void CheckPaths(Area area, HashSet<Vector2Int> occupied, string solid)
        {
            int width = area.rows[0].Length;
            var seen = new HashSet<Vector2Int>();
            var open = new Queue<Vector2Int>();
            open.Enqueue(new Vector2Int(area.stops[0].x, area.stops[0].y+1));
            while (open.Count != 0)
            {
                var p = open.Dequeue();
                if (p.x < 0 || p.x >= width || p.y < 0 || p.y >= area.rows.Length || occupied.Contains(p) ||
                    solid.Contains(area.rows[p.y][p.x]) || !seen.Add(p)) continue;
                open.Enqueue(p + Vector2Int.up);
                open.Enqueue(p + Vector2Int.down);
                open.Enqueue(p + Vector2Int.left);
                open.Enqueue(p + Vector2Int.right);
            }
            foreach (var stop in area.stops)
                Check(seen.Contains(new Vector2Int(stop.x, stop.y+1)), area.id + ": no path to " + stop.id);
        }

        static void CheckRule(Wardrobe.Unlock rule, string where)
        {
            try { Wardrobe.Unlock.Validate(rule); }
            catch (InvalidDataException e) { throw new InvalidDataException(where + ": " + e.Message, e); }
        }

        static void CheckStock(Stop stop, Dictionary<string, Goods> items, string where)
        {
            if (stop.stock != null)
            {
                Check(stop.to == null && stop.item == null && stop.price == 0, where + ": use stock on an NPC without item or price");
                Check(stop.stock.Length >= 1 && stop.stock.Length <= 32, where + ": use 1 to 32 offers");
            }
            else if (stop.item != null) stop.stock = new[] { new Offer { item = stop.item, price = stop.price } };
            else
            {
                Check(stop.price == 0, where + ": price needs an item");
                return;
            }

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var offer in stop.stock)
            {
                Check(offer != null && !string.IsNullOrEmpty(offer.item), where + ": missing item");
                CheckRule(offer.unlock, where + " " + offer.item);
                Goods goods;
                Check(items.TryGetValue(offer.item, out goods) && goods.id == offer.item || ItemCatalog.IsKey(offer.item),
                    where + ": unknown item " + offer.item);
                Check(ids.Add(offer.item), where + ": repeated item " + offer.item);
                Check(offer.price > 0 && offer.price <= 999999, where + ": check the price for " + offer.item);
            }
        }

        static void CheckRoutes(Route route)
        {
            foreach (var area in route.rooms.Values)
                foreach (var stop in area.stops)
                {
                    if (stop.to == null) continue;
                    if (stop.to == "town")
                    {
                        Check(area.id == route.data.entry, "Only the entry can return to town");
                        continue;
                    }
                    Check(route.rooms.ContainsKey(stop.to) && area.id != stop.to, area.id + ": unknown room " + stop.to);
                    Check(route.rooms[stop.to].stops.Count(other => other.to == area.id) == 1, "Need one door back from " + stop.to);
                }
            var linked = new HashSet<string> { route.data.entry };
            var pending = new Queue<string>();
            pending.Enqueue(route.data.entry);
            while (pending.Count != 0)
                foreach (var door in route.rooms[pending.Dequeue()].stops)
                    if (door.to != null && door.to != "town" && linked.Add(door.to)) pending.Enqueue(door.to);
            foreach (string id in route.rooms.Keys) Check(linked.Contains(id), id + ": no route from " + route.data.entry);
        }

        static PngFile Image(Route route, string file, int limit)
        {
            Check(Valid(file) && file.EndsWith(".png", StringComparison.OrdinalIgnoreCase), "Expected a PNG filename");
            var png = new PngFile(Path.Combine(route.folder, file), maxPngBytes);
            Check(png.width <= limit && png.height <= limit, "Check PNG dimensions for " + file);
            return png;
        }

        static PngFile Picture(Route route, string file)
        {
            Check(!string.IsNullOrEmpty(file), "Missing sprite or icon filename");
            PngFile picture;
            if (!route.pictures.TryGetValue(file, out picture))
            {
                picture = Image(route, file, 256);
                route.pictures.Add(file, picture);
            }
            return picture;
        }

        static void CheckArt(Route route)
        {
            int size = route.data.tileSize;
            var sheet = route.sheet = Image(route, route.data.tileset, 2048);
            Check(sheet.width % size == 0 && sheet.height % size == 0, "Tileset doesn't divide evenly");
            int count = (sheet.width / size) * (sheet.height / size);
            foreach (var tile in route.data.tiles)
                Check(tile.Key.Length == 1 && tile.Value >= 0 && tile.Value < count, "Invalid tile " + tile.Key);
            foreach (var area in route.rooms.Values)
                foreach (var stop in area.stops)
                    if (stop.sprite != null) Picture(route, stop.sprite);
        }
    }
}
