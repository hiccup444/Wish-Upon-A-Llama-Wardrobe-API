using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Sniccup.Saves;

namespace Sniccup.Maps
{
    internal sealed class Conversations
    {
        static readonly Dictionary<string, Conversations> books = new Dictionary<string, Conversations>();
        readonly SlotFile file;
        readonly JObject entries;
        bool changed;

        Conversations(string key)
        {
            int version;
            file = ModData.Current;
            var data = file.Get(key, out version);
            if (!file.Has(key)) entries = new JObject();
            else if (version == 1 && data != null) entries = (JObject)data.DeepClone();
            else Travel.Warn("Can't read " + key + " in slot " + file.slot + ". Keeping it as is.");
        }

        internal static void Start()
        {
            ModData.Unloaded += slot => books.Clear();
            ModData.Capturing += Save;
        }

        static void Save(int slot)
        {
            if (ModData.Slot != slot || !ModData.Ready) return;
            var file = ModData.Current;
            foreach (var pair in books)
            {
                var book = pair.Value;
                if (!book.changed || book.file != file) continue;
                if (file.Set(pair.Key, 1, (JObject)book.entries.DeepClone())) book.changed = false;
                else Travel.Warn("Couldn't save " + pair.Key + " in slot " + slot);
            }
        }

        internal static Conversations For(Route route)
        {
            if (!ModData.Ready) return null;
            string key = SlotFile.mapPrefix + route.data.id.ToLowerInvariant();
            Conversations book;
            if (!books.TryGetValue(key, out book) || book.file != ModData.Current)
            {
                book = new Conversations(key);
                books[key] = book;
            }
            return book.entries == null ? null : book;
        }

        static bool Count(JToken token, out int count)
        {
            count = 0;
            return token == null || token.Type == JTokenType.Integer && int.TryParse(token.ToString(), out count) && count >= 0;
        }

        internal bool Read(string key, out int talks, out int purchases)
        {
            talks = purchases = 0;
            var row = entries[key] as JObject;
            if (row == null) return entries[key] == null;
            if (Count(row["talks"], out talks) && Count(row["purchases"], out purchases)) return true;
            talks = purchases = 0;
            return false;
        }

        internal void Record(string key, bool purchase)
        {
            int talks, purchases;
            if (!Read(key, out talks, out purchases)) return;
            int count = purchase ? purchases : talks;
            if (count == int.MaxValue) return;
            if (entries[key] == null) entries[key] = new JObject();
            entries[key][purchase ? "purchases" : "talks"] = count + 1;
            changed = true;
        }

        internal static string Greeting(Route route, Area room, Stop npc)
        {
            if (npc.greetings == null) return npc.dialogue;
            int talks = 0, purchases = 0;
            var book = For(route);
            bool known = book != null && book.Read(room.id + "/" + npc.id, out talks, out purchases);
            foreach (var line in npc.greetings)
            {
                if (!known && (line.talks > 0 || line.purchases > 0)) continue;
                if (talks >= line.talks && purchases >= line.purchases && Wardrobe.Plugin.Meets(line.unlock))
                    return line.text;
            }
            return npc.dialogue;
        }
    }
}
