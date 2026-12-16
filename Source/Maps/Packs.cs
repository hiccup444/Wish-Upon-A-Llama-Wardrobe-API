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
        const int maxPng = 8 * 1024 * 1024;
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
                    Check(new FileInfo(file).Length <= 1024 * 1024, "map.json exceeds 1 MB");
                    var data = route.data = JsonConvert.DeserializeObject<Destination>(File.ReadAllText(file),
                        new JsonSerializerSettings { MaxDepth = 16, MissingMemberHandling = MissingMemberHandling.Error });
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
                        Check(item != null && Valid(item.id) && Text(item.name) && item.sell >= 0 && item.sell <= 999999, "Invalid item");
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

        static void Validate(Route route, Area a, Dictionary<string, Goods> items)
        {
            var d = route.data;
            Check(a != null && Valid(a.id) && a.id != "town", "Invalid area ID");
            route.rooms.Add(a.id, a);
            Check(a.rows != null && a.rows.Length >= 5 && a.rows.Length <= 160 && a.rows.All(row => row != null), a.id + ": invalid height");
            int width = a.rows[0].Length;
            Check(width >= 5 && width <= 160 && a.rows.All(row => row.Length == width), a.id + ": check row widths");
            foreach (char c in a.rows.SelectMany(row => row).Distinct())
                Check(d.tiles.ContainsKey(c.ToString()), a.id + ": unknown tile " + c);
            var occupied = new HashSet<Vector2Int>();
            Check(a.stops != null && a.stops.Length > 0 && a.stops.Length <= 128, a.id + ": missing or too many stops");
            var names = new HashSet<string>();
            foreach (var s in a.stops)
            {
                Check(s != null && Valid(s.id) && names.Add(s.id) && Text(s.name), a.id + ": check stop names and IDs");
                Check(s.x > 0 && s.y > 0 && s.x < width-1 && s.y < a.rows.Length-1 &&
                    occupied.Add(new Vector2Int(s.x, s.y)) && !d.solid.Contains(a.rows[s.y][s.x]), a.id + ": invalid stop " + s.id);
                Check(s.to != null ? s.dialogue == null && s.item == null : Text(s.dialogue) && s.sprite != null,
                    a.id + ": " + s.id + " needs a door target or NPC art and dialogue");
                if (s.greetings != null)
                {
                    Check(s.to == null && s.greetings.Length > 0 && s.greetings.Length <= 32,
                        a.id + "/" + s.id + ": use 1 to 32 greetings on an NPC");
                    foreach (var line in s.greetings)
                    {
                        Check(line != null && Text(line.text) && line.talks >= 0 && line.purchases >= 0 &&
                            (line.talks > 0 || line.purchases > 0 || line.unlock != null),
                            a.id + "/" + s.id + ": each greeting needs text and a requirement");
                        Wardrobe.Unlock.Validate(line.unlock);
                    }
                }
                CheckStock(s, items, a.id + "/" + s.id);
            }
            // Leave a full tile below each door for arrivals.
            foreach (var s in a.stops)
                Check(s.arrivalX >= -1 && s.arrivalX <= 1 &&
                    !occupied.Contains(new Vector2Int(s.x+s.arrivalX, s.y+1)) && !d.solid.Contains(a.rows[s.y+1][s.x+s.arrivalX]) &&
                    !occupied.Contains(new Vector2Int(s.x, s.y+1)) && !d.solid.Contains(a.rows[s.y+1][s.x]),
                    a.id + ": blocked approach to " + s.id);
            var seen = new HashSet<Vector2Int>();
            var open = new Queue<Vector2Int>();
            open.Enqueue(new Vector2Int(a.stops[0].x, a.stops[0].y+1));
            while (open.Count != 0)
            {
                var p = open.Dequeue();
                if (p.x < 0 || p.x >= width || p.y < 0 || p.y >= a.rows.Length || occupied.Contains(p) ||
                    d.solid.Contains(a.rows[p.y][p.x]) || !seen.Add(p)) continue;
                open.Enqueue(p + Vector2Int.up);
                open.Enqueue(p + Vector2Int.down);
                open.Enqueue(p + Vector2Int.left);
                open.Enqueue(p + Vector2Int.right);
            }
            foreach (var s in a.stops)
                Check(seen.Contains(new Vector2Int(s.x, s.y+1)), a.id + ": no path to " + s.id);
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
                Wardrobe.Unlock.Validate(offer.unlock);
                Goods goods;
                Check(items.TryGetValue(offer.item, out goods) && goods.id == offer.item || ItemCatalog.IsKey(offer.item),
                    where + ": unknown item " + offer.item);
                Check(ids.Add(offer.item), where + ": repeated item " + offer.item);
                Check(offer.price > 0 && offer.price <= 999999, where + ": check the price for " + offer.item);
            }
        }

        static void CheckRoutes(Route r)
        {
            foreach (var a in r.rooms.Values)
                foreach (var s in a.stops)
                {
                    if (s.to == null) continue;
                    if (s.to == "town")
                    {
                        Check(a.id == r.data.entry, "Only the entry can return to town");
                        continue;
                    }
                    Check(r.rooms.ContainsKey(s.to) && a.id != s.to, a.id + ": unknown room " + s.to);
                    Check(r.rooms[s.to].stops.Count(other => other.to == a.id) == 1, "Need one door back from " + s.to);
                }
            var linked = new HashSet<string> { r.data.entry };
            var pending = new Queue<string>();
            pending.Enqueue(r.data.entry);
            while (pending.Count != 0)
                foreach (var door in r.rooms[pending.Dequeue()].stops)
                    if (door.to != null && door.to != "town" && linked.Add(door.to)) pending.Enqueue(door.to);
            Check(linked.Count == r.rooms.Count, "An area is disconnected");
        }

        static PngFile Image(Route route, string file, int limit)
        {
            Check(Valid(file) && file.EndsWith(".png", StringComparison.OrdinalIgnoreCase), "Expected a PNG filename");
            var png = new PngFile(Path.Combine(route.folder, file), maxPng);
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
