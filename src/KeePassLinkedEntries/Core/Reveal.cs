using System;
using KeePass.Util.Spr;
using KeePassLib;
using KeePassLib.Utility;

namespace KeePassLinkedEntries.Core
{
    internal static class Reveal
    {
        public static PwEntry Original(PwDatabase active, Link link)
        {
            if (link == null || active == null || !active.IsOpen || !ReferenceEquals(link.Database, active)) return null;
            if (!LinkStore.IsPresent(active, link.Destination, link.Target)) return null;
            PwGroup destination = active.RootGroup.FindGroup(link.Destination, true);
            if (destination == null || LinkStore.IsInRecycleBin(active, destination)) return null;
            PwEntry original = active.RootGroup.FindEntry(link.Target, true);
            if (original == null || LinkStore.IsInRecycleBin(active, original.ParentGroup)) return null;
            return original;
        }

        private static bool MightDeref(string text)
        {
            int open = text.IndexOf('{');
            return open >= 0 && open < text.LastIndexOf('}');
        }

        public static string Password(PwDatabase active, Link link)
        {
            PwEntry original = Original(active, link);
            if (original == null) return null;
            string text = original.Strings.ReadSafe(PwDefs.PasswordField);
            if (KeePass.Program.Config.MainWindow.EntryListShowDerefData && MightDeref(text))
            {
                SprContext context = new SprContext(original, active, SprCompileFlags.Deref);
                context.ForcePlainTextPasswords = false;
                string compiled = SprEngine.Compile(text, context);
                if (KeePass.Program.Config.MainWindow.EntryListShowDerefDataAndRefs && compiled != text) compiled += " - " + text;
                text = compiled;
            }
            return StrUtil.MultiToSingleLine(text);
        }
    }
}
