# HEIC2JPG Converter

[![Build](https://github.com/Andrew0409git/HEICtoJPG/actions/workflows/build.yml/badge.svg)](https://github.com/Andrew0409git/HEICtoJPG/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

A **HEIC/HEIF → JPG** photo converter for Windows 10/11. A light Fluent-style window: drop your files, press "Convert", find the JPGs in a `JPG` subfolder next to the originals.

[Русская версия](README.md)

## Features

- **Drag & drop or the "Choose files" button** — add multiple files in one batch.
- **JPEG quality 90**, EXIF orientation is automatically baked into the pixels, extra metadata (EXIF/GPS) is stripped.
- **Output goes to a `JPG` subfolder** next to the source files. If a name already exists, a numbered suffix such as `(1)` or `(2)` is added. Existing JPG files are never overwritten.
- **Originals are moved to the Recycle Bin** (recoverable after a successful conversion).
- **Russian and English interface** — choose the language in the app window.
- **The ✕ button minimizes to the tray** — the conversion keeps running.
- **"Convert to JPG" entry in File Explorer's right-click menu** for `.heic`/`.heif` files — silent conversion, no window.
- **Error log `error.log`** is created in `%LOCALAPPDATA%\HEIC2JPG`, including application and conversion errors.
- Installs to `C:\Program Files\Heic2Jpg` and requests administrator permission; the location can be changed.

## Installation

1. Download `Heic2Jpg-Setup.exe` from the [Releases](../../releases) page.
2. Run the installer and approve the administrator prompt. On the first screen you can **change the installation folder** (default: `C:\Program Files\Heic2Jpg`).
3. Shortcuts are created on the **Desktop** and in the **Start menu** automatically.
4. After setup, launch the app from the Start menu or Desktop shortcut. This starts it without elevation, which is needed for dragging files from Explorer.

The installer writes `install.log` into the installation folder; the app log is `%LOCALAPPDATA%\HEIC2JPG\error.log`.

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
| `error.log` | `%LOCALAPPDATA%\HEIC2JPG` | application errors and every conversion (date, file, reason) |

If a single file fails to convert, it is marked "Error" in the list while the full reason (with stack trace) goes to `error.log`. The remaining files are still processed.

## Building from source

### GitHub Actions — automatic on every push

Nothing to install on your computer: GitHub sets up .NET 10 and NSIS itself.

1. After changing files, open the repository in **GitHub Desktop**, type a short summary in the "Summary" field, press **"Commit to main"**, then **"Push origin"**.
2. Open the repository on the website → the **Actions** tab: you can watch the tests (25) and the build run. A green check means success; a red X means open that run to see which step failed.
3. The files are under **Actions → latest successful run → Artifacts**: `Heic2Jpg-Setup` (installer) and `Heic2Jpg-portable` (zip), each downloadable with the arrow button.

> Action artifacts expire in 90 days and require a GitHub login to download. For permanent public links, publish a release (below).

### Release with the installer (once per version)

To make the app appear under **Releases** with direct public links:

**Option 1 — right on the GitHub website (easiest):**

1. Open the **Actions** tab → pick **Build** in the left list → click the **Run workflow** button on the right.
2. Enter a version number in the field, e.g. `v1.2.0`, make sure the `main` branch is selected, and click the green **Run workflow** button.
3. Actions builds the installer and **creates the Release** `v1.2.0` automatically with `Heic2Jpg-Setup.exe` and `Heic2Jpg-portable.zip` — see the **Releases** section of the repository. Build progress is visible in the Actions tab.
4. Public link to share: `https://github.com/Andrew0409git/HEICtoJPG/releases`

Bump the version each time: v1.2.0, v1.3.0… If a release with that number already exists, its files are simply updated.

**Option 2 — via the terminal (for those who prefer it):**

1. Open a terminal (PowerShell) in the repository folder and run:
   ```powershell
   git tag v1.2.0
   git push origin v1.2.0
   ```
   (In GitHub Desktop: **Repository → Open in Command Prompt**, then the same two commands.)
2. Actions builds the installer and **creates the Release** `v1.2.0` automatically with `Heic2Jpg-Setup.exe` and `Heic2Jpg-portable.zip`.

### Local build on Windows (optional)

To build the exe yourself, without GitHub:

1. Install the [.NET SDK 10](https://dotnet.microsoft.com/download) and [NSIS 3.x](https://nsis.sourceforge.io) (tick "Add NSIS to PATH" during NSIS setup).
2. From the repository folder run:
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\build_windows.ps1
   ```
3. The script runs the tests and produces the installer and the portable zip in `download\Heic2Jpg`.

The `scripts/build_windows.ps1` script is intended for Windows. GitHub Actions builds and tests the project on a Windows runner.

## Uninstalling

"Settings → Apps", or run `Uninstall.exe` from the installation folder. Uninstall removes the shortcuts, the context-menu entry and the registry record; the `JPG` folders with your photos are not touched.

## Tech stack

- C# / .NET 10, WPF (Windows Presentation Foundation)
- [LibHeifSharp](https://github.com/libheif/LibHeifSharp) + libheif 1.20 — HEIC/HEIF decoding
- NSIS (Modern UI 2) — installer
- xUnit — 25 unit tests (EXIF parser, path planning, logger, pixel-level decode checks)

## License

MIT — see [LICENSE](LICENSE).
