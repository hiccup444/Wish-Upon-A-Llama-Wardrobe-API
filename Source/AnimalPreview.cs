using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        internal sealed class AnimalFrame
        {
            internal string action, direction;
            internal float duration;
            internal string[] names;
            internal Sprite[] layers;
            internal string pose, pair;
            internal string Body { get { return pose ?? names[0]; } }

            internal string Key(Trait t)
            {
                return pair != null && t.ExplicitPose(pair) ? pair : Body;
            }
        }

        static readonly string[] animalParts = AnimalPoses.parts;
        // Same order as the sorting groups on the animal prefabs.
        static readonly int[] socketOrder = { 0, 2, 3, 8, 7, 4, 6, 1, 5 };
        static readonly string[] angles = { "Front", "Right", "Back", "Left" };
        static readonly int[] baseColors = { 0xffece0, 0xf3d4bd, 0xffebe0, 0xffebdb, 0xf9a48c, 0xebc4b1, 0x643545, 0x99504a, 0xf8b14c };
        List<AnimalFrame> animalFrames;
        Dictionary<string,int> poseUses;
        AnimalFrame[] sequence;
        readonly Image[] animalLayers = new Image[animalParts.Length + 1];
        string animalPose, facing;
        int animalFrame, animalZoom;
        float animalTime, artTime;
        int artStep;
        bool animalPlaying;
        TMP_Text animalPosition, artPosition;
        Button animalPlay;
        RectTransform animalViewport;
        Vector2 animalPan, dragStart;
        bool animalPanning;
        Dictionary<string,Sprite> animalSprites;
        AnimalFrame CurrentAnimal { get { return sequence[animalFrame]; } }

        void LoadAnimalFrames()
        {
            ReleaseAnimalSheet();
            animalFrames = ReadAnimalFrames(trait.species, trait.replace);
            poseUses = animalFrames.GroupBy(f => f.Key(trait)).ToDictionary(g => g.Key, g => g.Count());
            PickSequence();
        }

        internal static List<AnimalFrame> Poses(string species, string replace = null)
        {
            var frames = new List<AnimalFrame>();
            int slot = Array.IndexOf(animalParts, replace);
            foreach (var row in AnimalPoses.For(species))
            {
                if (slot < 0 && row[1] == "Portrait") continue;
                var names = row.Skip(4).Take(slot < 0 ? 7 : animalParts.Length).ToArray();
                var f = new AnimalFrame { action = row[1], direction = row[2], duration = int.Parse(row[3])/1000f,
                    names = names, layers = new Sprite[names.Length] };
                if (slot >= 0) f.pair = names[0] + "|" + names[slot];
                frames.Add(f);
            }
            if (slot >= 0)
            {
                foreach (var group in frames.Where(f => f.action != "Portrait").GroupBy(f => f.names[0]))
                {
                    if (!group.Select(f => f.names[slot]).Distinct().Skip(1).Any()) continue;
                    foreach (var f in group) f.pose = f.pair;
                }
                // The animal list uses the prefab's starting pose.
                var portrait = frames.First(f => f.action == "Portrait");
                var idle = frames.Find(f => f.action != "Portrait" && f.pair == portrait.pair);
                portrait.pose = idle == null ? portrait.pair : idle.Body;
            }
            return frames;
        }

        List<AnimalFrame> ReadAnimalFrames(string species, string replace = null)
        {
            var frames = Poses(species, replace);
            if (animalSprites == null)
            {
                animalSprites = new Dictionary<string,Sprite>();
                foreach (var sprite in Resources.FindObjectsOfTypeAll<Sprite>())
                {
                    string key = sprite.name;
                    // A blank socket isn't a lookup for an unnamed UI sprite.
                    if (string.IsNullOrEmpty(key) || sprite.texture && (sprite.texture.name == "Painted coat" || sprite.texture.name == "Wardrobe pattern")) continue;
                    // Two frog sheets have the same names.
                    if (key.StartsWith("Frog (1)_", StringComparison.Ordinal) && sprite.rect.width != 18) continue;
                    animalSprites[key] = sprite;
                }
            }
            int[] layers = GuideLayers(species, replace);
            foreach (var f in frames)
                foreach (int i in layers) animalSprites.TryGetValue(f.names[i], out f.layers[i]);
            return frames;
        }

        void PickSequence()
        {
            var options = animalFrames.Where(f => f.action == animalPose).ToArray();
            if (!options.Any(f => f.direction == facing)) facing = options[0].direction;
            sequence = options.Where(f => f.direction == facing).ToArray();
            animalFrame = 0;
            animalTime = 0;
        }

        void TurnAnimal(int by)
        {
            for (int i = 0; i < 4; i++)
            {
                facing = angles[(Array.IndexOf(angles, facing) + 4 + by) % 4];
                if (animalFrames.Any(f => f.action == animalPose && f.direction == facing)) break;
            }
            PickSequence();
            AnimalDesk();
        }

        void AnimalStage()
        {
            var stage = Box(fileCard, "Animal preview", -164, 5, 304, 194);
            Fill(stage, 0, 0, 304, 194, 0xffe1ca);
            Fill(stage, 0, 0, 300, 190, 0xffefd6);
            var clip = animalViewport = Box(stage, "Animal", 0, 0, 298, 186);
            clip.gameObject.AddComponent<RectMask2D>();
            for (int i = 0; i < animalLayers.Length; i++)
            {
                var img = Box(clip, i == animalParts.Length ? "Artwork" : animalParts[i], 0, 0, 32, 32).gameObject.AddComponent<Image>();
                img.useSpriteMesh = true;
                img.raycastTarget = false;
                img.enabled = false;
                animalLayers[i] = img;
            }
            if (trait.replace != null)
                foreach (int layer in socketOrder) animalLayers[layer].transform.SetAsLastSibling();
            Fill(stage, -100, 77, 87, 23, 0xffefd6);
            Text(stage, DisplaySpecies(trait.species), -100, 77, 84, 16);
            Key(stage, animalZoom + "x", 124, 76, 38, 21, paper, ChangeAnimalZoom, 15);
            bool rotate = animalFrames.Any(f => f.action == animalPose && f.direction != facing);
            Key(stage, "<", -124, -75, 42, 26, rose, () => TurnAnimal(-1)).interactable = rotate;
            Key(stage, ">", 124, -75, 42, 26, rose, () => TurnAnimal(1)).interactable = rotate;
            if (animalZoom == 1) Text(stage, facing, 0, -78, 118, 16);
            else
            {
                Fill(stage, -100, 55, 87, 23, 0xffefd6);
                Text(stage, facing, -100, 55, 83, 16);
            }
            var poses = animalFrames.Select(f => f.action).Distinct().ToArray();
            var action = Key(fileCard, animalPose, -245, -112, 141, 26, cream, () => {
                PauseAnimal();
                ListAt(fileCard, -241, -112, 150, poses, Array.IndexOf(poses, animalPose),
                    i => { animalPose = poses[i]; PickSequence(); AnimalDesk(); });
            });
            Arrow(action.transform, 53, 0, 0);
            action.interactable = poses.Length > 1;
            animalPlay = Key(fileCard, "Play", -90, -112, 151, 26, gold, PlayAnimal);
            animalPlay.interactable = sequence.Length > 1 || trait.loop > 0;
            artPosition = null;
            if (trait.loop > 0)
            {
                Key(fileCard, "<", -303, -145, 27, 24, cream, () => StepAnimal(-1)).interactable = sequence.Length > 1;
                animalPosition = Text(fileCard, "", -242, -145, 92, 15);
                Key(fileCard, ">", -181, -145, 27, 24, cream, () => StepAnimal(1)).interactable = sequence.Length > 1;
                Key(fileCard, "<", -148, -145, 27, 24, cream, () => StepArt(-1));
                artPosition = Text(fileCard, "", -87, -145, 92, 15);
                Key(fileCard, ">", -26, -145, 27, 24, cream, () => StepArt(1));
                return;
            }
            Key(fileCard, "< Frame", -272, -145, 89, 23, cream, () => StepAnimal(-1), 15).interactable = sequence.Length > 1;
            animalPosition = Text(fileCard, "", -164, -145, 119, 16);
            Key(fileCard, "Frame >", -59, -145, 89, 23, cream, () => StepAnimal(1), 15).interactable = sequence.Length > 1;
        }

        void ChangeAnimalZoom()
        {
            animalZoom = animalZoom == 1 ? 2 : 1;
            animalPan = Vector2.zero;
            animalPanning = false;
            AnimalDesk();
            if (animalZoom == 2) packNote.text = "Right-drag the preview to pan. Scroll down to zoom out.";
        }

        void PanAnimal()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (!mouse.rightButton.isPressed) animalPanning = false;
            if (scroll == 0 && !animalPanning && !mouse.rightButton.wasPressedThisFrame) return;
            var camera = previewCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : previewCanvas.worldCamera;
            var point = mouse.position.ReadValue();
            if (!animalPanning && !RectTransformUtility.RectangleContainsScreenPoint(animalViewport, point, camera)) return;
            if (scroll > 0 && animalZoom == 1 || scroll < 0 && animalZoom == 2) { ChangeAnimalZoom(); return; }
            if (animalZoom == 1 || !mouse.rightButton.isPressed) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(animalViewport, point, camera, out local)) return;
            if (animalPanning)
            {
                animalPan += local - dragStart;
                animalPan.x = Mathf.Clamp(animalPan.x, -146, 146);
                animalPan.y = Mathf.Clamp(animalPan.y, -140, 140);
                DrawAnimal();
            }
            dragStart = local;
            animalPanning = true;
        }

        void PlayAnimal()
        {
            if (sequence.Length < 2 && trait.loop == 0) return;
            animalPlaying = !animalPlaying;
            Caption(animalPlay).text = animalPlaying ? "Pause" : "Play";
            animalTime = 0;
        }

        void PauseAnimal()
        {
            if (animalPlaying) PlayAnimal();
        }

        void StepAnimal(int n)
        {
            PauseAnimal();
            animalFrame = (animalFrame + n + sequence.Length) % sequence.Length;
            DrawAnimal();
        }

        void StepArt(int by)
        {
            PauseAnimal();
            artStep = (artStep + by + trait.loop) % trait.loop;
            artTime = artStep;
            DrawAnimal();
        }

        void AnimateAnimal()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .2f);
            animalTime += dt;
            int before = artStep;
            if (trait.loop > 0)
            {
                artTime = (artTime + dt * trait.fps) % trait.loop;
                artStep = (int)artTime;
            }
            if (animalTime < CurrentAnimal.duration && before == artStep) return;
            while (animalTime >= CurrentAnimal.duration)
            {
                animalTime -= CurrentAnimal.duration;
                animalFrame = (animalFrame + 1) % sequence.Length;
            }
            DrawAnimal();
        }

        void DrawAnimal()
        {
            if (!animalDesk || !animalPosition) return;
            var f = CurrentAnimal;
            var body = f.layers[0];
            animalPosition.text = (artPosition ? "Pose " : "") + (animalFrame+1) + " / " + sequence.Length;
            if (artPosition) artPosition.text = "Art " + (artStep+1) + " / " + trait.loop;
            if (!body)
            {
                foreach (var layer in animalLayers) layer.enabled = false;
                animalPosition.text = "No preview";
                return;
            }
            float ratio = Mathf.Max(.01f, fileCard.lossyScale.x * previewCanvas.scaleFactor);
            float unit = Mathf.Max(1, Mathf.Floor(162 * ratio / Mathf.Max(body.rect.width, body.rect.height))) * animalZoom / ratio;
            Vector2 origin = body.pivot - body.rect.size * .5f;
            if (trait.replace != null && animalZoom == 1) origin.y += 6 / unit;
            Color tint;
            string palette = trait.Palette(colorVariant % trait.Variants);
            if (!ColorUtility.TryParseHtmlString(trait.Fallback ?? "", out tint)) tint = Color.white;
            for (int i = 0; i < f.layers.Length; i++)
            {
                var img = animalLayers[i];
                var sprite = f.layers[i];
                bool replacing = trait.replace == animalParts[i];
                if (replacing && sprite && !showOriginal && animalTexture) sprite = PatternPreview(f) ?? sprite;
                img.enabled = sprite != null;
                if (!sprite) continue;
                img.sprite = sprite;
                img.color = trait.part == animalParts[i] ? tint : PreviewColor(i);
                bool linked = trait.wholeCoat && i != 0;
                if (trait.colors != null && (trait.part == animalParts[i] || linked))
                    CoatColors.Show(img, sprite, palette, linked ? body : null, linked ? CoatColors.Shade(char.ToUpperInvariant(animalParts[i][0]) + animalParts[i].Substring(1)) : 1f);
                float scale = body.pixelsPerUnit / sprite.pixelsPerUnit;
                img.rectTransform.sizeDelta = sprite.rect.size * (scale * unit);
                img.rectTransform.anchoredPosition = animalPan + (origin + (sprite.rect.size * .5f - sprite.pivot) * scale) * unit;
            }
            DrawAnimalArt(f.Key(trait), unit);
        }
    }
}
