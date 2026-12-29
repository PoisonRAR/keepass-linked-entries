using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using KeePassLib;

namespace KeePassLinkedEntries.Core
{
    internal sealed class LeakReport
    {
        public int Removed;
        public int Kept;
    }

    internal sealed class LeakGuard
    {
        private sealed class State
        {
            public readonly Dictionary<string, bool> Stored = new Dictionary<string, bool>();
        }

        private ConditionalWeakTable<PwDatabase, State> m_states = new ConditionalWeakTable<PwDatabase, State>();

        public static List<PwEntry> Marked(PwDatabase database)
        {
            List<PwEntry> marked = new List<PwEntry>();
            foreach (PwEntry entry in database.RootGroup.GetEntries(true))
                if (LinkProxy.IsMarked(entry) && !LinkStore.IsInRecycleBin(database, entry.ParentGroup)) marked.Add(entry);
            return marked;
        }

        public int Inspect(PwDatabase database)
        {
            State state = new State();
            foreach (PwEntry entry in Marked(database)) state.Stored[entry.Uuid.ToHexString()] = true;
            m_states.Remove(database);
            m_states.Add(database, state);
            return state.Stored.Count;
        }

        public void Forget(PwDatabase database)
        {
            if (database != null) m_states.Remove(database);
        }

        public bool Knows(PwDatabase database)
        {
            State state;
            return m_states.TryGetValue(database, out state);
        }

        public LeakReport Clean(PwDatabase database)
        {
            LeakReport report = new LeakReport();
            if (!Knows(database)) Inspect(database);
            State state;
            m_states.TryGetValue(database, out state);
            foreach (PwEntry entry in Marked(database))
            {
                if (state.Stored.ContainsKey(entry.Uuid.ToHexString())) continue;
                if (LinkProxy.Of(entry) != null || LinkProxy.LooksGenerated(entry))
                {
                    entry.ParentGroup.Entries.Remove(entry);
                    ++report.Removed;
                }
                else ++report.Kept;
            }
            return report;
        }

        public static List<PwEntry> Recoverable(PwDatabase database)
        {
            return Marked(database).FindAll(LinkProxy.LooksGenerated);
        }

        public static int Recover(PwDatabase database, IList<PwEntry> entries)
        {
            PwGroup bin = database.RecycleBinEnabled ? database.RootGroup.FindGroup(database.RecycleBinUuid, true) : null;
            int count = 0;
            foreach (PwEntry entry in entries)
            {
                if (!LinkProxy.LooksGenerated(entry) || entry.ParentGroup == null || !entry.ParentGroup.Entries.Remove(entry)) continue;
                if (bin != null) bin.AddEntry(entry, true, true);
                else database.DeletedObjects.Add(new PwDeletedObject(entry.Uuid, DateTime.UtcNow));
                ++count;
            }
            return count;
        }
    }
}
