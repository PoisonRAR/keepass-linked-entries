# Building

## Requirements

- Windows.
- Visual Studio 2022 Build Tools, or Visual Studio 2022, for the C# compiler.
- .NET Framework 4.8 targeting pack.
- The official portable KeePass 2.62 from [keepass.info](https://keepass.info/download.html), extracted to a folder of your choice. The ZIP used for this release has SHA-256 `49b008e4ca9e9db9cb22e1173ec0f7676235b5309d7b47213cf81010cd1bbeed`.

No packages are downloaded.

## Build and run the unit tests

In the repository folder:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -KeePassDir C:\path\to\KeePass-2.62
```

| Parameter | Meaning |
|---|---|
| `-KeePassDir` | The KeePass folder. Required. It is only read |
| `-Output` | Output folder. Default: `out` in the repository folder |
| `-Compiler` | Path to `csc.exe`, if it is not found |
| `-SkipTests` | Build without the unit tests |

The plugin is `out\KeePassLinkedEntries.dll`. The script installs nothing. To try the plugin, copy the DLL into the `Plugins` folder of a test copy of KeePass.

The unit tests are compiled together with the plugin's source files, so they test the source code, not the built DLL. They create a database with made-up entries in `out\unit`.

## Reproducing a release

The build is deterministic. With the same source files, KeePass 2.62 and compiler version, the DLL has the same SHA-256. The 0.3.3 release was built with C# compiler 4.14.0. A different compiler version can give a different, equally valid DLL.
