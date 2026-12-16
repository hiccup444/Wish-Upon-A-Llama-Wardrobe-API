using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sniccup.Maps
{
    internal sealed class Route
    {
        internal Destination data;
        internal readonly Dictionary<string, Area> rooms = new Dictionary<string, Area>();
        internal readonly Dictionary<char, Tile> tiles = new Dictionary<char, Tile>();
        internal readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        internal readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
        internal string folder;
        internal string vanilla;
    }

    internal static class Packs
    {
        internal static readonly List<Route> list = new List<Route>();
        internal static readonly Dictionary<Item, string> labels = new Dictionary<Item, string>();
        internal static readonly Dictionary<string, Item> goods = new Dictionary<string, Item>();
        static readonly Regex valid = new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,63}\z");
        static readonly HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static string Key(string pack, string item) { return "map/" + pack + "/" + item; }

        internal static void Read()
        {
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
                    LoadArt(route);
                    var stock = new Dictionary<string, Item>();
                    foreach (var item in data.items)
                    {
                        var native = ScriptableObject.CreateInstance<Item>();
                        route.assets.Add(native);
                        native.name = native.itemName = Key(data.id, item.id);
                        native.locItemName = item.name;
                        native.itemDescription = native.locItemDescription = item.description ?? "";
                        native.itemCategory = ItemCategory.Generic;
                        native.energyBonus = 0;
                        native.cost = native.sellCost = item.sell;
                        var icon = Picture(route, item.icon);
                        native.sprites = new Item.Sprites { up = icon, down = icon, left = icon, right = icon };
                        stock.Add(native.Id, native);
                    }
                    foreach (var pair in stock)
                    {
                        goods.Add(pair.Key, pair.Value);
                        labels.Add(pair.Value, pair.Value.locItemName);
                    }
                    list.Add(route);
                    ids.Add(data.id);
                }
                catch (Exception e)
                {
                    foreach (var asset in route.assets) UnityEngine.Object.Destroy(asset);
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
                if (s.item != null)
                    Check(items.ContainsKey(s.item) && items[s.item].id == s.item && s.price > 0 && s.price <= 999999,
                        a.id + ": check stock and price for " + s.id);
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

        static Texture2D Texture(Route route, string file, int limit)
        {
            Check(Valid(file) && file.EndsWith(".png", StringComparison.OrdinalIgnoreCase), "Expected a PNG filename");
            var path = Path.Combine(route.folder, file);
            Check(new FileInfo(path).Length <= 8*1024*1024, file + " is too large");
            var bytes = File.ReadAllBytes(path);
            Check(bytes.Length >= 24 && bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71 &&
                bytes[16] == 0 && bytes[17] == 0 && bytes[20] == 0 && bytes[21] == 0 &&
                bytes[18]*256 + bytes[19] <= limit && bytes[22]*256 + bytes[23] <= limit, "Check PNG dimensions for " + file);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            route.assets.Add(tex);
            Check(tex.LoadImage(bytes, true), "Couldn't read " + file);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        static Sprite Picture(Route r, string file)
        {
            Sprite sprite;
            Check(!string.IsNullOrEmpty(file), "Missing sprite or icon filename");
            if (r.art.TryGetValue(file, out sprite)) return sprite;
            var t = Texture(r, file, 256);
            sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, 0), r.data.tileSize, 0, SpriteMeshType.FullRect);
            r.assets.Add(sprite);
            r.art.Add(file, sprite);
            return sprite;
        }

        static void LoadArt(Route r)
        {
            int n = r.data.tileSize;
            var t = Texture(r, r.data.tileset, 2048);
            Check(t.width % n == 0 && t.height % n == 0, "Tileset doesn't divide evenly");
            int columns = t.width / n;
            foreach (var kv in r.data.tiles)
            {
                int i = kv.Value;
                Check(kv.Key.Length == 1 && i >= 0 && i < columns * (t.height / n), "Invalid tile " + kv.Key);
                var tile = ScriptableObject.CreateInstance<Tile>();
                r.assets.Add(tile);
                tile.sprite = Sprite.Create(t, new Rect(i%columns*n, t.height-(i/columns+1)*n, n, n),
                    new Vector2(.5f,.5f), n, 0, SpriteMeshType.FullRect);
                r.assets.Add(tile.sprite);
                tile.colliderType = Tile.ColliderType.None;
                r.tiles.Add(kv.Key[0], tile);
            }
            foreach (var area in r.rooms.Values)
                foreach (var stop in area.stops)
                    if (stop.sprite != null) Picture(r, stop.sprite);
        }
    }
}
