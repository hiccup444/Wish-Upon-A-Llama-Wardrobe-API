using System;
using System.IO;
using UnityEngine;

namespace Sniccup
{
    internal sealed class PngFile
    {
        internal readonly string path;
        internal readonly int width, height;
        internal readonly long size, modified;
        readonly int limit;

        internal PngFile(string path, int maxBytes)
        {
            this.path = path;
            limit = maxBytes;
            var file = CheckFile();
            size = file.Length;
            modified = file.LastWriteTimeUtc.Ticks;
            using (var reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64)))
            {
                var header = reader.ReadBytes(33);
                CheckHeader(header);
                width = ReadInt(header, 16);
                height = ReadInt(header, 20);
            }
        }

        FileInfo CheckFile()
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length < 57 || file.Length > limit || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Missing or invalid PNG: " + path);
            return file;
        }

        static int ReadInt(byte[] bytes, int i)
        {
            return bytes[i] << 24 | bytes[i + 1] << 16 | bytes[i + 2] << 8 | bytes[i + 3];
        }

        void CheckHeader(byte[] bytes)
        {
            if (bytes.Length < 33 || ReadInt(bytes, 0) != unchecked((int)0x89504e47) ||
                ReadInt(bytes, 4) != 0x0d0a1a0a || ReadInt(bytes, 8) != 13 ||
                ReadInt(bytes, 12) != 0x49484452 || ReadInt(bytes, 16) <= 0 || ReadInt(bytes, 20) <= 0)
                throw new InvalidDataException("Invalid PNG: " + path);
        }

        internal void CheckDate()
        {
            var file = CheckFile();
            if (file.Length != size || file.LastWriteTimeUtc.Ticks != modified)
                throw new IOException("Artwork changed. Reload the pack: " + path);
        }

        internal Texture2D Decode(bool readable)
        {
            CheckDate();
            var bytes = File.ReadAllBytes(path);
            CheckHeader(bytes);
            if (ReadInt(bytes, 16) != width || ReadInt(bytes, 20) != height)
                throw new IOException("Image size changed: " + path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(bytes, !readable) || texture.width != width || texture.height != height)
                    throw new InvalidDataException("Couldn't read " + path);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.hideFlags = HideFlags.HideAndDontSave;
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }
    }
}
