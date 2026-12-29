using System;
using System.Collections.Generic;
using KeePassLib;

namespace KeePassLinkedEntries.Core
{
    internal static class LinkStore
    {
        public const string Prefix = "KPLE.1.R.";
        private const string Present = "1";
        private const string Removed = "0";

        public static string Key(PwUuid group, PwUuid entry)
        {
            return Prefix + group.ToHexString() + "." + entry.ToHexString();
        }

        public static bool IsPresent(PwDatabase database, PwUuid group, PwUuid entry)
        {
            return database.CustomData.Get(Key(group, entry)) == Present;
        }

        public static void Remove(PwDatabase database, PwUuid group, PwUuid entry)
        {
            database.CustomData.Set(Key(group, entry), Removed);
        }

        public static bool IsInRecycleBin(PwDatabase database, PwGroup group)
        {
            if (!database.RecycleBinEnabled) return false;
            for (PwGroup current = group; current != null; current = current.ParentGroup)
                if (current.Uuid.Equals(database.RecycleBinUuid)) return true;
            return false;
        }

        public static bool CanLink(PwDatabase database, PwGroup destination, PwEntry entry)
        {
            return destination != null && entry != null && entry.ParentGroup != null && entry.ParentGroup != destination
                && !IsInRecycleBin(database, destination) && !IsInRecycleBin(database, entry.ParentGroup);
        }

        public static int Add(PwDatabase database, IEnumerable<PwEntry> entries, IEnumerable<PwGroup> destinations)
        {
            int added = 0;
            List<PwGroup> groups = new List<PwGroup>(destinations);
            foreach (PwEntry entry in entries)
            {
                foreach (PwGroup group in groups)
                {
                    if (!CanLink(database, group, entry) || IsPresent(database, group.Uuid, entry.Uuid)) continue;
                    database.CustomData.Set(Key(group.Uuid, entry.Uuid), Present);
                    ++added;
                }
            }
            return added;
        }

        public static List<PwEntry> Targets(PwDatabase database, PwGroup group, Dictionary<string, PwEntry> index)
        {
            List<PwEntry> targets = new List<PwEntry>();
            if (IsInRecycleBin(database, group)) return targets;
            string start = Prefix + group.Uuid.ToHexString() + ".";
            foreach (KeyValuePair<string, string> pair in database.CustomData)
            {
                if (pair.Value != Present || !pair.Key.StartsWith(start, StringComparison.Ordinal)) continue;
                PwEntry entry;
                if (!index.TryGetValue(pair.Key.Substring(start.Length), out entry)) continue;
                if (entry.ParentGroup != group && !IsInRecycleBin(database, entry.ParentGroup)) targets.Add(entry);
            }
            return targets;
        }

        public static List<PwGroup> Linked(PwDatabase database, IEnumerable<PwGroup> groups)
        {
            Dictionary<string, bool> present = new Dictionary<string, bool>();
            foreach (KeyValuePair<string, string> pair in database.CustomData)
                if (pair.Value == Present && pair.Key.Length > Prefix.Length + 32 && pair.Key.StartsWith(Prefix, StringComparison.Ordinal))
                    present[pair.Key.Substring(Prefix.Length, 32)] = true;
            List<PwGroup> linked = new List<PwGroup>();
            foreach (PwGroup group in groups)
                if (present.ContainsKey(group.Uuid.ToHexString())) linked.Add(group);
            return linked;
        }

        public static Dictionary<string, PwEntry> Index(PwDatabase database)
        {
            Dictionary<string, PwEntry> index = new Dictionary<string, PwEntry>();
            foreach (PwEntry entry in database.RootGroup.GetEntries(true)) index[entry.Uuid.ToHexString()] = entry;
            return index;
        }

        public static int TombstoneDeleted(PwDatabase database)
        {
            Dictionary<string, bool> deleted = new Dictionary<string, bool>();
            foreach (PwDeletedObject item in database.DeletedObjects) deleted[item.Uuid.ToHexString()] = true;
            List<string> stale = new List<string>();
            foreach (KeyValuePair<string, string> pair in database.CustomData)
            {
                if (pair.Value != Present || !pair.Key.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                string[] parts = pair.Key.Substring(Prefix.Length).Split('.');
                if (parts.Length == 2 && (deleted.ContainsKey(parts[0]) || deleted.ContainsKey(parts[1]))) stale.Add(pair.Key);
            }
            foreach (string key in stale) database.CustomData.Set(key, Removed);
            return stale.Count;
        }
    }
}
