using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sniccup.Saves
{
    internal sealed class SaveReader : JsonTextReader
    {
        readonly string json;
        int line = 1, start;

        internal SaveReader(string json) : base(new StringReader(json)) { this.json = json; }

        internal void KeepNumbers(JContainer parent)
        {
            // replacing by value searches the array for every number
            var array = parent as JArray;
            if (array != null)
            {
                for (int i = 0; i < array.Count; i++)
                {
                    var item = array[i];
                    if (item.Type == JTokenType.Float) array[i] = Number(item);
                    else Check(item);
                }
                return;
            }
            foreach (var pair in ((JObject)parent).Properties())
            {
                if (pair.Value.Type == JTokenType.Float) pair.Value = Number(pair.Value);
                else Check(pair.Value);
            }
        }

        void Check(JToken token)
        {
            if (token.Type == JTokenType.Constructor || token.Type == JTokenType.Undefined)
                throw new JsonReaderException("Expected a JSON value.");
            if (token.HasValues) KeepNumbers((JContainer)token);
        }

        JRaw Number(JToken token)
        {
            var info = (IJsonLineInfo)token;
            double number = (double)token;
            if (double.IsNaN(number) || double.IsInfinity(number))
                throw new JsonReaderException("Use a finite number.");

            // keep the original digits when another mod saves
            while (line < info.LineNumber)
            {
                char c = json[start++];
                if (c == '\r' && start < json.Length && json[start] == '\n') start++;
                if (c == '\r' || c == '\n') line++;
            }
            int end = start + info.LinePosition;
            int first = end;
            while (first > start && "0123456789.eE+-".IndexOf(json[first - 1]) >= 0) first--;
            string text = json.Substring(first, end - first);
            if (!valid.IsMatch(text)) throw new JsonReaderException("Invalid number.");
            return new JRaw(text);
        }

        static readonly Regex valid =
            new Regex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?\z");
    }
}
