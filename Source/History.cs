using System.Collections.Generic;
using System.Linq;
using UnityEngine.UI;

namespace Sniccup.Wardrobe
{
    public sealed partial class Editor
    {
        const int undoLimit = 100;
        const int viewOffsets = 2 * (1 + 4); // x/y for the item and four views
        const int allOffsets = viewOffsets + 2 * (4 + 48); // poses and cells

        sealed class Edit
        {
            internal string slot, shop, box, name, description;
            // these are replaced on Apply, never edited in place
            internal Unlock unlock;
            internal NpcOutfit[] npcs;
            internal Dictionary<int,NpcOutfit[]> partners;
            internal ClothingLayers layers;
            internal Dictionary<string, string> names;
            internal bool dyeable, sortTop;
            internal float scale;
            internal int price, x, y;
            internal Frames scope;
            internal int view, pose, frame;
            internal readonly int[] offsets = new int[allOffsets];

            internal bool Same(Edit other)
            {
                return layers == other.layers && partners == other.partners && name == other.name && description == other.description && SameNames(names, other.names) &&
                    SameUnlock(unlock, other.unlock) && SameNpcs(npcs, other.npcs) && slot == other.slot && shop == other.shop && box == other.box &&
                    dyeable == other.dyeable && sortTop == other.sortTop && price == other.price &&
                    scale == other.scale && x == other.x && y == other.y && offsets.SequenceEqual(other.offsets);
            }
        }

        readonly List<Edit> edits = new List<Edit>();
        Button undo, redo;
        int cursor;
        Edit saved;

        Offset OffsetAt(int n)
        {
            if (n < 4) return item.views[Piece.facing[n]];
            if (n < 8) return item.poses[Piece.poses[n - 4]];
            return item.frames[Piece.numbers[n - 8]];
        }

        Edit Snapshot()
        {
            var edit = new Edit {
                name = item.name,
                description = item.description,
                names = item.names,
                unlock = item.unlock,
                npcs = item.npcs,
                partners = partners,
                layers = item.layers,
                slot = item.slot,
                shop = item.shop,
                box = item.jewelryBox,
                price = item.price,
                scale = item.iconScale,
                x = item.iconOffset.x,
                y = item.iconOffset.y,
                dyeable = item.dyeable,
                sortTop = item.sortTop,
                scope = scope,
                view = view,
                pose = pose,
                frame = frameNumber
            };
            edit.offsets[0] = item.x;
            edit.offsets[1] = item.y;
            for (int i = 2; i < (item.layout == "animated" ? allOffsets : viewOffsets); i += 2)
            {
                var offset = OffsetAt(i / 2 - 1);
                edit.offsets[i] = offset.x;
                edit.offsets[i + 1] = offset.y;
            }
            return edit;
        }

        void StartHistory()
        {
            edits.Clear();
            edits.Add(Snapshot());
            cursor = 0;
            Remember();
        }

        void Remember()
        {
            saved = edits[cursor];
            dirty = false;
        }

        void Changed()
        {
            var next = Snapshot();
            if (!next.Same(edits[cursor]))
            {
                edits.RemoveRange(cursor + 1, edits.Count - cursor - 1);
                edits.Add(next);
                if (edits.Count > undoLimit + 1) edits.RemoveAt(0);
                cursor = edits.Count - 1;
                dirty = !next.Same(saved);
            }
            Select(view);
        }

        void History(int step)
        {
            if (cursor + step < 0 || cursor + step >= edits.Count) return;
            var before = edits[cursor];
            cursor += step;
            var edit = edits[cursor];
            item.name = edit.name;
            item.description = edit.description;
            item.names = edit.names;
            item.unlock = edit.unlock;
            item.npcs = edit.npcs;
            partners = edit.partners;
            item.layers = edit.layers;
            if (item.slot != edit.slot) ClearReferences();
            item.slot = edit.slot;
            item.shop = edit.shop;
            item.jewelryBox = edit.box;
            item.price = edit.price;
            item.iconScale = edit.scale;
            item.iconOffset.x = edit.x;
            item.iconOffset.y = edit.y;
            item.dyeable = edit.dyeable;
            item.sortTop = edit.sortTop;
            item.x = edit.offsets[0];
            item.y = edit.offsets[1];
            for (int i = 2; i < (item.layout == "animated" ? allOffsets : viewOffsets); i += 2)
            {
                var offset = OffsetAt(i / 2 - 1);
                offset.x = edit.offsets[i];
                offset.y = edit.offsets[i + 1];
            }
            dirty = !edit.Same(saved);
            if (!before.offsets.SequenceEqual(edit.offsets))
            {
                var target = step < 0 ? before : edit;
                if (playing) Toggle();
                scope = target.scope;
                view = target.view;
                ChangePose(target.pose);
                Step(target.frame);
            }
            else
            {
                Select(view);
                status.text = (step < 0 ? "Undid " : "Redid ") +
                    (!SameNpcs(edit.npcs, before.npcs) ? "NPC outfits." :
                        !SameUnlock(edit.unlock, before.unlock) ? "unlock conditions." :
                        edit.name != before.name || edit.description != before.description || !SameNames(edit.names, before.names) ?
                        "item details." : edit.layers != before.layers || edit.slot != before.slot || edit.dyeable != before.dyeable || edit.sortTop != before.sortTop ?
                        "layer settings." : "shop settings.");
            }
        }
    }
}
