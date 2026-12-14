using System;
using System.Collections;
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
        IEnumerator CheckForm(Button owner)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                yield return new WaitForSecondsRealtime(attempt == 0 ? .15f : .35f);
                if (!owner || owner != create || !owner.gameObject.activeInHierarchy) break;
                try
                {
                    if (!SameSize() || attempt > 0) break;
                }
                catch (IOException ex)
                {
                    if (attempt == 4) packNote.text = ex.Message;
                }
                catch (UnauthorizedAccessException ex)
                {
                    packNote.text = ex.Message;
                    break;
                }
            }
            formCheck = null;
        }

        IEnumerator CheckArtwork(Piece original)
        {
            // Aseprite can still be writing on alt-tab
            for (int attempt = 0; attempt < 5; attempt++)
            {
                yield return new WaitForSecondsRealtime(attempt == 0 ? .15f : .35f);
                while (overlay && preview == original && (report || filePanel && npcRefresh == null)) yield return null;
                if (!overlay || preview != original) break;
                try
                {
                    bool updated = RefreshArtwork(false);
                    if (npcRefresh != null) npcRefresh();
                    else if (!updated && pageIndex == 3 && attempt == 0) DrawTown();
                    if (updated || attempt > 0) break;
                }
                catch (Exception ex)
                {
                    // the selected piece may already have refreshed
                    original = preview;
                    if (attempt == 4) status.text = ex.Message;
                }
            }
            focusCheck = null;
        }

        bool RefreshArtwork(bool force)
        {
            if (!file.Unchanged())
            {
                status.text = "The JSON changed. Check your edits before selecting Reload.";
                if (shopPanel) ShopCaption("Reload pack");
                return true;
            }

            var groups = new[] { preview }.Concat(references).Where(p => p != null)
                .GroupBy(p => p.definition.texture, StringComparer.OrdinalIgnoreCase);
            bool changed = false;
            string warning = null;
            foreach (var group in groups)
            {
                bool selected = group.First() == preview;
                try
                {
                    bool updated = RefreshSheet(group, force);
                    changed |= updated;
                    if (!selected || !shopPanel) continue;
                    ShopCaption(preview.icon ? item.name : "Empty frame");
                    if (!updated) continue;
                    shopImage.sprite = preview.icon;
                    shopImage.enabled = preview.icon != null;
                    DrawBox();
                    PaintShop();
                }
                catch (Exception ex)
                {
                    if (selected && shopPanel) ShopCaption("Old preview");
                    if (warning == null) warning = "Kept the old " + group.Key + " preview. " + ex.Message;
                }
            }
            if (changed)
            {
                Select(view);
                status.text = dirty ? "PNG reloaded. Unsaved edits kept." : "PNG reloaded.";
            }
            if (warning != null) throw new IOException(warning);
            return changed;
        }

        void ShopCaption(string text)
        {
            shopImage.transform.parent.GetComponentInChildren<TMP_Text>().text = text;
        }

        bool RefreshSheet(IGrouping<string, Piece> group, bool force)
        {
            var entry = group.First().definition;
            var hash = Fingerprint(file, entry);
            if (!force && group.All(p => hash.SequenceEqual(p == preview ? artworkHash : pairedHashes[Array.IndexOf(references, p)])))
                return false;

            // pieces sharing a PNG have to change together
            var fresh = new Dictionary<Piece, Piece>();
            try
            {
                foreach (var old in group)
                {
                    var def = old.definition;
                    fresh.Add(old, file.Preview(file.FindId(def.id), def));
                }
                if (!hash.SequenceEqual(Fingerprint(file, entry)))
                    throw new IOException("The PNG is still changing.");
            }
            catch
            {
                foreach (var piece in fresh.Values) piece.Dispose();
                throw;
            }
            foreach (var pair in fresh)
            {
                if (pair.Key == preview)
                {
                    ReleaseSheet(ref maskSheet, masks);
                    preview = pair.Value;
                    artworkHash = hash;
                }
                else
                {
                    int i = Array.IndexOf(references, pair.Key);
                    references[i] = pair.Value;
                    pairedHashes[i] = hash;
                }
                pair.Key.Dispose();
            }
            return true;
        }
    }
}
