using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed class AsepriteFile : IDisposable
    {
        readonly BinaryWriter file;
        readonly int width, height;
        int written;

        internal AsepriteFile(string path, int w, int h, int count, int gridWidth, int gridHeight)
        {
            width = w;
            height = h;
            file = new BinaryWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write));
            file.Write(0);
            Word(0xa5e0);
            Word(count);
            Word(w);
            Word(h);
            Word(32);
            file.Write(1);
            Word(100);
            file.Write(new byte[12]);
            Word(256);
            Word(0x0101);
            file.Write(0);
            Word(gridWidth);
            Word(gridHeight);
            file.Write(new byte[84]);
        }

        void Word(int value) { file.Write(checked((ushort)value)); }

        void Name(string name)
        {
            byte[] data = Encoding.UTF8.GetBytes(name);
            Word(data.Length);
            file.Write(data);
        }

        long Begin(int kind)
        {
            long start = file.BaseStream.Position;
            file.Write(0);
            Word(kind);
            return start;
        }

        void Finish(long start)
        {
            long end = file.BaseStream.Position;
            file.BaseStream.Position = start;
            file.Write(checked((int)(end - start)));
            file.BaseStream.Position = end;
        }

        void Layer(string name, bool editable)
        {
            long start = Begin(0x2004);
            Word(editable ? 3 : 5);
            file.Write(new byte[10]);
            file.Write(255);
            Name(name);
            Finish(start);
        }

        void Tags(string[] names)
        {
            long start = Begin(0x2018);
            int count = 1;
            for (int i = 1; i < names.Length; i++)
                if (names[i] != names[i-1]) count++;
            Word(count);
            file.Write(new byte[8]);
            for (int i = 0; i < names.Length;)
            {
                int first = i++;
                while (i < names.Length && names[first] == names[i]) i++;
                Word(first);
                Word(i-1);
                file.Write(new byte[9]);
                file.Write(new byte[] { 155, 87, 85, 0 });
                Name(names[first]);
            }
            Finish(start);
        }

        internal void Frame(Color32[] pixels, int ms, string[] tags = null)
        {
            int chunks = 1 + (written == 0 ? 2 : 0) + (tags != null ? 1 : 0);
            long frame = Begin(0xf1fa);
            Word(chunks);
            Word(ms);
            Word(0);
            file.Write(chunks);
            if (written++ == 0)
            {
                Layer("Mannequin", false);
                Layer("Artwork", true);
                if (tags != null) Tags(tags);
            }
            long cel = Begin(0x2005);
            file.Write(new byte[6]);
            file.Write((byte)255);
            file.Write(new byte[9]);
            Word(width);
            Word(height);
            // Unity starts at the bottom left.
            var row = new byte[width * 4];
            for (int y = height - 1; y >= 0; y--)
            {
                for (int x = 0; x < width; x++)
                {
                    var c = pixels[y*width+x];
                    row[x*4] = c.r;
                    row[x*4+1] = c.g;
                    row[x*4+2] = c.b;
                    row[x*4+3] = c.a;
                }
                file.Write(row);
            }
            Finish(cel);
            Finish(frame);
        }

        public void Dispose()
        {
            using (file) Finish(0);
        }
    }
}
