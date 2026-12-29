using System.Windows.Forms;
using KeePass.Plugins;
using KeePassLib.Utility;

namespace KeePassLinkedEntries
{
    public sealed class KeePassLinkedEntriesExt : Plugin
    {
        private LinkController m_controller;

        public override bool Initialize(IPluginHost host)
        {
            if (host == null) return false;
            m_controller = new LinkController(host.MainWindow);
            if (m_controller.Unsupported != null)
                MessageService.ShowWarning(LinkController.ProductName, "Linked entries are off.", m_controller.Unsupported);
            return true;
        }

        public override ToolStripMenuItem GetMenuItem(PluginMenuType t)
        {
            if (t == PluginMenuType.Entry)
            {
                ToolStripMenuItem add = new ToolStripMenuItem("Add Reference\u2026");
                add.Name = "kpleAddReference";
                add.Click += delegate { if (m_controller != null) m_controller.AddReferences(); };
                if (m_controller != null) m_controller.Register(add);
                return add;
            }
            if (t == PluginMenuType.Main)
            {
                ToolStripMenuItem status = new ToolStripMenuItem(LinkController.ProductName);
                status.Name = "kpleStatus";
                status.Click += delegate { if (m_controller != null) m_controller.ShowStatus(); };
                return status;
            }
            return null;
        }

        public override void Terminate()
        {
            if (m_controller == null) return;
            m_controller.Dispose();
            m_controller = null;
        }
    }
}
