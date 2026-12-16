using System;
using BepInEx;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        public const string Guid = "sniccup.llama.wardrobe";
        public const string Version = "2.4.0";

        internal static int mainThread;
        internal static bool Main { get { return System.Threading.Thread.CurrentThread.ManagedThreadId == mainThread; } }
    }

    [BepInPlugin(Wardrobe.Guid, "Wardrobe API", Wardrobe.Version)]
    [BepInProcess("Wish Upon A Llama.exe")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        static Plugin instance;

        static GameSaveManager saves;
        internal static T Data<T>() where T : ScriptableObject
        {
            if (!saves) saves = UnityEngine.Object.FindFirstObjectByType<GameSaveManager>();
            if (saves)
                foreach (var obj in saves.objects)
                    if (obj is T && obj) return (T)obj;
            return null;
        }

        internal static void Warn(string message) { instance.Logger.LogWarning(message); }

        void Awake()
        {
            instance = this;
            Wardrobe.mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            StartModule("Mod saves", () => Saves.ModData.Start(this));
            StartModule("Clothing", StartClothing);
            StartModule("Animal traits", () => AnimalHooks.Start(Logger, Config));
            StartModule("Items", () => Items.ItemCatalog.Start(Logger));
            StartModule("Maps", () => Maps.Travel.Start(this, Logger));
        }

        void Start() { Items.ItemCatalog.Finish(); }
        void OnApplicationQuit() { Saves.SaveQueue.Drain(-1); }

        void StartModule(string name, Action start)
        {
            try { start(); }
            catch (Exception e) { Logger.LogError(name + " disabled: " + e); }
        }
    }
}
