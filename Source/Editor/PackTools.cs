using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Sniccup.Wardrobe
{
    internal static class PackTools
    {
        internal static readonly string[] types = { "Hat", "Glasses", "Earrings", "Other", "Hair", "Top", "Bottom" };
        internal static readonly string[] layouts = { "static", "directions", "animated" };

        internal sealed class SetChecks
        {
            readonly Dictionary<string,int> seasons = new Dictionary<string,int>();
            readonly HashSet<string> slots = new HashSet<string>();

            internal void Add(Cosmetic entry)
            {
                if (entry.npcs == null) return;
                foreach (var fit in entry.npcs)
                {
                    if (fit.set == null) continue;
                    string key = fit.characterId + "/" + fit.set;
                    int mask = Editor.Seasons(fit);
                    int previous;
                    if (seasons.TryGetValue(key, out previous) && previous != mask)
                        throw new IOException("Choose the same seasons for every piece in " + fit.set + ".");
                    seasons[key] = mask;
                    if (!slots.Add(key + "/" + (entry.slot ?? entry.type)))
                        throw new IOException("Two pieces use the same slot in " + fit.set + ".");
                }
            }
        }

        internal static void Dimensions(string path, out int width, out int height)
        {
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Export your artwork as a PNG first.");
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > Wardrobe.maxPng || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose a local PNG up to 2 MiB.");
            if (info.Length < 24) throw new IOException("Incomplete PNG. Export it again and retry.");
            using (var reader = new BinaryReader(info.OpenRead()))
            {
                if (reader.ReadUInt64() != 0x0a1a0a0d474e5089UL) throw new IOException("Choose a PNG file.");
                reader.BaseStream.Position = 16;
                width = System.Net.IPAddress.NetworkToHostOrder(reader.ReadInt32());
                height = System.Net.IPAddress.NetworkToHostOrder(reader.ReadInt32());
            }
        }

        internal static int Columns(int layout) { return layout == 2 ? 8 : 1; }
        internal static int Rows(int layout) { return layout == 2 ? 6 : layout == 1 ? 4 : 1; }

        internal static bool FrameSize(int layout, int w, int h, out int x, out int y)
        {
            int cols = Columns(layout), rows = Rows(layout);
            x = w / cols;
            y = h / rows;
            return w % cols == 0 && h % rows == 0 && x > 0 && y > 0 && x <= 64 && y <= 64;
        }

        static void Check(Cosmetic entry, string folder, string id, bool shipping)
        {
            int blank, first;
            Check(entry, folder, id, shipping, out blank, out first);
        }

        internal static void Check(Cosmetic entry, string folder, string id, bool shipping, out int blank, out int first)
        {
            var shop = shipping ? Rules.ShopProblem(entry) : null;
            if (shop != null) throw new IOException(shop);
            var piece = Registration.Create(id, entry, folder, true);
            try
            {
                blank = piece.emptyCells;
                first = piece.firstBlank;
                if (entry.npcs != null)
                {
                    var checkedSheets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var npc in entry.npcs)
                    {
                        if (npc.texture == null || !checkedSheets.Add(npc.texture)) continue;
                        var other = Registration.Create(id, entry.Fitting(npc.texture), folder, true);
                        bool missingFront = !other.icon;
                        other.Dispose();
                        if (shipping && missingFront) throw new IOException("Add a front frame to " + npc.texture);
                    }
                }
                if (!shipping) return;
                if (piece.emptyCells == (entry.layout == "animated" ? 48 : entry.layout == "directions" ? 4 : 1))
                    throw new IOException(entry.id + " has no artwork yet.");
                if (!piece.icon && entry.shop != null)
                    throw new IOException(entry.id + " needs a nonempty first frame for the shop.");
            }
            finally { piece.Dispose(); }
        }

        static JObject CosmeticRow(string png, string title, string id, int type, int layout)
        {
            int w, h, x, y;
            Dimensions(png, out w, out h);
            if (!FrameSize(layout, w, h, out x, out y)) throw new IOException("Check the layout and frame size.");
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 64)
                throw new IOException("Enter a name up to 64 characters.");
            var entry = new JObject {
                { "id",id }, { "name",title.Trim() }, { "type",type < 4 ? "Accessory" : Plugin.slots[type-4] },
                { "texture", Path.GetFileName(png) }, { "layout", layouts[layout] }, { "width",x }, { "height",y }
            };
            if (type < 3) entry["slot"] = types[type];
            if (type == 5) entry["sortTop"] = true;
            return entry;
        }

        internal static string ItemId(PackFile pack, string stem)
        {
            string id = stem;
            for (int n = 2; pack.FindId(id) >= 0; n++) id = stem + "-" + n;
            return id;
        }

        internal static string ArtworkName(PackFile pack, string png)
        {
            string folder = Path.GetDirectoryName(pack.path);
            string name = Path.GetFileName(png);
            if (string.Equals(Path.Combine(folder, name), png, StringComparison.OrdinalIgnoreCase))
                return name;
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in pack.items)
                if (item["texture"] != null) taken.Add(item["texture"].ToString());
            string stem = Path.GetFileNameWithoutExtension(png);
            for (int n = 2; taken.Contains(name) || File.Exists(Path.Combine(folder, name)) ||
                Directory.Exists(Path.Combine(folder, name)); n++)
                name = stem + "-" + n + ".png";
            return name;
        }

        internal static void Add(PackFile pack, string png, string targetName, string title, string id, int type, int layout)
        {
            if (!pack.Unchanged()) throw new IOException("The JSON changed. Reload the pack first.");
            if (targetName != ArtworkName(pack, png)) throw new IOException("The folder changed. Choose the PNG again.");
            id = id.Trim();
            if (pack.FindId(id) >= 0) throw new IOException("That item ID is already taken.");
            var row = CosmeticRow(png, title, id, type, layout);
            Import(pack, png, targetName, row, -1);
        }

        internal static void ChangeSheet(PackFile pack, int index, string png, string targetName, int type, int layout)
        {
            if (!pack.Unchanged()) throw new IOException("Reload the pack before changing the artwork.");
            if (targetName != ArtworkName(pack, png)) throw new IOException("The folder changed. Choose the PNG again.");
            var old = pack.Read(index);
            var sheet = CosmeticRow(png, old.name, old.id, type, layout);
            var row = (JObject)pack.items[index].DeepClone();
            foreach (var key in new[] { "type", "layout", "width", "height" }) row[key] = sheet[key];
            if (sheet["slot"] == null) row.Remove("slot");
            else row["slot"] = sheet["slot"];
            if (old.npcs != null && (old.type != (string)sheet["type"] || old.slot != (string)sheet["slot"]))
                foreach (var fit in old.npcs)
                    if (pack.Paired(index, fit))
                        throw new IOException("Choose Wear separately under NPCs before changing the slot.");
            if (old.type != (string)sheet["type"]) row["sortTop"] = type == 5;
            if (layout != 2)
            {
                row.Remove("poses");
                row.Remove("frames");
            }
            Import(pack, png, targetName, row, index);
        }

        static void Import(PackFile pack, string png, string targetName, JObject row, int index)
        {
            string folder = Path.GetDirectoryName(pack.path);
            string target = Path.Combine(folder, targetName);
            bool copy = !string.Equals(png, target, StringComparison.OrdinalIgnoreCase);
            bool copied = false;
            try
            {
                if (copy)
                {
                    File.Copy(png, target, false);
                    copied = true;
                }
                row["texture"] = targetName;
                using (File.OpenRead(target))
                {
                    Check(PackReader.ReadItem(row), folder, (string)pack.document["id"], false);
                    if (index < 0) pack.Append(row);
                    else pack.Replace(index, row);
                    copied = false;
                }
            }
            finally { if (copied) File.Delete(target); }
        }

        internal static string Create(string png, string title, string firstName, string id, string author, int type, int layout, string copyFolder = null)
        {
            string folder = Path.GetDirectoryName(png);
            if (copyFolder != null)
            {
                if (Directory.Exists(copyFolder) || File.Exists(copyFolder))
                    throw new IOException("That folder is taken. Choose the PNG again.");
                // finish both files before the folder appears
                string staging = Path.Combine(folder, ".wardrobe-" + Guid.NewGuid().ToString("N"));
                string copy = Path.Combine(staging, Path.GetFileName(png));
                Directory.CreateDirectory(staging);
                try
                {
                    File.Copy(png, copy);
                    File.SetAttributes(copy, FileAttributes.Normal);
                    Create(copy, title, firstName, id, author, type, layout);
                    Directory.Move(staging, copyFolder);
                    return Path.Combine(copyFolder, "manifest.json");
                }
                finally
                {
                    if (Directory.Exists(staging))
                    {
                        File.Delete(copy);
                        File.Delete(Path.Combine(staging, "manifest.json"));
                        Directory.Delete(staging);
                    }
                }
            }
            string target = Path.Combine(folder, "manifest.json");
            if (File.Exists(target)) throw new IOException("This folder already has a pack. Choose a PNG in a new folder.");
            var entry = CosmeticRow(png, firstName, "item", type, layout);
            if (string.IsNullOrWhiteSpace(title)) throw new IOException("Enter a pack name.");
            var json = new JObject {
                { "id",id.Trim() }, { "name",title.Trim() }, { "author",author.Trim() }, { "version","1.0.0" },
                { "cosmetics", new JArray(entry) }
            };
            string text = json.ToString() + Environment.NewLine;
            PackReader.Parse(text);
            Check(PackReader.ReadItem(entry), folder, id.Trim(), false);
            string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                File.Move(temp, target);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            return target;
        }

        internal sealed class Export : IDisposable
        {
            readonly string temp, folder, prefix, id;
            readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>(StringComparer.OrdinalIgnoreCase);
            readonly PackFile pack;
            FileStream output;
            ZipArchive archive;

            sealed class Sheet
            {
                internal readonly FileInfo file;
                internal bool packed;
                readonly long length;
                readonly DateTime written, created;

                internal Sheet(string path)
                {
                    file = new FileInfo(path);
                    if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > Wardrobe.maxPng)
                        throw new IOException("Check " + file.Name + ". Use a local PNG up to 2 MiB.");
                    length = file.Length;
                    written = file.LastWriteTimeUtc;
                    created = file.CreationTimeUtc;
                }

                internal void CheckFile()
                {
                    file.Refresh();
                    if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
                        file.Length != length || file.LastWriteTimeUtc != written || file.CreationTimeUtc != created)
                        throw new IOException(file.Name + " changed during export. Finish saving it and try again.");
                }
            }

            static IEnumerable<string> Artwork(Cosmetic item)
            {
                yield return item.texture;
                if (item.layers != null)
                {
                    if (item.layers.back != null) yield return item.layers.back;
                    if (item.layers.dyeMask != null) yield return item.layers.dyeMask;
                    if (item.layers.mask != null) yield return item.layers.mask;
                }
                if (item.npcs == null) yield break;
                foreach (var fit in item.npcs)
                    if (fit.texture != null) yield return fit.texture;
            }

            internal Export(PackFile source)
            {
                pack = source;
                folder = Path.GetDirectoryName(pack.path);
                id = (string)pack.document["id"];
                // Aseprite can save between batches
                foreach (var row in pack.items)
                foreach (var name in Artwork(PackReader.ReadItem(row)))
                {
                    if (string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) || name.Contains(":") ||
                        name.Contains("/") || name.Contains("\\") || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Check the PNG name for " + PackReader.Entry(row));
                    Sheet sheet;
                    if (!sheets.TryGetValue(name, out sheet))
                        sheets.Add(name, new Sheet(Path.Combine(folder, name)));
                    else if (sheet.file.Name != name)
                        throw new IOException(sheet.file.Name + " and " + name +
                            " differ in case. Pick the same PNG for both items in File > Artwork.");
                }
                prefix = "BepInEx/plugins/WardrobePacks/Wardrobe-" + id + "/";
                temp = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".tmp");
                output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                try { archive = new ZipArchive(output, ZipArchiveMode.Create, true); }
                catch { Dispose(); throw; }
            }

            void Add(string name, Stream input)
            {
                using (var dest = archive.CreateEntry(prefix + name, CompressionLevel.Fastest).Open())
                    input.CopyTo(dest);
            }

            readonly SetChecks outfits = new SetChecks();

            internal void Include(int index)
            {
                var item = pack.Read(index);
                outfits.Add(item);
                Check(item, folder, id, true);
                foreach (var name in Artwork(item))
                {
                    var sheet = sheets[name];
                    sheet.CheckFile();
                    if (sheet.packed) continue;
                    using (var stream = sheet.file.OpenRead()) Add(name, stream);
                    sheet.packed = true;
                }
            }

            internal string Finish()
            {
                string stem = Path.Combine(folder, "Wardrobe-" + id);
                string path = stem + ".zip";
                for (int i = 2; File.Exists(path); i++) path = stem + "-" + i + ".zip";
                using (var stream = File.OpenRead(pack.path))
                {
                    if (!pack.Unchanged()) throw new IOException("The JSON changed. Reload before exporting.");
                    Add("manifest.json", stream);
                    Close();
                    foreach (var sheet in sheets.Values)
                    {
                        if (!sheet.packed) throw new IOException("Missing artwork: " + sheet.file.Name);
                        sheet.CheckFile();
                    }
                    File.Move(temp, path);
                }
                return path;
            }

            void Close()
            {
                try { if (archive != null) archive.Dispose(); }
                finally { archive = null; if (output != null) output.Dispose(); output = null; }
            }

            public void Dispose()
            {
                try { Close(); }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }
    }
}
