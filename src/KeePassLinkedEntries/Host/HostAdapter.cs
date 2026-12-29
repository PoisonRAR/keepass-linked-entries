using System;
using System.Reflection;
using System.Windows.Forms;
using KeePass.Forms;
using KeePassLib;
using KeePassLib.Native;

namespace KeePassLinkedEntries.Host
{
    internal sealed class HostAdapter
    {
        private static readonly string[] Validated = new string[] { "2.62" };

        private readonly MainForm m_window;
        private readonly FieldInfo m_entrySource;
        private readonly ListView m_list;

        public HostAdapter(MainForm window)
        {
            if (Array.IndexOf(Validated, PwDefs.VersionString) < 0)
                throw new NotSupportedException("KeePass " + PwDefs.VersionString + " has not been validated. Validated: " + string.Join(", ", Validated) + ".");
            if (NativeLib.IsUnix()) throw new NotSupportedException("Only Windows is supported.");
            m_window = window;
            Control[] found = window.Controls.Find("m_lvEntries", true);
            m_list = found.Length == 1 ? found[0] as ListView : null;
            if (m_list == null) throw new MissingMemberException("The KeePass entry list was not found.");
            m_entrySource = typeof(MainForm).GetField("m_pgEntrySource", BindingFlags.Instance | BindingFlags.NonPublic);
            if (m_entrySource == null || !typeof(PwGroup).IsAssignableFrom(m_entrySource.FieldType))
                throw new MissingFieldException("The KeePass entry list source was not found.");
        }

        public ListView EntryList
        {
            get { return m_list; }
        }

        public PwGroup EntrySource
        {
            get { return (PwGroup)m_entrySource.GetValue(m_window); }
        }

        public void ShowEntries(PwGroup source)
        {
            m_window.UpdateUI(false, null, false, null, true, source, false);
        }
    }
}
