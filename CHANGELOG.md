# Changelog

## 0.3.3 - 2026-12-29 (beta)

First public release. Earlier versions were development builds and were not published.

- Show one entry in several groups. In normal use the entry is stored once and is not duplicated. Another plugin that copies a linked row into the database can leave an extra entry without the password (see [Security and recovery](docs/security-and-recovery.md)).
- Linked rows in the normal entry list, marked with a blue link icon.
- A menu on each linked row, laid out like KeePass's entry menu: copy, URL, one-time code, attachments, Auto-Type, edit, go to original, remove.
- KeePass keyboard shortcuts keep working while a linked row is highlighted. Left Alt+A adds a reference.
- Handles recycled, restored and permanently deleted originals, locking, several open databases and synchronization.
- The plugin appears in KeePass as "Linked Entries".
