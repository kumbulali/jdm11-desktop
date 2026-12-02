# JDM11 Native Windows Desktop Application Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a 100% offline, single-file portable Windows desktop application (`JDM11Control.exe`) for configuring the JamesDonkey JDM11 mouse via Windows Native HID (`hid.dll`/`setupapi.dll`/`kernel32.dll`) with zero browser or WebHID dependency.

**Architecture:** A `.NET Framework 4.x` WinForms application compiled into a single standalone executable using Windows' built-in `csc.exe`, with `assets/mouse.png` embedded as a managed resource. Hardware communication uses an `IHidTransport` abstraction implemented by an overlapped Windows Native HID driver (`HidDevice`) and consumed by a serialized binary protocol client (`Jdm11Client`), backed by portable JSON persistence (`ProfileStore`) and a dark-mode 4-tab WinForms UI.

**Tech Stack:** C# 5 (`.NET Framework 4.x` via `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), WinForms (`System.Windows.Forms.dll`, `System.Drawing.dll`), `System.Web.Extensions.dll` (`JavaScriptSerializer`), Windows P/Invoke (`hid.dll`, `setupapi.dll`, `kernel32.dll`, `user32.dll`), PowerShell build/test scripts.

**Spec:** [2026-12-03-jdm11-native-desktop-design.md](file:///C:/Users/aliku/.gemini/antigravity/scratch/jdm11-desktop/docs/superpowers/specs/2026-12-03-jdm11-native-desktop-design.md)

## Global Constraints

- Compiler is `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` targeting `.NET Framework 4.x`; all C# code MUST use **C# 5 syntax only** (no `$""` interpolated strings, no `nameof`, no `?.` null-conditional, no expression-bodied members, no `var` tuple syntax, no `Span<T>`).
- Zero external NuGet packages, zero third-party DLLs, zero Chromium/Edge/WebView2/Electron; final deliverable MUST be a single portable `dist\JDM11Control.exe`.
- Strictly use only the HID report formats and VID/PID/Usage filters verified in the spec (`0xA8A4`/`0xA8A5`/`0x3837`, `PID 0x2255`, `UsagePage 0xFF01`, `Usage 0x0010`); never issue speculative HID commands.
- Inspected web bundle references reside in `C:\Users\aliku\.gemini\antigravity\brain\7b5bf3f7-41bc-4f62-a948-936c36ea5a36\scratch\inspect\` (`217.js`, `detail.js`, `524.js`, `124.js`, `181.js`); `assets\mouse.png` is fetched from `https://cdn.yjx2012.com/jdm11/products/mouse.png`.
- All 65-byte HID packets place Report ID at index `[0]` (`0x00` for `0x55` commands, `0x06` for `ResetMacroData`).
- Live macro recording captures keyboard/mouse events inside the app window only (no global `WH_KEYBOARD_LL` / `WH_MOUSE_LL` hooks).

## Review Focus

- **No mouse or sleeping 2.4G dongle (`mouse_status == 0`)**: Commands must time out cleanly at 500 ms without throwing unhandled exceptions, keeping the UI responsive for offline profile editing.
- **Wrong HID collection filtering**: Discovery must reject standard mouse/keyboard collections (`UsagePage 0x0001/0x0007`) and accept ONLY `UsagePage == 0xFF01 && Usage == 0x0010` matching the target VID/PIDs.
- **Read-modify-write preservation of untouched MCU bytes**: `SetMouseConfigData` must preserve `light_mode`, `lod_value`, `sensor_flag`, `key_respond`, `sleep_light`, `highspeed_mode`, `wakeup_flag`, and `move_light_flag` read from `GetMouseConfigInfo`.
- **Report ID `0x06` rejection in `ResetMacroData`**: `RestoreFactorySettings` must tolerate an `ERROR_INVALID_PARAMETER` / write failure on `[0x06, 0x0F, 0x04]` without aborting `ResetAllMouseKeys` and `SetMouseConfigData`.
- **Read-only directory fallback for `jdm11_data.json`**: `ProfileStore` must automatically fall back to `%AppData%\JDM11Control\jdm11_data.json` when the executable's directory is not writable.

---

### Task 1: Project Scaffolding, Assets, Models, Constants & Build Harness

**Files:**
- Create: `assets\mouse.png` (downloaded from CDN)
- Create: `src\Protocol\Jdm11Models.cs`
- Create: `src\Protocol\Jdm11Constants.cs`
- Create: `build.ps1`
- Test: `tests\ProtocolTests.cs`

**Interfaces:**
- Produces:
  - `Jdm11Control.Protocol.MouseConfig` (all fields: `LightMode`, `ReportRate`, `DpiIndex`, `DpiCount`, `DpiValues` (`int[6]`), `ScrollFlag`, `LodValue`, `SensorFlag`, `KeyRespond`, `SleepLight`, `HighspeedMode`, `WakeupFlag`, `MoveLightFlag`)
  - `Jdm11Control.Protocol.MouseKeyMapping` (`Index`, `KeyName`, `Type`, `Code1`, `Code2`, `Code3`)
  - `Jdm11Control.Protocol.MacroAction` (`Type` (`1`=Key, `2`=Delay, `3`=Mouse), `WebCode`, `Action` (`"keydown"`, `"keyup"`, `"mousedown"`, `"mouseup"`, `"time"`), `DelayMs`)
  - `Jdm11Control.Protocol.MacroDefinition` (`Name`, `LoopType`, `CycleCount`, `Actions`)
  - `Jdm11Control.Protocol.MouseProfile` (`Name`, `Active`, `MouseKeys`, `Config`, `DpiColors`)
  - `Jdm11Control.Protocol.KeyOption` (`Name`, `LangKey`, `Category`, `Type`, `Code1`, `Code2`, `Code3`)
  - `Jdm11Control.Protocol.Jdm11Constants` (`VendorIdWired = 0xA8A4`, `VendorIdDongle = 0xA8A5`, `VendorIdFallback = 0x3837`, `ProductIdJdm11 = 0x2255`, `UsagePageVendor = 0xFF01`, `UsageVendor = 0x0010`, `DefaultDpiColors`, `CreateDefaultConfig()`, `CreateDefaultMouseKeys()`, `Default10SlotRawKeys`, `AllKeyOptions`, `JsCodeToHidUsage`)

- [ ] **Step 1: Create project directory structure and fetch `assets\mouse.png`**

Create `C:\Users\aliku\.gemini\antigravity\scratch\jdm11-desktop` subdirectories (`assets`, `src\Hid`, `src\Protocol`, `src\Storage`, `src\UI`, `tests`, `dist`), initialize git repo if needed, and download `https://cdn.yjx2012.com/jdm11/products/mouse.png` to `assets\mouse.png` (verifying non-zero PNG file size).

- [ ] **Step 2: Write the failing test in `tests\ProtocolTests.cs`**

Create a minimal console test runner (`ProtocolTests.Main`) with an `AssertEqual` / `AssertTrue` helper and tests:
- `Test_DefaultConfigMatchesSpec()`: asserts `DpiCount == 6`, `DpiIndex == 1`, `ReportRate == 3`, `LodValue == 1`, `KeyRespond == 8`, `SleepLight == 10`, `DpiValues` equals `{800, 1600, 3600, 6400, 9600, 12000}`.
- `Test_DefaultKeysAndKeycodeLookup()`: asserts 6 default keys (Left `[32,1,0,0]` through DPI `[33,85,0,0]`), `Default10SlotRawKeys.Length == 40`, and `JsCodeToHidUsage["KeyA"] == 4`, `JsCodeToHidUsage["ControlLeft"] == 224`.

- [ ] **Step 3: Run `csc.exe` on `tests\ProtocolTests.cs` to verify it fails**

Run: `& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:dist\ProtocolTests.exe tests\ProtocolTests.cs`
Expected: FAIL with missing `Jdm11Models` / `Jdm11Constants` types.

- [ ] **Step 4: Implement `src\Protocol\Jdm11Models.cs`, `src\Protocol\Jdm11Constants.cs`, and `build.ps1`**

Extract the exact `keys.json` (`4827`), `3954` HID usage map (`JsCodeToHidUsage`), and `524.js` `DefaultProfile` tables from the inspected bundles in scratch into `Jdm11Constants.cs` (C# 5 compatible). Add `Clone()` helpers on `MouseConfig`, `MouseKeyMapping`, `MacroDefinition`, and `MouseProfile`. Write `build.ps1` with `-Target Tests` (compiles & runs `dist\ProtocolTests.exe`) and default app build (`dist\JDM11Control.exe` with `/target:winexe /resource:assets\mouse.png,JDM11Control.mouse.png`).

- [ ] **Step 5: Run tests to verify they pass**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests`
Expected: PASS (2/2 tests pass, exit code 0).

- [ ] **Step 6: Commit**

Commit `assets\mouse.png`, `src\Protocol\Jdm11Models.cs`, `src\Protocol\Jdm11Constants.cs`, `tests\ProtocolTests.cs`, `build.ps1`.

---

### Task 2: JDM11 Binary Protocol Codec & Serialized Client

**Files:**
- Create: `src\Hid\IHidTransport.cs`
- Create: `src\Protocol\Jdm11Client.cs`
- Modify: `tests\ProtocolTests.cs`

**Interfaces:**
- Consumes: `Jdm11Models`, `Jdm11Constants` (Task 1)
- Produces:
  - `Jdm11Control.Hid.IHidTransport`:
    - `int VendorId { get; }`
    - `int ProductId { get; }`
    - `string ProductName { get; }`
    - `bool IsConnected { get; }`
    - `event Action<byte[]> InputReportReceived;`
    - `bool WriteReport(byte[] report65, out string error);`
    - `byte[] ReadNextInputReport(int timeoutMs);`
  - `Jdm11Control.Protocol.Jdm11Client`:
    - `bool IsWired { get; }`
    - `event Action<int, int> LiveDpiOrRateChanged;` (`dpiIndex, reportRate`)
    - `event Action<int, int> BatteryUpdated;` (`batteryPct, chargeFlag`)
    - `event Action<int> MouseStatusChanged;` (`status`)
    - `string GetMouseInfo();`
    - `string GetVersionInfo();`
    - `string GetDongleVersion();`
    - `int GetConnectStatus();`
    - `BatteryStatus GetBatteryInfo();`
    - `MouseKeyMapping[] GetMouseKeys(MouseKeyMapping[] fallbackKeys);`
    - `void SetMouseKeys(MouseKeyMapping[] keys);`
    - `void ResetAllMouseKeys();`
    - `MouseConfig GetMouseConfigInfo();`
    - `void SetMouseConfigData(MouseConfig cfg);`
    - `void SetMacro(IList<MacroDefinition> macros);`
    - `bool ResetMacroData();`
    - `void RestoreFactorySettings();`

- [ ] **Step 1: Add failing protocol unit tests in `tests\ProtocolTests.cs`**

Create a `MockHidTransport : IHidTransport` recording sent 65-byte reports and returning scripted input reports (or empty array for 500 ms timeout simulation). Add tests covering all protocol contracts and Review Focus edge cases:
- `Test_GetAndSetMouseConfigPreservesUntouchedFields()`: scripts a `GetMouseConfigInfo` response with custom `lod_value=2`, `sensor_flag=16`, `key_respond=4`, `sleep_light=15`, `highspeed_mode=1`, `wakeup_flag=1`, `move_light_flag=1`, `dpi1=1200`; verifies parsed fields and verifies `SetMouseConfigData` with updated `report_rate=2` preserves all untouched bytes at indices `[49..55]` and encodes LE DPI values at `[14..25]`.
- `Test_InvalidConfigResponseFallsBackToDefault()`: scripts `all 0x00` and `all 0xFF` at bytes `[13..15]` and asserts `CreateDefaultConfig()` is returned.
- `Test_SetMouseKeysAndResetAllMouseKeys()`: verifies header `[0, 0x55, 0x09, 0xA5, 0x22, 0x2C, 0, 0, 0]`, 40-byte 10-slot default table at `[9..48]`, and overwrite of slots `0..5`.
- `Test_SetMacroChunkingAndChecksum()`: encodes a macro with `KeyA` down + `100ms` delay + `KeyA` up, asserts 64-byte header pointer `[68, 0]` for slot 0 and `[64, 0]` for unused slots, `[0, 0, 0x80, 0]` marker, action flags (`isDown<<6 | isLast<<7 | 2`), checksum byte `sum & 0xFF` at `[4]` of `55 0D`, and commit packet `[0, 0x55, 0x10, 0xA5, 0x22, 0, 0, 0, 5]`.
- `Test_ResetMacroDataFailureDoesNotAbortFactoryReset()`: configures `MockHidTransport.WriteReport` to return `false` for Report ID `0x06`, calls `RestoreFactorySettings()`, and asserts `ResetMacroData()` returns `false` while `ResetAllMouseKeys` and `SetMouseConfigData(default)` were both still sent.
- `Test_SleepingMouseTimeoutReturnsCleanly()`: configures `MockHidTransport` to return empty report (timeout) on `GetConnectStatus` / `GetMouseInfo` and asserts no exception is thrown.
- `Test_UnsolicitedInputReportsRaiseEvents()`: fires `0xAA 0xFA` (`0x10`), `0xAA 0x30`, `0xAA 0xED` on `MockHidTransport` and verifies `LiveDpiOrRateChanged`, `BatteryUpdated`, and `MouseStatusChanged` events.

- [ ] **Step 2: Run tests to verify failure**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests`
Expected: FAIL with missing `IHidTransport` / `Jdm11Client`.

- [ ] **Step 3: Implement `src\Hid\IHidTransport.cs` and `src\Protocol\Jdm11Client.cs`**

Implement serialized command queue (`lock` around write + read sequence), exact 65-byte report construction, 500 ms read timeout, unsolicited `0xAA` packet routing, and all protocol methods per spec Section 5.3.

- [ ] **Step 4: Run tests to verify they pass**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests`
Expected: PASS (all protocol tests green).

- [ ] **Step 5: Commit**

Commit `src\Hid\IHidTransport.cs`, `src\Protocol\Jdm11Client.cs`, `tests\ProtocolTests.cs`.

---

### Task 3: Windows Native HID Transport (`NativeMethods.cs` & `HidDevice.cs`)

**Files:**
- Create: `src\Hid\NativeMethods.cs`
- Create: `src\Hid\HidDevice.cs`
- Modify: `tests\ProtocolTests.cs`

**Interfaces:**
- Consumes: `IHidTransport`, `Jdm11Constants` (Tasks 1–2)
- Produces:
  - `Jdm11Control.Hid.HidDeviceInfo` (`DevicePath`, `VendorId`, `ProductId`, `UsagePage`, `Usage`, `InputReportByteLength`, `OutputReportByteLength`, `ProductName`, `IsWired`)
  - `Jdm11Control.Hid.HidDevice : IHidTransport, IDisposable`
    - `public static List<HidDeviceInfo> EnumerateMatchingDevices()`
    - `public static bool MatchesJdm11Filter(int vendorId, int productId, ushort usagePage, ushort usage)`
    - `public static HidDevice Open(HidDeviceInfo info)`

- [ ] **Step 1: Add failing device-filter unit tests in `tests\ProtocolTests.cs`**

Add `Test_MatchesJdm11Filter()`:
- Wired (`0xA8A4`, `0x2255`, `0xFF01`, `0x0010`) -> `true`
- 2.4G Dongle (`0xA8A5`, `0x2255`, `0xFF01`, `0x0010`) -> `true`
- Fallback VID (`0x3837`, `0x2255`, `0xFF01`, `0x0010`) -> `true`
- Standard Mouse collection (`0xA8A4`, `0x2255`, `0x0001`, `0x0002`) -> `false`
- Wrong Usage (`0xA8A4`, `0x2255`, `0xFF01`, `0x0001`) -> `false`
- Unrelated HID device (`0x046D`, `0xC52B`, `0xFF01`, `0x0010`) -> `false`

- [ ] **Step 2: Run tests to verify failure**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests`
Expected: FAIL with missing `HidDevice`.

- [ ] **Step 3: Implement `src\Hid\NativeMethods.cs` and `src\Hid\HidDevice.cs`**

Implement 64-bit safe P/Invoke structs/calls (`SetupDiGetClassDevs`, `SetupDiEnumDeviceInterfaces`, `SetupDiGetDeviceInterfaceDetail`, `HidD_GetHidGuid`, `HidD_GetAttributes`, `HidD_GetPreparsedData`, `HidD_FreePreparsedData`, `HidP_GetCaps`, `HidD_GetProductString`, `CreateFile`, `ReadFile`, `WriteFile`, `GetOverlappedResult`, `CancelIoEx`, `CloseHandle`, `RegisterDeviceNotification` / `WM_DEVICECHANGE` constants). Implement overlapped background reader thread with `BlockingCollection<byte[]>` for synchronous command replies (500 ms wait) and `InputReportReceived` dispatch for unsolicited `0xAA` packets. Handle `WriteFile` failures on Report ID `0x06` cleanly via `out string error`.

- [ ] **Step 4: Run tests + compile verification**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests`
Expected: PASS; `EnumerateMatchingDevices()` runs safely even with zero JDM11 devices attached (can be smoke-tested in `ProtocolTests`).

- [ ] **Step 5: Commit**

Commit `src\Hid\NativeMethods.cs`, `src\Hid\HidDevice.cs`, `tests\ProtocolTests.cs`.

---

### Task 4: Portable JSON Storage & Localization

**Files:**
- Create: `src\Storage\ProfileStore.cs`
- Create: `src\Storage\Localization.cs`
- Modify: `tests\ProtocolTests.cs`

**Interfaces:**
- Consumes: `Jdm11Models`, `Jdm11Constants` (Task 1)
- Produces:
  - `Jdm11Control.Storage.AppDataState` (`Language`, `Profiles` (`List<MouseProfile>`), `Macros` (`List<MacroDefinition>`))
  - `Jdm11Control.Storage.ProfileStore`:
    - `public ProfileStore(string primaryPath, string fallbackPath)`
    - `public string ActiveFilePath { get; }`
    - `public AppDataState Load()`
    - `public void Save(AppDataState state)`
    - `public void ExportProfile(MouseProfile profile, string filePath)`
    - `public MouseProfile ImportProfile(string filePath)`
  - `Jdm11Control.Storage.Localization`:
    - `public static string CurrentLang { get; set; }` (`"tr_TR"` default or `"en_US"`)
    - `public static string T(string key)`

- [ ] **Step 1: Add failing storage & localization unit tests in `tests\ProtocolTests.cs`**

- `Test_ProfileStoreRoundTripAndFallback()`: saves an `AppDataState` with custom profile + macro to a temp path, reloads and verifies equality; tests fallback by pointing `primaryPath` to an invalid/unwritable path and confirming `Save()` succeeds to `fallbackPath` and sets `ActiveFilePath`.
- `Test_ProfileExportImportRoundTrip()`: exports a `MouseProfile` to JSON and imports it back, verifying keys, DPI values, and colors match.
- `Test_LocalizationTrAndEn()`: checks key strings in both `"tr_TR"` and `"en_US"` and unknown-key fallback.

- [ ] **Step 2: Run tests to verify failure**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests`
Expected: FAIL with missing `ProfileStore` / `Localization`.

- [ ] **Step 3: Implement `src\Storage\ProfileStore.cs` and `src\Storage\Localization.cs`**

Use `System.Web.Script.Serialization.JavaScriptSerializer` (from `System.Web.Extensions.dll`) for zero-dependency JSON serialization. Populate Turkish (`tr_TR`) and English (`en_US`) dictionaries from the inspected `181.js` and `124.js` strings.

- [ ] **Step 4: Run tests to verify they pass**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests`
Expected: PASS.

- [ ] **Step 5: Commit**

Commit `src\Storage\ProfileStore.cs`, `src\Storage\Localization.cs`, `tests\ProtocolTests.cs`.

---

### Task 5: Native Dark-Mode Shell, Key Mapping Panel & DPI Panel

**Files:**
- Create: `src\UI\Theme.cs`
- Create: `src\UI\KeyMappingPanel.cs`
- Create: `src\UI\DpiPanel.cs`
- Create: `src\UI\MainForm.cs` (initial shell with KeyMapping + DPI tabs wired, placeholder tabs for Performance / Macro & Device)
- Create: `src\Program.cs`

**Interfaces:**
- Consumes: `HidDevice`, `Jdm11Client`, `ProfileStore`, `Localization`, `Jdm11Models`, `Jdm11Constants` (Tasks 1–4)
- Produces:
  - `Jdm11Control.UI.Theme` (dark colors `#13111C`, `#211A31`, `#FF5019`, button/panel/label factory helpers, resource loader for `JDM11Control.mouse.png`)
  - `Jdm11Control.UI.KeyMappingPanel : UserControl` (`BindState(MouseProfile, Jdm11Client, IList<MacroDefinition>)`, `RefreshLocalization()`)
  - `Jdm11Control.UI.DpiPanel : UserControl` (`BindState(MouseProfile, Jdm11Client)`, `UpdateLiveDpiIndex(int)`, `RefreshLocalization()`)
  - `Jdm11Control.UI.MainForm : Form` (top header with device status, battery, profile switcher, TR/EN toggle, `WM_DEVICECHANGE` hot-plug)

- [ ] **Step 1: Implement `src\UI\Theme.cs`, `src\UI\KeyMappingPanel.cs`, `src\UI\DpiPanel.cs`, `src\UI\MainForm.cs`, `src\Program.cs`**

Ensure:
- `Program.cs` sets Per-Monitor/System DPI awareness (`SetProcessDPIAware`) and installs `Application.ThreadException` / `AppDomain.CurrentDomain.UnhandledException` friendly error guards.
- `KeyMappingPanel` renders embedded `mouse.png` with 6 clickable button callouts (Left locked with clear tooltip/toast, Right/Middle/Backward/Forward/DPI selectable) and categorized tabs (`Mouse`, `Keyboard` with Ctrl/Shift/Alt/Win modifier checkboxes + HID key picker, `Media/System`, `Macro` picker from `AppDataState.Macros`) writing immediately via `Jdm11Client.SetMouseKeys`.
- `DpiPanel` supports 1–6 active stages, clickable stage cards with local color swatch (`ColorDialog`), active stage radio selection, and synchronized `TrackBar` + `NumericUpDown` (`200..24000`, step `50`) writing immediately via `Jdm11Client.SetMouseConfigData`.
- All HID calls run off the UI thread (`Task.Run` / background worker) with `BeginInvoke` marshaling back to UI so the window never freezes.

- [ ] **Step 2: Build `dist\JDM11Control.exe` and verify zero compiler errors/warnings**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1`
Expected: `dist\JDM11Control.exe` produced cleanly with exit code 0.

- [ ] **Step 3: Commit**

Commit `src\Program.cs`, `src\UI\Theme.cs`, `src\UI\KeyMappingPanel.cs`, `src\UI\DpiPanel.cs`, `src\UI\MainForm.cs`.

---

### Task 6: Performance, Macro Editor, Device/Reset Panels & End-to-End Verification

**Files:**
- Create: `src\UI\PerformancePanel.cs`
- Create: `src\UI\MacroPanel.cs`
- Create: `src\UI\DevicePanel.cs`
- Modify: `src\UI\MainForm.cs` (wire all 4 tabs)
- Modify: `build.ps1` (include new UI files)

**Interfaces:**
- Consumes: `Theme`, `Jdm11Client`, `ProfileStore`, `Localization`, `KeyMappingPanel` (Task 5)
- Produces:
  - `Jdm11Control.UI.PerformancePanel : UserControl` (Polling rate 125/250/500/1000 Hz or fixed 1000 Hz wired; Scroll direction Forward/Reverse)
  - `Jdm11Control.UI.MacroPanel : UserControl` (Macro CRUD up to 32 macros, loop types `0..3`, cycle count `1..255`, in-window live keyboard/mouse capture + manual step insertion/deletion/delay edit, `SetMacro` upload + sync to `KeyMappingPanel`)
  - `Jdm11Control.UI.DevicePanel : UserControl` (Mouse & Dongle firmware version display, profile Create/Rename/Delete/Import/Export up to 6 profiles, `RestoreFactorySettings` confirmation dialog)

- [ ] **Step 1: Implement `PerformancePanel.cs`, `MacroPanel.cs`, `DevicePanel.cs` and wire them in `MainForm.cs`**

Implement all controls in C# 5:
- `PerformancePanel`: handles live `reportRate` updates from mouse hardware button (`LiveDpiOrRateChanged`) and locks polling rate selector to `1000 Hz` when `Jdm11Client.IsWired` is true.
- `MacroPanel`: enforces 32-macro cap, converts WinForms `Keys` / `MouseButtons` during in-app recording to `MacroAction` (`Type=1` key with `JsCodeToHidUsage` mapping, `Type=3` mouse button `"0".."4"`, `Type=2` delay ms), saves to `ProfileStore`, and uploads full bank via `Jdm11Client.SetMacro`.
- `DevicePanel`: enforces 6-profile cap and 1–20 char valid filename rules matching `detail.js`, exposes Import/Export `.json` via `OpenFileDialog`/`SaveFileDialog`, and executes `RestoreFactorySettings` on confirmation.

- [ ] **Step 2: Build full `dist\JDM11Control.exe` and run full test suite**

Run: `powershell -ExecutionPolicy Bypass -File build.ps1 -RunTests` and `powershell -ExecutionPolicy Bypass -File build.ps1`
Expected: All unit tests in `ProtocolTests.exe` PASS; `dist\JDM11Control.exe` compiles cleanly as a single standalone `.exe` (verify `Get-ChildItem dist\` shows only `JDM11Control.exe` plus test exe if kept separate).

- [ ] **Step 3: Live UI startup & portable persistence smoke test**

Launch `dist\JDM11Control.exe` briefly in a non-blocking smoke test (or verify process starts cleanly, creates no unhandled crash logs, responds to window close, and clean-tests portable folder behavior). Verify `dist\JDM11Control.exe` size and file listing.

- [ ] **Step 4: Commit**

Commit `src\UI\PerformancePanel.cs`, `src\UI\MacroPanel.cs`, `src\UI\DevicePanel.cs`, `src\UI\MainForm.cs`, `build.ps1`.
