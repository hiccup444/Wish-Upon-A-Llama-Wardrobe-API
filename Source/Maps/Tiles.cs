using UnityEngine;
using UnityEngine.Tilemaps;

namespace Sniccup.Maps
{
    internal static class Tiles
    {
        internal static void Build(Transform root, Scenery scenery, string solid, Area area)
        {
            var floor = new GameObject("Floor", typeof(Tilemap), typeof(TilemapRenderer));
            floor.transform.SetParent(root, false);
            var renderer = floor.GetComponent<TilemapRenderer>();
            // The town camera has a mountain backdrop at -2.
            renderer.sortingOrder = -1;
            int w = area.rows[0].Length, h = area.rows.Length;

            // The sheet and the map both read from the top left.
            var cells = new TileBase[w*h];
            for (int y = 0; y < h; y++)
            {
                int run = -1;
                for (int x = 0; x <= w; x++)
                {
                    if (x < w)
                    {
                        char c = area.rows[y][x];
                        cells[(h-1-y)*w+x] = scenery.tiles[c];
                        if (solid.IndexOf(c) >= 0)
                        {
                            if (run < 0) run = x;
                            continue;
                        }
                    }
                    if (run < 0) continue;
                    Wall(root, (run+x)*.5f, -y-.5f, x-run, 1);
                    run = -1;
                }
            }
            floor.GetComponent<Tilemap>().SetTilesBlock(new BoundsInt(0,-h,0,w,h,1), cells);
            Wall(root, -.5f,-h*.5f,1,h);
            Wall(root, w+.5f,-h*.5f,1,h);
            Wall(root, w*.5f,.5f,w+2,1);
            Wall(root, w*.5f,-h-.5f,w+2,1);
        }

        internal static void Wall(Transform root, float x, float y, float w, float h)
        {
            var box = root.gameObject.AddComponent<BoxCollider2D>();
            box.offset = new Vector2(x,y);
            box.size = new Vector2(w,h);
            root.gameObject.layer = CustomMonoBehaviour.LayerObstacle;
        }
    }
}
