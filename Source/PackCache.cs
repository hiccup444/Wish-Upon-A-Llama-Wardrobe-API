using System;
using System.IO;
using System.Collections.Generic;

namespace Sniccup.Wardrobe
{
    // The editor always opens the original JSON.
    internal sealed class PackCache
    {
        readonly BinaryReader input;
        readonly BinaryWriter output;

        PackCache(BinaryReader reader) { input = reader; }
        PackCache(BinaryWriter writer) { output = writer; }

        internal static Pack Read(LocalCache cache)
        {
            try
            {
                using (var file = cache.Open(4 * Wardrobe.maxManifest))
                {
                    if (file == null) return null;
                    var pack = new Pack();
                    new PackCache(file).Transfer(pack);
                    if (file.BaseStream.Position != file.BaseStream.Length) return null;
                    Registration.CheckPackId(pack.id);
                    return pack;
                }
            }
            catch (Exception) { return null; }
        }

        internal static void Save(LocalCache cache, Pack pack)
        {
            try
            {
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    new PackCache(writer).Transfer(pack);
                    if (stream.Length <= 4 * Wardrobe.maxManifest) cache.Save(stream.ToArray());
                }
            }
            catch (InvalidDataException) { }
        }

        void Number(ref int n)
        {
            if (input != null) n = input.ReadInt32();
            else output.Write(n);
        }

        void Flag(ref bool flag)
        {
            if (input != null) flag = input.ReadBoolean();
            else output.Write(flag);
        }

        void Text(ref string value)
        {
            bool present = value != null;
            Flag(ref present);
            if (!present) { value = null; return; }
            if (input != null) value = input.ReadString();
            else output.Write(value);
        }

        void Count(ref int n, int max)
        {
            Number(ref n);
            if (n < -1 || n > max) throw new InvalidDataException();
        }

        void List(ref string[] names)
        {
            int n = names == null ? -1 : names.Length;
            Count(ref n, 256);
            if (n < 0) return;
            if (input != null) names = new string[n];
            for (int i = 0; i < n; i++) Text(ref names[i]);
        }

        void Map<T>(ref Dictionary<string, T> map, Action<Dictionary<string, T>, string, T> entry)
        {
            int n = map == null ? -1 : map.Count;
            Count(ref n, 256);
            if (n < 0) return;
            if (input != null)
            {
                map = new Dictionary<string, T>();
                for (int i = 0; i < n; i++) entry(map, input.ReadString(), default(T));
            }
            else foreach (var pair in map)
            {
                output.Write(pair.Key);
                entry(map, pair.Key, pair.Value);
            }
        }

        void Label(Dictionary<string, string> map, string key, string value)
        {
            Text(ref value);
            if (input != null) map.Add(key, value);
        }

        void Shift(Dictionary<string, Offset> map, string key, Offset value)
        {
            if (input != null) map.Add(key, value = new Offset());
            if (value == null) throw new InvalidDataException();
            Number(ref value.x);
            Number(ref value.y);
        }

        void View(Dictionary<string, NpcFit> map, string key, NpcFit value)
        {
            if (input != null) map.Add(key, value = new NpcFit());
            if (value == null) throw new InvalidDataException();
            Number(ref value.x);
            Number(ref value.y);
            Number(ref value.scale);
        }

        void Transfer(Pack pack)
        {
            Text(ref pack.id);
            Text(ref pack.name);
            Text(ref pack.author);
            Text(ref pack.version);
            int count = input == null ? pack.cosmetics.Length : 0;
            Count(ref count, 8192);
            if (count < 1) throw new InvalidDataException();
            if (input != null) pack.cosmetics = new Cosmetic[count];
            for (int i = 0; i < count; i++)
            {
                if (input != null) pack.cosmetics[i] = new Cosmetic();
                Item(pack.cosmetics[i]);
            }
        }

        void Order(Dictionary<string, int> map, string key, int value)
        {
            Number(ref value);
            if (input != null) map.Add(key, value);
        }

        void Numbers(ref int[] values)
        {
            int count = values == null ? -1 : values.Length;
            Count(ref count, 64);
            if (count < 0) return;
            if (input != null) values = new int[count];
            for (int i = 0; i < count; i++) Number(ref values[i]);
        }

        void Item(Cosmetic c)
        {
            Text(ref c.id);
            Text(ref c.name);
            Text(ref c.type);
            Text(ref c.texture);
            Text(ref c.layout);
            Number(ref c.width);
            Number(ref c.height);
            Number(ref c.x);
            Number(ref c.y);
            Map(ref c.names, Label);
            Map(ref c.views, Shift);
            Flag(ref c.dyeable);
            Flag(ref c.sortTop);
            Text(ref c.shop);
            Text(ref c.description);
            Text(ref c.slot);
            Number(ref c.price);
            Text(ref c.jewelryBox);
            if (input != null) c.iconScale = input.ReadSingle();
            else output.Write(c.iconScale);
            if (c.iconOffset == null) throw new InvalidDataException();
            Number(ref c.iconOffset.x);
            Number(ref c.iconOffset.y);
            Map(ref c.poses, Shift);
            Map(ref c.frames, Shift);

            bool layers = c.layers != null;
            Flag(ref layers);
            if (layers)
            {
                if (input != null) c.layers = new ClothingLayers();
                Text(ref c.layers.back);
                Text(ref c.layers.mask);
                Text(ref c.layers.maskSlot);
                Text(ref c.layers.dyeMask);
                List(ref c.layers.hide);
                Number(ref c.layers.order);
                Map(ref c.layers.directions, Order);
            }
            bool animated = c.cycle != null;
            Flag(ref animated);
            if (animated)
            {
                if (input != null) c.cycle = new AnimationCycle();
                Numbers(ref c.cycle.frames);
                Numbers(ref c.cycle.milliseconds);
                List(ref c.cycle.poses);
                Flag(ref c.cycle.loop);
            }

            bool locked = c.unlock != null;
            Flag(ref locked);
            if (locked)
            {
                if (input != null) c.unlock = new Unlock();
                var u = c.unlock;
                List(ref u.seasons);
                Number(ref u.year);
                Number(ref u.day);
                Number(ref u.adoptions);
                Number(ref u.earned);
                Number(ref u.hearts);
                Number(ref u.characterId);
                Text(ref u.status);
                Text(ref u.condition);
                Flag(ref u.value);
            }

            int count = c.npcs == null ? -1 : c.npcs.Length;
            Count(ref count, TownWardrobe.count);
            if (count < 0) return;
            if (input != null) c.npcs = new NpcOutfit[count];
            for (int i = 0; i < count; i++)
            {
                if (input != null) c.npcs[i] = new NpcOutfit();
                var fit = c.npcs[i];
                Number(ref fit.characterId);
                Text(ref fit.texture);
                Text(ref fit.set);
                List(ref fit.seasons);
                Number(ref fit.x);
                Number(ref fit.y);
                Number(ref fit.scale);
                Map(ref fit.views, View);
            }
        }
    }
}
