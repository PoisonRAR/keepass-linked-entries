using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KeePass.UI;
using KeePassLib;
using KeePassLinkedEntries.Core;

namespace KeePassLinkedEntries.UI
{
    internal sealed class DestinationForm : Form, IGwmWindow
    {
        private readonly TreeView m_tree = new TreeView();
        private readonly List<PwGroup> m_selected = new List<PwGroup>();

        public DestinationForm(PwDatabase database, IList<PwEntry> entries)
        {
            Text = "Add Reference";
            Name = "KpleDestinationForm";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(380, 440);
            MinimumSize = new Size(300, 300);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;

            Label label = new Label();
            label.Dock = DockStyle.Top;
            label.Height = 44;
            label.Padding = new Padding(8, 8, 8, 4);
            label.Text = entries.Count == 1
                ? "Show \"" + entries[0].Strings.ReadSafe(PwDefs.TitleField) + "\" also in these groups:"
                : "Show the " + entries.Count + " selected entries also in these groups:";
            label.AutoEllipsis = true;
            label.UseMnemonic = false;

            m_tree.Name = "m_tvDestinations";
            m_tree.CheckBoxes = true;
            m_tree.Dock = DockStyle.Fill;
            m_tree.HideSelection = false;
            TreeNode root = Node(database, database.RootGroup, entries);
            m_tree.Nodes.Add(root);
            root.ExpandAll();
            m_tree.BeforeCheck += OnBeforeCheck;

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Bottom;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Height = 40;
            buttons.Padding = new Padding(4);
            Button cancel = new Button();
            cancel.Name = "m_btnCancel";
            cancel.Text = "Cancel";
            cancel.DialogResult = DialogResult.Cancel;
            Button accept = new Button();
            accept.Name = "m_btnOK";
            accept.Text = "OK";
            accept.DialogResult = DialogResult.OK;
            accept.Click += delegate { Collect(m_tree.Nodes); };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(accept);
            AcceptButton = accept;
            CancelButton = cancel;

            Controls.Add(m_tree);
            Controls.Add(label);
            Controls.Add(buttons);
        }

        public bool CanCloseWithoutDataLoss
        {
            get { return true; }
        }

        public IList<PwGroup> Selected
        {
            get { return m_selected; }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            GlobalWindowManager.AddWindow(this, this);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            GlobalWindowManager.RemoveWindow(this);
            base.OnFormClosed(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (m_tree.Nodes.Count != 0) m_tree.Nodes[0].EnsureVisible();
            m_tree.Focus();
        }

        private static TreeNode Node(PwDatabase database, PwGroup group, IList<PwEntry> entries)
        {
            TreeNode node = new TreeNode(group.Name);
            node.Name = group.Uuid.ToHexString();
            bool possible = false;
            foreach (PwEntry entry in entries)
                if (LinkStore.CanLink(database, group, entry) && !LinkStore.IsPresent(database, group.Uuid, entry.Uuid)) possible = true;
            if (possible) node.Tag = group;
            else node.ForeColor = SystemColors.GrayText;
            foreach (PwGroup child in group.Groups)
                if (!LinkStore.IsInRecycleBin(database, child)) node.Nodes.Add(Node(database, child, entries));
            return node;
        }

        private void OnBeforeCheck(object sender, TreeViewCancelEventArgs e)
        {
            if (e.Node.Tag == null && !e.Node.Checked) e.Cancel = true;
        }

        private void Collect(TreeNodeCollection nodes)
        {
            foreach (TreeNode node in nodes)
            {
                PwGroup group = node.Tag as PwGroup;
                if (node.Checked && group != null) m_selected.Add(group);
                Collect(node.Nodes);
            }
        }
    }
}
