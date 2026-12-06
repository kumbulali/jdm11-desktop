# JDM11 Desktop (`JDM11Control.exe`)

Standalone, 100% offline, single-file portable Windows desktop configurator for the **JamesDonkey JDM11** wireless/wired gaming mouse.

Built as a pure native `.NET Framework 4.x` WinForms application communicating directly over **Windows Native HID** (`hid.dll`, `setupapi.dll`, `kernel32.dll`) — **zero browser, Chromium, WebView2, or WebHID dependency**.

## Features
- **Native USB & 2.4G HID Support:** Auto-detects JDM11 wired (`VID 0xA8A4`) and 2.4G dongle (`VID 0xA8A5`) on vendor interface `UsagePage 0xFF01 / Usage 0x0010` with hot-plug support (`WM_DEVICECHANGE`).
- **Key Remapping:** Configure the programmable buttons (Right, Middle, Backward, Forward, DPI; Left button locked) with Mouse functions, Keyboard shortcuts + modifiers, Multimedia/System commands, or Macros.
- **DPI Stages:** 1–6 active stages, `200–24,000 DPI` (step `50`), active stage indicator, and locally saved stage colors.
- **Performance:** Polling rate (`125 / 250 / 500 / 1000 Hz` in 2.4G mode, `1000 Hz` in wired mode) and scroll wheel direction (`Forward` / `Reverse`).
- **Macro Editor:** Create/rename/delete up to 32 macros, choose firmware loop modes (`Once`, `Cycle while holding`, `Loop until another key`, `Loop until same key`), record keyboard/mouse events inside the app window or add steps manually, and upload to onboard mouse memory.
- **Portable Profiles & Localization:** Stores profiles and macros in `jdm11_data.json` next to `JDM11Control.exe` (falls back to `%AppData%\JDM11Control\jdm11_data.json` if read-only), with JSON import/export, Turkish/English UI, and factory reset.

- **Background Tray Service & Single Instance:** Minimizes to the system tray with the **JD** icon when closed (`X`), monitors hot-plug & live battery/DPI in the background, supports `--minimized` Windows startup auto-run, and brings the existing window forward on relaunch.
- **Native Windows Setup (`JDM11ControlSetup.exe`):** Installs under `C:\Program Files\JDM11Control\`, offers optional Desktop and Start Menu shortcuts, configures Windows startup, and registers a full uninstaller in Windows Apps & Features.

## Quick Start
### Option 1: Windows Installer (Recommended)
1. Run `dist\JDM11ControlSetup.exe` (prompts for Administrator permission to install under `Program Files`).
2. Choose whether to create a **Desktop JD shortcut**, Start Menu shortcut, and **Start with Windows in background tray**.

### Option 2: Portable
1. Run `dist\JDM11Control.exe` directly on Windows 10 / 11 (no installation required).

## Build from Source
Requires only built-in Windows PowerShell and `.NET Framework 4.x` (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`):

```powershell
# Run unit tests
powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests

# Build dist\JDM11Control.exe and dist\JDM11ControlSetup.exe
powershell -ExecutionPolicy Bypass -File build.ps1
```

## License
Licensed under the [MIT License](LICENSE).
