using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using KeePass.UI;
using KeePass.Util;
using KeePassLib;

namespace KeePassLinkedEntries.Host
{
    internal sealed class Browser
    {
        public readonly string Name;
        public readonly string Path;
        public readonly bool Executable;
        public readonly Image Image;

        public Browser(string name, string path, bool executable, Image image)
        {
            Name = name;
            Path = path;
            Executable = executable;
            Image = image;
        }
    }

    internal sealed class KeePassInternals : IDisposable
    {
        private const string Placeholder = "<URL>";
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly Assembly m_keepass = typeof(OpenWithMenu).Assembly;
        private readonly Dictionary<string, Image> m_images = new Dictionary<string, Image>();
        private ToolStripMenuItem m_host;
        private OpenWithMenu m_openWith;
        private List<Browser> m_browsers;

        public Image Image(string name)
        {
            Image image;
            if (m_images.TryGetValue(name, out image)) return image;
            try
            {
                PropertyInfo property = m_keepass.GetType("KeePass.Properties.Resources", true).GetProperty(name, Static);
                image = property == null ? null : property.GetValue(null, null) as Image;
            }
            catch (Exception) { image = null; }
            m_images[name] = image;
            return image;
        }

        public Image FileIcon(string name)
        {
            try
            {
                MethodInfo method = m_keepass.GetType("KeePass.UI.FileIcons", true)
                    .GetMethod("GetImageForName", Static, null, new Type[] { typeof(string), typeof(Size?) }, null);
                return method == null ? null : method.Invoke(null, new object[] { name, null }) as Image;
            }
            catch (Exception) { return null; }
        }

        private MethodInfo Encoder()
        {
            Type type = m_keepass.GetType("KeePass.Util.Spr.SprEncoding", false);
            return type == null ? null : type.GetMethod("EncodeForCommandLine", Static, null, new Type[] { typeof(string) }, null);
        }

        private static MethodInfo Launcher()
        {
            return typeof(WinUtil).GetMethod("OpenUrl", Static, null,
                new Type[] { typeof(string), typeof(PwEntry), typeof(bool), typeof(string), typeof(bool) }, null);
        }

        public IList<Browser> Browsers()
        {
            if (m_browsers != null) return m_browsers;
            m_browsers = new List<Browser>();
            try
            {
                m_host = new ToolStripMenuItem();
                m_openWith = new OpenWithMenu(m_host);
                typeof(OpenWithMenu).GetMethod("CreateOpenWithList", Instance).Invoke(m_openWith, null);
                IEnumerable items = (IEnumerable)typeof(OpenWithMenu).GetField("m_lOpenWith", Instance).GetValue(m_openWith);
                bool expandable = Encoder() != null && Launcher() != null;
                foreach (object item in items)
                {
                    string kind = Read(item, "FilePathType").ToString();
                    bool executable = kind == "Executable";
                    if (!executable && (kind != "ShellExpand" || !expandable)) continue;
                    m_browsers.Add(new Browser((string)Read(item, "Name"), (string)Read(item, "FilePath"), executable, (Image)Read(item, "Image")));
                }
            }
            catch (Exception) { m_browsers.Clear(); }
            return m_browsers;
        }

        private static object Read(object item, string property)
        {
            return item.GetType().GetProperty(property, Instance).GetValue(item, null);
        }

        public void Open(Browser browser, string url, PwEntry entry)
        {
            if (browser.Executable)
            {
                WinUtil.OpenUrlWithApp(url, entry, browser.Path);
                return;
            }
            string command = browser.Path.Replace(Placeholder, (string)Encoder().Invoke(null, new object[] { url }));
            Launcher().Invoke(null, new object[] { command, entry, false, null, false });
        }

        public void Dispose()
        {
            m_browsers = null;
            if (m_openWith != null) m_openWith.Destroy();
            if (m_host != null) m_host.Dispose();
            m_openWith = null;
            m_host = null;
            foreach (Image image in m_images.Values)
                if (image != null) image.Dispose();
            m_images.Clear();
        }
    }
}
