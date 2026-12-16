using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using BepInEx;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed class LocalCache
    {
        readonly string path;
        readonly byte[] stamp;

        LocalCache(string kind, string source, string version)
        {
            path = Path.Combine(Paths.CachePath, "Wardrobe", kind,
                BitConverter.ToString(Hash(Encoding.UTF8.GetBytes(source))).Replace("-", "") + ".bin");
            stamp = Hash(Encoding.UTF8.GetBytes(version));
        }

        static byte[] Hash(byte[] data)
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(data);
        }

        internal static LocalCache Manifest(FileInfo file, string text)
        {
            // Some zip tools restore the old timestamp.
            // Bump the prefix when the pack layout changes.
            return new LocalCache("packs", file.FullName, "3/" + file.LastWriteTimeUtc.Ticks + "/" + text);
        }

        internal static LocalCache Icon(string file, long size, long time, int w, int h)
        {
            return new LocalCache("icons", file, "1/" + time + "/" + size + "/" + w + "/" + h);
        }

        internal BinaryReader Open(int limit)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length < 65 || file.Length > limit + 64) return null;
            var bytes = File.ReadAllBytes(path);
            int length = bytes.Length - 64;
            if (length < 1 || length > limit) return null;
            for (int i = 0; i < stamp.Length; i++)
                if (bytes[i] != stamp[i]) return null;
            using (var sha = SHA256.Create())
            {
                var digest = sha.ComputeHash(bytes, 64, length);
                for (int i = 0; i < digest.Length; i++)
                    if (digest[i] != bytes[32 + i]) return null;
            }
            return new BinaryReader(new MemoryStream(bytes, 64, length, false));
        }

        internal void Save(byte[] data)
        {
            // No Unity calls on the writer.
            ThreadPool.QueueUserWorkItem(delegate {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var output = new BinaryWriter(File.Open(path, FileMode.Create, FileAccess.Write, FileShare.None)))
                    {
                        output.Write(stamp);
                        output.Write(Hash(data));
                        output.Write(data);
                    }
                }
                catch (Exception) { /* rebuild it next time */ }
            });
        }

        internal Color32[] ReadIcon(int w, int h, out int width)
        {
            width = 0;
            try
            {
                using (var input = Open(2 + w * h * 4))
                {
                    if (input == null) return null;
                    int x = input.ReadByte(), y = input.ReadByte();
                    if (x < 1 || x > w || y < 1 || y > h || input.BaseStream.Length != 2 + x * y * 4) return null;
                    var pixels = new Color32[x * y];
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color32(input.ReadByte(), input.ReadByte(), input.ReadByte(), input.ReadByte());
                    width = x;
                    return pixels;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal void SaveIcon(Color32[] pixels, int w)
        {
            var data = new byte[2 + 4 * pixels.Length];
            data[0] = (byte)w;
            data[1] = (byte)(pixels.Length / w);
            int i = 2;
            foreach (var p in pixels)
            {
                data[i++] = p.r;
                data[i++] = p.g;
                data[i++] = p.b;
                data[i++] = p.a;
            }
            Save(data);
        }
    }
}
