using System;
using System.Collections.Generic;
using System.Linq;

namespace Sniccup.Maps
{
    public sealed class Destination
    {
        public string id, name, transport, tileset, entry;
        public int fare, adoptions, tileSize = 16;
        public Dictionary<string, int> tiles;
        public string solid = "";
        public Goods[] items = new Goods[0];
        public Area[] areas;
    }

    public sealed class Goods
    {
        public string id, name, description, icon;
        public int sell;
    }

    public sealed class Area
    {
        public string id;
        public bool indoor;
        public string[] rows;
        public Stop[] stops;
    }

    public sealed class Stop
    {
        public int x, y, arrivalX;
        public string id, name, to, sprite, dialogue, item;
        public int price;
        public Greeting[] greetings;
        public Offer[] stock;
    }

    public sealed class Greeting
    {
        public string text;
        public int talks, purchases;
        public Wardrobe.Unlock unlock;
    }

    public sealed class Offer
    {
        public Wardrobe.Unlock unlock;
        public string item;
        public int price;
    }

    public static class Destinations
    {
        public static bool Ready { get { return Travel.routes != null; } }
        public static string Current { get { return Visit.Current; } }
        public static string Room { get { return Visit.Room; } }
        public static IEnumerable<string> All { get { return Ready ? Travel.routes.Select(p => p.data.id).ToArray() : new string[0]; } }
        public static event Action<string, string> Arrived;
        public static event Action<string> Returned;
        public static event Action<string, string> Talked;
        public static event Action<string, string, string, int> Purchased;

        public static Item FindItem(string pack, string id)
        {
            return Ready ? Items.ItemRegistry.Find(Packs.Key(pack, id)) : null;
        }

        public static bool TryGetHistory(string pack, string area, string npc, out int talks, out int purchases)
        {
            talks = purchases = 0;
            if (!Ready || !Saves.ModData.Ready || area == null || npc == null) return false;
            var route = Travel.routes.Find(r => r.data.id == pack);
            Area room;
            if (route == null || !route.rooms.TryGetValue(area, out room) ||
                !room.stops.Any(s => s.to == null && s.id == npc)) return false;
            var book = Conversations.For(route);
            return book != null && book.Read(area + "/" + npc, out talks, out purchases);
        }

        internal static void Entered(string pack, string room) { Send(Arrived, pack, room); }
        internal static void Spoke(string pack, string npc) { Send(Talked, pack, npc); }

        internal static void Sold(string pack, string npc, string item, int price)
        {
            var handler = Purchased;
            if (handler == null) return;
            foreach (Action<string, string, string, int> listener in handler.GetInvocationList())
                try { listener(pack, npc, item, price); }
                catch (Exception e) { Travel.Warn(e.ToString()); }
        }

        internal static void Left(string pack)
        {
            var handler = Returned;
            if (handler == null) return;
            foreach (Action<string> listener in handler.GetInvocationList())
                try { listener(pack); }
                catch (Exception e) { Travel.Warn(e.ToString()); }
        }

        static void Send(Action<string, string> handler, string pack, string id)
        {
            if (handler == null) return;
            foreach (Action<string, string> listener in handler.GetInvocationList())
                try { listener(pack, id); }
                catch (Exception e) { Travel.Warn(e.ToString()); }
        }
    }
}
