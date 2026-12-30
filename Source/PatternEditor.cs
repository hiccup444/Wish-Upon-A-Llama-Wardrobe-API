using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        bool showOriginal;
        Button compareArt;
        Sprite sample, sampleBody;
        TraitFrame sampleFrame;
        Rect[] thumbnails;

        Color PreviewColor(int layer)
        {
            if (trait.replace == null) return Colour(baseColors[layer]);
            if (trait.replace == animalParts[layer]) return Colour(samples[sampleColor]);
            if (animalParts[layer] == "eyes") return Colour(0x49263e);
            if (animalParts[layer] == "face") return Colour(0xc17c67);
            return Colour(0xe4a283);
        }

        void ClearPatternPreview()
        {
            if (sample)
            {
                if (sample.texture != animalTexture) Destroy(sample.texture);
                Destroy(sample);
            }
            sample = null;
            sampleBody = null;
        }

        Sprite PatternPreview(AnimalFrame pose)
        {
            string key = pose.Key(trait);
            int cell = trait.Cell(key);
            if (cell < 0) return null;
            var body = pose.layers[0];
            var frame = new TraitFrame(trait, key, cell, artStep);
            if (sample && body == sampleBody && frame.Cell == sampleFrame.Cell &&
                frame.OffsetX == sampleFrame.OffsetX && frame.OffsetY == sampleFrame.OffsetY) return sample;
            ClearPatternPreview();
            sample = PatternSheet.Slice(animalTexture, trait, frame, body);
            sampleFrame = frame;
            sampleBody = body;
            return sample;
        }

        // A horse's blaze can be one pixel wide on a 64 px cell.
        Rect Thumbnail(int index)
        {
            int w = trait.width, h = trait.height;
            int x = index % trait.columns * w;
            int y = (trait.rows - 1 - index / trait.columns) * h;
            if (trait.replace == null) return new Rect(x, y, w, h);
            if (thumbnails != null) return thumbnails[index];

            var pixels = animalTexture.GetPixels32();
            int width = animalTexture.width;
            thumbnails = new Rect[trait.columns * trait.rows];
            for (int i = 0; i < thumbnails.Length; i++)
            {
                int left = w, right = -1, bottom = h, top = -1;
                x = i % trait.columns * w;
                y = (trait.rows - 1 - i / trait.columns) * h;
                for (int row = 0; row < h; row++)
                {
                    int start = (y+row)*width+x;
                    for (int col = 0; col < w; col++)
                    {
                        if (pixels[start+col].a == 0) continue;
                        left = Math.Min(col, left);
                        right = Math.Max(col, right);
                        bottom = Math.Min(row, bottom);
                        top = row;
                    }
                }
                if (right >= left) thumbnails[i] = new Rect(x+left, y+bottom, right-left+1, top-bottom+1);
            }
            return thumbnails[index];
        }

        void PatternInfo()
        {
            Text(fileCard, "Original " + PatternLabel(trait.replace).ToLowerInvariant(), 163, 31, 294, 22);
            Text(fileCard, "Select Show edit to adjust your PNG.", 163, -18, 304, 17);
        }

        int sampleColor;
        static readonly int[] samples = { 0xffffff, 0x4f303e, 0x404071, 0x549fc6, 0xc34343, 0xbe7f69 };

        static string PatternLabel(string part)
        {
            switch (part)
            {
                case "dots": return "Spots";
                case "legs": return "Legs / fins";
                default: return char.ToUpperInvariant(part[0]) + part.Substring(1);
            }
        }

        void PickPattern(string species, string current, int y, Action<string> select)
        {
            var parts = Wardrobe.GetPatternParts(species);
            ListAt(fileCard, 122, y, 174, parts.Select(PatternLabel).ToArray(), Array.IndexOf(parts, current),
                i => select(parts[i]));
        }

        void KeepBreed(string species, string part, string breed, Action<string> apply)
        {
            if (breed == null || Wardrobe.GetPatternBreeds(species, part).Contains(breed, StringComparer.OrdinalIgnoreCase))
                apply(breed);
            else PickBreed(species, part, breed, apply);
        }

        void PickBreed(string species, string part, string selected, Action<string> choose)
        {
            var options = new[] { (string)null }.Concat(Wardrobe.GetPatternBreeds(species, part)).ToArray();
            int page = Math.Max(0, Array.IndexOf(options, selected)) / 16;
            BreedPage(options, page, selected, choose);
        }

        void BreedPage(string[] options, int page, string selected, Action<string> choose)
        {
            int pages = (options.Length + 15) / 16;
            var card = Drop(fileCard, 0, 174, 540, 306);
            Text(card, "Choose a breed", 0, 130, 476, 19);
            for (int i = page*16; i < options.Length && i < page*16+16; i++)
            {
                string name = options[i];
                Key(card, name ?? "Any breed", i%2 == 0 ? -131 : 131, 101 - (i%16)/2*27, 255, 24,
                    selected == name ? gold : cream, () => { Dismiss(); choose(name); }, 16);
            }
            Key(card, "<", -202, -126, 81, 24, rose, () => BreedPage(options, page-1, selected, choose)).interactable = page > 0;
            Text(card, (page+1) + " / " + pages, 0, -126, 142, 16);
            Key(card, ">", 202, -126, 81, 24, rose, () => BreedPage(options, page+1, selected, choose)).interactable = page+1 < pages;
        }

        void ChangePattern(string part, string breed)
        {
            if (part == trait.replace && breed == trait.breed) return;
            var next = new Trait { species = trait.species, replace = part, breed = breed };
            if (animals.pack.traits.Any(t => t != trait && Patterns.Overlap(t, next)))
            {
                packNote.text = "This pack already replaces " + Patterns.Target(next) + ".";
                return;
            }
            if (trait.replace != part && trait.texture != null)
            {
                var poses = Poses(trait.species, part);
                if (!animalFrames.Select(f => f.Key(trait)).SequenceEqual(poses.Select(f => f.Key(trait))))
                {
                    var card = Drop(fileCard, 0, 95, 487, 142);
                    Text(card, "Switch to " + PatternLabel(part) + "?", 0, 46, 465, 20);
                    Text(card, "This layer uses different poses. Keep the PNG", 0, 15, 469, 16);
                    Text(card, "and reset cell assignments and pose offsets?", 0, -6, 469, 16);
                    Key(card, "Cancel", -111, -42, 201, 28, rose, Dismiss);
                    Key(card, "Reset and switch", 111, -42, 201, 28, gold, () => {
                        Dismiss();
                        trait.frames = AnimalMapping(trait.Cells, trait.species, poses);
                        trait.offsets = null;
                        SetPattern(part, breed);
                    });
                    return;
                }
            }
            SetPattern(part, breed);
        }

        void SetPattern(string part, string breed)
        {
            if (trait.replace != part)
            {
                trait.replace = part;
                LoadAnimalFrames();
            }
            trait.breed = breed;
            AnimalChange();
            AnimalDesk();
        }

        void PatternTab()
        {
            TraitName();
            Label(fileCard, "Pattern", 14, 39, 98, 17);
            var part = Key(fileCard, PatternLabel(trait.replace), 213, 39, 204, 27, cream,
                () => PickPattern(trait.species, trait.replace, 39, s => {
                    if (s != trait.replace) KeepBreed(trait.species, s, trait.breed, b => ChangePattern(s, b));
                }));
            Arrow(part.transform, 86, 0, 0);
            Label(fileCard, "Breed", 14, 1, 98, 17);
            var breed = Key(fileCard, trait.breed ?? "Any breed", 213, 1, 204, 27, cream,
                () => PickBreed(trait.species, trait.replace, trait.breed, s => ChangePattern(trait.replace, s)), 16);
            Caption(breed).rectTransform.sizeDelta = new Vector2(167,24);
            Arrow(breed.transform, 86, 0, 0);
            Text(fileCard, "Preview color", 164, -40, 290, 17);
            for (int i = 0; i < samples.Length; i++)
            {
                int n = i;
                var chip = Key(fileCard, "", 44 + 48*i, -71, 40, 28, sampleColor == i ? gold : cream,
                    () => { sampleColor = n; AnimalDesk(); });
                Fill(chip.transform, 0, 0, 27, 16, samples[i]);
            }
            Text(fileCard, "The game tints white pixels with", 164, -110, 306, 16);
            Text(fileCard, "the animal's own color.", 164, -131, 306, 16);
        }

        void ComparePattern()
        {
            compareArt = Key(fileCard, showOriginal ? "Show edit" : "Show original", 263, 123, 106, 28,
                showOriginal ? gold : paper, () => { showOriginal = !showOriginal; AnimalDesk(); }, 15);
            compareArt.interactable = trait.texture != null && (showOriginal || animalTexture);
        }
    }
}
