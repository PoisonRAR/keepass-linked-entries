# Known limitations (0.3.3)

- While a reference is highlighted, only the keys listed in the [README](../README.md) reach KeePass. Shortcuts added by other plugins, and Ctrl+D, Ctrl+G, Ctrl+K and the entry clipboard keys, do nothing until you select an entry.
- Esc first removes the highlight; press it again for KeePass's Esc action.
- One reference can be active at a time; Ctrl, Shift, box selection and Ctrl+A skip references.
- KeePass's toolbar, Entry menu and details panel show nothing for a reference.
- "Auto-Type selected entry" shows KeePass's "no entry selected" warning on a reference.
- Not offered on a reference: HMAC-based one-time codes, the advanced Auto-Type variants, Edit Quick, Duplicate, Delete, Cut, the entry clipboard commands, Move, Rearrange, Select All, other plugins' entry commands, and history (use Go to Original).
- The menu is the plugin's own. A later change to KeePass's entry menu is not picked up by itself.
- Browser and private-mode commands come from KeePass internals. If KeePass changes them, the commands are hidden.
- An attachment edit is discarded, with a message, if the reference or original changed while the editor was open.
- Search results show originals only.
- In subgroup view, references sit at the end of their section.
- The status bar counts references as entries.
- No maintenance dialog for references whose original vanished without a deletion record; they stay hidden.
- A save made by another component on a background thread is not swept: the plugin does not remove stray copies of linked rows before it. See [Background saves by other plugins](#background-saves-by-other-plugins).
- While passwords are shown, a reference's password is painted on screen but not held in the row: screen readers, plugins reading rows and column sorting see `********` or the mask.
- A highlighted or hovered reference's password cell is painted flat, without the hover effect.
- Alt+A works only with the left Alt key and only with the entry list focused.

## Background saves by other plugins

A linked row is a temporary object that is not part of the database. Another plugin could still copy one into the database. The plugin normally removes such a copy before the database is saved, but only when the save runs on KeePass's main thread. A save that another component runs on a background thread is not swept.

**What may happen.** If a copy is in the database when a background save runs, the saved file gets an extra entry. It holds the title, user name, URL and icon of the original (masked where they are protected, or where a URL or name contains certain placeholders), the internal ID of the original, and `********` in place of a password. It does not hold the password, and the original entry is not changed.

**Why cleanup is not guaranteed.** Removing a copy changes the open database, which the plugin does only on KeePass's main thread. It does not stop or change a background save. It may remove the copy from the open database later, and then it switches linked entries off and tells you. The file that was already written still holds the copy until the database is saved again, and KeePass may not ask you to save.

**What to do if you use plugins that save in the background** (for example automatic save, backup or synchronization plugins):

- If you do not know how such a plugin saves, assume that it saves in the background. Consider not using it together with Linked Entries.
- Keep backups of your database.
- To check a database, close it and open it again. If the file holds a copy, the plugin reports leftover copies of reference rows and switches linked entries off.
- Then choose **Tools > Linked Entries**. The plugin asks before it moves the copies to the recycle bin. If the database has no recycle bin group, it asks before it deletes them permanently (see [Recovery](security-and-recovery.md#recovery)). Save the database afterwards.
- A copy that something else has changed is not removed automatically. Review it yourself.

A background save has not been tested. This description follows from how the plugin works. Detecting and removing a copy that is stored in a file has been tested.

## Not tested

- That each browser starts and opens in private mode.
- Attachments that open in an external program.
- Third-party plugins, including ones with their own entry list behavior. PLGX is not provided.
- Screen readers.
- High-contrast and other Windows themes.
- Display scaling other than 100 %. The icon was rendered at 16, 20, 24 and 32 px only.
- Synchronizing with a URL target.
- KeePass's "always group" list setting.
- Interface languages other than English.
- Windows versions other than Windows 11, and the installed (setup) KeePass rather than the portable one.
- Other KeePass-compatible apps opening a database with references.
- F1, Ctrl+Tab, Ctrl+Shift+H and J with real key presses.
- A KeePass version newer than 2.62.
