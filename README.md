# Linked Entries for KeePass

A KeePass 2 plugin that shows one entry in several groups. In normal use the entry is stored once and is not copied: the other groups show a linked row that leads back to it. Another plugin can still copy a linked row into the database, which leaves an extra entry without the password (see [Security](#security)).

![A group with two linked entries](docs/images/reference-list.png)

![Adding references and using one](docs/images/demo.gif)

## Beta

This is the first public beta, version 0.3.3. It has been tested on one KeePass version on one Windows version, and some things are untested (see [Known limitations](docs/known-limitations.md)). **Back up your database before you use it.**

## Features

- Add one or several entries to one or several groups.
- Linked rows appear in the normal KeePass entry list. There is no separate window.
- Every command on a linked row acts on the original entry, so there is one password to maintain.
- References are stored inside the encrypted database and hold no password.
- Removing a reference never changes the original.

## Example

You keep a server account where the server belongs, and also want it next to the web tool you use to manage that server:

```text
Servers
└── Server01          the entry "Server01 admin" is stored here
Services
└── Portainer         a linked row "Server01 admin" appears here
```

1. In **Servers → Server01**, create the entry, for example with the title `Server01 admin`.
2. Right-click it, choose **Add Reference…** and tick **Services → Portainer**.
3. **Services → Portainer** now shows `Server01 admin` with a blue link icon. Copy, Auto-Type and Edit there use the entry in **Servers → Server01**.

When you change the password, you change it once. Both groups use the new one.

A linked row has the same title as its original, so name the entry so that you recognize it in both places.

## Supported versions and platforms

| | |
|---|---|
| KeePass | 2.62 only. Older versions refuse to load the plugin. On a newer version the plugin says that the version is not validated and adds no references |
| Windows | Tested on Windows 11. Other Windows versions are untested |
| Linux (Mono) | Not supported |
| macOS | Not supported |
| KeePassXC | **KeePassXC cannot load this KeePass 2 plugin.** It shows no linked rows |
| Other KeePass-compatible apps | Do not run this plugin and show no linked rows |

Whether KeePassXC or other apps keep the reference data when they save a database is untested.

## Install

1. Download `KeePassLinkedEntries.dll` from the release page. You can compare it with the published SHA-256:

   ```powershell
   Get-FileHash .\KeePassLinkedEntries.dll -Algorithm SHA256
   ```

2. Close KeePass and copy the DLL into the `Plugins` folder of your KeePass folder. The DLL is not code-signed.
3. If Windows marked the download as blocked, right-click the DLL, open **Properties**, tick **Unblock** and choose **OK**.
4. Start KeePass. **Tools > Linked Entries** shows whether the plugin is on.

To uninstall, close KeePass and delete the DLL. The database keeps working; the linked rows are no longer shown.

## Use

1. Select one or more entries, then right-click > **Add Reference…**, or press **left Alt+A** with the entry list focused. Tick the destination groups.

   ![Choosing the destination groups](docs/images/add-reference.png)

2. A linked row appears in each destination group, with a blue link icon and the same title as the original.
3. Click a linked row to highlight it. Right-click it for its menu. Double-click or Enter edits the original.

   ![The menu of a linked row](docs/images/reference-menu.png)

4. **Remove Reference**, or the Delete key, removes only the linked row.

## Reference behavior

- A linked row is highlighted on its own. It cannot be part of a multiple selection, and KeePass's toolbar, Entry menu and details panel show nothing for it.
- Ctrl+H and Ctrl+J show and hide the password and user name as for any entry.
- When the original is in the recycle bin, its references are hidden. Restoring it brings them back.
- When the original is permanently deleted, its references are gone.
- References never point into another database.
- Search results show originals only.

## Keyboard shortcuts while a linked row is highlighted

### Act on the original entry

| Shortcut | What it does |
|---|---|
| Ctrl+C | Copies the password of the original entry |
| Ctrl+Insert | Copies the password of the original entry |
| Ctrl+B | Copies the user name of the original entry |
| Ctrl+U | Opens the URL of the original entry |
| Ctrl+Shift+U | Copies the URL of the original entry |
| Ctrl+V | Performs Auto-Type with the original entry |
| Ctrl+T | Copies the time-based one-time code of the original entry |
| Ctrl+Shift+T | Shows the time-based one-time code of the original entry |
| Alt+A (left Alt key) | Adds a reference to the original entry in other groups |
| Enter | Opens the original entry in the entry editor |
| F2 | Opens the original entry in the entry editor |

### Act on the linked row

| Shortcut | What it does |
|---|---|
| Delete | Removes the reference. The original entry is not changed |
| Menu key | Opens the menu of the linked row |
| Shift+F10 | Opens the menu of the linked row |
| Esc | Removes the highlight |
| Up arrow | Moves to the row above |
| Down arrow | Moves to the row below |

### Remove the highlight, then work as usual in KeePass

| Shortcut | What it does |
|---|---|
| Ctrl+A | Selects all entries. Linked rows are not selected |
| Ctrl+E | Moves to the quick search box |
| Home | Moves in the entry list |
| End | Moves in the entry list |
| Page Up | Moves in the entry list |
| Page Down | Moves in the entry list |
| Tab | Moves the focus |

### Work as usual in KeePass

| Shortcut | What it does |
|---|---|
| Ctrl+S | Saves the database |
| Ctrl+L | Locks the database |
| Ctrl+N | Creates a new database |
| Ctrl+O | Opens a database file |
| Ctrl+Shift+O | Opens a database from a URL |
| Ctrl+W | Closes the database |
| Ctrl+Q | Exits KeePass |
| Ctrl+R | Synchronizes with a file |
| Ctrl+Shift+R | Synchronizes with a URL |
| Ctrl+F | Opens Find |
| Ctrl+Shift+F | Opens Find in the selected group |
| F3 | Opens Find |
| Ctrl+P | Opens printing |
| Ctrl+Shift+P | Opens printing for the selected group |
| Ctrl+I | Adds a new entry |
| Insert | Adds a new entry |
| Ctrl+H | Shows or hides passwords |
| Ctrl+J | Shows or hides user names |
| Ctrl+Tab | Switches to another database tab |
| Ctrl+Multiply (numeric keypad) | Expands the group |
| Ctrl+Divide (numeric keypad) | Collapses the group |
| F1 | Opens the KeePass help |
| F10 | Goes to the menu bar |
| Alt, alone or with a letter | Uses the menus |

Other keys do nothing while a linked row is highlighted.

## Security

- A reference is a pair of IDs (group and entry) in the database's custom data. No password is stored a second time.
- A linked row is a temporary object in memory with masked protected values. It is not part of the database. If another component copies one into the database, the plugin removes the copy before saves made on KeePass's main thread.
- The plugin changes no KeePass code at run time and has no network code of its own.
- It relies on some internal and undocumented parts of KeePass, which is why it accepts only validated versions.
- There is a residual risk with other plugins that copy list rows into a database. A save that another plugin runs on a background thread, or writes with its own code, can put such a copy into the file. See [Background saves by other plugins](docs/known-limitations.md#background-saves-by-other-plugins).

Details and recovery steps: [Security and recovery](docs/security-and-recovery.md). The design: [Architecture](docs/architecture.md). The plugin has not had an independent security review.

## Report a bug

Open an issue at [github.com/PoisonRAR/keepass-linked-entries](https://github.com/PoisonRAR/keepass-linked-entries/issues). Include the plugin, KeePass and Windows versions, the steps, and what you expected.

**Never attach a database, a key file, a password or a screenshot that shows one.** Reproduce the problem with a new test database and made-up entries.

## Build

See [Building](docs/building.md).

## License

Copyright © 2026 PoisonRAR

This program is free software; you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation; either version 2 of the License, or (at your option) any later version.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See [LICENSE](LICENSE) for the full text. The source of each release is in this repository under the tag of the same version.

The link icon is from [Lucide](https://lucide.dev/icons/link). Its ISC and MIT notices are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). The license and the notices are also embedded in the DLL.

KeePass is by Dominik Reichl. This plugin is an independent project and is not part of KeePass.
