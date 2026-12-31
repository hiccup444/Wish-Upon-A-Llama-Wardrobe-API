using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sniccup.Wardrobe
{
    internal sealed class AnimalFiles
    {
        internal AnimalPack pack;
        internal string folder;
        internal string Manifest { get { return Path.Combine(folder, "animals.json"); } }
        internal bool Dirty { get { return saved != current; } }
        string disk, saved, current;
        readonly Dictionary<string,string> imports = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> history = new List<string>();
        int cursor = -1;

        static readonly JsonSerializerSettings settings = new JsonSerializerSettings {
            NullValueHandling = NullValueHandling.Ignore, TypeNameHandling = TypeNameHandling.None
        };

        internal AnimalFiles(string name, string id)
        {
            Registration.CheckPackId(id);
            pack = new AnimalPack { name = name, id = id, traits = new Trait[0] };
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Wardrobe Packs", "Animals-" + id);
            if (File.Exists(folder) || Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                throw new IOException("That pack folder is in use. Open it or choose another ID.");
        }

        internal AnimalFiles(string path)
        {
            var file = new FileInfo(path);
            folder = file.DirectoryName;
            if (!file.Exists || file.Length > Wardrobe.maxManifest || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose a local animals.json up to 256 KiB.");
            disk = File.ReadAllText(file.FullName);
            pack = Genes.Parse(disk);
            // let artists fix a resized or missing sheet
            Check(false);
            Mark();
            saved = current;
        }

        static readonly string[] stats = { "slot", "rarity", "value", "shop", "wild", "mutation", "oneParent", "bothParents", "request" };

        string ManifestText(Formatting format)
        {
            if (!pack.traits.Any(t => !t.Inherited)) return JsonConvert.SerializeObject(pack, format, settings);
            var data = JObject.FromObject(pack, JsonSerializer.Create(settings));
            foreach (JObject entry in data["traits"])
                if (entry["replace"] != null || entry["clothing"] != null)
                    foreach (string field in stats) entry.Remove(field);
            return data.ToString(format);
        }

        internal void Mark()
        {
            string next = ManifestText(Formatting.None);
            if (next == current) return;
            current = next;
            history.RemoveRange(cursor + 1, history.Count - cursor - 1);
            history.Add(next);
            if (history.Count > 48) history.RemoveAt(0);
            cursor = history.Count - 1;
        }

        internal bool CanMove(int delta) { return cursor + delta >= 0 && cursor + delta < history.Count; }

        internal void Move(int delta)
        {
            if (!CanMove(delta)) return;
            current = history[cursor += delta];
            pack = Genes.Parse(current);
        }

        internal string Source(string png)
        {
            string path;
            return imports.TryGetValue(png, out path) ? path : Path.Combine(folder, png);
        }

        internal string Import(string source)
        {
            string file = Path.GetFileName(source);
            if (String.Equals(Path.Combine(folder, file), source, StringComparison.OrdinalIgnoreCase))
            {
                if (imports.ContainsKey(file)) throw new IOException(file + " is already waiting to be copied. Rename one of the images.");
                return file;
            }
            foreach (var pair in imports)
                if (String.Equals(pair.Value, source, StringComparison.OrdinalIgnoreCase)) return pair.Key;
            string stem = Path.GetFileNameWithoutExtension(source);
            // a missing PNG can still be in use by another trait
            for (int n = 2; imports.ContainsKey(file) || File.Exists(Path.Combine(folder, file)) ||
                pack.traits.Any(t => string.Equals(t.texture, file, StringComparison.OrdinalIgnoreCase)); n++)
                file = stem + "-" + n + ".png";
            imports[file] = source;
            return file;
        }

        internal SheetFile Sheet(Trait t)
        {
            return SheetFile.Open(Source(t.texture), new Cosmetic { width = t.width, height = t.height }, t.columns, t.rows, true);
        }

        internal bool SavedPartChanged(Trait trait, string next)
        {
            if (saved == null || trait.part == next) return false;
            var old = Array.Find(Genes.Parse(saved).traits, t => t.id == trait.id);
            return old != null && old.part != next;
        }

        internal void Check(bool checkSheet = true)
        {
            var ids = new HashSet<string>();
            var patterns = new List<Trait>();
            if (pack.traits.Length == 0) throw new IOException("Add a trait first.");
            foreach (var t in pack.traits)
            {
                if (t == null || !ids.Add(t.id)) throw new IOException("Each trait needs its own ID.");
                if (t.replace != null && t.texture == null) throw new IOException(t.name + " - choose a PNG first.");
                try { t.Setup(pack, folder, true, checkSheet); }
                catch (Exception ex) { throw new IOException(t.name + " - " + ex.Message.Replace(folder + Path.DirectorySeparatorChar, "")); }
                if (t.replace == null) continue;
                if (checkSheet && patterns.Any(p => Patterns.Overlap(t, p)))
                    throw new IOException("Two entries replace " + Patterns.Target(t) + ". Keep one or choose different breeds.");
                patterns.Add(t);
            }
            if (checkSheet) BreedingPairs.CheckPack(pack.traits, true);
        }

        void CheckDisk()
        {
            var file = new FileInfo(Manifest);
            if (disk == null ? file.Exists : !file.Exists || file.Length > Wardrobe.maxManifest ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0 || File.ReadAllText(Manifest) != disk)
                throw new IOException("The pack changed on disk. Reopen it before saving.");
        }

        internal void Save()
        {
            CheckDisk();
            Mark();
            foreach (var t in pack.traits)
                if (t.part == null && string.IsNullOrEmpty(t.texture))
                    throw new IOException("Choose a PNG for " + t.name + " before saving.");
            var encoding = new UTF8Encoding(false);
            var text = ManifestText(Formatting.Indented) + Environment.NewLine;
            if (encoding.GetByteCount(text) > Wardrobe.maxManifest) text = current;
            if (encoding.GetByteCount(text) > Wardrobe.maxManifest) throw new IOException("Pack exceeds 256 KiB. Split it into smaller packs.");
            Genes.Parse(text);
            Directory.CreateDirectory(folder);
            string temp = Manifest + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var copied = new List<string>();
            try
            {
                foreach (string name in pack.traits.Select(t => t.texture).Where(n => n != null).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    string from;
                    if (!imports.TryGetValue(name, out from)) continue;
                    string dest = Path.Combine(folder, name);
                    File.Copy(from, dest, false);
                    copied.Add(dest);
                }
                Check();
                File.WriteAllText(temp, text, encoding);
                CheckDisk();
                if (disk == null) File.Move(temp, Manifest);
                else File.Replace(temp, Manifest, Manifest + ".bak");
                disk = text;
                saved = current;
                foreach (string file in copied) imports.Remove(Path.GetFileName(file));
            }
            catch
            {
                foreach (string file in copied) File.Delete(file);
                throw;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        static void CheckArtwork(IGrouping<string,Trait> file, Dictionary<string,string[]> poses)
        {
            var texture = file.First().sheet.Decode(true);
            try
            {
                var pixels = texture.GetPixels32();
                foreach (var t in file)
                {
                    // A transparent replacement clears the marking.
                    if (t.replace != null) continue;
                    string[] names;
                    string group = t.species;
                    if (!poses.TryGetValue(group, out names))
                        poses[group] = names = Editor.Poses(t.species, t.replace).Select(p => p.Body).Distinct().ToArray();
                    var cells = names.Select(t.Cell).Where(cell => cell >= 0).Distinct().ToArray();
                    if (cells.Length == 0)
                        throw new IOException(t.name + " - no matching poses. Check the body names in Frames.txt.");
                    if (!cells.Any(cell => HasArt(t, cell, pixels)))
                        throw new IOException(t.name + " - the cells used by this trait are all blank.");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        static bool HasArt(Trait t, int cell, UnityEngine.Color32[] pixels)
        {
            int width = t.width * t.columns;
            for (int i = cell; i < t.rows * t.columns; i += t.Cells)
            {
                int start = (t.rows - 1 - i / t.columns) * t.height * width + i % t.columns * t.width;
                for (int y = 0; y < t.height; y++, start += width)
                    for (int x = 0; x < t.width; x++)
                        if (pixels[start + x].a != 0) return true;
            }
            return false;
        }

        internal string Export()
        {
            CheckDisk();
            Check();
            string prefix = "BepInEx/plugins/WardrobePacks/Animals-" + pack.id + "/";
            string stem = Path.Combine(folder, "Animals-" + pack.id);
            string path = stem + ".zip";
            for (int i = 2; File.Exists(path); i++) path = stem + "-" + i + ".zip";
            string temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var output = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
                {
                    var poses = new Dictionary<string,string[]>();
                    using (var input = File.OpenRead(Manifest))
                    using (var dest = zip.CreateEntry(prefix + "animals.json", CompressionLevel.Fastest).Open())
                        input.CopyTo(dest);
                    var files = pack.traits.Where(t => t.texture != null).GroupBy(t => t.texture, StringComparer.OrdinalIgnoreCase);
                    foreach (var file in files)
                    using (var input = File.OpenRead(Path.Combine(folder, file.Key)))
                    {
                        CheckArtwork(file, poses);
                        using (var dest = zip.CreateEntry(prefix + file.Key, CompressionLevel.Fastest).Open())
                            input.CopyTo(dest);
                    }
                }
                foreach (var t in pack.traits) if (t.texture != null) t.sheet.CheckDate();
                CheckDisk();
                File.Move(temp, path);
                return Path.GetFileName(path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
