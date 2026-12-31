using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Sniccup.Wardrobe
{
    public static partial class Wardrobe
    {
        public static partial class Events
        {
            public static event Action<Animal> AnimalTraitsChanged;
            public static event Action<Animal> AnimalOutfitChanged;
            public static event Action<string> AnimalClothingUnlocked;

            internal static void UnlockedAnimalItem(string key) { Tell(AnimalClothingUnlocked, key); }

            internal static void Edited(Animal animal, bool outfit)
            {
                Tell(outfit ? AnimalOutfitChanged : AnimalTraitsChanged, animal);
            }
        }

        public static bool TrySetAnimalTrait(Animal animal, string key, out string error, bool replace = false)
        {
            var t = FindTrait(key);
            if (t == null) { error = "Unknown trait."; return false; }
            var current = GetTraitInSlot(animal, t.slot);
            if (current != null && current != key && !replace)
            {
                error = "Another trait is using " + t.slot + ".";
                return false;
            }
            var keys = new List<string>(AnimalTraits(animal));
            if (current == null) keys.Add(key);
            else keys[keys.IndexOf(current)] = key;
            return TrySetAnimalTraits(animal, keys.ToArray(), out error);
        }

        public static bool TryRemoveAnimalTrait(Animal animal, string key, out string error)
        {
            var keys = new List<string>(AnimalTraits(animal));
            if (!keys.Remove(key)) { error = "This animal doesn't have that trait."; return false; }
            return TrySetAnimalTraits(animal, keys.ToArray(), out error);
        }

        public static bool TrySetAnimalTraits(Animal animal, string[] keys, out string error)
        {
            if (!AnimalChanges.CanEdit(animal, out error)) return false;
            if (keys == null) { error = "Pass an empty array to remove all traits."; return false; }
            var slots = new HashSet<string>();
            var traits = new Trait[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                var t = FindTrait(keys[i]);
                if (t == null || t.kind != animal.type)
                {
                    error = "Choose a trait for this animal.";
                    return false;
                }
                if (!slots.Add(t.slot))
                {
                    error = "Two traits use " + t.slot + ".";
                    return false;
                }
                traits[i] = t;
            }
            if (TraitRules.SameTraits(traits, Genes.Get(animal.coloring))) return true;
            return AnimalChanges.Apply(animal, traits, out error);
        }
    }

    internal static class AnimalChanges
    {
        static BreedScript breeder;
        static readonly System.Reflection.FieldInfo changed = AccessTools.Field(typeof(AnimalInformation), "herdChanged");

        internal static Animals Herd
        {
            get
            {
                if (!breeder) breeder = UnityEngine.Object.FindFirstObjectByType<BreedScript>(FindObjectsInactive.Include);
                return breeder ? breeder.curAnimals : null;
            }
        }

        static bool Owned(Animal animal, Animals herd)
        {
            Animal current;
            return animal != null && !animal.wild && !animal.sold && !animal.characterOwned &&
                animal.status == AnimalStatus.ONFARM && animal.age >= 0 && animal.coloring != null &&
                herd && herd.animalDict.TryGetValue(animal.id, out current) && current == animal;
        }

        internal static bool CanEdit(Animal animal, out string error)
        {
            error = null;
            if (!Wardrobe.Main || Wardrobe.Events.busy)
                error = "Edit on the game thread outside a Wardrobe callback.";
            else if (!Owned(animal, Herd) || !breeder.gameObject.scene.IsValid() || breeder.gameObject.scene.name == "GeeseMiniGame")
                error = "Choose an animal on your farm.";
            return error == null;
        }

        internal static void Reprice(Animal a)
        {
            var book = breeder.animalBreed;
            int i = book.isBreed(a.coloring, a.type);
            a.breed = i < 0 ? "Generic" : book.breedArray[i].breedName;
            a.cost = breeder.GetPrice(a);
            a.shopCost = 4 * a.cost;
        }

        internal static bool Apply(Animal animal, Trait[] traits, out string error)
        {
            error = null;
            try
            {
                // Registering a breed can leave the book pointing at this animal's colors.
                var colors = animal.coloring.Clone();
                Genes.Set(colors, traits);
                var next = new Animal { coloring = colors, type = animal.type };
                Reprice(next);
                animal.coloring = colors;
                animal.breed = next.breed;
                animal.cost = next.cost;
                animal.shopCost = next.shopCost;
            }
            catch (Exception e)
            {
                error = "Couldn't update this animal. " + e.Message;
                return false;
            }
            Refresh(animal, false);
            return true;
        }

        internal static void Refresh(Animal animal, bool clothes)
        {
            try
            {
                var list = breeder.animalList ? breeder.animalList.GetComponent<AnimalList>() : null;
                if (list && list.list != null)
                {
                    foreach (var model in list.list)
                    {
                        GenericAnimal view;
                        if (!model || !model.TryGetComponent(out view)) continue;
                        var a = view.animalTrait;
                        if (a == null || a.id != animal.id || a.type != animal.type || a.wild || a.characterOwned) continue;
                        view.animalTrait = animal;
                        TraitArt.Redraw(model, animal);
                    }
                }

                var info = breeder.animalModal ? breeder.animalModal.GetComponent<AnimalInformation>() : null;
                if (info && info.playerInformation.activeInHierarchy)
                    foreach (var tile in info.playerInformation.GetComponentsInChildren<ItemDetails>())
                        if (tile.selectedAnimal == animal && tile.LlamaImage) animal.colorAnimal(tile.LlamaImage);
                if (info && info.isActiveAndEnabled && info.animalTraitInformation == animal)
                {
                    if (changed != null) changed.SetValue(info, true);
                    if (!AnimalDresser.Refresh(info, clothes))
                    {
                        var profile = info.transform.Find("Profile/ProfileImage");
                        if (profile) animal.colorAnimal(profile.gameObject);
                        if (!clothes) AnimalDresser.RefreshInfo(info, animal);
                    }
                }
            }
            catch (Exception e) { Plugin.Warn("Couldn't redraw " + animal.animalName + ": " + e.Message); }
            Wardrobe.Events.Edited(animal, clothes);
        }
    }
}
