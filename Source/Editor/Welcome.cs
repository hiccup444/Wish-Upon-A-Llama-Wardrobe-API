using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        Texture2D closet;

        void StartCard(string name, string heading, int w, int h)
        {
            HideFiles();
            panel.gameObject.SetActive(false);
            filePanel = Box(overlay, "Start", 0, 0, 0, 0);
            filePanel.anchorMin = Vector2.zero;
            filePanel.anchorMax = Vector2.one;
            fileCard = Board(filePanel, name, w, h);
            fileCard.localScale = panel.localScale;
            Text(fileCard, heading, 0, h/2-43, w-150, 24);
            Rule(fileCard, h/2-65, w-68);
            Key(fileCard, "X", w/2-46, h/2-41, 26, 23, rose, () => { if (name == "Welcome") CloseEditor(); else BackToPack(); });
        }

        void Welcome()
        {
            StartCard("Welcome", "Wardrobe Editor", 480, 306);
            if (!closet)
            {
                using (var stream = typeof(Editor).Assembly.GetManifestResourceStream("Closet"))
                using (var reader = new BinaryReader(stream))
                {
                    closet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    closet.LoadImage(reader.ReadBytes((int)stream.Length), true);
                    closet.filterMode = FilterMode.Point;
                }
            }
            var art = Box(fileCard, "Wardrobe", -117, -20, 168, 160).gameObject.AddComponent<RawImage>();
            art.raycastTarget = false;
            art.texture = closet;
            Key(fileCard, "Create clothing pack", 95, 55, 212, 29, gold, NewPack);
            Key(fileCard, "Create animal pack", 95, 15, 212, 29, gold, () => NewAnimal(false));
            Key(fileCard, "Open a pack", 95, -25, 212, 29, cream, ChooseFile);
            Key(fileCard, "Animal guides", 95, -62, 212, 26, cream, AnimalGuides);
            packNote = Text(fileCard, "", -119, -109, 188, 14);
            if (File.Exists(recent.Value) && !InstalledPack(recent.Value))
                Key(fileCard, "Resume   " + Path.GetFileName(Path.GetDirectoryName(recent.Value)), 95, -94,
                    212, 24, paper, () => OpenPath(recent.Value), 15);
        }

    }
}
