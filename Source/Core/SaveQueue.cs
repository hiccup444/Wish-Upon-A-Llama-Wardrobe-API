using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Sniccup.Saves
{
    internal static class SaveQueue
    {
        sealed class Pending
        {
            internal SlotFile file;
            internal Task<SaveResult> task;
            internal int revision;
            internal string json;
        }

        static readonly List<Pending> writes = new List<Pending>();
        internal static bool Empty { get { return writes.Count == 0; } }

        internal static bool Contains(int slot)
        {
            foreach (var job in writes)
                if (job.file.slot == slot) return true;
            return false;
        }

        internal static void Cancel(int slot)
        {
            writes.RemoveAll(job => job.file.slot == slot);
        }

        internal static void Add(SlotFile file, Task<SaveResult> task)
        {
            // another purchase can land while Steam is saving
            writes.Add(new Pending { file = file, task = task, revision = file.revision, json = file.Snapshot() });
            if (task.IsCompleted) Flush();
        }

        internal static void Flush()
        {
            for (int i = writes.Count - 1; i >= 0; i--)
            {
                var job = writes[i];
                if (!job.task.IsCompleted) continue;
                writes.RemoveAt(i);
                if (job.task.Status != TaskStatus.RanToCompletion || job.task.Result != SaveResult.Success) continue;

                // skip older saves for this slot, even if the write needs a retry
                int slot = job.file.slot;
                for (int j = i - 1; j >= 0; j--)
                {
                    if (writes[j].file.slot != slot) continue;
                    writes.RemoveAt(j);
                    i--;
                }
                try { job.file.Commit(job.json, job.revision); }
                catch (Exception e) { Wardrobe.Plugin.Warn("Couldn't save mod data for slot " + slot + ". " + e.Message); }
            }
        }
    }
}
