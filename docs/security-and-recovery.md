# Security and recovery

- References hold no password. A proxy shows title, user name, URL and icon; protected values and URLs or names with placeholders are masked.
- References are stored inside the encrypted database.
- Shown passwords: when KeePass's password column is unhidden, the plugin reads the original's password while painting the cell and draws it. Nothing is written to the proxy, the row or disk, and nothing is logged. It stops as soon as the column is hidden, the reference or original is gone, another database is active, or the plugin is off or unloaded. The text exists briefly in process memory, as with KeePass's own rows.
- Marked entries created during a session are removed before writes through KeePass that run on its main thread, and at each list refresh, then references are switched off. A save made by another component on a background thread is not swept.
- An entry carrying the marker that the plugin did not create is never deleted.

## Residual risk

Another component could take a proxy from the list rows or a custom column, add a copy to a database, and write it with its own serializer. The file then holds an extra entry without a password. It cannot be fully prevented without patching KeePass in memory, which this plugin does not do.

The same can happen when another component adds a copy and the database is then saved on a background thread, because that save is not swept. What may happen and what to do is described in [Background saves by other plugins](known-limitations.md#background-saves-by-other-plugins).

## Recovery

| Symptom | Action |
|---|---|
| "Linked entries have been switched off" | Tools > Linked Entries, read the reason, turn them on again |
| A database already holds proxy copies | Same menu item. It offers only copies that are still as the plugin made them, and asks first. It moves them to the recycle bin. **If the database has no recycle bin group, they are deleted permanently after you confirm.** See below |
| Plugin causes trouble | Close KeePass and remove the DLL from `Plugins`. The database works normally |
| Database damaged | Restore your own backup. Take one before first use |

A database has no recycle bin group when the recycle bin is turned off, or when it is turned on but nothing has been moved to it yet. The confirmation question says whether the copies will be moved to the recycle bin or deleted permanently. Read it before you answer. Permanent deletion cannot be undone without a backup.
