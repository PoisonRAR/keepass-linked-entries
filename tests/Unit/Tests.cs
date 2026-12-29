using System;
using System.Collections.Generic;
using System.IO;
using KeePassLib;
using KeePassLib.Keys;
using KeePassLib.Security;
using KeePassLib.Serialization;
using KeePassLinkedEntries.Core;
using KeePassLinkedEntries.UI;

internal static class Tests
{
    private static int s_passed;
    private static int s_failed;

    private static void Check(string name, bool ok)
    {
        if (ok) ++s_passed; else ++s_failed;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
    }

    private static CompositeKey Key()
    {
        CompositeKey key = new CompositeKey();
        key.AddUserKey(new KcpPassword("synthetic-test-only"));
        return key;
    }

    private static PwGroup Group(PwGroup parent, string name)
    {
        PwGroup group = new PwGroup(true, true, name, PwIcon.Folder);
        parent.AddGroup(group, true);
        return group;
    }

    private static PwEntry Entry(PwGroup parent, string title)
    {
        PwEntry entry = new PwEntry(true, true);
        entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, title));
        entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, title + "-user"));
        entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, title + "-synthetic"));
        entry.Strings.Set(PwDefs.UrlField, new ProtectedString(false, "http://localhost/" + title));
        parent.AddEntry(entry, true);
        return entry;
    }

    private static int Targets(PwDatabase db, PwGroup group)
    {
        return LinkStore.Targets(db, group, LinkStore.Index(db)).Count;
    }

    private static PwDatabase Load(string path)
    {
        PwDatabase db = new PwDatabase();
        db.Open(IOConnectionInfo.FromPath(path), Key(), null);
        return db;
    }

    private static int Main(string[] args)
    {
        string path = Path.Combine(args[0], "unit.kdbx");
        PwDatabase db = new PwDatabase();
        db.New(IOConnectionInfo.FromPath(path), Key());
        db.RecycleBinEnabled = true;
        PwGroup a = Group(db.RootGroup, "A");
        PwGroup b = Group(db.RootGroup, "B");
        PwGroup c = Group(db.RootGroup, "C");
        PwGroup bin = Group(db.RootGroup, "Recycle Bin");
        db.RecycleBinUuid = bin.Uuid;
        PwEntry one = Entry(a, "one");
        PwEntry two = Entry(a, "two");

        Check("one reference per destination, several entries and groups", LinkStore.Add(db, new PwEntry[] { one, two }, new PwGroup[] { b, c }) == 4);
        Check("no duplicate reference in a group", LinkStore.Add(db, new PwEntry[] { one }, new PwGroup[] { b }) == 0);
        Check("the entry's own group is refused", LinkStore.Add(db, new PwEntry[] { one }, new PwGroup[] { a }) == 0);
        Check("the recycle bin is refused", LinkStore.Add(db, new PwEntry[] { one }, new PwGroup[] { bin }) == 0);
        Check("targets resolve", Targets(db, b) == 2 && Targets(db, c) == 2 && Targets(db, a) == 0);
        Check("linked groups are found", LinkStore.Linked(db, new PwGroup[] { a, b, c }).Count == 2);
        Check("no entry was added", db.RootGroup.GetEntries(true).UCount == 2);

        PwGroup holder = LinkProxy.Holder(b);
        PwEntry proxy = LinkProxy.Create(one, b, holder);
        Check("proxy has its own UUID", !proxy.Uuid.Equals(one.Uuid));
        Check("proxy is in no group list", holder.Entries.UCount == 0 && b.Entries.UCount == 0 && proxy.ParentGroup == holder);
        Check("proxy password is a mask", proxy.Strings.ReadSafe(PwDefs.PasswordField) == LinkProxy.Mask);
        Check("proxy resolves by original UUID", LinkProxy.Of(proxy).Target.Equals(one.Uuid) && LinkProxy.Of(proxy).Destination.Equals(b.Uuid));
        Check("an original is not a proxy", LinkProxy.Of(one) == null && !LinkProxy.IsMarked(one));
        Check("generated proxy is recognised", LinkProxy.LooksGenerated(proxy));
        Check("a generated proxy survives cloning", LinkProxy.LooksGenerated(proxy.CloneDeep()));

        PwEntry secret = Entry(a, "secret");
        secret.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, "{REF:P@I:00000000000000000000000000000000}"));
        secret.Strings.Set(PwDefs.UrlField, new ProtectedString(false, "http://localhost/?p={PASSWORD}"));
        secret.Strings.Set(PwDefs.TitleField, new ProtectedString(true, "protected-title"));
        secret.Strings.Set("TimeOtp-Secret-Base32", new ProtectedString(true, "SYNTHETIC"));
        secret.Strings.Set(PwDefs.NotesField, new ProtectedString(false, "synthetic note"));
        secret.OverrideUrl = "cmd://synthetic";
        PwEntry masked = LinkProxy.Create(secret, b, holder);
        Check("references, placeholders and protected values are masked",
            masked.Strings.ReadSafe(PwDefs.UserNameField) == LinkProxy.Mask && masked.Strings.ReadSafe(PwDefs.UrlField) == LinkProxy.Mask
            && masked.Strings.ReadSafe(PwDefs.TitleField) == LinkProxy.Mask);
        Check("no custom field, note or override URL is copied",
            masked.Strings.Get("TimeOtp-Secret-Base32") == null && masked.Strings.ReadSafe(PwDefs.NotesField).Length == 0 && masked.OverrideUrl.Length == 0);
        secret.ParentGroup.Entries.Remove(secret);

        LeakGuard guard = new LeakGuard();
        Check("clean database reports nothing", guard.Inspect(db) == 0);
        b.AddEntry(proxy.CloneDeep(), true, true);
        LeakReport report = guard.Clean(db);
        Check("a new leaked proxy is removed", report.Removed == 1 && report.Kept == 0 && b.Entries.UCount == 0);

        PwEntry edited = proxy.CloneDeep();
        edited.Strings.Set(PwDefs.NotesField, new ProtectedString(false, "a user's own note"));
        b.AddEntry(edited, true, true);
        report = guard.Clean(db);
        Check("a marked entry with user content is never deleted", report.Removed == 0 && report.Kept == 1 && b.Entries.UCount == 1);
        Check("and is not offered for recovery", LeakGuard.Recoverable(db).Count == 0);
        b.Entries.Remove(edited);

        PwEntry stored = proxy.CloneDeep();
        b.AddEntry(stored, true, true);
        LeakGuard fresh = new LeakGuard();
        Check("a persisted proxy is detected", fresh.Inspect(db) == 1);
        report = fresh.Clean(db);
        Check("a persisted proxy is not silently deleted", report.Removed == 0 && b.Entries.UCount == 1);
        Check("recovery moves only the verified proxy to the recycle bin",
            LeakGuard.Recover(db, LeakGuard.Recoverable(db)) == 1 && b.Entries.UCount == 0 && bin.Entries.UCount == 1);
        Check("recycled leftovers are no longer reported", LeakGuard.Marked(db).Count == 0);
        Check("recovery refuses an ordinary entry", LeakGuard.Recover(db, new PwEntry[] { one }) == 0 && a.Entries.UCount == 2);
        bin.Entries.Remove(stored);

        a.Entries.Remove(one);
        bin.AddEntry(one, true, true);
        Check("references hide while the original is recycled", Targets(db, b) == 1);
        Check("recycling tombstones nothing", LinkStore.TombstoneDeleted(db) == 0);
        bin.Entries.Remove(one);
        a.AddEntry(one, true, true);
        Check("and return when it is restored", Targets(db, b) == 2);

        a.Entries.Remove(two);
        db.DeletedObjects.Add(new PwDeletedObject(two.Uuid, DateTime.UtcNow));
        Check("permanent deletion hides references", Targets(db, b) == 1);
        Check("and tombstones them", LinkStore.TombstoneDeleted(db) == 2 && !LinkStore.IsPresent(db, b.Uuid, two.Uuid));
        Check("tombstones are kept", db.CustomData.Get(LinkStore.Key(b.Uuid, two.Uuid)) == "0");

        db.RootGroup.Groups.Remove(c);
        db.DeletedObjects.Add(new PwDeletedObject(c.Uuid, DateTime.UtcNow));
        Check("a deleted destination group tombstones its references", LinkStore.TombstoneDeleted(db) == 1);

        LinkStore.Remove(db, b.Uuid, one.Uuid);
        Check("removing a reference keeps the original", Targets(db, b) == 0 && a.Entries.UCount == 1 && db.DeletedObjects.UCount == 2);
        Check("a removed reference can be added again", LinkStore.Add(db, new PwEntry[] { one }, new PwGroup[] { b }) == 1);

        PwEntry shown = LinkProxy.Create(one, b, LinkProxy.Holder(b), db);
        Check("the password is revealed from the original", Reveal.Password(db, LinkProxy.Of(shown)) == "one-synthetic" && shown.Strings.ReadSafe(PwDefs.PasswordField) == LinkProxy.Mask);
        Check("another database reveals nothing", Reveal.Password(new PwDatabase(), LinkProxy.Of(shown)) == null && Reveal.Password(null, LinkProxy.Of(shown)) == null);
        LinkStore.Remove(db, b.Uuid, one.Uuid);
        Check("a removed reference reveals nothing", Reveal.Password(db, LinkProxy.Of(shown)) == null);
        LinkStore.Add(db, new PwEntry[] { one }, new PwGroup[] { b });
        a.Entries.Remove(one);
        bin.AddEntry(one, true, true);
        Check("a recycled original reveals nothing", Reveal.Password(db, LinkProxy.Of(shown)) == null);
        bin.Entries.Remove(one);
        a.AddEntry(one, true, true);

        foreach (string data in LinkIcon.Paths)
            using (System.Drawing.Drawing2D.GraphicsPath outline = LinkIcon.Parse(data))
            {
                System.Drawing.RectangleF box = outline.GetBounds();
                Check("icon path stays inside the 24 unit box", box.Left >= 1.5f && box.Top >= 1.5f && box.Right <= 22.5f && box.Bottom <= 22.5f && box.Width > 4);
            }
        foreach (int size in new int[] { 16, 24, 32 })
            using (System.Drawing.Bitmap icon = LinkIcon.Render(size))
            {
                int inked = 0;
                for (int y = 0; y < size; ++y)
                    for (int x = 0; x < size; ++x)
                    {
                        System.Drawing.Color pixel = icon.GetPixel(x, y);
                        if (pixel.A > 128 && Math.Abs(pixel.R - 0x28) < 8 && Math.Abs(pixel.G - 0x78) < 8 && Math.Abs(pixel.B - 0xCF) < 8) ++inked;
                    }
                Check("icon " + size + " px is #2878CF on transparent", inked >= size / 2 && icon.GetPixel(0, 0).A == 0 && icon.GetPixel(size - 1, size - 1).A == 0);
            }
        Check("the license notices are embedded", typeof(LinkIcon).Assembly.GetManifestResourceStream("KeePassLinkedEntries.THIRD-PARTY-NOTICES.txt") != null);
        Check("the license is embedded", typeof(LinkIcon).Assembly.GetManifestResourceStream("KeePassLinkedEntries.LICENSE") != null);

        db.CustomData.Set("KPLE.9.unknown", "kept");
        db.Save(null);
        db.Close();
        PwDatabase again = Load(path);
        PwGroup reopened = again.RootGroup.FindGroup(b.Uuid, true);
        Check("references survive save and reopen", Targets(again, reopened) == 1);
        Check("unknown keys are left alone", again.CustomData.Get("KPLE.9.unknown") == "kept");
        Check("the saved file holds one original and no proxy", again.RootGroup.GetEntries(true).UCount == 1 && LeakGuard.Marked(again).Count == 0);
        again.Close();

        Console.WriteLine("passed=" + s_passed + " failed=" + s_failed);
        return s_failed == 0 ? 0 : 1;
    }
}
