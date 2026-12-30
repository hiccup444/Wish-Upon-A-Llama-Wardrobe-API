using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    internal sealed partial class CoatColors
    {
        internal static void RefreshBreed(GameObject model, Animal animal)
        {
            var coat = model.GetComponent<CoatColors>();
            if (coat)
            {
                for (int i = coat.parts.Count - 1; i >= 0; i--)
                {
                    var art = coat.parts[i].pattern;
                    if (art != null) art.CheckBreed(animal.breed);
                }
            }
            Replace(model, animal, false);
        }

        internal static void Replace(GameObject model, Animal animal, bool portrait)
        {
            if (animal.coloring == null) return;
            var kind = animal.type;
            string breed = animal.breed;
            // The breed book draws a llama but leaves the example's type at Pig.
            if (portrait && animal.id == 0 && string.IsNullOrEmpty(breed) && model.name == "ExampleAnimalImage")
            {
                kind = global::Type.Llama;
                breed = Patterns.ExampleBreed(animal);
            }
            else if (portrait && animal.id == 0 && string.IsNullOrEmpty(breed) && Patterns.byBreed.Contains(kind))
                breed = Patterns.BabyBreed(animal);
            var list = Patterns.For(kind);
            if (list == null) return;
            CoatColors coat = null;
            foreach (var sheet in list)
            {
                if (!sheet.Matches(breed) || !Patterns.Visible(animal.getPart(sheet.trait.replace))) continue;
                var root = model.transform;
                var socket = sheet.socket == "" ? root : root.Find(sheet.socket + "Socket");
                if (!socket) continue;
                if (!coat) coat = For(model);
                coat.ReplacePart(sheet, socket, portrait, animal.id);
            }
            // A portrait can detach and reattach several sheets in one call.
            PatternSheet.Trim();
        }

        void ReplacePart(PatternSheet sheet, Transform socket, bool portrait, int animalId)
        {
            var image = portrait ? socket.GetComponent<Image>() : null;
            var target = portrait ? null : socket.GetComponent<SpriteRenderer>();
            if (!image && !target) return;
            Part part = null;
            foreach (var p in parts)
                if (p.image == image && p.target == target) { part = p; break; }
            if (part != null && part.pattern != null) return;
            if (part == null)
            {
                part = new Part { image = image, target = target };
                parts.Add(part);
            }
            enabled = true;
            part.pattern = new PatternArt(sheet, this, part, animalId);
            part.Update();
        }

        sealed class PatternArt
        {
            readonly PatternSheet sheet;
            readonly CoatColors coat;
            readonly Part part;
            readonly int id;
            readonly System.Action cancel;
            readonly SpriteRenderer body;
            readonly Image portrait;
            Sprite lastBody, original;
            int phase;
            internal Sprite drawn;

            internal PatternArt(PatternSheet replacement, CoatColors coat, Part socket, int animalId)
            {
                sheet = replacement;
                this.coat = coat;
                part = socket;
                id = animalId;
                if (socket.image) portrait = coat.GetComponent<Image>();
                else body = coat.GetComponent<SpriteRenderer>();
                cancel = Cancel;
                sheet.Attach(cancel);
            }

            internal void CheckBreed(string breed)
            {
                if (!sheet.Matches(breed)) Cancel();
            }

            internal Sprite Frame(Sprite source)
            {
                if (drawn && source == drawn) source = original;
                if (!sheet.Active)
                {
                    drawn = null;
                    return source;
                }
                var pose = sheet.socket == "" ? source : body ? body.sprite : portrait ? portrait.sprite : null;
                int step = sheet.trait.loop == 0 ? 0 : sheet.trait.Phase(id, portrait ? Time.unscaledTimeAsDouble : Time.timeAsDouble);
                if (pose != lastBody || source != original || step != phase)
                {
                    lastBody = pose;
                    original = source;
                    phase = step;
                    drawn = sheet.Frame(pose, source, phase);
                }
                return drawn ? drawn : source;
            }

            internal void Restore()
            {
                if (drawn)
                {
                    if (part.target && part.target.sprite == drawn) part.target.sprite = original;
                    if (part.image && part.image.overrideSprite == drawn) part.image.overrideSprite = null;
                }
                sheet.Detach(cancel);
                part.pattern = null;
            }

            void Cancel()
            {
                // A destroyed portrait can still hold a painted frame.
                if (!coat) { coat.ClearParts(); return; }
                part.Restore();
                if (part.colored) part.Update();
                else
                {
                    coat.parts.Remove(part);
                    if (coat.parts.Count == 0) coat.enabled = false;
                }
            }
        }
    }
}
