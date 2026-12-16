using System;
using BepInEx;
using Sniccup.Maps;
using Sniccup.Saves;
using UnityEngine;

[BepInPlugin("example.islandnotes", "Island Notes", "1.0.0")]
[BepInDependency(Sniccup.Wardrobe.Wardrobe.Guid, "2.4.0")]
public class IslandNotes : BaseUnityPlugin
{
    const string id = "example.islandnotes";

    [Serializable]
    class Journal
    {
        public int talks;
    }

    void Awake()
    {
        if (Destinations.Ready) Destinations.Talked += OnTalk;
    }

    void OnDestroy()
    {
        Destinations.Talked -= OnTalk;
    }

    void OnTalk(string pack, string npc)
    {
        if (pack != "sniccup.starling" || Destinations.Room != "shop" || npc != "piper" || !ModData.Ready) return;

        int version;
        string json;
        var book = new Journal();
        if (ModData.TryRead(id, out version, out json))
        {
            if (version != 1) return;
            book = JsonUtility.FromJson<Journal>(json);
        }

        book.talks++;
        if (ModData.Write(id, 1, JsonUtility.ToJson(book)))
            Logger.LogInfo("Conversations with Piper: " + book.talks);
    }
}
