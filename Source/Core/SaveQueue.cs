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
            internal SaveRows copy;
        }

        static readonly List<Pending> writes = new List<Pending>();
        static Pending saving;
        static Task writer;
        internal static bool Empty { get { return writes.Count == 0 && writer == null && SectionWrites.Empty; } }

        internal static bool Contains(int slot)
        {
            if (saving != null && saving.file.slot == slot) return true;
            foreach (var job in writes)
                if (job.file.slot == slot) return true;
            return false;
        }

        internal static void Cancel(int slot)
        {
            foreach (var job in writes)
                if (job.file.slot == slot) job.file.Leave(true);
            writes.RemoveAll(job => job.file.slot == slot);
            if (saving != null && saving.file.slot == slot) FinishWrite();
        }

        internal static void Add(SlotFile file, Task<SaveResult> task)
        {
            // another purchase can land while Steam is saving
            writes.Add(new Pending { file = file, task = task, copy = file.Capture() });
            if (task.IsCompleted) Flush();
        }

        static void FinishWrite()
        {
            try
            {
                writer.GetAwaiter().GetResult();
                saving.file.Saved(saving.copy.revision);
            }
            catch (Exception e) { Wardrobe.Plugin.Warn("Couldn't save mod data for slot " + saving.file.slot + ". " + e.Message); }
            writer = null;
            saving = null;
        }

        // copy and quit need the file on disk
        internal static void Drain(int slot)
        {
            if (slot >= 0 && !Contains(slot)) return;
            if (writes.Exists(job => job.copy.pending > 0 && (slot < 0 || job.file.slot == slot)))
                SectionWrites.Finish(true);
            while (true)
            {
                Flush();
                if (writer == null || slot >= 0 && !Contains(slot)) return;
                FinishWrite();
            }
        }

        internal static void Flush()
        {
            SectionWrites.Finish(false);
            if (writer != null)
            {
                if (!writer.IsCompleted) return;
                FinishWrite();
            }
            for (int i = writes.Count - 1; i >= 0; i--)
            {
                var job = writes[i];
                if (!job.task.IsCompleted || job.copy.pending != 0) continue;
                writes.RemoveAt(i);
                if (job.task.Status != TaskStatus.RanToCompletion || job.task.Result != SaveResult.Success) continue;

                // an older save can still win if the newer one fails
                for (int j = i - 1; j >= 0; j--)
                    if (writes[j].file.slot == job.file.slot) writes.RemoveAt(j);
                saving = job;
                writer = Task.Run(() => job.file.Commit(job.copy));
                return;
            }
        }
    }
}
