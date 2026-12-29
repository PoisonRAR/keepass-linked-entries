using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using KeePass.App.Configuration;
using KeePass.UI;
using KeePassLib;
using KeePassLinkedEntries.Core;
using KeePassLinkedEntries.UI;

namespace KeePassLinkedEntries.Host
{
    internal sealed class RowPainter : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public IntPtr From;
            public IntPtr Id;
            public int Code;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Draw
        {
            public Header Header;
            public uint Stage;
            public IntPtr Hdc;
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public IntPtr Item;
            public uint ItemState;
            public IntPtr Data;
            public int TextColor;
            public int BackColor;
            public int SubItem;
        }

        public const int CustomDraw = -12;
        private const uint ItemPrePaint = 0x10001;
        private const uint ItemPostPaint = 0x10002;
        private const uint SubItemPrePaint = 0x30001;
        private const long SkipDefault = 0x4;
        private const long NotifyPostPaint = 0x10;
        private const long NotifySubItemDraw = 0x20;

        private readonly ListView m_list;
        private readonly Func<PwDatabase> m_database;
        private readonly Dictionary<int, Bitmap> m_icons = new Dictionary<int, Bitmap>();

        public RowPainter(ListView list, Func<PwDatabase> database)
        {
            m_list = list;
            m_database = database;
        }

        public bool Before(ref Message m)
        {
            try
            {
                Draw draw = (Draw)Marshal.PtrToStructure(m.LParam, typeof(Draw));
                if (draw.Stage != SubItemPrePaint && draw.Stage != ItemPostPaint) return false;
                ListViewItem item = Item(draw);
                Link link = RowGuard.LinkOf(item);
                if (link == null) return false;
                if (draw.Stage == SubItemPrePaint)
                {
                    if (draw.SubItem <= 0 || draw.SubItem >= item.SubItems.Count || !Shown(draw.SubItem)) return false;
                    string text = Reveal.Password(m_database(), link);
                    if (text == null) return false;
                    Cell(draw.Hdc, item, draw.SubItem, item.SubItems[draw.SubItem].Bounds, text, false);
                    m.Result = (IntPtr)SkipDefault;
                    return true;
                }
                if (Shown(0))
                {
                    string first = Reveal.Password(m_database(), link);
                    if (first != null) Cell(draw.Hdc, item, 0, item.GetBounds(ItemBoundsPortion.Label), first, true);
                }
                Icon(draw.Hdc, item);
                m.Result = IntPtr.Zero;
                return true;
            }
            catch (Exception) { return false; }
        }

        public void After(ref Message m)
        {
            try
            {
                Draw draw = (Draw)Marshal.PtrToStructure(m.LParam, typeof(Draw));
                if (draw.Stage == ItemPrePaint && RowGuard.LinkOf(Item(draw)) != null)
                    m.Result = (IntPtr)(m.Result.ToInt64() | NotifyPostPaint | NotifySubItemDraw);
            }
            catch (Exception) { }
        }

        private ListViewItem Item(Draw draw)
        {
            long index = draw.Item.ToInt64();
            return index >= 0 && index < m_list.Items.Count ? m_list.Items[(int)index] : null;
        }

        internal static bool Shown(int column)
        {
            List<AceColumn> columns = KeePass.Program.Config.MainWindow.EntryListColumns;
            return column >= 0 && column < columns.Count && columns[column].Type == AceColumnType.Password && !columns[column].HideWithAsterisks;
        }

        private void Cell(IntPtr hdc, ListViewItem item, int column, Rectangle bounds, string text, bool fill)
        {
            using (Graphics graphics = Graphics.FromHdc(hdc))
            {
                if (fill || item.BackColor.ToArgb() != m_list.BackColor.ToArgb())
                    using (Brush back = new SolidBrush(item.BackColor)) graphics.FillRectangle(back, bounds);
                TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                HorizontalAlignment align = column < m_list.Columns.Count ? m_list.Columns[column].TextAlign : HorizontalAlignment.Left;
                if (align == HorizontalAlignment.Right) flags |= TextFormatFlags.Right;
                if (align == HorizontalAlignment.Center) flags |= TextFormatFlags.HorizontalCenter;
                int inset = column == 0 ? 0 : DpiUtil.ScaleIntX(6);
                Rectangle area = new Rectangle(bounds.X + inset, bounds.Y, Math.Max(0, bounds.Width - 2 * inset), bounds.Height);
                TextRenderer.DrawText(graphics, text, m_list.Font, area, item.ForeColor, flags);
            }
        }

        private void Icon(IntPtr hdc, ListViewItem item)
        {
            if (m_list.SmallImageList == null) return;
            Rectangle area = item.GetBounds(ItemBoundsPortion.Icon);
            int size = m_list.SmallImageList.ImageSize.Width;
            using (Graphics graphics = Graphics.FromHdc(hdc))
            {
                graphics.SetClip(new Rectangle(item.Bounds.X, area.Y, m_list.Columns.Count == 0 ? area.Width : m_list.Columns[0].Width, area.Height));
                Rectangle target = new Rectangle(area.X + (area.Width - size) / 2, area.Y + (area.Height - size) / 2, size, size);
                if (item.ImageIndex >= 0)
                    using (Brush back = new SolidBrush(item.BackColor)) graphics.FillRectangle(back, target);
                graphics.DrawImage(Image(size), target);
            }
        }

        private Bitmap Image(int size)
        {
            Bitmap image;
            if (!m_icons.TryGetValue(size, out image))
            {
                image = LinkIcon.Render(size);
                m_icons.Add(size, image);
            }
            return image;
        }

        public void Dispose()
        {
            foreach (Bitmap image in m_icons.Values) image.Dispose();
            m_icons.Clear();
        }
    }
}
