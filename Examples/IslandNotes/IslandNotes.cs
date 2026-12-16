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
        public long spent;
    }

    Journal book;
    bool changed;

    void Awake()
    {
        ModData.Loaded += Read;
        ModData.Saving += Save;
        ModData.Unloaded += Close;
        if (!Destinations.Ready) return;
        Destinations.Talked += OnTalk;
        Destinations.Purchased += OnPurchase;
    }

    void OnDestroy()
    {
        ModData.Loaded -= Read;
        ModData.Saving -= Save;
        ModData.Unloaded -= Close;
        Destinations.Talked -= OnTalk;
        Destinations.Purchased -= OnPurchase;
    }

    void Read(int slot)
    {
        Close(slot);
        if (!ModData.CanWrite(id, 1)) return;
        int version;
        string json;
        if (!ModData.TryRead(id, out version, out json)) book = new Journal();
        else if (version == 1) book = JsonUtility.FromJson<Journal>(json);
    }

    void OnTalk(string pack, string npc)
    {
        if (book == null || pack != "sniccup.starling" || Destinations.Room != "shop" || npc != "piper") return;
        changed = true;
        book.talks++;
        Logger.LogInfo("Conversations with Piper: " + book.talks);
    }

    void OnPurchase(string pack, string npc, string item, int price)
    {
        if (book == null || pack != "sniccup.starling" || Destinations.Room != "shop" || npc != "piper") return;
        changed = true;
        book.spent += price;
        Logger.LogInfo("Spent at Piper's shop: $" + book.spent);
    }

    void Save(int slot)
    {
        if (!changed) return;
        if (ModData.Write(id, 1, JsonUtility.ToJson(book))) changed = false;
        else Logger.LogWarning("Couldn't update the journal for slot " + slot);
    }

    void Close(int slot)
    {
        book = null;
        changed = false;
    }
}
