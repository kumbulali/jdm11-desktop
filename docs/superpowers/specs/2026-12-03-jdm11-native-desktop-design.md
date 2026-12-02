# JamesDonkey JDM11 Native Windows Desktop Application — Design Specification

**Date:** 2026-12-03
**Target Directory:** `C:\Users\aliku\.gemini\antigravity\scratch\jdm11-desktop`
**Output Artifact:** Single portable executable `JDM11Control.exe`

---

## 1. Intent and Why

The JamesDonkey JDM11 mouse currently relies on a web-based configurator (`https://jdm11.yjx2012.com/detail?productName=JDM11`) that communicates with the hardware via Chromium's WebHID API (`navigator.hid`). If the website or CDN (`cdn.yjx2012.com`) goes offline, the user loses the ability to configure their mouse.

This project builds a **100% offline, standalone, single-file portable Windows desktop application (`JDM11Control.exe`)** with **zero browser, WebView, or WebHID dependency**. It communicates directly with the JDM11 mouse (both wired USB and 2.4G wireless receiver) using native Windows HID APIs and reproduces the configurator's hardware capabilities in a fast, lightweight native Windows UI.

---

## 2. Goals, Non-Goals, and Anti-Goals

### Goals
- **Pure Native Windows App & Native HID:** Built with WinForms on .NET Framework 4.x (compiled via Windows' built-in `csc.exe` into a single standalone `.exe`, ~200–500 KB) using P/Invoke against `hid.dll`, `setupapi.dll`, and `kernel32.dll`.
- **Zero External Dependencies / Portable:** Runs from any folder on Windows 10/11 without installing .NET SDKs, WebView2, Node.js, or external DLLs. Local profiles and macros are stored in `jdm11_data.json` adjacent to the `.exe` (with `%AppData%\JDM11Control\jdm11_data.json` fallback if the directory is read-only).
- **Hardware-Exact Protocol Parity:** Implements the exact binary HID packet formats, checksums, command queue serialization, and VID/PID/Usage filtering extracted from the official web configurator.
- **Complete Feature Coverage for JDM11:**
  - Auto-detection & hot-plug support (`WM_DEVICECHANGE`) for Wired USB and 2.4G Dongle modes.
  - Connection mode, firmware version (`mouse` / `dongle`), and live battery level + charging status display.
  - **Key Remapping** (6 programmable buttons: Left [locked], Right, Middle, Backward, Forward, DPI; mouse functions, keyboard keys + modifiers, multimedia/system commands, macro binding, disable).
  - **DPI Settings** (1–6 active stages, 200–24,000 DPI in 50-DPI increments, active stage selection, custom per-stage color).
  - **Performance Settings** (Polling rate: 125/250/500/1000 Hz in 2.4G mode, fixed 1000 Hz in wired mode; Scroll wheel direction: Forward/Reverse).
  - **Macro Editor** (Create/rename/delete macros, live keyboard & mouse recording or manual action insertion, configurable delays, loop modes, upload to onboard memory via chunked macro write + commit).
  - **Profiles & Factory Reset** (Create/switch/rename/delete/import/export JSON profiles; factory reset command sequence).
  - **Turkish & English UI** (defaulting to Turkish, switchable in-app).

### Non-Goals
- **Online Firmware Updates (OTA):** Firmware `.bin` downloading from remote servers is intentionally excluded because this is an offline preservation tool. Firmware versions are read and displayed offline.
- **Multi-brand / Other Mouse Models:** Scoped specifically to the JamesDonkey JDM11 protocol and layout (`mouse_info_mouseproduct`).
- **Background Tray Daemon Requirement:** Hardware settings are written to onboard mouse memory; the app does not need to stay open in the background after saving.

### Anti-Goals
- No Chromium, Electron, Edge, or WebView2 runtime usage.
- No speculative/unverified HID commands outside the protocol observed in the official web client (e.g., do not expose hidden/untested registers that could misconfigure the sensor or MCU).
- No multi-DLL folder distribution — the build output must be a single portable `.exe`.

---

## 3. Constraints

- **Available Toolchain:** Windows `.NET Framework 4.x` (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) is available out-of-the-box; `.NET 8 SDK` is **not** installed. Therefore, the application targets `.NET Framework 4.x` (C# 5 language features supported by the built-in `csc.exe`) with WinForms (`System.Windows.Forms.dll`, `System.Drawing.dll`) and `System.Web.Extensions.dll` (`JavaScriptSerializer` for zero-dependency JSON serialization).
- **USB / HID Interface Exclusivity:** The JDM11 exposes multiple HID collections. Only the vendor-defined control collection (`UsagePage = 0xFF01`, `Usage = 0x0010`) accepts configuration reports; standard mouse movement/click HID collections must never be opened exclusively.
- **Report Sizing:** Windows `WriteFile` / `ReadFile` on HID handles requires exact report byte lengths matching the device's `HIDP_CAPS.OutputReportByteLength` / `InputReportByteLength` (65 bytes: 1-byte Report ID `0x00` + 64-byte payload).

---

## 4. Approaches Considered

| Approach | Summary | Trade-offs | Decision |
|---|---|---|---|
| **1. Electron Portable `.exe`** | Bundle static web app + Chromium + Node (`navigator.hid`). | 1:1 UI, ~100 MB size, still relies on WebHID. | Rejected (too heavy, not native HID) |
| **2. WebView2 + Native HID Bridge** | Embed static web UI in Windows WebView2 and intercept `navigator.hid` to C# `hid.dll`. | 1:1 UI + native HID, ~2–5 MB, but still depends on WebView2 browser engine. | Rejected by user |
| **3. Pure Native WinForms + Native Windows HID (Selected)** | Pure C# WinForms dark-mode desktop UI + P/Invoke `hid.dll` / `setupapi.dll` / `kernel32.dll`, compiled via built-in `csc.exe`. | Zero web/browser runtime, ~300 KB single `.exe`, fastest startup; UI is custom-built natively rather than web-cloned, and protocol logic is ported to C#. | **Selected** |

---

## 5. Architecture & Technical Design

### 5.1 Project Structure & Source Assets
- **Inspected Reference Bundles:** Located during research in conversation scratch (`C:\Users\aliku\.gemini\antigravity\brain\7b5bf3f7-41bc-4f62-a948-936c36ea5a36\scratch\inspect\`: `217.js`, `detail.js`, `524.js`, `124.js`, `181.js`). The `4827` (`keys.json`) and `524` (`mouse_info_mouseproduct.json`) tables are extracted directly from these inspected files into `Jdm11Constants.cs`.
- **Visual Asset:** `assets/mouse.png` will be downloaded from `https://cdn.yjx2012.com/jdm11/products/mouse.png` during implementation and embedded into `JDM11Control.exe` via `/resource:assets\mouse.png,JDM11Control.mouse.png`.

```text
jdm11-desktop/
  docs/superpowers/specs/2026-12-03-jdm11-native-desktop-design.md
  assets/
    mouse.png                  # Embedded resource for mouse visual & button callouts
  src/
    Program.cs                 # Entry point, DPI awareness, unhandled exception guard
    Hid/
      NativeMethods.cs         # P/Invoke declarations (hid.dll, setupapi.dll, kernel32.dll, user32.dll)
      HidDevice.cs             # Device discovery, handle open (async overlapped), read/write loop, hot-plug
    Protocol/
      Jdm11Constants.cs        # VID/PID/Usage filters, DefaultProfile, keycode tables (Mouse, Keyboard, Media, System)
      Jdm11Models.cs           # MouseConfig, MouseKeyMapping, MacroDef, MacroAction, Profile, BatteryStatus
      Jdm11Client.cs           # Serialized command queue & binary packet encode/decode
    Storage/
      ProfileStore.cs          # Portable JSON persistence (jdm11_data.json) + Import/Export
      Localization.cs          # TR / EN string dictionary
    UI/
      Theme.cs                 # Dark theme palette (#13111C bg, #211A31 cards, #FF5019 accent) & helper controls
      MainForm.cs              # Top status bar, navigation tabs, WM_DEVICECHANGE listener
      KeyMappingPanel.cs       # 6-button visual selector + target assignment tabs (Mouse/Keyboard/Media/Macro)
      DpiPanel.cs              # Stage count (1-6), active stage, 200-24000 DPI sliders/inputs, stage colors
      PerformancePanel.cs      # Polling rate (125/250/500/1000 Hz) & scroll direction (Forward/Reverse)
      MacroPanel.cs            # Macro list, step table, live keyboard/mouse recorder, loop mode, device upload
      DevicePanel.cs           # Device info, firmware versions, profile management, factory reset
  tests/
    ProtocolTests.cs           # Self-contained console test runner verifying packet encoding/decoding & checksums
  build.ps1                    # Compiles src/*.cs + embedded mouse.png via csc.exe into dist/JDM11Control.exe
```

### 5.2 Native Windows HID Transport (`HidDevice.cs`)
1. **Discovery (`SetupDiGetClassDevs` + `HidD_GetHidGuid`):**
   - Enumerates active HID device interfaces (`DIGCF_PRESENT | DIGCF_DEVICEINTERFACE`).
   - Opens each candidate path with `CreateFile(..., GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, ..., FILE_FLAG_OVERLAPPED)` (or read/query mode first for attributes).
   - Reads `HIDD_ATTRIBUTES` (`VendorID`, `ProductID`) and `HIDP_CAPS` (`UsagePage`, `Usage`, `InputReportByteLength`, `OutputReportByteLength`).
   - **Match filter:** `UsagePage == 0xFF01` (`65281`) and `Usage == 0x0010` (`16`) AND (`(VID == 0xA8A4 && PID == 0x2255)` [Wired] OR `(VID == 0xA8A5 && PID == 0x2255)` [2.4G Dongle] OR `VID == 0x3837` [fallback vendor match]).
   - If multiple matching devices exist, Wired (`0xA8A4`) is prioritized or selectable in the header dropdown.
2. **Async Overlapped Read Loop & Command Queue:**
   - A dedicated background reader thread issues overlapped `ReadFile` on the opened handle for 65-byte input reports.
   - Incoming reports are inspected:
     - **Unsolicited notifications:**
       - `o[0] == 0xAA && o[1] == 0xFA && o[8] == 0x10`: Live DPI index (`o[9] - 1`) & Report rate (`o[10] - 1`) change from mouse hardware button.
       - `o[0] == 0xAA && o[1] == 0xFA && o[8] == 0x11`: Light indicator event (`o[9]`).
       - `o[0] == 0xAA && o[1] == 0x30`: Battery level (`o[8]` %, `o[9]` charge flag).
       - `o[0] == 0xAA && o[1] == 0xED`: Wireless mouse wake/sleep connection status (`o[8]`).
     - **Command responses:** Delivered to the currently awaiting command in the serialized queue (`SemaphoreSlim(1, 1)` + `BlockingCollection` / `TaskCompletionSource`), with a 500 ms read timeout matching the official driver.
   - Outgoing commands pad/copy into a fixed 65-byte buffer (`[0] = reportId`, `[1..64]` payload) and send via overlapped `WriteFile` (using `payload[0]` as Report ID, matching WebHID's `sendReport(e[0], e.slice(1))`).
   - **Command ACK / Read Semantics:** Every `SendCommand` is serialized through the queue: it writes the 65-byte report and awaits the next 65-byte input report with a **500 ms timeout** (returning an empty/timeout result cleanly if no `0xAA` response is sent, matching `217.js`'s `Promise.race` 500 ms read behavior). Write-only commands that do not emit an `0xAA` reply complete after the 500 ms window without error.
   - **Hot-plug:** `MainForm` overrides `WndProc` to handle `WM_DEVICECHANGE` (`DBT_DEVNODES_CHANGED` = `0x0007`), debouncing 300 ms and re-scanning HID devices.

### 5.3 JDM11 Binary Protocol & Sync Policy (`Jdm11Client.cs`)
- **Device-Connect Sync Policy:** Hardware onboard memory is the source of truth on connect. `Connect()` sequentially queries `GetConnectStatus()`, `GetMouseInfo()`, `GetMouseKeys()`, and `GetMouseConfigInfo()` without gating on `mouse_status` (any timed-out read in 2.4G sleep mode is tolerated cleanly and retried when `0xAA 0xED` wake notification arrives). Retrieved settings populate the UI and update the active local profile; `DefaultProfile` values are used only as fallback when hardware returns uninitialized key slots (`type == 0 || 255`) or invalid DPI bytes (`all 0x00` or `all 0xFF`).
- **DPI Colors:** Per `detail.js` and `524.js`, DPI stage colors (`#0000ff`, `#00ff00`, `#ff0000`, `#ffff00`, `#800080`, `#ffffff` defaults) are **UI-only** and are not stored in `SetMouseConfigData` bytes `[26..48]` (those bytes remain `0`). Custom stage colors selected by the user are persisted locally in `jdm11_data.json`.
- **Untouched MCU Field Defaults (`524.js` `DefaultProfile.defaultConfig`):**
  - `light_mode = 0`, `report_rate = 3` (1000 Hz), `dpi_index = 1`, `dpi_count = 6`, `dpi1..6 = [800, 1600, 3600, 6400, 9600, 12000]`, `scroll_flag = 0`, `lod_value = 1`, `sensor_flag = 0`, `key_respond = 8`, `sleep_light = 10`, `highspeed_mode = 0`, `wakeup_flag = 0`, `move_light_flag = 0`.
  - When reading hardware config via `GetMouseConfigInfo`, all fields are preserved on write (`SetMouseConfigData`) via read-modify-write.
- **Key-Mapping 4-Byte Tuples `(type, code1, code2, code3)` (`217.js` module `4827`):**
  - `type = 32` (`0x20`): Standard mouse button (`code1`: `1`=Left, `2`=Right, `4`=Middle, `8`=Backward, `16`=Forward, `0`=Disable; `code2=0, code3=0`).
  - `type = 33` (`0x21`): Mouse special (`code1=56, code2=1`=Scroll Up; `code1=56, code2=255`=Scroll Down; `code1=85, code2=0`=DPI Loop+; `code1=170, code2=0`=DPI-; `code1=97, code2=0`=FireKey).
  - `type = 16` (`0x10`): Keyboard key / shortcut (`code1` = modifier bitmask: `1=LCtrl, 2=LShift, 4=LAlt, 8=LWin`; `code2` = HID Keyboard Usage ID from `3954`; `code3=0`).
  - `type = 48` (`0x30`): Multimedia / Consumer Control (`code1` = HID Consumer Usage low byte e.g. `233=Vol+, 234=Vol-, 226=Mute, 205=Play/Pause`; `code2, code3` from `4827` table).
  - `type = 112` (`0x70`): Assigned Macro (`code1` = macro index `0..31`, `code2` = cycle count `1..255`, `code3` = macro loop type).
- **Default 10-Slot Key Table (`SetMouseKeys` / `ResetAllMouseKeys` offsets `9..48`):**
  `[32,1,0,0]`, `[32,2,0,0]`, `[32,4,0,0]`, `[32,8,0,0]`, `[32,16,0,0]`, `[33,85,0,0]`, `[33,56,1,0]`, `[33,56,255,0]`, `[33,170,0,0]`, `[33,97,0,0]`. Slots `0..5` are overwritten with the 6 configured buttons on `SetMouseKeys`.

All commands use 65-byte buffers (`byte[65]`, index `0` is Report ID `0x00` unless noted):

- **GetMouseInfo:** `[0]=0, [1]=0x55, [2]=0x52, [3]=0x01, [5]=0x1A` -> response `[0]==0xAA && [1]==0x52`, ASCII name in `resp[9..31]` when `resp[8] != 0`.
- **GetVersionInfo (Mouse):** `[0]=0, [1]=0x55, [2]=0x03` -> ASCII digit bytes at `[23], [24], [25]` formatted as `a.b.c`.
- **GetDongleVersion (2.4G):** `[0]=0, [1]=0x55, [2]=0x04` -> ASCII digit bytes at `[32], [34], [36]` formatted as `a.b.c`.
- **GetConnectStatus:** `[0]=0, [1]=0x55, [2]=0xED, [3]=0x01` -> status byte at `resp[8]`.
- **GetBatteryInfo:** `[0]=0, [1]=0x55, [2]=0x30, [3]=0x01, [4]=0x0B, [5]=0x2E, [6]=0x01, [7]=0x01, [8]=0x01` -> fulfilled by `AA 30` listener (`battery = resp[8]`, `charge_flag = resp[9]`).
- **GetMouseConfigInfo:** `[0]=0, [1]=0x55, [2]=0x0E, [3]=0x01, [4]=0x0B, [5]=0x30`:
  - If bytes `[13..15]` are all `0x00` or all `0xFF`, returns JDM11 default config.
  - Otherwise parses:
    - `light_mode = resp[9]`
    - `report_rate = resp[10] - 1` (`0=125Hz, 1=250Hz, 2=500Hz, 3=1000Hz`)
    - `dpi_count = resp[11]` (`1..6`), `dpi_index = Math.Max(0, resp[12] - 1)`
    - `dpi1..dpi6` at `[13..24]` as little-endian `uint16` (`lo | (hi << 8)`), clamped to `[50, 50000]` (UI enforces `200..24000`, step `50`).
    - `scroll_flag = resp[48]` (`0=Forward, 1=Reverse`)
    - `lod_value = resp[49]`, `sensor_flag = resp[50]`, `key_respond = resp[51]`, `sleep_light = resp[52]`, `highspeed_mode = resp[53]`, `wakeup_flag = (resp[54] >> 4) & 0x0F`, `move_light_flag = resp[54] & 0x0F` (preserved on read-modify-write so untouched hardware fields are never clobbered).
- **SetMouseConfigData:** `[0]=0, [1]=0x55, [2]=0x0F, [3]=0xAE, [4]=0x0A, [5]=0x2F, [6]=0x01, [7]=0x01, [8]=0x01, [9]=0x00`:
  - `[10]=light_mode`, `[11]=report_rate+1`, `[12]=dpi_count`, `[13]=dpi_index+1`, `[14..25]` LE uint16 DPI1..6, `[49]=scroll_flag`, `[50]=lod_value`, `[51]=sensor_flag`, `[52]=key_respond`, `[53]=sleep_light`, `[54]=highspeed_mode`, `[55]=(wakeup_flag << 4) | move_light_flag`.
- **GetMouseKeys:** `[0]=0, [1]=0x55, [2]=0x08, [3]=0x01, [4]=0x0B, [5]=0x2C`:
  - Response `[0]==0xAA && [1]==0x08`: 6 buttons starting at offset `8`, 4 bytes each: `(type, code1, code2, code3)`.
- **SetMouseKeys / ResetAllMouseKeys:**
  - 64-byte payload (padded to 65-byte report) starting with `[0]=0, [1]=0x55, [2]=0x09, [3]=0xA5, [4]=0x22, [5]=0x2C, [6]=0, [7]=0, [8]=0`, followed by default 10-slot table at offsets `9..48`, with slots `0..5` populated from the 6 button mappings (`4 * i + 9`).
- **SetMacro(macroList):**
  - Uploads the **entire local macro bank** (up to **32 macros** max, matching `detail.js`'s `macroList.length >= 32` limit and 64-byte header = 32 x 2-byte pointers) starting at bank offset `0` (`macroIndex = 0`). Note: macros are stored locally in `jdm11_data.json` and written one-way to the mouse; the firmware does not read macros back.
  - Header table (64 bytes): for each macro `t`, 2-byte LE pointer (`offset + 68`) if actions exist, else `[64, 0]`. Followed by `[0x00, 0x00, 0x80, 0x00]`, then 4-byte action tuples `[delayLo, delayHi, flags, hidCode]`:
    - `flags = kindBit | (isDown << 6) | (isLast << 7)` where `kindBit`: `1` = modifier (`code >= 224` encoded as `1 << (code & 15)`), `2` = keyboard key, `3` = mouse button (`1=L, 2=M, 4=R, 8=Back, 16=Fwd`).
  - Split concatenated payload into 56-byte chunks; for each chunk `e` at offset `56 * e`:
    - Header `[len, offLo, offHi, 0, ...chunk]`, checksum `sum & 0xFF`, send `[0, 0x55, 0x0D, 0, checksum, len, offLo, offHi, 0, ...chunk]`.
  - Commit with `[0, 0x55, 0x10, 0xA5, 0x22, 0, 0, 0, 5]`.
- **ResetMacroData:** Sends `[0x06, 0x0F, 0x04]` padded to 65 bytes (`Report ID = 0x06`, payload `[0x0F, 0x04, 0...]`, matching `webhid_write_command`). At the Windows HID layer, if the `0xFF01` collection's HID descriptor rejects non-zero Report ID `0x06` (`ERROR_INVALID_PARAMETER`), `HidDevice` logs and handles it gracefully without aborting `RestoreFactorySettings` (so `ResetAllMouseKeys` + `SetMouseConfigData(DefaultConfig)` always succeed).
- **RestoreFactorySettings:** Calls `ResetAllMouseKeys()`, `SetMouseConfigData(DefaultConfig)`, and `ResetMacroData()`, and resets the active local profile.

### 5.4 UI Design (WinForms Dark Mode) & Macro Capture Scope
- **Macro Recording Scope (Builder Call):** Live macro recording captures keyboard and mouse events **within the application's macro editor panel/dialog** (matching the web app's `window.addEventListener` scope) rather than installing global low-level Windows hooks (`WH_KEYBOARD_LL` / `WH_MOUSE_LL`), avoiding Windows Defender false-positive heuristics on unsigned portable `.exe` binaries. Users can also manually insert/edit any key, mouse click, and delay step directly.
- Single window (`1080 x 720`, minimum `960 x 640`, dark theme `#13111C`, card surfaces `#211A31`, accent `#FF5019`, crisp Segoe UI typography).
- **Top Header Bar:**
  - Product title (`JAMESDONKEY JDM11`), Connection pill (`Kablolu` / `2.4G` / `Bağlı Değil` + `Yenile` button), Battery badge (`%` + charging indicator), Profile dropdown + quick save/export/import, Language toggle (`TR` / `EN`).
  - If no device is connected, shows an informative banner while still allowing local profile/macro inspection (or demo preview) and disables hardware-write actions safely.
- **Left Navigation Rail (4 Tabs matching JDM11 features):**
  1. **Tuş Atama (Key Mapping):** Embedded `mouse.png` on the left with numbered/labeled button callout buttons (1: Sol Tuş [Kilitli], 2: Sağ Tuş, 3: Orta Tuş, 4: İleri, 5: Geri, 6: DPI) and a right-hand action selector (Fare İşlevleri, Klavye Tuşu + Modifikatörler, Multimedya & Sistem, Makro Ata, Devre Dışı) that writes immediately via `SetMouseKeys`.
  2. **DPI Ayarları:** Active stage count (`1–6`), clickable stage cards showing active stage + color swatch (customizable via `ColorDialog`), and `TrackBar` + `NumericUpDown` (`200–24,000`, step `50`) writing immediately via `SetMouseConfigData`.
  3. **Performans:** Polling rate radio cards (`125 / 250 / 500 / 1000 Hz` for 2.4G; `1000 Hz` locked display for Wired) and Scroll direction (`İleri` / `Ters`).
  4. **Makro & Cihaz:** Split view or sub-tabs for:
     - **Makro Düzenleyici:** Macro list (New/Rename/Delete), loop type selector (`Basılı Tutarken`, `Başka Tuşa Basılana Kadar`, `Aynı Tuşa Basılana Kadar`, `Tek Sefer`), live keyboard/mouse capture toggle (`Kaydı Başlat` / `Durdur`) + manual add step (Key / Mouse / Delay ms) + `Cihaza Kaydet` (`SetMacro`).
     - **Cihaz & Sıfırlama:** Firmware versions (Mouse & 2.4G Receiver), Profile manager (Create/Rename/Delete/Import/Export JSON), and `Fabrika Ayarlarına Dön` confirmation dialog.

---

## 6. Verification Plan
1. **Compile Check:** Run `build.ps1` (`csc.exe`) and verify zero warnings/errors and single-file output `dist\JDM11Control.exe` (no companion DLLs required).
2. **Protocol Unit Tests (`ProtocolTests.cs`):** Verify packet bytes, little-endian DPI encoding/decoding, config round-trip preservation of untouched bytes (`lod_value`, `sensor_flag`, etc.), macro chunking + checksum calculation, and Report ID `0x00` vs `0x06` framing against exact payloads from `217.js`.
3. **Runtime Smoke Test:** Launch `JDM11Control.exe` cleanly on Windows, verify UI startup, profile persistence (`jdm11_data.json`), language switching, and clean exit without crashes when no mouse is attached (and live verification with the user's JDM11 mouse if connected).

---

## 7. What Is Left to the Builder
- Exact WinForms custom painting / spacing / button coordinates over `mouse.png`.
- Extracting the complete HID Usage ID tables (`keys.json` / `keyinfos.json` / `newKeyInfos.json`) from the inspected web chunks into `Jdm11Constants.cs`.
- Thread-safe UI marshaling (`BeginInvoke`) for hot-plug and hardware DPI/battery notification events.
