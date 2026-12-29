# Compatibility

| | |
|---|---|
| Supported | KeePass 2.62 on Windows. Older versions: KeePass itself refuses to load the DLL (checked with 2.61). A version that loads it but is not on the allow list: the plugin adds no references and says why |
| Menu icons and browser commands | Use internal KeePass members; if one is missing, the icon or command is left out |
| New KeePass version | Run all tests, then add it to `HostAdapter.Validated` |
| Databases | Standard KDBX. The first reference raises the file to KDBX 4.1. Without the plugin, references are simply invisible |
| Plugins using selection APIs or the database | Get no linked row from KeePass's selection or from the database, unless another component has copied one into the database |
| Plugins with a custom column | Receive masked proxy objects while rows are drawn, also while passwords are shown |
| Reference row drawing | Uses the list's custom-draw notifications. A plugin or theme that owner-draws the entry list is unsupported |
| Plugins changing the entry list itself | Unsupported |
| Third-party plugins, PLGX | None tested |
