using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Jdm11Control.Hid;

namespace Jdm11Control.Protocol
{
    public class Jdm11Client
    {
        private readonly IHidTransport _hid;
        private readonly object _cmdLock = new object();
        private readonly object _batLock = new object();
        private ManualResetEventSlim _batteryWaiter;
        private BatteryStatus _pendingBattery;
        private readonly object _statusLock = new object();
        private ManualResetEventSlim _statusWaiter;
        private int? _pendingConnectStatus;

        public event Action<int, int> LiveDpiOrRateChanged;
        public event Action<int> LightModeChanged;
        public event Action<int, int> BatteryUpdated;
        public event Action<int> MouseStatusChanged;

        public bool IsWired
        {
            get { return _hid != null && _hid.VendorId == Jdm11Constants.VendorIdWired; }
        }

        public bool IsConnected
        {
            get { return _hid != null && _hid.IsConnected; }
        }

        public string ProductName
        {
            get { return _hid != null ? _hid.ProductName : "JDM11"; }
        }

        public Jdm11Client(IHidTransport hid)
        {
            if (hid == null) throw new ArgumentNullException("hid");
            _hid = hid;
            _hid.InputReportReceived += HandleInputReport;
        }

        private void HandleInputReport(byte[] o)
        {
            if (o == null || o.Length < 11) return;

            if (o[0] == 0xAA && o[1] == 0xFA)
            {
                if (o[8] == 0x10)
                {
                    Action<int, int> h = LiveDpiOrRateChanged;
                    if (h != null) h(o[9] - 1, o[10] - 1);
                }
                else if (o[8] == 0x11)
                {
                    Action<int> h = LightModeChanged;
                    if (h != null) h(o[9]);
                }
            }
            else if (o[0] == 0xAA && o[1] == 0x30)
            {
                BatteryStatus bs = new BatteryStatus
                {
                    BatteryValue = o[8],
                    ChargeFlag = o[9]
                };
                lock (_batLock)
                {
                    _pendingBattery = bs;
                    if (_batteryWaiter != null) _batteryWaiter.Set();
                }
                Action<int, int> h = BatteryUpdated;
                if (h != null) h(o[8], o[9]);
            }
            else if (o[0] == 0xAA && o[1] == 0xED)
            {
                bool awaited = false;
                lock (_statusLock)
                {
                    if (_statusWaiter != null)
                    {
                        _pendingConnectStatus = o[8];
                        _statusWaiter.Set();
                        awaited = true;
                    }
                }
                if (!awaited)
                {
                    Action<int> h = MouseStatusChanged;
                    if (h != null) h(o[8]);
                }
            }
        }

        private byte[] SendCommand(byte[] payload, out bool writeOk, int timeoutMs = 500)
        {
            byte[] buf = new byte[65];
            if (payload != null)
            {
                int len = Math.Min(65, payload.Length);
                Buffer.BlockCopy(payload, 0, buf, 0, len);
            }

            lock (_cmdLock)
            {
                string err;
                writeOk = _hid.WriteReport(buf, out err);
                if (!writeOk) return new byte[0];
                byte[] reply = _hid.ReadNextInputReport(timeoutMs);
                return reply ?? new byte[0];
            }
        }

        public string GetMouseInfo()
        {
            byte[] cmd = new byte[65];
            cmd[0] = 0; cmd[1] = 85; cmd[2] = 82; cmd[3] = 1; cmd[5] = 26;
            bool ok;
            byte[] t = SendCommand(cmd, out ok);
            if (!ok || t.Length < 32) return "";
            if (t[0] == 170 && t[1] == 82)
            {
                if (t[8] == 0) return "";
                StringBuilder sb = new StringBuilder();
                for (int i = 9; i < 32; i++)
                {
                    if (t[i] == 0) break;
                    sb.Append((char)t[i]);
                }
                return sb.ToString();
            }
            return "";
        }

        public string GetVersionInfo()
        {
            byte[] cmd = new byte[65];
            cmd[0] = 0; cmd[1] = 85; cmd[2] = 3;
            bool ok;
            byte[] t = SendCommand(cmd, out ok);
            if (!ok || t.Length < 26 || t[0] != 170 || t[1] != 3) return "0.0.0";
            return FormatDigitVersion(t[23], t[24], t[25]);
        }

        public string GetDongleVersion()
        {
            byte[] cmd = new byte[65];
            cmd[0] = 0; cmd[1] = 85; cmd[2] = 4;
            bool ok;
            byte[] t = SendCommand(cmd, out ok);
            if (!ok || t.Length < 37 || t[0] != 170 || t[1] != 4) return "0.0.0";
            return FormatDigitVersion(t[32], t[34], t[36]);
        }

        private static string FormatDigitVersion(byte a, byte b, byte c)
        {
            char c1 = (a >= 48 && a <= 57) ? (char)a : '0';
            char c2 = (b >= 48 && b <= 57) ? (char)b : '0';
            char c3 = (c >= 48 && c <= 57) ? (char)c : '0';
            return string.Format("{0}.{1}.{2}", c1, c2, c3);
        }

        public int GetConnectStatus(int timeoutMs = 500)
        {
            byte[] cmd = new byte[65];
            cmd[0] = 0; cmd[1] = 85; cmd[2] = 237; cmd[3] = 1;

            ManualResetEventSlim waiter = new ManualResetEventSlim(false);
            lock (_statusLock)
            {
                _pendingConnectStatus = null;
                _statusWaiter = waiter;
            }
            try
            {
                bool ok;
                byte[] reply = SendCommand(cmd, out ok, 0);
                if (!ok) return 0;
                if (reply != null && reply.Length >= 9 && reply[0] == 170 && reply[1] == 237)
                    return reply[8];

                if (waiter.Wait(timeoutMs))
                {
                    lock (_statusLock)
                    {
                        if (_pendingConnectStatus.HasValue) return _pendingConnectStatus.Value;
                    }
                }
                return 0;
            }
            finally
            {
                lock (_statusLock)
                {
                    if (_statusWaiter == waiter) _statusWaiter = null;
                }
                waiter.Dispose();
            }
        }

        public BatteryStatus GetBatteryInfo(int timeoutMs = 800)
        {
            byte[] cmd = new byte[65];
            cmd[0] = 0; cmd[1] = 85; cmd[2] = 48; cmd[3] = 1; cmd[4] = 11; cmd[5] = 46;
            cmd[6] = 1; cmd[7] = 1; cmd[8] = 1;

            ManualResetEventSlim waiter = new ManualResetEventSlim(false);
            lock (_batLock)
            {
                _pendingBattery = null;
                _batteryWaiter = waiter;
            }
            try
            {
                bool ok;
                byte[] reply = SendCommand(cmd, out ok, 0);
                if (!ok) return null;
                if (reply != null && reply.Length >= 10 && reply[0] == 0xAA && reply[1] == 0x30)
                {
                    return new BatteryStatus { BatteryValue = reply[8], ChargeFlag = reply[9] };
                }
                if (waiter.Wait(timeoutMs))
                {
                    lock (_batLock)
                    {
                        if (_pendingBattery != null) return _pendingBattery;
                    }
                }
                return null;
            }
            finally
            {
                lock (_batLock)
                {
                    if (_batteryWaiter == waiter) _batteryWaiter = null;
                }
                waiter.Dispose();
            }
        }

        public MouseKeyMapping[] GetMouseKeys(MouseKeyMapping[] fallbackKeys)
        {
            byte[] cmd = new byte[65];
            cmd[0] = 0; cmd[1] = 85; cmd[2] = 8; cmd[3] = 1; cmd[4] = 11; cmd[5] = 44;
            bool ok;
            byte[] t = SendCommand(cmd, out ok);
            if (!ok || t.Length < 32 || t[0] != 170 || t[1] != 8)
            {
                return fallbackKeys;
            }
            MouseKeyMapping[] result = new MouseKeyMapping[6];
            for (int i = 0; i < 6; i++)
            {
                byte type = t[8 + 4 * i];
                byte c1 = t[8 + 4 * i + 1];
                byte c2 = t[8 + 4 * i + 2];
                byte c3 = t[8 + 4 * i + 3];
                if ((type == 0 || type == 255) && fallbackKeys != null && i < fallbackKeys.Length)
                {
                    result[i] = fallbackKeys[i].Clone();
                }
                else
                {
                    result[i] = new MouseKeyMapping
                    {
                        Index = i,
                        KeyName = "",
                        Type = type,
                        Code1 = c1,
                        Code2 = c2,
                        Code3 = c3
                    };
                }
            }
            return result;
        }

        public void SetMouseKeys(MouseKeyMapping[] keys)
        {
            byte[] pkt = new byte[64];
            pkt[0] = 0; pkt[1] = 85; pkt[2] = 9; pkt[3] = 165; pkt[4] = 34; pkt[5] = 44;
            Buffer.BlockCopy(Jdm11Constants.Default10SlotRawKeys, 0, pkt, 9, Jdm11Constants.Default10SlotRawKeys.Length);
            if (keys != null)
            {
                int count = Math.Min(6, keys.Length);
                for (int i = 0; i < count; i++)
                {
                    pkt[9 + 4 * i] = keys[i].Type;
                    pkt[9 + 4 * i + 1] = keys[i].Code1;
                    pkt[9 + 4 * i + 2] = keys[i].Code2;
                    pkt[9 + 4 * i + 3] = keys[i].Code3;
                }
            }
            bool ok;
            SendCommand(pkt, out ok);
        }

        public void ResetAllMouseKeys()
        {
            byte[] pkt = new byte[64];
            pkt[0] = 0; pkt[1] = 85; pkt[2] = 9; pkt[3] = 165; pkt[4] = 34; pkt[5] = 44;
            Buffer.BlockCopy(Jdm11Constants.Default10SlotRawKeys, 0, pkt, 9, Jdm11Constants.Default10SlotRawKeys.Length);
            bool ok;
            SendCommand(pkt, out ok);
        }

        private static int ValidateDpi(int val)
        {
            if (val < 50) return 50;
            if (val > 50000) return 50000;
            return val;
        }

        public MouseConfig GetMouseConfigInfo()
        {
            bool timedOut;
            return GetMouseConfigInfo(out timedOut);
        }

        public MouseConfig GetMouseConfigInfo(out bool timedOut)
        {
            byte[] cmd = new byte[65];
            cmd[0] = 0; cmd[1] = 85; cmd[2] = 14; cmd[3] = 1; cmd[4] = 11; cmd[5] = 48;
            bool ok;
            byte[] t = SendCommand(cmd, out ok);
            if (!ok || t.Length < 55)
            {
                timedOut = true;
                return Jdm11Constants.CreateDefaultConfig();
            }
            if ((t[0] != 0 && t[0] != 170) || (t[0] == 170 && t[1] != 14))
            {
                timedOut = true;
                return Jdm11Constants.CreateDefaultConfig();
            }
            timedOut = false;

            bool allZero = t[13] == 0 && t[14] == 0 && t[15] == 0;
            bool allFf = t[13] == 255 && t[14] == 255 && t[15] == 255;
            if (allZero || allFf) return Jdm11Constants.CreateDefaultConfig();

            MouseConfig cfg = new MouseConfig();
            cfg.LightMode = t[9];
            cfg.ReportRate = Math.Max(0, t[10] - 1);
            cfg.DpiCount = Math.Max(1, Math.Min(6, (int)t[11]));
            cfg.DpiIndex = t[12] - 1 > 0 ? t[12] - 1 : 0;
            if (cfg.DpiIndex >= cfg.DpiCount) cfg.DpiIndex = cfg.DpiCount - 1;
            for (int i = 0; i < 6; i++)
            {
                int raw = (t[13 + 2 * i + 1] << 8) | t[13 + 2 * i];
                cfg.DpiValues[i] = ValidateDpi(raw);
            }
            cfg.ScrollFlag = t[48];
            cfg.LodValue = t[49];
            cfg.SensorFlag = t[50];
            cfg.KeyRespond = t[51];
            cfg.SleepLight = t[52];
            cfg.HighspeedMode = t[53];
            cfg.WakeupFlag = (t[54] >> 4) & 0x0F;
            cfg.MoveLightFlag = t[54] & 0x0F;
            return cfg;
        }

        public void SetMouseConfigData(MouseConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException("cfg");
            byte[] t = new byte[65];
            t[0] = 0; t[1] = 85; t[2] = 15; t[3] = 174; t[4] = 10; t[5] = 47;
            t[6] = 1; t[7] = 1; t[8] = 1; t[9] = 0;
            t[10] = (byte)cfg.LightMode;
            t[11] = (byte)(cfg.ReportRate + 1);
            t[12] = (byte)cfg.DpiCount;
            t[13] = (byte)(cfg.DpiIndex + 1);
            for (int i = 0; i < 6; i++)
            {
                int v = cfg.DpiValues[i];
                t[14 + 2 * i] = (byte)(v & 0xFF);
                t[15 + 2 * i] = (byte)((v >> 8) & 0xFF);
            }
            t[49] = (byte)cfg.ScrollFlag;
            t[50] = (byte)cfg.LodValue;
            t[51] = (byte)cfg.SensorFlag;
            t[52] = (byte)cfg.KeyRespond;
            t[53] = (byte)cfg.SleepLight;
            t[54] = (byte)cfg.HighspeedMode;
            t[55] = (byte)(((cfg.WakeupFlag & 0x0F) << 4) | (cfg.MoveLightFlag & 0x0F));
            bool ok;
            SendCommand(t, out ok);
        }

        private class CompiledMacroAction
        {
            public byte Code;
            public string Action;
            public int Delay;
        }

        public void SetMacro(IList<MacroDefinition> macroList, int macroIndex = 0)
        {
            byte[] header = new byte[64];
            int totalActionBytes = 0;
            List<List<CompiledMacroAction>> compiledMacros = new List<List<CompiledMacroAction>>();

            if (macroList != null)
            {
                int maxMacros = Math.Min(32, macroList.Count);
                for (int mIdx = 0; mIdx < maxMacros; mIdx++)
                {
                    MacroDefinition macro = macroList[mIdx];
                    List<CompiledMacroAction> list = new List<CompiledMacroAction>();
                    if (macro != null && macro.Actions != null)
                    {
                        for (int i = 0; i < macro.Actions.Count; i++)
                        {
                            MacroAction act = macro.Actions[i];
                            if (act.Type == 1)
                            {
                                byte code;
                                if (!Jdm11Constants.JsCodeToHidUsage.TryGetValue(act.WebCode ?? "", out code))
                                    code = 0;
                                list.Add(new CompiledMacroAction { Code = code, Action = act.Action, Delay = act.DelayMs });
                            }
                            else if (act.Type == 3)
                            {
                                byte btn = 1;
                                if (act.WebCode == "0") btn = 1;
                                else if (act.WebCode == "1") btn = 4;
                                else if (act.WebCode == "2") btn = 2;
                                else if (act.WebCode == "3") btn = 8;
                                else if (act.WebCode == "4") btn = 16;
                                list.Add(new CompiledMacroAction { Code = btn, Action = act.Action, Delay = act.DelayMs });
                            }
                            else if (act.Type == 2 && list.Count > 0)
                            {
                                int add = act.DelayMs > 0 ? act.DelayMs : 10;
                                list[list.Count - 1].Delay += add;
                            }
                        }
                    }
                    compiledMacros.Add(list);
                    if (list.Count > 0)
                    {
                        int ptr = totalActionBytes + 68;
                        header[2 * mIdx] = (byte)(ptr & 0xFF);
                        header[2 * mIdx + 1] = (byte)((ptr >> 8) & 0xFF);
                        totalActionBytes += 4 * list.Count;
                    }
                    else
                    {
                        header[2 * mIdx] = 64;
                        header[2 * mIdx + 1] = 0;
                    }
                }
            }

            byte[] actionBuf = new byte[totalActionBytes];
            int cursor = 0;
            for (int mIdx = 0; mIdx < compiledMacros.Count; mIdx++)
            {
                List<CompiledMacroAction> list = compiledMacros[mIdx];
                for (int i = 0; i < list.Count; i++)
                {
                    CompiledMacroAction item = list[i];
                    int delay = item.Delay > 0 ? item.Delay : 2;
                    int isLast = (i == list.Count - 1) ? 1 : 0;
                    int isDown = (item.Action == "keydown" || item.Action == "mousedown") ? 1 : 0;
                    int kindBit = item.Code >= 224 ? 1 : ((item.Action == "mousedown" || item.Action == "mouseup") ? 3 : 2);
                    byte flags = (byte)(kindBit | (isDown << 6) | (isLast << 7));
                    byte hidByte = item.Code >= 224 ? (byte)(1 << (item.Code & 15)) : item.Code;

                    actionBuf[cursor] = (byte)(delay & 0xFF);
                    actionBuf[cursor + 1] = (byte)((delay >> 8) & 0xFF);
                    actionBuf[cursor + 2] = flags;
                    actionBuf[cursor + 3] = hidByte;
                    cursor += 4;
                }
            }

            byte[] fullPayload = new byte[64 + 4 + totalActionBytes];
            Buffer.BlockCopy(header, 0, fullPayload, 0, 64);
            fullPayload[64] = 0; fullPayload[65] = 0; fullPayload[66] = 128; fullPayload[67] = 0;
            if (totalActionBytes > 0)
                Buffer.BlockCopy(actionBuf, 0, fullPayload, 68, totalActionBytes);

            int chunkCount = (fullPayload.Length + 55) / 56;
            for (int c = 0; c < chunkCount; c++)
            {
                int srcOff = c * 56;
                int chunkLen = Math.Min(56, fullPayload.Length - srcOff);
                int addr = 2048 * macroIndex + 56 * c;
                byte offLo = (byte)(addr & 0xFF);
                byte offHi = (byte)((addr >> 8) & 0xFF);

                int sum = chunkLen + offLo + offHi;
                for (int k = 0; k < chunkLen; k++) sum += fullPayload[srcOff + k];
                byte checksum = (byte)(sum & 0xFF);

                byte[] pkt = new byte[65];
                pkt[0] = 0; pkt[1] = 85; pkt[2] = 13; pkt[3] = 0; pkt[4] = checksum;
                pkt[5] = (byte)chunkLen; pkt[6] = offLo; pkt[7] = offHi; pkt[8] = 0;
                Buffer.BlockCopy(fullPayload, srcOff, pkt, 9, chunkLen);

                bool ok;
                SendCommand(pkt, out ok);
            }

            bool commitOk;
            SendCommand(new byte[] { 0, 85, 16, 165, 34, 0, 0, 0, 5 }, out commitOk);
        }

        public bool ResetMacroData()
        {
            bool ok;
            SendCommand(new byte[] { 6, 15, 4 }, out ok);
            return ok;
        }

        public void RestoreFactorySettings()
        {
            ResetAllMouseKeys();
            SetMouseConfigData(Jdm11Constants.CreateDefaultConfig());
            ResetMacroData();
        }
    }
}
