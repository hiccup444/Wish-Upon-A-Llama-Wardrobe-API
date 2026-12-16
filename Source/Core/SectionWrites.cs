using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sniccup.Wardrobe;

namespace Sniccup.Saves
{
    internal static class SectionWrites
    {
        const int maxQueued = 64;
        const int maxChars = 16 * 1024 * 1024;
        static readonly Queue<Change> changes = new Queue<Change>();
        static Task tail;
        static int queuedChars;

        sealed class Change
        {
            internal SaveRows rows;
            internal string id;
            internal int version, length;
            internal Task<SaveRow> work;
            internal readonly List<SaveRows> copies = new List<SaveRows>();
            internal readonly TaskCompletionSource<bool> result =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            internal bool Apply(SaveRow row)
            {
                if (!rows.CanWrite(id, version)) return false;
                if (row == rows.Find(id)) return true;
                if (!rows.Fits(id, row)) return false;
                foreach (var copy in copies)
                    if (!copy.Fits(id, row)) return false;

                rows.Replace(id, row);
                foreach (var copy in copies) copy.Replace(id, row);
                return true;
            }
        }

        internal static bool Empty { get { return changes.Count == 0; } }

        internal static bool Busy(SaveRows rows, string id)
        {
            if (rows.pending == 0) return false;
            foreach (var change in changes)
                if (change.rows == rows && change.id == id) return true;
            return false;
        }

        internal static Task<bool> Submit(SaveRows rows, string id, int version, string json)
        {
            if (!rows.CanWrite(id, version) || changes.Count >= maxQueued || queuedChars + json.Length > maxChars)
                return Task.FromResult(false);

            var old = rows.Find(id);
            // one parser, even if every mod writes on the same frame
            var job = new Change { rows = rows, id = id, version = version, length = json.Length };
            Func<SaveRow> prepare = () => job.result.Task.IsCompleted ? null :
                SaveRow.Prepare(id, version, SlotFile.Parse(json, 32), old);
            job.work = tail == null ? Task.Run(prepare) :
                tail.ContinueWith(done => prepare(), TaskScheduler.Default);
            tail = job.work;
            changes.Enqueue(job);
            rows.pending++;
            queuedChars += json.Length;
            return job.result.Task;
        }

        // a save gets the edits already queued when it started
        internal static void Include(SaveRows rows, SaveRows copy)
        {
            foreach (var job in changes)
                if (job.rows == rows) job.copies.Add(copy);
        }

        internal static void Leave(SaveRows rows, bool reset)
        {
            foreach (var job in changes)
                if (job.rows == rows && (reset || job.copies.Count == 0))
                    job.result.TrySetResult(false);
        }

        internal static void Finish(bool wait)
        {
            while (changes.Count > 0)
            {
                var job = changes.Peek();
                if (!wait && !job.work.IsCompleted) return;
                bool accepted = false;
                try
                {
                    var row = job.work.GetAwaiter().GetResult();
                    if (!job.result.Task.IsCompleted) accepted = job.Apply(row);
                }
                catch (Exception e) { Plugin.Warn(job.id + ": " + e.Message); }

                changes.Dequeue();
                queuedChars -= job.length;
                job.rows.pending--;
                foreach (var copy in job.copies) copy.pending--;
                job.result.TrySetResult(accepted);
            }
            tail = null;
        }
    }
}
