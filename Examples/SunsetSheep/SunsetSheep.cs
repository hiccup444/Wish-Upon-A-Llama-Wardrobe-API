using System.Collections.Generic;
using System.IO;
using BepInEx;
using Sniccup.Wardrobe;

[BepInPlugin("example.sunset", "Sunset Sheep", "1.0.0")]
[BepInDependency(Wardrobe.Guid, "2.3.0")]
public sealed class SunsetSheep : BaseUnityPlugin
{
    const string sunset = "example.sunset/coat";
    const string fireflies = "example.sunset/fireflies";

    void Awake()
    {
        var coat = new Trait {
            id = "coat", name = "Sunset", species = "Sheep", part = "body",
            colors = new[] { "#F5A6C4", "#FFC875", "#A2ABF7" },
            wholeCoat = true, varyColors = true,
            rarity = "Rare", value = 75, shop = 1, wild = 1, request = 2
        };

        var lights = new Trait {
            id = "fireflies", name = "Fireflies", species = "Sheep", slot = "fireflies",
            texture = "Fireflies.png", width = 48, height = 48, rows = 6,
            loop = 6, fps = 5, frames = new Dictionary<string, int> { { "*", 0 } },
            // keep them closer to the wool while sleeping
            offsets = new Dictionary<string, Offset> {
                { "Sheep sleep_0", new Offset { y = -12 } },
                { "Sheep sleep_1", new Offset { y = -12 } },
                { "Sheep  clone_0", new Offset { y = -12 } }
            },
            value = 5, oneParent = 0, bothParents = 0
        };

        var pack = new AnimalPack { id = "example.sunset", name = "Sunset Sheep", traits = new[] { coat, lights } };
        string error;
        if (!Wardrobe.RegisterAnimalPack(pack, Path.GetDirectoryName(Info.Location), out error))
        {
            Logger.LogWarning(error);
            return;
        }
        Wardrobe.Events.RollingTraits += AddFireflies;
        Wardrobe.Events.AnimalGenerated += ShowCoat;
    }

    static void AddFireflies(TraitRoll roll)
    {
        if (roll.InSlot("color.body") == sunset) roll.TrySet(fireflies);
    }

    void ShowCoat(Animal animal, AnimalSource source)
    {
        var coat = Wardrobe.GetCoat(animal);
        if (coat == null || coat.Key != sunset) return;
        Logger.LogInfo(source + " Sunset sheep " + animal.id + "   " + string.Join(" / ", coat.Colors));
    }

    void OnDestroy()
    {
        Wardrobe.Events.RollingTraits -= AddFireflies;
        Wardrobe.Events.AnimalGenerated -= ShowCoat;
    }
}
