using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Jdm11Control.Hid;
using Jdm11Control.Protocol;
using Jdm11Control.Storage;
using Jdm11Control.UI;

namespace Jdm11Control.Tests
{
    public class MockHidTransport : IHidTransport
    {
        public int VendorId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; }
        public bool IsConnected { get; set; }

        public List<byte[]> SentReports = new List<byte[]>();
        public Queue<byte[]> ReplyQueue = new Queue<byte[]>();
        public Func<byte[], bool> WriteInterceptor;

        public event Action<byte[]> InputReportReceived;

        public MockHidTransport(int vid = Jdm11Constants.VendorIdWired)
        {
            VendorId = vid;
            ProductId = Jdm11Constants.ProductIdJdm11;
            ProductName = "JDM11";
            IsConnected = true;
        }

        public bool WriteReport(byte[] report65, out string error)
        {
            byte[] copy = new byte[report65.Length];
            Buffer.BlockCopy(report65, 0, copy, 0, report65.Length);
            SentReports.Add(copy);
            if (WriteInterceptor != null && !WriteInterceptor(copy))
            {
                error = "Simulated WriteFile rejection";
                return false;
            }
            error = null;
            return true;
        }

        public byte[] ReadNextInputReport(int timeoutMs)
        {
            if (ReplyQueue.Count > 0) return ReplyQueue.Dequeue();
            return new byte[0];
        }

        public void SimulateUnsolicited(byte[] report64)
        {
            Action<byte[]> handler = InputReportReceived;
            if (handler != null) handler(report64);
        }
    }

    public static class ProtocolTests
    {
        private static int _passed = 0;
        private static int _failed = 0;

        public static void AssertTrue(bool cond, string message)
        {
            if (!cond) throw new Exception("Assertion failed: " + message);
        }

        public static void AssertEqual(object expected, object actual, string message)
        {
            if (expected == null && actual == null) return;
            if (expected == null || !expected.Equals(actual))
                throw new Exception(string.Format("{0}: expected <{1}>, actual <{2}>", message, expected, actual));
        }

        public static void AssertBytesEqual(byte[] expected, byte[] actual, int offset, int length, string message)
        {
            AssertTrue(actual != null && actual.Length >= offset + length, message + " (array too short)");
            for (int i = 0; i < length; i++)
            {
                if (expected[i] != actual[offset + i])
                    throw new Exception(string.Format("{0}: byte[{1}] expected 0x{2:X2}, actual 0x{3:X2}", message, offset + i, expected[i], actual[offset + i]));
            }
        }

        private static void RunTest(string name, Action body)
        {
            try
            {
                body();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void Test_DefaultConfigMatchesSpec()
        {
            MouseConfig cfg = Jdm11Constants.CreateDefaultConfig();
            AssertEqual(6, cfg.DpiCount, "DpiCount");
            AssertEqual(1, cfg.DpiIndex, "DpiIndex");
            AssertEqual(3, cfg.ReportRate, "ReportRate");
            AssertEqual(1, cfg.LodValue, "LodValue");
            AssertEqual(8, cfg.KeyRespond, "KeyRespond");
            AssertEqual(10, cfg.SleepLight, "SleepLight");
            int[] expectedDpi = new int[] { 800, 1600, 3600, 6400, 9600, 12000 };
            for (int i = 0; i < 6; i++)
                AssertEqual(expectedDpi[i], cfg.DpiValues[i], "DpiValues[" + i + "]");
        }

        private static void Test_DefaultKeysAndKeycodeLookup()
        {
            MouseKeyMapping[] keys = Jdm11Constants.CreateDefaultMouseKeys();
            AssertEqual(6, keys.Length, "Default key count");
            AssertEqual((byte)32, keys[0].Type, "Left type");
            AssertEqual((byte)1, keys[0].Code1, "Left code1");
            AssertEqual((byte)33, keys[5].Type, "DPI type");
            AssertEqual((byte)85, keys[5].Code1, "DPI code1");
            AssertEqual(40, Jdm11Constants.Default10SlotRawKeys.Length, "Default 10-slot length");
            AssertEqual((byte)4, Jdm11Constants.JsCodeToHidUsage["KeyA"], "KeyA HID usage");
            AssertEqual((byte)224, Jdm11Constants.JsCodeToHidUsage["ControlLeft"], "ControlLeft HID usage");
        }

        private static void Test_GetAndSetMouseConfigPreservesUntouchedFields()
        {
            MockHidTransport hid = new MockHidTransport(Jdm11Constants.VendorIdDongle);
            byte[] resp = new byte[64];
            resp[9] = 2;    // light_mode
            resp[10] = 4;   // report_rate = 3 (1000Hz)
            resp[11] = 6;   // dpi_count
            resp[12] = 2;   // dpi_index = 1
            resp[13] = 0xB0; resp[14] = 0x04; // dpi1 = 1200
            resp[15] = 0x40; resp[16] = 0x06; // dpi2 = 1600
            resp[48] = 1;   // scroll_flag
            resp[49] = 2;   // lod_value
            resp[50] = 16;  // sensor_flag
            resp[51] = 4;   // key_respond
            resp[52] = 15;  // sleep_light
            resp[53] = 1;   // highspeed_mode
            resp[54] = 0x11; // wakeup=1, move_light=1
            hid.ReplyQueue.Enqueue(resp);

            Jdm11Client client = new Jdm11Client(hid);
            MouseConfig cfg = client.GetMouseConfigInfo();
            AssertEqual(2, cfg.LightMode, "LightMode");
            AssertEqual(3, cfg.ReportRate, "ReportRate");
            AssertEqual(1, cfg.DpiIndex, "DpiIndex");
            AssertEqual(1200, cfg.DpiValues[0], "DpiValues[0]");
            AssertEqual(2, cfg.LodValue, "LodValue");
            AssertEqual(16, cfg.SensorFlag, "SensorFlag");
            AssertEqual(4, cfg.KeyRespond, "KeyRespond");
            AssertEqual(15, cfg.SleepLight, "SleepLight");
            AssertEqual(1, cfg.HighspeedMode, "HighspeedMode");
            AssertEqual(1, cfg.WakeupFlag, "WakeupFlag");
            AssertEqual(1, cfg.MoveLightFlag, "MoveLightFlag");

            cfg.ReportRate = 2; // 500 Hz
            client.SetMouseConfigData(cfg);
            byte[] sent = hid.SentReports[1];
            AssertEqual((byte)0x55, sent[1], "SetConfig cmd[1]");
            AssertEqual((byte)0x0F, sent[2], "SetConfig cmd[2]");
            AssertEqual((byte)0xAE, sent[3], "SetConfig cmd[3]");
            AssertEqual((byte)3, sent[11], "report_rate + 1");
            AssertEqual((byte)0xB0, sent[14], "dpi1 lo");
            AssertEqual((byte)0x04, sent[15], "dpi1 hi");
            AssertEqual((byte)1, sent[49], "scroll_flag");
            AssertEqual((byte)2, sent[50], "lod_value preserved");
            AssertEqual((byte)16, sent[51], "sensor_flag preserved");
            AssertEqual((byte)4, sent[52], "key_respond preserved");
            AssertEqual((byte)15, sent[53], "sleep_light preserved");
            AssertEqual((byte)1, sent[54], "highspeed_mode preserved");
            AssertEqual((byte)0x11, sent[55], "wakeup|move_light preserved");
        }

        private static void Test_InvalidConfigResponseFallsBackToDefault()
        {
            MockHidTransport hid = new MockHidTransport();
            byte[] zeros = new byte[64];
            byte[] ffs = new byte[64];
            ffs[13] = 255; ffs[14] = 255; ffs[15] = 255;
            hid.ReplyQueue.Enqueue(zeros);
            hid.ReplyQueue.Enqueue(ffs);

            Jdm11Client client = new Jdm11Client(hid);
            MouseConfig c1 = client.GetMouseConfigInfo();
            MouseConfig c2 = client.GetMouseConfigInfo();
            AssertEqual(800, c1.DpiValues[0], "Zeros fallback dpi1");
            AssertEqual(12000, c2.DpiValues[5], "0xFF fallback dpi6");
        }

        private static void Test_SetMouseKeysAndResetAllMouseKeys()
        {
            MockHidTransport hid = new MockHidTransport();
            Jdm11Client client = new Jdm11Client(hid);
            MouseKeyMapping[] keys = Jdm11Constants.CreateDefaultMouseKeys();
            keys[3] = new MouseKeyMapping { Index = 3, Type = 16, Code1 = 1, Code2 = 6, Code3 = 0 }; // Ctrl+C on Back

            client.SetMouseKeys(keys);
            byte[] sent = hid.SentReports[0];
            AssertBytesEqual(new byte[] { 0, 85, 9, 165, 34, 44, 0, 0, 0 }, sent, 0, 9, "SetMouseKeys header");
            AssertBytesEqual(new byte[] { 16, 1, 6, 0 }, sent, 9 + 12, 4, "Slot 3 Ctrl+C");
            AssertBytesEqual(new byte[] { 33, 56, 1, 0 }, sent, 9 + 24, 4, "Slot 6 ScrollUp preserved");

            client.ResetAllMouseKeys();
            byte[] resetSent = hid.SentReports[1];
            AssertBytesEqual(Jdm11Constants.Default10SlotRawKeys, resetSent, 9, 40, "ResetAllMouseKeys 10-slot table");
        }

        private static void Test_SetMacroChunkingAndChecksum()
        {
            MockHidTransport hid = new MockHidTransport();
            Jdm11Client client = new Jdm11Client(hid);
            MacroDefinition m = new MacroDefinition { Name = "TestA", LoopType = 3, CycleCount = 1 };
            m.Actions.Add(new MacroAction { Type = 1, WebCode = "KeyA", Action = "keydown" });
            m.Actions.Add(new MacroAction { Type = 2, Action = "time", DelayMs = 100 });
            m.Actions.Add(new MacroAction { Type = 1, WebCode = "KeyA", Action = "keyup" });

            MacroDefinition empty = new MacroDefinition { Name = "Empty", LoopType = 0, CycleCount = 1 };
            client.SetMacro(new List<MacroDefinition> { m, empty });
            AssertEqual(3, hid.SentReports.Count, "2 chunks + 1 commit");

            byte[] chunk0 = hid.SentReports[0];
            AssertEqual((byte)0x55, chunk0[1], "Macro chunk0 cmd");
            AssertEqual((byte)0x0D, chunk0[2], "Macro chunk0 subcmd");
            AssertEqual((byte)56, chunk0[5], "Chunk0 len");
            AssertEqual((byte)0, chunk0[6], "Chunk0 offLo");
            AssertEqual((byte)0, chunk0[7], "Chunk0 offHi");
            AssertEqual((byte)68, chunk0[9], "Slot 0 ptr lo = 68");
            AssertEqual((byte)0, chunk0[10], "Slot 0 ptr hi = 0");
            AssertEqual((byte)64, chunk0[11], "Slot 1 empty macro ptr = 64");
            AssertEqual((byte)0, chunk0[13], "Slot 2 unused ptr = 0");

            int sum = 0;
            for (int i = 5; i < 5 + 4 + 56; i++) sum += chunk0[i];
            AssertEqual((byte)(sum & 0xFF), chunk0[4], "Chunk0 checksum");

            byte[] chunk1 = hid.SentReports[1];
            AssertEqual((byte)20, chunk1[5], "Chunk1 len = (64+4+8)-56 = 20");
            AssertEqual((byte)56, chunk1[6], "Chunk1 offLo = 56");
            // Actions start at index 68 total => byte index 12 of chunk1 payload => chunk1[9 + 12] = chunk1[21]
            // Action 0: delay=100 (0x64, 0x00), flags = 2 | (1<<6) | (0<<7) = 0x42, code=4
            AssertBytesEqual(new byte[] { 100, 0, 0x42, 4 }, chunk1, 9 + 12, 4, "Action 0 KeyA down + 100ms");
            // Action 1: delay=2 (default), flags = 2 | (0<<6) | (1<<7) = 0x82, code=4
            AssertBytesEqual(new byte[] { 2, 0, 0x82, 4 }, chunk1, 9 + 16, 4, "Action 1 KeyA up (last)");

            byte[] commit = hid.SentReports[2];
            AssertBytesEqual(new byte[] { 0, 85, 16, 165, 34, 0, 0, 0, 5 }, commit, 0, 9, "Macro commit packet");
        }

        private static void Test_ResetMacroDataFailureDoesNotAbortFactoryReset()
        {
            MockHidTransport hid = new MockHidTransport();
            hid.WriteInterceptor = delegate(byte[] pkt)
            {
                return pkt[0] != 6; // simulate Report ID 0x06 rejected
            };
            Jdm11Client client = new Jdm11Client(hid);
            client.RestoreFactorySettings();

            AssertEqual(3, hid.SentReports.Count, "ResetKeys + SetConfig + ResetMacro all attempted");
            AssertEqual((byte)9, hid.SentReports[0][2], "ResetKeys sent");
            AssertEqual((byte)15, hid.SentReports[1][2], "SetConfig sent");
            AssertEqual((byte)6, hid.SentReports[2][0], "ResetMacro ReportID 6 attempted");
        }

        private static void Test_SleepingMouseTimeoutReturnsCleanly()
        {
            MockHidTransport hid = new MockHidTransport(Jdm11Constants.VendorIdDongle);
            Jdm11Client client = new Jdm11Client(hid);
            int status = client.GetConnectStatus();
            string info = client.GetMouseInfo();
            AssertEqual(0, status, "Timeout connect status = 0");
            AssertEqual("", info, "Timeout mouse info = empty");
        }

        private static void Test_UnsolicitedInputReportsRaiseEvents()
        {
            MockHidTransport hid = new MockHidTransport(Jdm11Constants.VendorIdDongle);
            Jdm11Client client = new Jdm11Client(hid);
            int gotDpi = -1, gotRate = -1, gotBat = -1, gotCharge = -1, gotStatus = -1;
            client.LiveDpiOrRateChanged += delegate(int d, int r) { gotDpi = d; gotRate = r; };
            client.BatteryUpdated += delegate(int b, int c) { gotBat = b; gotCharge = c; };
            client.MouseStatusChanged += delegate(int s) { gotStatus = s; };

            byte[] p1 = new byte[64]; p1[0] = 0xAA; p1[1] = 0xFA; p1[8] = 0x10; p1[9] = 3; p1[10] = 4;
            hid.SimulateUnsolicited(p1);
            byte[] p2 = new byte[64]; p2[0] = 0xAA; p2[1] = 0x30; p2[8] = 85; p2[9] = 1;
            hid.SimulateUnsolicited(p2);
            byte[] p3 = new byte[64]; p3[0] = 0xAA; p3[1] = 0xED; p3[8] = 1;
            hid.SimulateUnsolicited(p3);

            AssertEqual(2, gotDpi, "DPI index o[9]-1");
            AssertEqual(3, gotRate, "ReportRate o[10]-1");
            AssertEqual(85, gotBat, "Battery 85%");
            AssertEqual(1, gotCharge, "ChargeFlag 1");
            AssertEqual(1, gotStatus, "MouseStatus 1");
        }

        private static void Test_MatchesJdm11Filter()
        {
            AssertTrue(HidDevice.MatchesJdm11Filter(Jdm11Constants.VendorIdWired, Jdm11Constants.ProductIdJdm11, 0xFF01, 0x0010), "Wired JDM11");
            AssertTrue(HidDevice.MatchesJdm11Filter(Jdm11Constants.VendorIdDongle, Jdm11Constants.ProductIdJdm11, 0xFF01, 0x0010), "2.4G Dongle JDM11");
            AssertTrue(HidDevice.MatchesJdm11Filter(Jdm11Constants.VendorIdFallback, Jdm11Constants.ProductIdJdm11, 0xFF01, 0x0010), "Fallback VID");
            AssertTrue(!HidDevice.MatchesJdm11Filter(Jdm11Constants.VendorIdWired, Jdm11Constants.ProductIdJdm11, 0x0001, 0x0002), "Reject standard mouse collection");
            AssertTrue(!HidDevice.MatchesJdm11Filter(Jdm11Constants.VendorIdWired, Jdm11Constants.ProductIdJdm11, 0xFF01, 0x0001), "Reject wrong usage");
            AssertTrue(!HidDevice.MatchesJdm11Filter(0x046D, 0xC52B, 0xFF01, 0x0010), "Reject unrelated vendor");
            List<HidDeviceInfo> found = HidDevice.EnumerateMatchingDevices();
            AssertTrue(found != null, "EnumerateMatchingDevices non-null");
        }

        private static void Test_ProfileStoreRoundTripAndFallback()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "jdm11_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                string primary = Path.Combine(tmpDir, "jdm11_data.json");
                string fallback = Path.Combine(tmpDir, "fallback", "jdm11_data.json");
                ProfileStore store = new ProfileStore(primary, fallback);

                AppDataState state = store.Load();
                AssertEqual("tr_TR", state.Language, "Default language tr_TR");
                AssertTrue(state.Profiles.Count >= 1, "Default profile created");

                state.Profiles[0].Config.DpiValues[0] = 1550;
                MacroDefinition m = new MacroDefinition { Name = "Burst", LoopType = 3, CycleCount = 2 };
                m.Actions.Add(new MacroAction { Type = 1, WebCode = "KeyF", Action = "keydown", DelayMs = 15 });
                state.Macros.Add(m);
                store.Save(state);
                AssertEqual(primary, store.ActiveFilePath, "Saved to primary path");

                AppDataState reloaded = new ProfileStore(primary, fallback).Load();
                AssertEqual(1550, reloaded.Profiles[0].Config.DpiValues[0], "Reloaded DPI");
                AssertEqual(1, reloaded.Macros.Count, "Reloaded macro count");
                AssertEqual("Burst", reloaded.Macros[0].Name, "Reloaded macro name");

                // Simulate unwritable primary path (invalid filename char on Windows or non-existent drive)
                string badPrimary = "Z:\\nonexistent_drive_jdm11_test\\locked\\jdm11_data.json";
                ProfileStore fbStore = new ProfileStore(badPrimary, fallback);
                fbStore.Save(state);
                AssertEqual(fallback, fbStore.ActiveFilePath, "Fell back to fallbackPath");
                AssertTrue(File.Exists(fallback), "Fallback file written");
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static void Test_ProfileExportImportRoundTrip()
        {
            string tmpFile = Path.Combine(Path.GetTempPath(), "jdm11_prof_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProfileStore store = new ProfileStore(tmpFile, tmpFile);
                MouseProfile p = new MouseProfile { Name = "FPS_Pro", Active = true };
                p.MouseKeys = new List<MouseKeyMapping>(Jdm11Constants.CreateDefaultMouseKeys());
                p.MouseKeys[4].Type = 16; p.MouseKeys[4].Code1 = 1; p.MouseKeys[4].Code2 = 6;
                p.Config = Jdm11Constants.CreateDefaultConfig();
                p.Config.DpiValues[2] = 4000;
                p.DpiColors[2] = "#123456";

                store.ExportProfile(p, tmpFile);
                MouseProfile imported = store.ImportProfile(tmpFile);
                AssertEqual("FPS_Pro", imported.Name, "Imported profile name");
                AssertEqual(4000, imported.Config.DpiValues[2], "Imported DPI");
                AssertEqual("#123456", imported.DpiColors[2], "Imported DPI color");
                AssertEqual((byte)6, imported.MouseKeys[4].Code2, "Imported key mapping");
            }
            finally
            {
                try { File.Delete(tmpFile); } catch { }
            }
        }

        private static void Test_LocalizationTrAndEn()
        {
            Localization.CurrentLang = "tr_TR";
            AssertEqual("Tuş yeniden atama", Localization.T("keySetting"), "TR keySetting");
            Localization.CurrentLang = "en_US";
            AssertEqual("Key remapping", Localization.T("keySetting"), "EN keySetting");
            AssertEqual("unknownKeyXYZ", Localization.T("unknownKeyXYZ"), "Unknown key fallback");
            Localization.CurrentLang = "tr_TR";
        }

        private static void Test_PinnedOverlappedHelperAndReplyFilter()
        {
            AssertTrue(!HidDevice.IsCommandReplyReport(new byte[] { 0xAA, 0xFA, 0, 0 }), "Filter AA FA");
            AssertTrue(!HidDevice.IsCommandReplyReport(new byte[] { 0xAA, 0x30, 0, 0 }), "Filter AA 30");
            AssertTrue(!HidDevice.IsCommandReplyReport(new byte[] { 0xAA, 0xED, 0, 0 }), "Filter AA ED");
            AssertTrue(HidDevice.IsCommandReplyReport(new byte[] { 0xAA, 0x0E, 0, 0 }), "Allow AA 0E");
            AssertTrue(HidDevice.IsCommandReplyReport(new byte[] { 0xAA, 0x08, 0, 0 }), "Allow AA 08");

            IntPtr ovPtr, bufPtr;
            using (System.Threading.ManualResetEvent evt = new System.Threading.ManualResetEvent(false))
            {
                HidDevice.AllocateUnmanagedOverlapped(65, evt.SafeWaitHandle.DangerousGetHandle(), out ovPtr, out bufPtr);
                try
                {
                    AssertTrue(ovPtr != IntPtr.Zero && bufPtr != IntPtr.Zero, "Allocated unmanaged OVERLAPPED + buffer");
                }
                finally
                {
                    HidDevice.FreeUnmanagedOverlapped(ovPtr, bufPtr);
                }
            }
        }

        private static void Test_MacroLoopTypeFirmwareMapping()
        {
            MacroDefinition def = new MacroDefinition();
            AssertEqual(0, def.LoopType, "Default MacroDefinition.LoopType is 0 (once)");
            AssertEqual(4, Jdm11Constants.MacroLoopFirmwareValues.Length, "4 macro loop modes");
            // Firmware codes: 2=while held, 3=other key, 4=same key, 0=once
            AssertEqual(2, Jdm11Constants.MacroLoopFirmwareValues[0], "Index 0 -> firmware 2");
            AssertEqual(3, Jdm11Constants.MacroLoopFirmwareValues[1], "Index 1 -> firmware 3");
            AssertEqual(4, Jdm11Constants.MacroLoopFirmwareValues[2], "Index 2 -> firmware 4");
            AssertEqual(0, Jdm11Constants.MacroLoopFirmwareValues[3], "Index 3 -> firmware 0");
            AssertEqual(3, Jdm11Constants.FirmwareLoopTypeToUiIndex(0), "Firmware 0 -> UI index 3");
            AssertEqual(0, Jdm11Constants.FirmwareLoopTypeToUiIndex(2), "Firmware 2 -> UI index 0");
        }

        private static void Test_MacroPanelButtonsNotClipped()
        {
            using (MainForm form = new MainForm())
            {
                form.Size = new System.Drawing.Size(1080, 720);
                IntPtr h = form.Handle;
                form.ShowMacroTabForTest();
                form.PerformLayout();
                MacroPanel mp = form.MacroPanelForTest;
                mp.PerformLayout();
                AssertTrue(mp.UploadButtonBounds.Bottom <= mp.UploadButtonContainerClientHeight,
                    string.Format("Upload button clipped: bottom={0}, container={1}", mp.UploadButtonBounds.Bottom, mp.UploadButtonContainerClientHeight));
                AssertTrue(mp.DeleteStepButtonBounds.Bottom <= mp.StepButtonsContainerClientHeight,
                    string.Format("DeleteStep button clipped: bottom={0}, container={1}", mp.DeleteStepButtonBounds.Bottom, mp.StepButtonsContainerClientHeight));
            }
        }

        private static void Test_ShouldReconnectLogic()
        {
            AssertTrue(MainForm.ShouldReconnect(true, "pathA", "pathA", true), "Refresh forces reconnect");
            AssertTrue(MainForm.ShouldReconnect(false, "pathA", "pathA", false), "Disconnected forces reconnect");
            AssertTrue(MainForm.ShouldReconnect(true, "pathA", "pathB", false), "Path change triggers reconnect");
            AssertTrue(!MainForm.ShouldReconnect(true, "pathA", "pathA", false), "Same live path skips reconnect");
        }

        private static void Test_SleepingMouseDoesNotOverwriteLocalProfile()
        {
            MouseProfile local = ProfileStore.CreateDefaultProfile();
            local.Config.DpiValues[0] = 1550;
            MouseConfig hwTimedOut = Jdm11Constants.CreateDefaultConfig();
            bool applied = MainForm.ApplyHardwareSyncIfAwake(local, 0, true, Jdm11Constants.CreateDefaultMouseKeys(), hwTimedOut);
            AssertTrue(!applied, "Sleeping + timeout must not overwrite local profile");
            AssertEqual(1550, local.Config.DpiValues[0], "Local DPI preserved on sleep");
        }

        private static void Test_CommandRejectsMismatchedHeader()
        {
            MockHidTransport hid = new MockHidTransport(Jdm11Constants.VendorIdDongle);
            byte[] wrongBatteryReply = new byte[64];
            wrongBatteryReply[0] = 0xAA; wrongBatteryReply[1] = 0x30; wrongBatteryReply[13] = 50;
            hid.ReplyQueue.Enqueue(wrongBatteryReply);

            Jdm11Client client = new Jdm11Client(hid);
            bool timedOut;
            MouseConfig cfg = client.GetMouseConfigInfo(out timedOut);
            AssertTrue(timedOut, "Mismatched 0xAA 0x30 header rejected as invalid/timeout");
            AssertEqual(800, cfg.DpiValues[0], "Fallback default returned on mismatched header");
        }

        private static void Test_NormalizeProfileClampsInvalidBounds()
        {
            string tmpFile = Path.Combine(Path.GetTempPath(), "jdm11_bad_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(tmpFile, "{\"Name\":\"Bad\",\"MouseKeys\":[{\"Index\":0,\"Type\":32,\"Code1\":1},{\"Index\":1,\"Type\":32,\"Code1\":2},{\"Index\":2,\"Type\":32,\"Code1\":4},{\"Index\":3,\"Type\":32,\"Code1\":8},{\"Index\":4,\"Type\":32,\"Code1\":16},{\"Index\":5,\"Type\":33,\"Code1\":85}],\"Config\":{\"DpiCount\":99,\"DpiIndex\":-3,\"ReportRate\":12,\"ScrollFlag\":5,\"DpiValues\":[10,99999,800,1600,3200,6400]}}");
                ProfileStore store = new ProfileStore(tmpFile, tmpFile);
                MouseProfile p = store.ImportProfile(tmpFile);
                AssertEqual(6, p.Config.DpiCount, "Clamped DpiCount");
                AssertEqual(0, p.Config.DpiIndex, "Clamped DpiIndex");
                AssertEqual(3, p.Config.ReportRate, "Clamped ReportRate");
                AssertEqual(0, p.Config.ScrollFlag, "Clamped ScrollFlag");
                AssertEqual(200, p.Config.DpiValues[0], "Clamped min DPI");
                AssertEqual(24000, p.Config.DpiValues[1], "Clamped max DPI");
            }
            finally { try { File.Delete(tmpFile); } catch { } }
        }

        private static void Test_MacroDeleteReindexesKeyBindings()
        {
            MouseKeyMapping[] keys = Jdm11Constants.CreateDefaultMouseKeys();
            keys[3] = new MouseKeyMapping { Index = 3, KeyName = "MacroA", Type = 112, Code1 = 0, Code2 = 1, Code3 = 0 };
            keys[4] = new MouseKeyMapping { Index = 4, KeyName = "MacroB", Type = 112, Code1 = 1, Code2 = 2, Code3 = 2 };
            List<MacroDefinition> remaining = new List<MacroDefinition> { new MacroDefinition { Name = "MacroB", LoopType = 2 } };

            Jdm11Constants.ReindexBindingsOnMacroDelete(keys, 0, remaining);
            AssertEqual((byte)32, keys[3].Type, "Deleted macro binding reset to default Backward");
            AssertEqual((byte)8, keys[3].Code1, "Deleted macro binding default Backward code1=8");
            AssertEqual((byte)112, keys[4].Type, "Following macro binding stays macro");
            AssertEqual((byte)0, keys[4].Code1, "Following macro binding shifted index 1->0");
        }

        private static void Test_ProfileStorePrefersNewerFallbackWhenBothExist()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "jdm11_newer_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                string primary = Path.Combine(tmpDir, "primary.json");
                string fallback = Path.Combine(tmpDir, "fallback.json");
                ProfileStore s1 = new ProfileStore(primary, fallback);
                AppDataState st1 = new AppDataState();
                st1.Profiles.Add(ProfileStore.CreateDefaultProfile());
                st1.Profiles[0].Config.DpiValues[0] = 1100;
                s1.Save(st1);
                File.SetLastWriteTimeUtc(primary, DateTime.UtcNow.AddMinutes(-10));

                ProfileStore s2 = new ProfileStore(fallback, fallback);
                AppDataState st2 = new AppDataState();
                st2.Profiles.Add(ProfileStore.CreateDefaultProfile());
                st2.Profiles[0].Config.DpiValues[0] = 2200;
                s2.Save(st2);
                File.SetLastWriteTimeUtc(fallback, DateTime.UtcNow);

                AppDataState loaded = new ProfileStore(primary, fallback).Load();
                AssertEqual(2200, loaded.Profiles[0].Config.DpiValues[0], "Newer fallback file preferred over older primary");
            }
            finally { try { Directory.Delete(tmpDir, true); } catch { } }
        }

        private static void Test_MainFormInstantiatesCleanly()
        {
            using (MainForm form = new MainForm())
            {
                IntPtr hwnd = form.Handle;
                AssertTrue(hwnd != IntPtr.Zero && form.IsHandleCreated, "MainForm handle created");
                AssertTrue(form.Text.Contains("JDM11"), "MainForm title set");
                AssertTrue(Theme.LoadEmbeddedMouseImage() != null, "Embedded mouse.png loaded");
                AssertTrue(Theme.LoadEmbeddedLogoImage() != null, "Embedded logo.png loaded");
                AssertTrue(form.Icon != null, "MainForm JD icon loaded");
                AssertTrue(form.IsTrayIconInitialized, "MainForm NotifyIcon initialized");
            }
        }

        private static void Test_AppIconAndTrayTooltipFormatting()
        {
            using (System.Drawing.Icon ic = Theme.LoadEmbeddedAppIcon())
            {
                AssertTrue(ic != null && ic.Width > 0, "Embedded jd.ico loaded");
            }
            string disc = MainForm.FormatTrayTooltip("JDM11 Control", "2.4G", -1, false, false, false, "Pil", "Bağlı Değil");
            AssertTrue(disc.Contains("Bağlı Değil"), "Disconnected tooltip");
            string wired = MainForm.FormatTrayTooltip("JDM11 Control", "Kablolu", 100, false, true, true, "Pil", "Bağlı Değil");
            AssertTrue(wired.Contains("USB"), "Wired tooltip");
            string longTip = MainForm.FormatTrayTooltip("JDM11 Control Very Long Application Name Prefix", "2.4G Wireless Mode", 88, true, false, true, "Battery", "Disconnected");
            AssertTrue(longTip.Length <= 63, "Tray tooltip capped at 63 chars for NotifyIcon");
        }

        private sealed class InMemoryStartupStore : IStartupStore
        {
            public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
            public string ReadValue(string name)
            {
                string v;
                return Values.TryGetValue(name, out v) ? v : null;
            }
            public void WriteValue(string name, string value) { Values[name] = value; }
            public void DeleteValue(string name) { Values.Remove(name); }
        }

        private static void Test_StartupManagerRoundTrip()
        {
            InMemoryStartupStore store = new InMemoryStartupStore();
            AssertTrue(!StartupManager.IsEnabled(store), "Initially disabled");
            StartupManager.SetEnabled(true, @"C:\Program Files\JDM11Control\JDM11Control.exe", store);
            AssertTrue(StartupManager.IsEnabled(store), "Enabled after SetEnabled(true)");
            AssertEqual("\"C:\\Program Files\\JDM11Control\\JDM11Control.exe\" --minimized", store.ReadValue(StartupManager.ValueName), "Startup command includes --minimized");
            StartupManager.SetEnabled(false, null, store);
            AssertTrue(!StartupManager.IsEnabled(store), "Disabled after SetEnabled(false)");
        }

        private static void Test_SingleInstanceIpcLoopback()
        {
            string testBase = @"Local\JDM11Test_IPC_" + Guid.NewGuid().ToString("N");
            string received = null;
            using (System.Threading.ManualResetEvent evt = new System.Threading.ManualResetEvent(false))
            using (SingleInstanceManager primary = new SingleInstanceManager(testBase))
            {
                AssertTrue(primary.IsFirstInstance, "Primary owns mutex");
                primary.StartListening(delegate(string cmd)
                {
                    received = cmd;
                    evt.Set();
                });

                using (SingleInstanceManager secondary = new SingleInstanceManager(testBase))
                {
                    AssertTrue(!secondary.IsFirstInstance, "Secondary does not own mutex");
                    bool sent = SingleInstanceManager.SendCommand("SHOW", 1500, testBase);
                    AssertTrue(sent, "Secondary sent SHOW over IPC event");
                }

                AssertTrue(evt.WaitOne(2000), "Primary received IPC command");
                AssertEqual("SHOW", received, "Received SHOW command");
            }
        }

        private static void Test_InstallEngineDefaults()
        {
            string defDir = Jdm11Control.Installer.InstallEngine.GetDefaultInstallDir();
            AssertTrue(defDir.EndsWith("JDM11Control", StringComparison.OrdinalIgnoreCase), "Default dir ends with JDM11Control");
            AssertTrue(defDir.IndexOf("Program Files", StringComparison.OrdinalIgnoreCase) >= 0, "Default dir is under Program Files");
            AssertEqual(@"C:\Program Files\JDM11Control", Jdm11Control.Installer.InstallEngine.NormalizeInstallDir(@"C:\Program Files\JDM11Control\"), "Normalize strips trailing slash");
            AssertEqual("\"C:\\Program Files\\JDM11Control\\JDM11Control.exe\" --minimized",
                Jdm11Control.Installer.InstallEngine.BuildStartupCommand(@"C:\Program Files\JDM11Control\JDM11Control.exe"),
                "Installer startup command format");
        }

        private static void Test_GetConnectStatusViaInputReportAndSuppression()
        {
            MockHidTransport hid = new MockHidTransport(Jdm11Constants.VendorIdDongle);
            hid.WriteInterceptor = delegate(byte[] pkt)
            {
                if (pkt.Length >= 3 && pkt[1] == 0x55 && pkt[2] == 0xED)
                {
                    byte[] reply = new byte[64];
                    reply[0] = 0xAA; reply[1] = 0xED; reply[8] = 2;
                    hid.SimulateUnsolicited(reply);
                }
                return true;
            };

            Jdm11Client client = new Jdm11Client(hid);
            int unsolicitedCount = 0;
            client.MouseStatusChanged += delegate(int s) { unsolicitedCount++; };

            int status = client.GetConnectStatus(500);
            AssertEqual(2, status, "GetConnectStatus receives 0xAA 0xED via InputReport");
            AssertEqual(0, unsolicitedCount, "Awaited GetConnectStatus does not re-trigger MouseStatusChanged");

            byte[] wake = new byte[64];
            wake[0] = 0xAA; wake[1] = 0xED; wake[8] = 2;
            hid.SimulateUnsolicited(wake);
            AssertEqual(1, unsolicitedCount, "Genuine unsolicited 0xAA 0xED raises MouseStatusChanged");
        }

        private static void Test_ChargingNotificationFocusSafetyGate()
        {
            AssertTrue(!MainForm.ShouldShowChargingNotification(false, true, false, 5), "No notification without baseline");
            AssertTrue(!MainForm.ShouldShowChargingNotification(true, true, true, 5), "No duplicate notification if already charging");
            AssertTrue(!MainForm.ShouldShowChargingNotification(true, false, true, 5), "No notification on unplug");
            AssertTrue(!MainForm.ShouldShowChargingNotification(false, true, true, 3), "Suppress notification in D3D fullscreen game (QUNS=3)");
            AssertTrue(!MainForm.ShouldShowChargingNotification(false, true, true, 2), "Suppress notification when busy/fullscreen (QUNS=2)");
            AssertTrue(!MainForm.ShouldShowChargingNotification(false, true, true, 6), "Suppress notification in quiet time (QUNS=6)");
            AssertTrue(MainForm.ShouldShowChargingNotification(false, true, true, 5), "Show notification on false->true transition when desktop accepts notifications");
        }

        [STAThread]
        public static int Main(string[] args)
        {
            RunTest("Test_DefaultConfigMatchesSpec", Test_DefaultConfigMatchesSpec);
            RunTest("Test_DefaultKeysAndKeycodeLookup", Test_DefaultKeysAndKeycodeLookup);
            RunTest("Test_GetAndSetMouseConfigPreservesUntouchedFields", Test_GetAndSetMouseConfigPreservesUntouchedFields);
            RunTest("Test_InvalidConfigResponseFallsBackToDefault", Test_InvalidConfigResponseFallsBackToDefault);
            RunTest("Test_SetMouseKeysAndResetAllMouseKeys", Test_SetMouseKeysAndResetAllMouseKeys);
            RunTest("Test_SetMacroChunkingAndChecksum", Test_SetMacroChunkingAndChecksum);
            RunTest("Test_ResetMacroDataFailureDoesNotAbortFactoryReset", Test_ResetMacroDataFailureDoesNotAbortFactoryReset);
            RunTest("Test_SleepingMouseTimeoutReturnsCleanly", Test_SleepingMouseTimeoutReturnsCleanly);
            RunTest("Test_UnsolicitedInputReportsRaiseEvents", Test_UnsolicitedInputReportsRaiseEvents);
            RunTest("Test_MatchesJdm11Filter", Test_MatchesJdm11Filter);
            RunTest("Test_ProfileStoreRoundTripAndFallback", Test_ProfileStoreRoundTripAndFallback);
            RunTest("Test_ProfileExportImportRoundTrip", Test_ProfileExportImportRoundTrip);
            RunTest("Test_LocalizationTrAndEn", Test_LocalizationTrAndEn);
            RunTest("Test_MainFormInstantiatesCleanly", Test_MainFormInstantiatesCleanly);
            RunTest("Test_PinnedOverlappedHelperAndReplyFilter", Test_PinnedOverlappedHelperAndReplyFilter);
            RunTest("Test_MacroLoopTypeFirmwareMapping", Test_MacroLoopTypeFirmwareMapping);
            RunTest("Test_MacroPanelButtonsNotClipped", Test_MacroPanelButtonsNotClipped);
            RunTest("Test_ShouldReconnectLogic", Test_ShouldReconnectLogic);
            RunTest("Test_SleepingMouseDoesNotOverwriteLocalProfile", Test_SleepingMouseDoesNotOverwriteLocalProfile);
            RunTest("Test_CommandRejectsMismatchedHeader", Test_CommandRejectsMismatchedHeader);
            RunTest("Test_NormalizeProfileClampsInvalidBounds", Test_NormalizeProfileClampsInvalidBounds);
            RunTest("Test_MacroDeleteReindexesKeyBindings", Test_MacroDeleteReindexesKeyBindings);
            RunTest("Test_ProfileStorePrefersNewerFallbackWhenBothExist", Test_ProfileStorePrefersNewerFallbackWhenBothExist);
            RunTest("Test_AppIconAndTrayTooltipFormatting", Test_AppIconAndTrayTooltipFormatting);
            RunTest("Test_StartupManagerRoundTrip", Test_StartupManagerRoundTrip);
            RunTest("Test_SingleInstanceIpcLoopback", Test_SingleInstanceIpcLoopback);
            RunTest("Test_InstallEngineDefaults", Test_InstallEngineDefaults);
            RunTest("Test_GetConnectStatusViaInputReportAndSuppression", Test_GetConnectStatusViaInputReportAndSuppression);
            RunTest("Test_ChargingNotificationFocusSafetyGate", Test_ChargingNotificationFocusSafetyGate);

            Console.WriteLine(string.Format("Summary: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }
    }
}
