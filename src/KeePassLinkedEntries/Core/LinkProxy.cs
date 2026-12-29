using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using KeePassLib;
using KeePassLib.Security;

namespace KeePassLinkedEntries.Core
{
    internal sealed class Link
    {
        public readonly PwUuid Target;
        public readonly PwUuid Destination;
        public readonly PwDatabase Database;

        public Link(PwUuid target, PwUuid destination, PwDatabase database)
        {
            Database = database;
            Target = target;
            Destination = destination;
        }
    }

    internal static class LinkProxy
    {
        public const string Marker = "KPLE.Proxy";
        public const string Mask = "********";

        private static readonly string[] Sensitive = new string[] { "{REF:", "{PASSWORD", "{S:", "{TOTP", "{TIMEOTP", "{HMACOTP" };
        private static readonly ConditionalWeakTable<PwEntry, Link> Created = new ConditionalWeakTable<PwEntry, Link>();

        public static PwGroup Holder(PwGroup destination)
        {
            return new PwGroup(true, true, destination.Name, destination.IconId);
        }

        public static PwEntry Create(PwEntry source, PwGroup destination, PwGroup holder, PwDatabase database = null)
        {
            PwEntry proxy = new PwEntry(true, true);
            foreach (string name in new string[] { PwDefs.TitleField, PwDefs.UserNameField, PwDefs.UrlField })
                proxy.Strings.Set(name, new ProtectedString(false, Shown(source.Strings.GetSafe(name))));
            bool hasPassword = !source.Strings.GetSafe(PwDefs.PasswordField).IsEmpty;
            proxy.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, hasPassword ? Mask : string.Empty));
            proxy.IconId = source.IconId;
            proxy.CustomIconUuid = source.CustomIconUuid;
            proxy.CustomData.Set(Marker, source.Uuid.ToHexString());
            holder.AddEntry(proxy, true);
            holder.Entries.Remove(proxy);
            Created.Add(proxy, new Link(source.Uuid, destination.Uuid, database));
            return proxy;
        }

        private static string Shown(ProtectedString value)
        {
            if (value.IsProtected) return value.IsEmpty ? string.Empty : Mask;
            string text = value.ReadString();
            foreach (string placeholder in Sensitive)
                if (text.IndexOf(placeholder, StringComparison.OrdinalIgnoreCase) >= 0) return Mask;
            return text;
        }

        public static Link Of(PwEntry entry)
        {
            Link link;
            return entry != null && Created.TryGetValue(entry, out link) ? link : null;
        }

        public static bool IsMarked(PwEntry entry)
        {
            return entry != null && entry.CustomData.Exists(Marker);
        }

        public static bool LooksGenerated(PwEntry entry)
        {
            if (!IsMarked(entry) || entry.Binaries.UCount != 0 || entry.History.UCount != 0 || entry.CustomData.Count != 1) return false;
            string target = entry.CustomData.Get(Marker);
            if (target == null || target.Length != 32) return false;
            foreach (char c in target)
                if (!Uri.IsHexDigit(c)) return false;
            foreach (KeyValuePair<string, ProtectedString> pair in entry.Strings)
            {
                if (pair.Key == PwDefs.TitleField || pair.Key == PwDefs.UserNameField || pair.Key == PwDefs.UrlField) continue;
                if (pair.Key == PwDefs.NotesField && pair.Value.IsEmpty) continue;
                if (pair.Key != PwDefs.PasswordField) return false;
                if (!pair.Value.IsEmpty && pair.Value.ReadString() != Mask) return false;
            }
            return true;
        }
    }
}
