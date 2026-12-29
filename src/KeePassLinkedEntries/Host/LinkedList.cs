using System;
using System.Collections.Generic;
using System.Windows.Forms;
using KeePass.App.Configuration;
using KeePass.UI;
using KeePassLib;
using KeePassLinkedEntries.Core;

namespace KeePassLinkedEntries.Host
{
    internal sealed class LinkedList
    {
        private readonly HostAdapter m_host;
        private readonly RowGuard m_guard;
        private PwGroup m_view;
        private PwGroup m_group;

        public LinkedList(HostAdapter host, RowGuard guard)
        {
            m_host = host;
            m_guard = guard;
        }

        private static bool HasLink(PwGroup group)
        {
            foreach (PwEntry entry in group.Entries)
                if (LinkProxy.Of(entry) != null) return true;
            return false;
        }

        public bool Show(PwDatabase database, PwGroup group)
        {
            PwGroup source = m_host.EntrySource;
            if (group == null || source == null) { Clear(); return true; }
            bool subgroups = KeePass.Program.Config.MainWindow.ShowEntriesOfSubGroups;
            if (ReferenceEquals(group, m_group) && source.IsVirtual && HasLink(source))
            {
                if (ReferenceEquals(source, m_view)) { Mark(); return true; }
                m_view = source;
                Link copied = m_guard.Active;
                m_guard.Forget();
                if (!Decorate(group, subgroups)) return false;
                m_guard.Restore(copied);
                return true;
            }
            if (!ReferenceEquals(source, group)) { Clear(); return true; }
            return Build(database, group, subgroups);
        }

        private void Clear()
        {
            m_view = null;
            m_guard.Forget();
        }

        private bool Build(PwDatabase database, PwGroup group, bool subgroups)
        {
            List<PwGroup> destinations = new List<PwGroup>();
            destinations.Add(group);
            if (subgroups)
                foreach (PwGroup child in group.GetGroups(true)) destinations.Add(child);
            destinations = LinkStore.Linked(database, destinations);
            Dictionary<string, PwEntry> index = destinations.Count == 0 ? null : LinkStore.Index(database);
            List<KeyValuePair<PwGroup, List<PwEntry>>> links = new List<KeyValuePair<PwGroup, List<PwEntry>>>();
            foreach (PwGroup destination in destinations)
            {
                List<PwEntry> targets = LinkStore.Targets(database, destination, index);
                if (targets.Count != 0) links.Add(new KeyValuePair<PwGroup, List<PwEntry>>(destination, targets));
            }
            Link active = ReferenceEquals(group, m_group) ? m_guard.Active : null;
            m_group = group;
            if (links.Count == 0) { Clear(); return true; }

            PwGroup view = new PwGroup(true, true);
            view.IsVirtual = true;
            foreach (PwEntry entry in group.GetEntries(subgroups)) view.AddEntry(entry, false);
            foreach (KeyValuePair<PwGroup, List<PwEntry>> pair in links)
            {
                PwGroup holder = LinkProxy.Holder(pair.Key);
                foreach (PwEntry target in pair.Value) view.AddEntry(LinkProxy.Create(target, pair.Key, holder, database), false);
            }

            m_guard.Forget();
            m_view = view;
            m_host.ShowEntries(view);
            if (!Decorate(group, subgroups)) return false;
            m_guard.Restore(active);
            return true;
        }

        private bool Decorate(PwGroup group, bool subgroups)
        {
            Mark();
            Headings(group, subgroups);
            return Verify();
        }

        private void Mark()
        {
            ListView list = m_host.EntryList;
            foreach (ListViewItem item in list.Items)
                if (RowGuard.LinkOf(item) != null && item.ImageIndex != -1) item.ImageIndex = -1;
            m_guard.Highlight();
            list.Invalidate();
        }

        private void Headings(PwGroup group, bool subgroups)
        {
            ListView list = m_host.EntryList;
            bool forced = ((int)KeePass.Program.Config.MainWindow.ListGrouping & (int)AceListGrouping.Primary) == (int)AceListGrouping.On;
            if (!subgroups && !forced)
            {
                foreach (ListViewItem item in list.Items) item.Group = null;
                list.Groups.Clear();
                list.ShowGroups = false;
                return;
            }
            Dictionary<string, ListViewGroup> headings = new Dictionary<string, ListViewGroup>();
            foreach (ListViewItem item in list.Items)
            {
                PwListItem row = item.Tag as PwListItem;
                if (row != null && RowGuard.LinkOf(item) == null && item.Group != null && row.Entry.ParentGroup != null)
                    headings[row.Entry.ParentGroup.Uuid.ToHexString()] = item.Group;
            }
            foreach (ListViewItem item in list.Items)
            {
                Link link = RowGuard.LinkOf(item);
                ListViewGroup heading;
                if (link != null && headings.TryGetValue(link.Destination.ToHexString(), out heading)) item.Group = heading;
            }
        }

        private bool Verify()
        {
            foreach (ListViewItem item in m_host.EntryList.Items)
            {
                if (RowGuard.LinkOf(item) == null) continue;
                item.Selected = true;
                item.Focused = true;
                if (item.Selected || item.Focused) return false;
            }
            return true;
        }

        public void Remove()
        {
            Clear();
            m_group = null;
            m_host.ShowEntries(null);
        }

        public void Empty()
        {
            if (m_view != null) m_host.EntryList.Items.Clear();
            Clear();
            m_group = null;
        }
    }
}
