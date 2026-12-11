# HEIC2JPG Converter

A **HEIC/HEIF → JPG** photo converter for Windows 10/11. A light Fluent-style window: drop your files, press "Convert", find the JPGs in a `JPG` subfolder next to the originals.

[Русская версия](README.md)

## Features

- **Drag & drop or "Choose files" button** — about 30 files at a time.
- **JPEG quality 90**, EXIF orientation is automatically baked into the pixels, extra metadata (EXIF/GPS) is stripped.
- **Output goes to a `JPG` subfolder** next to the source files. Name conflicts are overwritten.
- **Originals are moved to the Recycle Bin** (recoverable after a successful conversion).
- **The ✕ button minimizes to the tray** — the conversion keeps running.
- **"Convert to JPG" entry in File Explorer's right-click menu** for `.heic`/`.heif` files — silent conversion, no window.
- **Error log `error.log`** is created in the installation folder: application errors and per-file conversion errors land there.
- Installs **without administrator rights** (into your user profile), with a custom install location.

## Installation

1. Download `Heic2Jpg-Setup.exe` from the [Releases](../../releases) page.
2. Run the installer. On the second page you can **change the installation folder** (default: `C:\Users\<name>\AppData\Local\Programs\Heic2Jpg`).
3. Shortcuts are created on the **Desktop** and in the **Start menu** automatically.
4. Press "Run" at the end — or use the shortcut later.

The installer writes its own `install.log` into the installation folder: if something goes wrong, the reason is there.

> Portable version: `Heic2Jpg-portable.zip` — just unpack and run `Heic2Jpg.exe`, no installation (the Explorer context-menu entry is not registered).

## Usage

1. Open the converter window (the "HEIC2JPG Converter" shortcut).
2. Drag HEIC files onto the window (or use the "Choose files" button).
3. Press **"Convert"**. Progress is shown in the list; "Cancel" stops the batch.
4. Done — the JPGs are in the `JPG` subfolder next to the sources; the sources are in the Recycle Bin.

**Right-click a `.heic`/`.heif` file in Explorer → "Convert to JPG"** — instant silent conversion, no window opens.

**Closing with ✕** hides the app into the notification area (tray). To exit fully: right-click the tray icon → "Exit".

## Logs (troubleshooting)

| File | Location | What it records |
| --- | --- | --- |
| `install.log` | install folder | installer steps and errors |
| `error.log` | install folder | application errors and every conversion (date, file, reason) |

If a single file fails to convert, it is marked "Error" in the list while the full reason (with stack trace) goes to `error.log`. The remaining files are still processed.

## Building from source

### GitHub Actions (automatic)

1. Push this repository to GitHub.
2. On every push to `main`, Actions runs the tests and builds the app; the files appear under **Actions → latest run → Artifacts**.
3. To publish a release, create a tag:
   ```bash
   git tag v1.0.0
   git push origin v1.0.0
   ```
   Actions automatically creates a **Release** with `Heic2Jpg-Setup.exe` and `Heic2Jpg-portable.zip`.

### Locally (Windows)

You need the .NET SDK 10 and NSIS 3.x:

```powershell
dotnet test src/Heic2Jpg.Core.Tests
dotnet publish src/Heic2Jpg.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o work/publish
makensis installer/installer.nsi
```

## Uninstalling

"Settings → Apps", or run `Uninstall.exe` from the installation folder. Uninstall removes the shortcuts, the context-menu entry and the registry record; the `JPG` folders with your photos are not touched.

## Tech stack

- C# / .NET 10, WPF (Windows Presentation Foundation)
- [LibHeifSharp](https://github.com/libheif/LibHeifSharp) + libheif 1.20 — HEIC/HEIF decoding
- NSIS (Modern UI 2) — installer
- xUnit — 24 unit tests (EXIF parser, path planning, logger, pixel-level decode checks)

## License

MIT — see [LICENSE](LICENSE).
