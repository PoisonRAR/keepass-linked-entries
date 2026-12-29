using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.Resources;
using KeePass.UI;
using KeePass.Util;
using KeePass.Util.Spr;
using KeePassLib;
using KeePassLib.Collections;
using KeePassLib.Security;
using KeePassLib.Serialization;
using KeePassLib.Utility;
using KeePassLinkedEntries.Core;
using KeePassLinkedEntries.Host;
using KeePassLinkedEntries.UI;

namespace KeePassLinkedEntries
{
    internal sealed class LinkController : IDisposable
    {
        public const string ProductName = "Linked Entries";
        private const string TimeOtp = "{TIMEOTP}";

        private readonly MainForm m_window;
        private readonly LeakGuard m_leaks = new LeakGuard();
        private readonly ReferenceMenu m_menu;
        private readonly List<ToolStripMenuItem> m_adds = new List<ToolStripMenuItem>();
        private ToolStripMenuItem m_entryMenu;
        private readonly Bitmap m_icon;
        private HostAdapter m_host;
        private RowGuard m_guard;
        private LinkedList m_list;
        private bool m_busy;
        private bool m_disposed;
        private bool m_noticePending;
        private string m_disabled;
        private string m_unsupported;

        public LinkController(MainForm window)
        {
            m_window = window;
            m_icon = LinkIcon.Render(DpiUtil.ScaleIntX(16));
            m_menu = new ReferenceMenu(window, this, m_icon);
            try
            {
                m_host = new HostAdapter(window);
                m_guard = new RowGuard(m_host.EntryList, m_menu.Strip, Execute, QueueAdd, Showable);
                m_list = new LinkedList(m_host, m_guard);
            }
            catch (Exception ex)
            {
                m_unsupported = ex.Message;
                return;
            }
            window.UIStateUpdated += OnUpdated;
            window.FileOpened += OnOpened;
            window.FileSavingPre += OnSaving;
            window.FileClosingPre += OnClosing;
            IOConnection.IOAccessPre += OnAccess;
            window.EntryContextMenu.Opening += OnEntryMenu;
            ToolStripItem[] entryMenu = window.MainMenu.Items.Find("m_menuEntry", false);
            m_entryMenu = entryMenu.Length == 1 ? entryMenu[0] as ToolStripMenuItem : null;
            if (m_entryMenu != null) m_entryMenu.DropDownOpening += OnEntryMenu;
            foreach (PwDocument document in window.DocumentManager.Documents)
                if (document.Database != null && document.Database.IsOpen) m_leaks.Inspect(document.Database);
            Refresh();
        }

        public void Register(ToolStripMenuItem item)
        {
            item.Image = m_icon;
            item.ShortcutKeyDisplayString = "Alt+A";
            m_adds.Add(item);
            UpdateCommands();
        }

        private void UpdateCommands()
        {
            if (m_adds.Count == 0 || m_unsupported != null) return;
            bool available = Originals().Count != 0;
            foreach (ToolStripMenuItem item in m_adds) item.Enabled = available;
        }

        private void OnEntryMenu(object sender, EventArgs e)
        {
            UpdateCommands();
        }

        private PwDatabase Showable()
        {
            return m_disposed || m_disabled != null ? null : Database;
        }

        private void QueueAdd()
        {
            if (Originals().Count == 0) return;
            m_window.BeginInvoke(new MethodInvoker(delegate
            {
                if (!m_disposed && Originals().Count != 0) AddReferences();
            }));
        }

        private List<PwEntry> Originals()
        {
            List<PwEntry> entries = new List<PwEntry>();
            PwDatabase database = Database;
            Link link = ActiveLink;
            if (link != null)
            {
                PwEntry original = Resolve(link);
                if (original != null) entries.Add(original);
                return entries;
            }
            PwEntry[] selected = database == null ? null : m_window.GetSelectedEntries();
            if (selected != null)
                foreach (PwEntry entry in selected)
                    if (LinkProxy.Of(entry) == null && entry.ParentGroup != null && !LinkStore.IsInRecycleBin(database, entry.ParentGroup)) entries.Add(entry);
            return entries;
        }
        internal string Unsupported { get { return m_unsupported; } }

        private PwDatabase Database
        {
            get
            {
                PwDatabase database = m_window.ActiveDatabase;
                return database != null && database.IsOpen ? database : null;
            }
        }

        internal Link ActiveLink
        {
            get { return m_guard == null ? null : m_guard.Active; }
        }

        internal PwEntry Resolve(Link link)
        {
            return m_disposed || m_disabled != null ? null : Reveal.Original(Database, link);
        }

        private void Run(Link link, Action<PwDatabase, PwEntry> action)
        {
            try
            {
                PwEntry original = Resolve(link);
                if (original != null) action(Database, original);
            }
            catch (Exception ex) { MessageService.ShowWarning(ProductName, ex.Message); }
        }

        private void Run(Action<PwDatabase, PwEntry> action)
        {
            Run(ActiveLink, action);
        }

        internal void Execute(RowCommand command)
        {
            if (command == RowCommand.Edit) Run(Edit);
            else if (command == RowCommand.CopyUserName) CopyField(PwDefs.UserNameField);
            else if (command == RowCommand.CopyPassword) CopyField(PwDefs.PasswordField);
            else if (command == RowCommand.CopyUrl) Run(CopyUrl);
            else if (command == RowCommand.OpenUrl) Run(OpenUrl);
            else if (command == RowCommand.CopyTotp) Run(CopyTimeOtp);
            else if (command == RowCommand.ShowTotp) Run(ShowTimeOtp);
            else if (command == RowCommand.AutoType) Run(PerformAutoType);
            else if (command == RowCommand.Remove) Run(RemoveReference);
        }

        internal void CopyField(string field)
        {
            Run(delegate(PwDatabase d, PwEntry e) { Copy(d, e, field); });
        }

        internal void GoToOriginal()
        {
            Run(GoToOriginal);
        }

        internal void OpenWith(Link link, Browser browser)
        {
            Run(link, delegate(PwDatabase d, PwEntry e)
            {
                string url = e.Strings.ReadSafe(PwDefs.UrlField);
                if (url.Length != 0 && !WinUtil.IsCommandLineUrl(url)) m_menu.Internals.Open(browser, url, e);
            });
        }

        internal void OpenAttachment(Link link, string name)
        {
            Run(link, delegate(PwDatabase database, PwEntry original)
            {
                ProtectedBinary current = original.Binaries.Get(name);
                if (current == null) return;
                ProtectedBinary modified = BinaryDataUtil.Open(name, current, null);
                if (modified == null) return;
                if (!ReferenceEquals(Resolve(link), original) || !ReferenceEquals(original.Binaries.Get(name), current))
                {
                    MessageService.ShowWarning(ProductName, "The changes to the attachment were not saved, because the original entry changed or is no longer available.");
                    return;
                }
                original.CreateBackup(database);
                original.Binaries.Set(name, modified);
                original.Touch(true, false);
                m_window.UpdateUI(false, null, false, null, true, null, true);
            });
        }

        internal void SaveAttachments(Link link)
        {
            if (Resolve(link) == null) return;
            try
            {
                using (FolderBrowserDialog dialog = UIUtil.CreateFolderBrowserDialog(KPRes.AttachmentsSave))
                {
                    if (UIUtil.ShowDialog(dialog) != DialogResult.OK) return;
                    string path = dialog.SelectedPath;
                    Run(link, delegate(PwDatabase d, PwEntry e) { EntryUtil.SaveEntryAttachments(new PwEntry[] { e }, path); });
                }
            }
            catch (Exception ex) { MessageService.ShowWarning(ProductName, ex.Message); }
        }

        private void CopyUrl(PwDatabase database, PwEntry original)
        {
            if (!original.Strings.GetSafe(PwDefs.UrlField).IsEmpty) Copy(database, original, PwDefs.UrlField);
        }

        private void CopyTimeOtp(PwDatabase database, PwEntry original)
        {
            if (!ReferenceMenu.HasTimeOtp(original)) return;
            if (ClipboardUtil.CopyAndMinimize(TimeOtp, true, m_window, original, database)) m_window.StartClipboardCountdown();
        }

        private void ShowTimeOtp(PwDatabase database, PwEntry original)
        {
            if (!ReferenceMenu.HasTimeOtp(original)) return;
            string value = SprEngine.Compile(TimeOtp, new SprContext(original, database, SprCompileFlags.All)) ?? string.Empty;
            bool complex = value.Length > 30 || value.IndexOfAny(new char[] { '\r', '\n' }) >= 0;
            if (complex || !VistaTaskDialog.ShowMessageBox(null, value, PwDefs.ShortProductName, VtdIcon.Information, m_window))
                MessageService.ShowInfo(value);
            m_window.UpdateUI(false, null, false, null, true, null, false);
        }

        private void Edit(PwDatabase database, PwEntry original)
        {
            PwEntryForm form = new PwEntryForm();
            form.InitEx(original, PwEditMode.EditExistingEntry, database, m_window.ClientIcons, false, false);
            bool accepted = form.ShowDialog(m_window) == DialogResult.OK;
            bool modified = accepted && form.HasModifiedEntry;
            UIUtil.DestroyForm(form);
            if (!database.IsOpen) return;
            m_window.UpdateUI(false, null, false, null, true, null, modified);
            if (modified && KeePass.Program.Config.Application.AutoSaveAfterEntryEdit) m_window.SaveDatabase(database, null);
        }

        private void Copy(PwDatabase database, PwEntry original, string field)
        {
            bool expired = field == PwDefs.PasswordField && EntryUtil.ExpireTanEntryIfOption(original, database);
            ProtectedString value = original.Strings.GetSafe(field);
            if (expired) m_window.UpdateUI(false, null, false, null, true, null, true);
            if (ClipboardUtil.CopyAndMinimize(value, true, m_window, original, database)) m_window.StartClipboardCountdown();
        }

        private void OpenUrl(PwDatabase database, PwEntry original)
        {
            WinUtil.OpenEntryUrl(original);
        }

        private void PerformAutoType(PwDatabase database, PwEntry original)
        {
            if (!original.GetAutoTypeEnabled())
            {
                MessageService.ShowInfo(ProductName, "Auto-Type is disabled for the original entry or its group.");
                return;
            }
            AutoType.PerformIntoPreviousWindow(m_window, original, database);
        }

        private void GoToOriginal(PwDatabase database, PwEntry original)
        {
            m_guard.Deactivate();
            m_window.UpdateUI(false, null, true, original.ParentGroup, true, original.ParentGroup, false);
            PwObjectList<PwEntry> entries = new PwObjectList<PwEntry>();
            entries.Add(original);
            m_window.SelectEntries(entries, true, true);
            m_window.EnsureVisibleEntry(original.Uuid);
            m_host.EntryList.Focus();
        }

        private void RemoveReference(PwDatabase database, PwEntry original)
        {
            Link link = m_guard.Active;
            LinkStore.Remove(database, link.Destination, link.Target);
            m_guard.Forget();
            m_window.UpdateUI(false, null, false, null, true, null, true);
        }

        public void AddReferences()
        {
            if (m_unsupported != null || m_disabled != null) { ShowStatus(); return; }
            PwDatabase database = Database;
            if (database == null) return;
            List<PwEntry> entries = Originals();
            if (entries.Count == 0)
            {
                MessageService.ShowInfo(ProductName, "Select one or more entries first.");
                return;
            }
            DestinationForm form = new DestinationForm(database, entries);
            bool accepted = form.ShowDialog(m_window) == DialogResult.OK;
            List<PwGroup> destinations = new List<PwGroup>(form.Selected);
            UIUtil.DestroyForm(form);
            if (!accepted || !database.IsOpen || database != Database) return;
            entries.RemoveAll(delegate(PwEntry entry) { return !ReferenceEquals(database.RootGroup.FindEntry(entry.Uuid, true), entry); });
            if (LinkStore.Add(database, entries, destinations) != 0) m_window.UpdateUI(false, null, false, null, true, null, true);
        }

        public void ShowStatus()
        {
            if (m_unsupported != null)
            {
                MessageService.ShowWarning(ProductName, "Linked entries are off.", m_unsupported);
                return;
            }
            PwDatabase database = Database;
            if (database != null) Recover(database);
            if (m_disabled == null)
            {
                MessageService.ShowInfo(ProductName, "Linked entries are on.");
                return;
            }
            if (!MessageService.AskYesNo("Linked entries are off: " + m_disabled + "\r\n\r\nTurn them on again?", ProductName)) return;
            m_disabled = null;
            if (database != null) m_window.UpdateUI(false, null, false, null, true, null, false);
        }

        private void Recover(PwDatabase database)
        {
            List<PwEntry> leftovers = LeakGuard.Recoverable(database);
            if (leftovers.Count == 0) return;
            string where = database.RecycleBinEnabled && database.RootGroup.FindGroup(database.RecycleBinUuid, true) != null
                ? "move them to the recycle bin" : "delete them permanently";
            string question = leftovers.Count + " entries in this database are leftover copies of reference rows. They hold no password."
                + "\r\nOriginal entries are not affected.\r\n\r\nDo you want to " + where + "?";
            if (!MessageService.AskYesNo(question, ProductName)) return;
            if (LeakGuard.Recover(database, leftovers) != 0) m_window.UpdateUI(false, null, true, null, true, null, true);
            m_leaks.Inspect(database);
        }

        private void Disable(string reason)
        {
            bool first = m_disabled == null;
            m_disabled = reason;
            if (!first || m_noticePending || m_disposed) return;
            m_noticePending = true;
            m_window.BeginInvoke(new MethodInvoker(delegate
            {
                m_noticePending = false;
                if (m_disposed || m_disabled == null) return;
                if (m_guard != null && Database != null) m_list.Remove();
                MessageService.ShowWarning(ProductName, "Linked entries have been switched off: " + m_disabled,
                    "Use Tools > " + ProductName + " to review and turn them on again.");
            }));
        }

        private void Clean()
        {
            foreach (PwDocument document in m_window.DocumentManager.Documents)
            {
                PwDatabase database = document.Database;
                if (database == null || !database.IsOpen) continue;
                Sweep(database);
                LinkStore.TombstoneDeleted(database);
            }
        }

        private void Sweep(PwDatabase database)
        {
            LeakReport report = m_leaks.Clean(database);
            if (report.Removed != 0) Disable("another component put a copy of a reference row into a database. The copy was removed.");
            else if (report.Kept != 0) Disable("a database holds an entry carrying the reference marker that this plugin did not create. Nothing was deleted.");
        }

        private void OnAccess(object sender, IOAccessEventArgs e)
        {
            if (e.Type == IOAccessType.Write && !m_window.InvokeRequired) Clean();
        }

        private void OnSaving(object sender, FileSavingEventArgs args)
        {
            Clean();
        }

        private void OnOpened(object sender, FileOpenedEventArgs args)
        {
            if (m_leaks.Inspect(args.Database) != 0)
                Disable("this database contains leftover copies of reference rows.");
            Refresh();
        }

        private void OnClosing(object sender, FileClosingEventArgs args)
        {
            m_busy = true;
            try
            {
                m_menu.Close();
                m_list.Empty();
                if (args.Database != null) m_leaks.Forget(args.Database);
            }
            finally { m_busy = false; }
        }

        private void OnUpdated(object sender, EventArgs e)
        {
            Refresh();
            UpdateCommands();
        }

        internal void Refresh()
        {
            if (m_busy || m_disposed || m_guard == null) return;
            PwDatabase database = Database;
            if (database == null) return;
            m_busy = true;
            try
            {
                if (!m_leaks.Knows(database) && m_leaks.Inspect(database) != 0)
                    Disable("this database contains leftover copies of reference rows.");
                Sweep(database);
                if (m_disabled != null) return;
                if (!m_list.Show(database, m_window.GetSelectedGroup()))
                {
                    m_list.Remove();
                    Disable("the entry list did not keep reference rows unselectable.");
                }
            }
            catch (Exception ex)
            {
                m_list.Remove();
                Disable("an error occurred while showing references: " + ex.Message);
            }
            finally { m_busy = false; }
        }

        public void Dispose()
        {
            if (m_disposed) return;
            m_disposed = true;
            if (m_guard != null)
            {
                m_window.UIStateUpdated -= OnUpdated;
                m_window.FileOpened -= OnOpened;
                m_window.FileSavingPre -= OnSaving;
                m_window.FileClosingPre -= OnClosing;
                IOConnection.IOAccessPre -= OnAccess;
                m_window.EntryContextMenu.Opening -= OnEntryMenu;
                if (m_entryMenu != null) m_entryMenu.DropDownOpening -= OnEntryMenu;
                m_guard.Dispose();
                if (!m_window.IsDisposed && !m_window.Disposing && Database != null) m_list.Remove();
            }
            foreach (ToolStripMenuItem item in m_adds) item.Image = null;
            m_adds.Clear();
            m_menu.Dispose();
            m_icon.Dispose();
        }
    }
}
