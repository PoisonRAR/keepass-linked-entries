# Architecture

References are records in the database. The linked rows are temporary proxy objects that the plugin never adds to a group. Another component can still copy one into a group (see [Security and recovery](security-and-recovery.md)).

| File in `src/KeePassLinkedEntries` | Responsibility | KeePass internals |
|---|---|---|
| `Core/LinkStore.cs` | Reference keys, targets, tombstones | None |
| `Core/LinkProxy.cs` | Proxy rows and their identity | None |
| `Core/LeakGuard.cs` | Detecting, removing and recovering leaked proxies | None |
| `Host/HostAdapter.cs` | Version allow list and the two internal members | `m_lvEntries`, `MainForm.m_pgEntrySource` |
| `Host/RowGuard.cs` | Unselectable rows, mouse, keys | Win32 list notifications |
| `Host/LinkedList.cs` | Building and decorating the list | `UpdateUI` with a virtual group |
| `Host/RowPainter.cs` | Link icon and shown passwords | `NM_CUSTOMDRAW` of the list |
| `Core/Reveal.cs` | Which password, if any, a row may show | None |
| `UI/LinkIcon.cs` | Drawing the Lucide path data | None |
| `UI/ReferenceMenu.cs` | The reference menu, built to match KeePass's entry menu | Public `MainForm.MainMenu` item names |
| `Host/KeePassInternals.cs` | Menu images and the installed browser list; a missing member only hides what needs it | `Properties.Resources`, `FileIcons`, `OpenWithMenu` list, `SprEncoding.EncodeForCommandLine`, internal `WinUtil.OpenUrl` |
| `UI/DestinationForm.cs` | Destination picker | None |
| `LinkController.cs` | Events, commands, fail-closed state | Public, undocumented APIs |

Commands never act on a proxy or on KeePass's selection. Each one resolves the active reference again (`Reveal.Original`: same database, link still present, destination and original present and not recycled). KeePass's own handlers for Other Data and Attachments are not reused because they act on the selection; the plugin calls the same public functions (`WinUtil.OpenEntryUrl`, `ClipboardUtil`, `BinaryDataUtil.Open`, `EntryUtil.SaveEntryAttachments`) with the original.

Data: `PwDatabase.CustomData`, `KPLE.1.R.<groupUuid>.<entryUuid>` = `1` present or `0` removed. Proxy marker: `PwEntry.CustomData["KPLE.Proxy"]`.
