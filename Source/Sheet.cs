using System;
using System.IO;
using TMPro;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        PackFile sheetPack;
        Cosmetic sheetItem;
        int sheetIndex;
        TMP_Text sheetSource;
        bool confirmReset;

        void SheetForm(PackFile pack, int n)
        {
            HideFiles();
            create = null;
            artPath = artworkName = null;
            pngWidth = pngHeight = 0;
            sheetPack = pack;
            sheetIndex = n;
            FileCard("Artwork");
            if (pack.items.Count > 1)
            {
                int count = pack.items.Count;
                Button(fileCard, "<", -244, 109, 54, () => SheetForm(pack, (n + count - 1) % count));
                Button(fileCard, ">", 244, 109, 54, () => SheetForm(pack, (n + 1) % count));
            }
            Button(fileCard, "Cancel", -143, -153, 228, BackToPack);
            packNote = Text(fileCard, "", 0, -107, 552, 17);
            try
            {
                sheetItem = pack.Read(n);
                Text(fileCard, (n + 1) + " / " + pack.items.Count + "    " + sheetItem.name, 0, 109, 418, 21);
                newType = sheetItem.type == "Accessory" ?
                    Array.IndexOf(PackTools.types, sheetItem.slot ?? "Other") : Array.IndexOf(Plugin.slots, sheetItem.type) + 4;
                if (newType < 0) newType = 3;
                newLayout = Math.Max(0, Array.IndexOf(PackTools.layouts, sheetItem.layout));
                sheetSource = Text(fileCard, "", 0, 68, 540, 18);
                if (pack.items.Count > 1)
                {
                    Button(fileCard, "Choose PNG", -135, 26, 244, ChooseSheet);
                    Button(fileCard, "Remove from pack", 135, 26, 244, () => ConfirmRemoval(pack, n));
                }
                else Button(fileCard, "Choose PNG", 0, 26, 244, ChooseSheet);
                SheetControls();
                create = Button(fileCard, "Save artwork", 143, -153, 228, SaveSheet).GetComponent<Button>();
                Describe();
                string name = sheetItem.texture;
                if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name || name.Contains(":") ||
                    name.Contains("/") || name.Contains("\\") || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose the PNG for this item.");
                SetSheet(Path.Combine(Path.GetDirectoryName(pack.path), name));
            }
            catch (Exception ex)
            {
                if (create) create.interactable = false;
                packNote.text = ex.Message;
            }
        }

        void ConfirmRemoval(PackFile pack, int n)
        {
            OpenPicker("Remove from pack?");
            Text(picker, sheetItem.name, 0, 90, 540, 23);
            Text(picker, "This removes the item from the pack and saves the change.", 0, 40, 544, 18);
            Text(picker, "Your PNG stays in the folder.", 0, 4, 544, 18);
            if (sheetItem.npcs != null && Array.Exists(sheetItem.npcs, f => f.set != null))
                Text(picker, "Other pieces keep their NPC assignments and fit.", 0, -24, 544, 17);
            Text(picker, "Players who update the pack will lose access to this item.", 0, -57, 544, 17);
            Button(picker, "Cancel", -143, -146, 220, ClosePicker);
            Button(picker, "Remove", 143, -146, 220, () =>
            {
                try
                {
                    pack.Remove(n);
                    HideFiles();
                    if (file != null && string.Equals(file.path, pack.path, StringComparison.OrdinalIgnoreCase))
                        ClearSelection();
                    var next = new PackFile(pack.path);
                    OpenItem(next, Math.Min(n, next.items.Count - 1), 1);
                    if (file == next) status.text = "Removed from the pack. The PNG is still in your folder.";
                }
                catch (Exception ex)
                {
                    if (picker) ClosePicker();
                    if (filePanel) packNote.text = ex.Message;
                    else status.text = ex.Message;
                }
            });
        }

        void ChooseSheet()
        {
            try
            {
                var png = PackFile.Choose(Path.GetDirectoryName(sheetPack.path), true);
                if (!string.IsNullOrEmpty(png)) SetSheet(png);
            }
            catch (Exception ex) { packNote.text = ex.Message; }
        }

        void SetSheet(string png)
        {
            create.interactable = false;
            sizeLabel.text = "";
            pngWidth = pngHeight = 0;
            artPath = Path.GetFullPath(png);
            artworkName = PackTools.ArtworkName(sheetPack, artPath);
            sheetSource.text = artworkName;
            if (!File.Exists(artPath)) throw new IOException("File missing. Use Choose PNG to relink " + artworkName + ".");
            PackTools.Dimensions(artPath, out pngWidth, out pngHeight);
            sheetSource.text = artworkName + "    " + pngWidth + " x " + pngHeight;
            int w, h;
            if (!PackTools.FrameSize(newLayout, pngWidth, pngHeight, out w, out h)) GuessLayout();
            Describe();
        }

        bool RemovesOffsets()
        {
            return newLayout != 2 && (sheetItem.poses != null && sheetItem.poses.Count > 0 ||
                sheetItem.frames != null && sheetItem.frames.Count > 0);
        }

        void SheetNote()
        {
            confirmReset = false;
            create.GetComponentInChildren<TMP_Text>().text = "Save artwork";
            if (pngWidth <= 0 || pngHeight <= 0 || string.IsNullOrEmpty(artworkName))
            {
                packNote.text = "Choose a PNG to continue.";
                return;
            }
            string target = Path.Combine(Path.GetDirectoryName(sheetPack.path), artworkName);
            bool shared = false;
            for (int i = 0; i < sheetPack.items.Count; i++)
                if (i != sheetIndex && string.Equals((string)sheetPack.items[i]["texture"], artworkName, StringComparison.OrdinalIgnoreCase))
                    shared = true;
            packNote.text = RemovesOffsets() ? "Leaving animated removes pose and cell offsets." :
                !string.Equals(target, artPath, StringComparison.OrdinalIgnoreCase) ? "Copies the PNG into this pack as " + artworkName :
                shared ? "Shared PNG. If you resized it, check the other items too." :
                "Keeps the item ID, shop settings and unlocks. Your PNG stays untouched.";
        }

        void SaveSheet()
        {
            if (RemovesOffsets() && !confirmReset)
            {
                confirmReset = true;
                packNote.text = "Remove the pose and cell offsets and save this layout?";
                create.GetComponentInChildren<TMP_Text>().text = "Remove and save";
                return;
            }
            try
            {
                if (!SameSize()) return;
                var pack = sheetPack;
                PackTools.ChangeSheet(pack, sheetIndex, artPath, artworkName, newType, newLayout);
                HideFiles();
                if (pack == file && index == sheetIndex) pack = new PackFile(pack.path);
                OpenItem(pack, sheetIndex, 1);
                if (file == pack && index == sheetIndex && item.shop != null && !preview.icon)
                    status.text = "Draft saved. Draw the first frame before exporting to a shop.";
            }
            catch (Exception ex)
            {
                if (filePanel) packNote.text = ex.Message;
                else status.text = ex.Message;
            }
        }
    }
}
