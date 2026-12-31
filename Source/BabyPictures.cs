using UnityEngine;

namespace Sniccup.Wardrobe
{
    internal sealed partial class TraitArt
    {
        static void FitExamples(BreedScript __instance, Confirmation box)
        {
            var row = box.transform.Find("ExamplePictures");
            if (!row) return;
            var layers = row.GetComponentsInChildren<TraitArt>();
            if (layers.Length == 0) return;

            // Keep all three babies at the same scale, even if only one has antlers.
            var body = BreedScript.PictureContent(__instance.femaleAnimal.type);
            var area = body;
            foreach (var layer in layers)
            {
                if (!layer.picture || !layer.picture.enabled || layer.atlas == null) continue;
                var ink = layer.PictureBounds();
                if (ink.width <= 0 || ink.height <= 0) continue;
                var rect = layer.picture.rectTransform;
                var size = rect.anchorMax - rect.anchorMin;
                area.min = Vector2.Min(area.min, rect.anchorMin + Vector2.Scale(size, ink.min));
                area.max = Vector2.Max(area.max, rect.anchorMin + Vector2.Scale(size, ink.max));
            }
            if (area != body)
                foreach (Transform slot in row)
                    if (slot.gameObject.activeSelf && slot.childCount > 0)
                        box.FramePicture(slot.GetChild(0).gameObject, area);

            // FramePicture sizes every child. Our layers already stretch with the body.
            foreach (var layer in layers)
                if (layer.picture) layer.picture.rectTransform.sizeDelta = Vector2.zero;
        }

        Rect PictureBounds()
        {
            if (atlas.measured == frame) return atlas.bounds;
            Texture2D sheet = null;
            try
            {
                sheet = trait.sheet.Decode(true);
                int w = trait.width, h = trait.height;
                var min = new Vector2(w, h);
                var max = Vector2.zero;
                for (int i = 0; i < Mathf.Max(1, trait.loop); i++)
                {
                    int cell = frame + i * trait.Cells;
                    int left = cell % trait.columns * w;
                    int bottom = sheet.height - (1 + cell / trait.columns) * h;
                    var pixels = sheet.GetPixels(left, bottom, w, h);
                    for (int p = 0; p < pixels.Length; p++)
                    {
                        if (pixels[p].a == 0) continue;
                        int x = p % w, y = p / w;
                        min = Vector2.Min(min, new Vector2(x, y));
                        max = Vector2.Max(max, new Vector2(x + 1, y + 1));
                    }
                }
                atlas.bounds = Rect.MinMaxRect(min.x / w, min.y / h, max.x / w, max.y / h);
            }
            catch (System.Exception e)
            {
                Plugin.Warn("Couldn't measure " + trait.key + ": " + e.Message);
                atlas.bounds = new Rect(0, 0, 1, 1);
            }
            finally { if (sheet) Destroy(sheet); }
            atlas.measured = frame;
            return atlas.bounds;
        }
    }
}
