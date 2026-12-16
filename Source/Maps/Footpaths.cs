using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sniccup.Maps
{
    internal sealed class Footpaths
    {
        static readonly int[] across = { 0, 1, 0, -1, 1, 1, -1, -1 };
        static readonly int[] down = { -1, 0, 1, 0, -1, 1, 1, -1 };
        readonly int width, height, stride;
        readonly int[] previous, queue;
        readonly bool[] open;

        internal Footpaths(Area area, string solid)
        {
            width = area.rows[0].Length;
            height = area.rows.Length;
            // one closed tile all the way around
            stride = width + 2;
            open = new bool[stride * (height + 2)];
            previous = new int[open.Length];
            queue = new int[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    open[Index(x,y)] = solid.IndexOf(area.rows[y][x]) < 0;
            foreach (var stop in area.stops) open[Index(stop.x,stop.y)] = false;
        }

        int Index(int x, int y)
        {
            if (x < 0 || x >= width || y < 0 || y >= height) return 0;
            return (y+1)*stride + x+1;
        }

        internal bool Walk(Vector2 origin, Vector2 start, Vector2 end, List<Vector2> steps)
        {
            int from = Index(Mathf.FloorToInt(start.x-origin.x), Mathf.FloorToInt(origin.y-start.y));
            int to = Index(Mathf.FloorToInt(end.x-origin.x), Mathf.FloorToInt(origin.y-end.y));
            if (!open[from] || !open[to]) return false;

            Array.Clear(previous, 0, previous.Length);
            previous[from] = from;
            queue[0] = from;
            int count = 1;
            for (int i = 0; i < count && previous[to] == 0; i++)
            {
                int at = queue[i];
                for (int dir = 0; dir < across.Length; dir++)
                {
                    int dx = across[dir], dy = down[dir]*stride;
                    int next = at + dx + dy;
                    if (!open[next] || previous[next] != 0) continue;
                    // don't squeeze diagonally through corners
                    if (!open[at+dx] || !open[at+dy]) continue;
                    previous[next] = at;
                    queue[count++] = next;
                }
            }
            if (previous[to] == 0) return false;

            for (int p = to; ; p = previous[p])
            {
                steps.Add(origin + new Vector2(p % stride - .5f, .5f - p / stride));
                if (p == from) break;
            }
            steps.Reverse();
            return true;
        }
    }
}
