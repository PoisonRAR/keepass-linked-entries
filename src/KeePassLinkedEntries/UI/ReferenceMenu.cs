using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.Resources;
using KeePass.Util;
using KeePassLib;
using KeePassLib.Collections;
using KeePassLib.Security;
using KeePassLinkedEntries.Core;
using KeePassLinkedEntries.Host;

namespace KeePassLinkedEntries.UI
{
    internal sealed class ReferenceMenu : IDisposable
    {
        private const string HmacOtpPrefix = "HmacOtp-";
        private const string TimeOtpPrefix = "TimeOtp-";
        private const string Parameter = "{PARAM}";

        private readonly MainForm m_window;
        private readonly LinkController m_controller;
        private readonly ContextMenuStrip m_menu = new ContextMenuStrip();
        private readonly KeePassInternals m_internals = new KeePassInternals();
        private readonly ToolStripMenuItem m_user;
        private readonly ToolStripMenuItem m_password;
        private readonly ToolStripMenuItem m_url;
        private readonly ToolStripMenuItem m_data;
        private readonly ToolStripMenuItem m_files;
        private readonly ToolStripMenuItem m_autoType;
        private readonly ToolStripMenuItem m_add;

        public ReferenceMenu(MainForm window, LinkController controller, Image linkIcon)
        {
            m_window = window;
            m_controller = controller;

            m_user = Command("user", "m_menuEntryCopyUserName", "Copy &User Name", "Ctrl+B", RowCommand.CopyUserName);
            m_password = Command("password", "m_menuEntryCopyPassword", "Copy &Password", "Ctrl+C", RowCommand.CopyPassword);
            m_url = Submenu("url", "m_menuEntryUrl", "&URL(s)");
            m_data = Submenu("data", "m_menuEntryOtherData", "Other &Data");
            m_files = Submenu("files", "m_menuEntryAttachments", "Attac&hments");
            m_menu.Items.Add(new ToolStripSeparator());
            m_autoType = Command("autotype", "m_menuEntryPerformAutoType", "Perform &Auto-Type", "Ctrl+V", RowCommand.AutoType);
            m_menu.Items.Add(new ToolStripSeparator());
            m_add = Native("add", "m_menuEntryAdd", "&Add Entry...", "Ctrl+I");
            m_add.Click += delegate { AddEntry(); };
            m_menu.Items.Add(m_add);
            ToolStripMenuItem edit = Command("edit", "m_menuEntryEdit", "&Edit Entry", "Enter", RowCommand.Edit);
            edit.Text = "&Edit Entry (Original)...";
            m_menu.Items.Add(new ToolStripSeparator());
            Own("addref", "Add &Reference...", "Alt+A", linkIcon).Click += delegate { m_controller.AddReferences(); };
            Own("goto", "&Go to Original", null, linkIcon).Click += delegate { m_controller.GoToOriginal(); };
            Own("remove", "&Remove Reference", "Del", linkIcon).Click += delegate { m_controller.Execute(RowCommand.Remove); };
            m_menu.Opening += OnOpening;
        }

        public ContextMenuStrip Strip
        {
            get { return m_menu; }
        }

        internal KeePassInternals Internals
        {
            get { return m_internals; }
        }

        private ToolStripMenuItem Source(string name)
        {
            ToolStripItem[] found = m_window.MainMenu.Items.Find(name, true);
            return found.Length == 1 ? found[0] as ToolStripMenuItem : null;
        }

        private ToolStripMenuItem Native(string name, string source, string text, string keys)
        {
            ToolStripMenuItem native = Source(source);
            ToolStripMenuItem item = new ToolStripMenuItem(native == null || string.IsNullOrEmpty(native.Text) ? text : native.Text);
            item.Name = name;
            item.Image = native == null ? null : native.Image;
            item.ShortcutKeyDisplayString = native == null || string.IsNullOrEmpty(native.ShortcutKeyDisplayString) ? keys : native.ShortcutKeyDisplayString;
            return item;
        }

        private ToolStripMenuItem Command(string name, string source, string text, string keys, RowCommand command)
        {
            ToolStripMenuItem item = Native(name, source, text, keys);
            item.Click += delegate { m_controller.Execute(command); };
            m_menu.Items.Add(item);
            return item;
        }

        private ToolStripMenuItem Submenu(string name, string source, string text)
        {
            ToolStripMenuItem item = Native(name, source, text, null);
            m_menu.Items.Add(item);
            return item;
        }

        private ToolStripMenuItem Own(string name, string text, string keys, Image image)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Name = name;
            item.Image = image;
            item.ShortcutKeyDisplayString = keys;
            m_menu.Items.Add(item);
            return item;
        }

        private static ToolStripMenuItem Child(ToolStripMenuItem parent, string name, string text, Image image, string keys, bool enabled, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Name = name;
            item.Image = image;
            item.ShortcutKeyDisplayString = keys;
            item.Enabled = enabled;
            item.Click += click;
            parent.DropDownItems.Add(item);
            return item;
        }

        private static string Escape(string text)
        {
            return text.Replace("&", "&&");
        }

        public static bool HasTimeOtp(PwEntry entry)
        {
            foreach (KeyValuePair<string, ProtectedString> pair in entry.Strings)
                if (pair.Key.StartsWith(TimeOtpPrefix, StringComparison.Ordinal)) return true;
            return false;
        }

        private void OnOpening(object sender, CancelEventArgs e)
        {
            e.Cancel = !Prepare();
        }

        internal bool Prepare()
        {
            Clear();
            Link link = m_controller.ActiveLink;
            PwEntry original = m_controller.Resolve(link);
            if (original == null) return false;
            m_user.Enabled = !original.Strings.GetSafe(PwDefs.UserNameField).IsEmpty;
            m_password.Enabled = !original.Strings.GetSafe(PwDefs.PasswordField).IsEmpty;
            m_password.Text = PwDefs.IsTanEntry(original) ? KPRes.CopyTanMenu : KPRes.CopyPasswordMenu;
            m_autoType.Enabled = original.GetAutoTypeEnabled();
            ToolStripMenuItem add = Source("m_menuEntryAdd");
            m_add.Available = add != null;
            FillUrl(link, original);
            FillData(original);
            FillFiles(link, original);
            return true;
        }

        private void FillUrl(Link link, PwEntry original)
        {
            string url = original.Strings.ReadSafe(PwDefs.UrlField);
            bool present = url.Length != 0;
            m_url.Enabled = present;
            ToolStripMenuItem open = Source("m_menuEntryOpenUrl");
            ToolStripMenuItem copy = Source("m_menuEntryCopyUrl");
            Child(m_url, "urlopen", open == null ? "&Open" : open.Text, open == null ? null : open.Image, "Ctrl+U", present,
                delegate { m_controller.Execute(RowCommand.OpenUrl); });
            Child(m_url, "urlcopy", copy == null ? "&Copy to Clipboard" : copy.Text, copy == null ? null : copy.Image, "Ctrl+Shift+U", present,
                delegate { m_controller.Execute(RowCommand.CopyUrl); });
            if (!present) return;
            IList<Browser> browsers = m_internals.Browsers();
            if (browsers.Count == 0) return;
            m_url.DropDownItems.Add(new ToolStripSeparator());
            bool possible = !WinUtil.IsCommandLineUrl(url);
            for (int i = 0; i < browsers.Count; ++i)
            {
                Browser browser = browsers[i];
                Child(m_url, "browser" + i, KPRes.OpenWith.Replace(Parameter, Escape(browser.Name)), browser.Image, null, possible,
                    delegate { m_controller.OpenWith(link, browser); });
            }
        }

        private void FillData(PwEntry original)
        {
            Image copy = m_internals.Image("B16x16_EditCopy");
            Child(m_data, "title", KPRes.CopyTitle, copy, null, true, delegate { m_controller.CopyField(PwDefs.TitleField); });
            Child(m_data, "notes", KPRes.CopyNotes, copy, null, true, delegate { m_controller.CopyField(PwDefs.NotesField); });
            bool first = true;
            foreach (KeyValuePair<string, ProtectedString> pair in original.Strings)
            {
                if (PwDefs.IsStandardField(pair.Key) || pair.Key.StartsWith(HmacOtpPrefix, StringComparison.Ordinal)
                    || pair.Key.StartsWith(TimeOtpPrefix, StringComparison.Ordinal)) continue;
                if (first) m_data.DropDownItems.Add(new ToolStripSeparator());
                first = false;
                string field = pair.Key;
                Child(m_data, "field:" + field, KPRes.CopyObject.Replace(Parameter, Escape(field)),
                    pair.Value.IsProtected ? m_internals.Image("B16x16_KGPG_Info") : copy, null, true,
                    delegate { m_controller.CopyField(field); });
            }
            m_data.DropDownItems.Add(new ToolStripSeparator());
            bool otp = HasTimeOtp(original);
            Child(m_data, "totpcopy", KPRes.CopyTimeOtp, m_internals.Image("B16x16_KGPG_Gen"), "Ctrl+T", otp,
                delegate { m_controller.Execute(RowCommand.CopyTotp); });
            Child(m_data, "totpshow", KPRes.ShowTimeOtp, m_internals.Image("B16x16_File_Locked"), "Ctrl+Shift+T", otp,
                delegate { m_controller.Execute(RowCommand.ShowTotp); });
        }

        private void FillFiles(Link link, PwEntry original)
        {
            m_files.Enabled = original.Binaries.UCount != 0;
            foreach (KeyValuePair<string, ProtectedBinary> pair in original.Binaries)
            {
                string name = pair.Key;
                Child(m_files, "file:" + name, Escape(name), m_internals.FileIcon(name), null, true, delegate { m_controller.OpenAttachment(link, name); });
            }
            m_files.DropDownItems.Add(new ToolStripSeparator());
            Child(m_files, "filesave", KPRes.SaveFilesTo + "...", m_internals.Image("B16x16_Attach"), null, original.Binaries.UCount != 0,
                delegate { m_controller.SaveAttachments(link); });
        }

        private void AddEntry()
        {
            ToolStripMenuItem add = Source("m_menuEntryAdd");
            if (add != null && m_controller.Resolve(m_controller.ActiveLink) != null) add.PerformClick();
        }

        private static void Discard(ToolStripMenuItem parent)
        {
            while (parent.DropDownItems.Count != 0) parent.DropDownItems[0].Dispose();
        }

        private void Clear()
        {
            Discard(m_url);
            Discard(m_data);
            Discard(m_files);
        }

        public void Close()
        {
            m_menu.Close();
            Clear();
        }

        public void Dispose()
        {
            m_menu.Opening -= OnOpening;
            Clear();
            m_menu.Dispose();
            m_internals.Dispose();
        }
    }
}
