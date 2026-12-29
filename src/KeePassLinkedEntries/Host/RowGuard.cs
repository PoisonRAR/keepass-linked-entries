using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using KeePass.UI;
using KeePassLib;
using KeePassLinkedEntries.Core;

namespace KeePassLinkedEntries.Host
{
    internal enum RowCommand
    {
        Edit,
        CopyUserName,
        CopyPassword,
        OpenUrl,
        AutoType,
        Remove,
        CopyUrl,
        CopyTotp,
        ShowTotp
    }

    internal sealed class RowGuard : NativeWindow, IMessageFilter, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public IntPtr From;
            public IntPtr Id;
            public int Code;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Change
        {
            public Header Header;
            public int Item;
            public int SubItem;
            public uint NewState;
            public uint OldState;
            public uint Changed;
            public int X;
            public int Y;
            public IntPtr Data;
        }

        private const int ReflectedNotify = 0x204E;
        private const int ItemChanging = -100;
        private const int LeftAlt = 0xA4;
        private const int RightAlt = 0xA5;
        private const uint FocusedOrSelected = 3u;

        private readonly ListView m_list;
        private readonly ContextMenuStrip m_menu;
        private readonly Action<RowCommand> m_command;
        private readonly Action m_add;
        private readonly RowPainter m_painter;
        private bool m_swallowAlt;
        private Link m_active;
        private bool m_swallowUp;
        private bool m_disposed;

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int key);

        public RowGuard(ListView list, ContextMenuStrip menu, Action<RowCommand> command, Action add, Func<PwDatabase> database)
        {
            m_list = list;
            m_menu = menu;
            m_command = command;
            m_add = add;
            m_painter = new RowPainter(list, database);
            AssignHandle(list.Handle);
            list.HandleCreated += OnHandle;
            list.SelectedIndexChanged += OnSelected;
            Application.AddMessageFilter(this);
        }

        public Link Active
        {
            get { return m_active; }
        }

        public static Link LinkOf(ListViewItem item)
        {
            PwListItem row = item == null ? null : item.Tag as PwListItem;
            return row == null ? null : LinkProxy.Of(row.Entry);
        }

        private void OnHandle(object sender, EventArgs e)
        {
            ReleaseHandle();
            AssignHandle(m_list.Handle);
        }

        private void OnSelected(object sender, EventArgs e)
        {
            if (m_list.SelectedIndices.Count != 0) Deactivate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ReflectedNotify && Veto(m.LParam))
            {
                m.Result = (IntPtr)1;
                return;
            }
            if (m.Msg >= 0x201 && m.Msg <= 0x209 && Mouse(ref m)) return;
            bool draw = m.Msg == ReflectedNotify && Code(m.LParam) == RowPainter.CustomDraw;
            if (draw && m_painter.Before(ref m)) return;
            base.WndProc(ref m);
            if (draw) m_painter.After(ref m);
        }

        private static int Code(IntPtr data)
        {
            return ((Header)Marshal.PtrToStructure(data, typeof(Header))).Code;
        }

        private bool Veto(IntPtr data)
        {
            if (Code(data) != ItemChanging) return false;
            Change change = (Change)Marshal.PtrToStructure(data, typeof(Change));
            if ((change.NewState & ~change.OldState & FocusedOrSelected) == 0 || change.Item < 0 || change.Item >= m_list.Items.Count) return false;
            try { return LinkOf(m_list.Items[change.Item]) != null; }
            catch (ArgumentException) { return false; }
        }

        private bool Mouse(ref Message m)
        {
            long value = m.LParam.ToInt64();
            Point at = new Point((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
            if (m.Msg == 0x202 && m_swallowUp) { m_swallowUp = false; return true; }
            if (m.Msg == 0x202 || m.Msg == 0x208) return false;
            ListViewItem item = m_list.HitTest(at).Item;
            if (LinkOf(item) == null)
            {
                if (m.Msg != 0x205) Deactivate();
                return false;
            }
            if (m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0x203)
            {
                m_list.Focus();
                Activate(item);
            }
            if (m.Msg == 0x201 || m.Msg == 0x203) m_swallowUp = true;
            if (m.Msg == 0x203) m_command(RowCommand.Edit);
            if (m.Msg == 0x205) m_menu.Show(m_list, at);
            return true;
        }

        public void Activate(ListViewItem item)
        {
            Link link = LinkOf(item);
            if (link == null) return;
            Deactivate();
            m_list.SelectedItems.Clear();
            if (m_list.FocusedItem != null) m_list.FocusedItem.Focused = false;
            m_active = link;
            Shade(item);
            item.EnsureVisible();
        }

        private static void Shade(ListViewItem item)
        {
            item.BackColor = SystemColors.GradientInactiveCaption;
        }

        public void Highlight()
        {
            if (m_active == null) return;
            foreach (ListViewItem item in m_list.Items)
                if (Same(LinkOf(item), m_active)) Shade(item);
        }

        public bool Restore(Link link)
        {
            if (link == null) return false;
            foreach (ListViewItem item in m_list.Items)
            {
                if (!Same(LinkOf(item), link)) continue;
                Activate(item);
                return true;
            }
            return false;
        }

        private static bool Same(Link a, Link b)
        {
            return a != null && b != null && a.Target.Equals(b.Target) && a.Destination.Equals(b.Destination);
        }

        public void Deactivate()
        {
            if (m_active == null) return;
            m_active = null;
            foreach (ListViewItem item in m_list.Items)
                if (LinkOf(item) != null) item.BackColor = m_list.BackColor;
        }

        public void Forget()
        {
            m_active = null;
        }

        private bool Shortcut(ref Message m)
        {
            int key = (int)m.WParam.ToInt64();
            if ((m.Msg == 0x101 || m.Msg == 0x105) && key == (int)Keys.Menu && m_swallowAlt)
            {
                m_swallowAlt = false;
                return m.HWnd == m_list.Handle;
            }
            if (m.Msg != 0x104 || m.HWnd != m_list.Handle || key != (int)Keys.A) return false;
            if (Control.ModifierKeys != Keys.Alt || GetKeyState(LeftAlt) >= 0 || GetKeyState(RightAlt) < 0) return false;
            m_swallowAlt = true;
            if ((m.LParam.ToInt64() & 0x40000000L) == 0) m_add();
            return true;
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (Shortcut(ref m)) return true;
            if ((m.Msg != 0x100 && m.Msg != 0x104) || m.HWnd != m_list.Handle) return false;
            Keys key = (Keys)(int)m.WParam.ToInt64();
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu) return false;
            bool control = (Control.ModifierKeys & Keys.Control) != 0;
            bool alt = (Control.ModifierKeys & Keys.Alt) != 0;
            bool shift = (Control.ModifierKeys & Keys.Shift) != 0;
            if (key == Keys.Up || key == Keys.Down) return Step(key == Keys.Down ? 1 : -1);
            if (m_active == null) return false;
            if (control && !alt && (key == Keys.H || key == Keys.J)) return false;
            if (control && !alt && key == Keys.E)
            {
                Deactivate();
                return false;
            }
            if (key == Keys.Escape) { Deactivate(); return true; }
            if ((control && key == Keys.A) || key == Keys.Home || key == Keys.End || key == Keys.PageUp || key == Keys.PageDown || key == Keys.Tab)
            {
                Deactivate();
                return false;
            }
            if (alt || IsApplicationCommand(key, control, shift)) return false;
            if (control && key == Keys.T) m_command(shift ? RowCommand.ShowTotp : RowCommand.CopyTotp);
            else if (control && shift && key == Keys.U) m_command(RowCommand.CopyUrl);
            else if (key == Keys.Delete) m_command(RowCommand.Remove);
            else if (key == Keys.Return || key == Keys.F2) m_command(RowCommand.Edit);
            else if (control && !shift && (key == Keys.C || key == Keys.Insert)) m_command(RowCommand.CopyPassword);
            else if (control && !shift && key == Keys.B) m_command(RowCommand.CopyUserName);
            else if (control && !shift && key == Keys.U) m_command(RowCommand.OpenUrl);
            else if (control && !shift && key == Keys.V) m_command(RowCommand.AutoType);
            else if (key == Keys.Apps || (shift && key == Keys.F10)) ShowMenu();
            return true;
        }

        private static bool IsApplicationCommand(Keys key, bool control, bool shift)
        {
            if (control)
            {
                if (key == Keys.O || key == Keys.R || key == Keys.F || key == Keys.P) return true;
                return !shift && (key == Keys.N || key == Keys.W || key == Keys.S || key == Keys.L || key == Keys.Q
                    || key == Keys.I || key == Keys.Multiply || key == Keys.Divide);
            }
            if (key == Keys.F1 || key == Keys.F3) return true;
            return !shift && (key == Keys.F10 || key == Keys.Insert);
        }

        private void ShowMenu()
        {
            foreach (ListViewItem item in m_list.Items)
            {
                if (!Same(LinkOf(item), m_active)) continue;
                m_menu.Show(m_list, new Point(item.Bounds.Left + 30, item.Bounds.Bottom));
                return;
            }
        }

        private bool Step(int step)
        {
            if ((Control.ModifierKeys & (Keys.Control | Keys.Shift | Keys.Alt)) != 0) return false;
            List<ListViewItem> items = new List<ListViewItem>();
            foreach (ListViewItem item in m_list.Items) items.Add(item);
            items.Sort(delegate(ListViewItem a, ListViewItem b) { return a.Position.Y.CompareTo(b.Position.Y); });
            int current = items.FindIndex(delegate(ListViewItem item) { return m_active != null ? Same(LinkOf(item), m_active) : item.Focused; });
            int next = current + step;
            if (current < 0 || next < 0 || next >= items.Count) return m_active != null;
            if (LinkOf(items[next]) != null) { Activate(items[next]); return true; }
            if (m_active == null) return false;
            Deactivate();
            items[next].Selected = true;
            items[next].Focused = true;
            items[next].EnsureVisible();
            return true;
        }

        public void Dispose()
        {
            if (m_disposed) return;
            m_disposed = true;
            Application.RemoveMessageFilter(this);
            m_list.HandleCreated -= OnHandle;
            m_list.SelectedIndexChanged -= OnSelected;
            ReleaseHandle();
            m_painter.Dispose();
            if (!m_list.IsDisposed) m_list.Invalidate();
        }
    }
}
