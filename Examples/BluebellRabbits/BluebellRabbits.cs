using BepInEx;
using Sniccup.Wardrobe;

[BepInPlugin("example.bluebell", "Bluebell Rabbits", "1.0.0")]
[BepInDependency(Wardrobe.Guid, "2.2.0")]
public sealed class BluebellRabbits : BaseUnityPlugin
{
    const string coat = "example.bluebell/coat";
    const string ears = "example.bluebell/ears";

    void Awake()
    {
        var pack = new AnimalPack {
            id = "example.bluebell", name = "Bluebell Rabbits",
            traits = new[] {
                new Trait {
                    id = "coat", name = "Bluebell", species = "Rabbit",
                    part = "body", color = "#909ADB", rarity = "Rare", value = 75,
                    wild = 4, shop = 1, request = 2, oneParent = 50, bothParents = 100
                },
                new Trait {
                    id = "ears", name = "Periwinkle", species = "Rabbit",
                    part = "ears", color = "#C9B7F0", value = 5
                }
            }
        };

        string error;
        if (!Wardrobe.RegisterAnimalPack(pack, null, out error))
        {
            Logger.LogWarning(error);
            return;
        }

        Wardrobe.Events.PacksLoaded += ShowOdds;
        Wardrobe.Events.RollingTraits += MatchEars;
        Wardrobe.Events.AnimalGenerated += Generated;
        Wardrobe.Events.TraitRequested += Requested;
    }

    void ShowOdds()
    {
        var chances = Wardrobe.GetTraitChances(coat);
        if (chances != null) Logger.LogInfo("Bluebell chance in the wild " + chances.Wild.ToString("0.####") + "%");
    }

    static void MatchEars(TraitRoll roll)
    {
        // leave other packs' ears alone
        if (roll.InSlot("color.body") == coat) roll.TrySet(ears);
    }

    void Generated(Animal animal, AnimalSource source)
    {
        if (Wardrobe.HasTrait(animal, coat))
            Logger.LogInfo(source + " Bluebell rabbit, base cost $" + animal.cost);
    }

    void Requested(AdoptionRequest request, string key)
    {
        if (key == coat) Logger.LogInfo("Bluebell request from character " + request.charId);
    }

    void OnDestroy()
    {
        Wardrobe.Events.PacksLoaded -= ShowOdds;
        Wardrobe.Events.RollingTraits -= MatchEars;
        Wardrobe.Events.AnimalGenerated -= Generated;
        Wardrobe.Events.TraitRequested -= Requested;
    }
}
