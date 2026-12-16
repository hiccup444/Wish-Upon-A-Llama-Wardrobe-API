using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sniccup.Maps
{
    internal sealed class Scenery : IDisposable
    {
        readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
        readonly Dictionary<string, Sprite> pictures = new Dictionary<string, Sprite>();
        internal readonly Dictionary<char, Tile> tiles = new Dictionary<char, Tile>();

        internal void Load(Route route)
        {
            int size = route.data.tileSize;
            var texture = route.sheet.Decode(false);
            assets.Add(texture);
            texture.name = route.data.id + "/" + route.data.tileset;
            int columns = texture.width / size;
            foreach (var pair in route.data.tiles)
            {
                int i = pair.Value;
                var rect = new Rect(i % columns * size, texture.height - (i / columns + 1) * size, size, size);
                var tile = ScriptableObject.CreateInstance<Tile>();
                assets.Add(tile);
                tile.sprite = Sprite.Create(texture, rect, new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
                assets.Add(tile.sprite);
                tile.colliderType = Tile.ColliderType.None;
                tiles.Add(pair.Key[0], tile);
            }
        }

        internal Sprite Picture(Route route, string name)
        {
            if (name == null) return null;
            Sprite sprite;
            if (pictures.TryGetValue(name, out sprite)) return sprite;

            var texture = route.pictures[name].Decode(false);
            assets.Add(texture);
            texture.name = route.data.id + "/" + name;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, 0), route.data.tileSize, 0, SpriteMeshType.FullRect);
            assets.Add(sprite);
            pictures.Add(name, sprite);
            return sprite;
        }

        public void Dispose()
        {
            foreach (var asset in assets) UnityEngine.Object.Destroy(asset);
            assets.Clear();
            pictures.Clear();
            tiles.Clear();
        }
    }
}
