using System;
using System.Collections.Generic;

namespace Jdm11Control.Protocol
{
    public static class Jdm11Constants
    {
        public const int VendorIdWired = 43172;    // 0xA8A4
        public const int VendorIdDongle = 43173;   // 0xA8A5
        public const int VendorIdFallback = 14391; // 0x3837
        public const int ProductIdJdm11 = 8789;    // 0x2255
        public const ushort UsagePageVendor = 0xFF01; // 65281
        public const ushort UsageVendor = 0x0010;     // 16

        public static readonly string[] DefaultDpiColors = new string[]
        {
            "#0000FF", "#00FF00", "#FF0000", "#FFFF00", "#800080", "#FFFFFF"
        };

        // UI index -> firmware macro type (2=while held, 3=other key, 4=same key, 0=once/cyclic)
        public static readonly int[] MacroLoopFirmwareValues = new int[] { 2, 3, 4, 0 };

        public static int FirmwareLoopTypeToUiIndex(int firmwareLoopType)
        {
            for (int i = 0; i < MacroLoopFirmwareValues.Length; i++)
            {
                if (MacroLoopFirmwareValues[i] == firmwareLoopType) return i;
            }
            return 3; // default: onceMacro (0)
        }

        public static void ReindexBindingsOnMacroDelete(IList<MouseKeyMapping> keys, int deletedIndex, IList<MacroDefinition> remainingMacros)
        {
            if (keys == null) return;
            MouseKeyMapping[] defaults = CreateDefaultMouseKeys();
            for (int i = 0; i < keys.Count; i++)
            {
                MouseKeyMapping k = keys[i];
                if (k == null || k.Type != 112) continue;
                if (k.Code1 == deletedIndex)
                {
                    if (i < defaults.Length)
                    {
                        k.Type = defaults[i].Type;
                        k.Code1 = defaults[i].Code1;
                        k.Code2 = defaults[i].Code2;
                        k.Code3 = defaults[i].Code3;
                        k.KeyName = defaults[i].KeyName;
                    }
                }
                else if (k.Code1 > deletedIndex)
                {
                    k.Code1 = (byte)(k.Code1 - 1);
                    if (remainingMacros != null && k.Code1 < remainingMacros.Count)
                        k.KeyName = remainingMacros[k.Code1].Name;
                }
            }
        }

        // Exact 10-slot default key table from 217.js setMouseKeys / resetAllMouseKeys (offsets 9..48)
        public static readonly byte[] Default10SlotRawKeys = new byte[]
        {
            32, 1, 0, 0,      // 0: Left
            32, 2, 0, 0,      // 1: Right
            32, 4, 0, 0,      // 2: Middle
            32, 8, 0, 0,      // 3: Backward
            32, 16, 0, 0,     // 4: Forward
            33, 85, 0, 0,     // 5: DPI Loop+
            33, 56, 1, 0,     // 6: Scroll Up
            33, 56, 255, 0,   // 7: Scroll Down
            33, 170, 0, 0,    // 8: DPI-
            33, 97, 0, 0      // 9: FireKey
        };

        public static MouseConfig CreateDefaultConfig()
        {
            MouseConfig cfg = new MouseConfig();
            cfg.LightMode = 0;
            cfg.ReportRate = 3; // 1000 Hz
            cfg.DpiIndex = 1;   // Stage 2 (1600)
            cfg.DpiCount = 6;
            cfg.DpiValues = new int[] { 800, 1600, 3600, 6400, 9600, 12000 };
            cfg.ScrollFlag = 0;
            cfg.LodValue = 1;
            cfg.SensorFlag = 0;
            cfg.KeyRespond = 8;
            cfg.SleepLight = 10;
            cfg.HighspeedMode = 0;
            cfg.WakeupFlag = 0;
            cfg.MoveLightFlag = 0;
            return cfg;
        }

        public static MouseKeyMapping[] CreateDefaultMouseKeys()
        {
            return new MouseKeyMapping[]
            {
                new MouseKeyMapping { Index = 0, KeyName = "leftButton", Type = 32, Code1 = 1, Code2 = 0, Code3 = 0 },
                new MouseKeyMapping { Index = 1, KeyName = "rightButton", Type = 32, Code1 = 2, Code2 = 0, Code3 = 0 },
                new MouseKeyMapping { Index = 2, KeyName = "middleButton", Type = 32, Code1 = 4, Code2 = 0, Code3 = 0 },
                new MouseKeyMapping { Index = 3, KeyName = "backward", Type = 32, Code1 = 8, Code2 = 0, Code3 = 0 },
                new MouseKeyMapping { Index = 4, KeyName = "forward", Type = 32, Code1 = 16, Code2 = 0, Code3 = 0 },
                new MouseKeyMapping { Index = 5, KeyName = "dpi", Type = 33, Code1 = 85, Code2 = 0, Code3 = 0 }
            };
        }

        public static readonly Dictionary<string, byte> JsCodeToHidUsage = BuildJsCodeMap();
        public static readonly List<KeyOption> AllKeyOptions = BuildAllKeyOptions();

        private static Dictionary<string, byte> BuildJsCodeMap()
        {
            Dictionary<string, byte> m = new Dictionary<string, byte>();
            m["KeyA"] = 4; m["KeyB"] = 5; m["KeyC"] = 6; m["KeyD"] = 7; m["KeyE"] = 8; m["KeyF"] = 9;
            m["KeyG"] = 10; m["KeyH"] = 11; m["KeyI"] = 12; m["KeyJ"] = 13; m["KeyK"] = 14; m["KeyL"] = 15;
            m["KeyM"] = 16; m["KeyN"] = 17; m["KeyO"] = 18; m["KeyP"] = 19; m["KeyQ"] = 20; m["KeyR"] = 21;
            m["KeyS"] = 22; m["KeyT"] = 23; m["KeyU"] = 24; m["KeyV"] = 25; m["KeyW"] = 26; m["KeyX"] = 27;
            m["KeyY"] = 28; m["KeyZ"] = 29;
            m["Digit1"] = 30; m["Digit2"] = 31; m["Digit3"] = 32; m["Digit4"] = 33; m["Digit5"] = 34;
            m["Digit6"] = 35; m["Digit7"] = 36; m["Digit8"] = 37; m["Digit9"] = 38; m["Digit0"] = 39;
            m["Enter"] = 40; m["Escape"] = 41; m["Backspace"] = 42; m["Tab"] = 43; m["Space"] = 44;
            m["Minus"] = 45; m["Equal"] = 46; m["BracketLeft"] = 47; m["BracketRight"] = 48; m["Backslash"] = 49;
            m["Semicolon"] = 51; m["Quote"] = 52; m["Backquote"] = 53; m["Comma"] = 54; m["Period"] = 55; m["Slash"] = 56;
            m["CapsLock"] = 57;
            m["F1"] = 58; m["F2"] = 59; m["F3"] = 60; m["F4"] = 61; m["F5"] = 62; m["F6"] = 63;
            m["F7"] = 64; m["F8"] = 65; m["F9"] = 66; m["F10"] = 67; m["F11"] = 68; m["F12"] = 69;
            m["PrintScreen"] = 70; m["ScrollLock"] = 71; m["Pause"] = 72; m["Insert"] = 73; m["Home"] = 74;
            m["PageUp"] = 75; m["Delete"] = 76; m["End"] = 77; m["PageDown"] = 78;
            m["ArrowRight"] = 79; m["ArrowLeft"] = 80; m["ArrowDown"] = 81; m["ArrowUp"] = 82;
            m["NumLock"] = 83; m["NumpadDivide"] = 84; m["NumpadMultiply"] = 85; m["NumpadSubtract"] = 86;
            m["NumpadAdd"] = 87; m["NumpadEnter"] = 88;
            m["Numpad1"] = 89; m["Numpad2"] = 90; m["Numpad3"] = 91; m["Numpad4"] = 92; m["Numpad5"] = 93;
            m["Numpad6"] = 94; m["Numpad7"] = 95; m["Numpad8"] = 96; m["Numpad9"] = 97; m["Numpad0"] = 98;
            m["NumpadDecimal"] = 99; m["ContextMenu"] = 101; m["NumpadEqual"] = 103;
            m["F13"] = 104; m["F14"] = 105; m["F15"] = 106; m["F16"] = 107; m["F17"] = 108; m["F18"] = 109;
            m["F19"] = 110; m["F20"] = 111; m["F21"] = 112; m["F22"] = 113; m["F23"] = 114; m["F24"] = 115;
            m["Help"] = 117; m["IntlRo"] = 135; m["IntlYen"] = 137;
            m["AudioVolumeMute"] = 168; m["AudioVolumeUp"] = 169; m["AudioVolumeDown"] = 170;
            m["ControlLeft"] = 224; m["ShiftLeft"] = 225; m["AltLeft"] = 226; m["MetaLeft"] = 227;
            m["ControlRight"] = 228; m["ShiftRight"] = 229; m["AltRight"] = 230; m["MetaRight"] = 231;
            return m;
        }

        private static List<KeyOption> BuildAllKeyOptions()
        {
            List<KeyOption> list = new List<KeyOption>();

            // Mouse
            list.Add(new KeyOption("leftButton", "leftButton", "mouse", 32, 1, 0, 0));
            list.Add(new KeyOption("rightButton", "rightButton", "mouse", 32, 2, 0, 0));
            list.Add(new KeyOption("middleButton", "middleButton", "mouse", 32, 4, 0, 0));
            list.Add(new KeyOption("backward", "backward", "mouse", 32, 8, 0, 0));
            list.Add(new KeyOption("forward", "forward", "mouse", 32, 16, 0, 0));
            list.Add(new KeyOption("scrollUp", "scrollUp", "mouse", 33, 56, 1, 0));
            list.Add(new KeyOption("scrollDown", "scrollDown", "mouse", 33, 56, 255, 0));
            list.Add(new KeyOption("DPI", "dpiSwitch", "mouse", 33, 85, 0, 0));
            list.Add(new KeyOption("DPI +", "111_dpiadd", "mouse", 240, 1, 1, 0));
            list.Add(new KeyOption("DPI -", "111_dpisubtract", "mouse", 240, 1, 2, 0));
            list.Add(new KeyOption("forbidden", "forbidden", "mouse", 32, 0, 0, 0));

            // Edit / Office
            list.Add(new KeyOption("Ctrl + X", "cut", "media", 16, 1, 27, 0));
            list.Add(new KeyOption("Ctrl + C", "copy", "media", 16, 1, 6, 0));
            list.Add(new KeyOption("Ctrl + V", "paste", "media", 16, 1, 25, 0));
            list.Add(new KeyOption("Ctrl + Z", "undo", "media", 16, 1, 29, 0));
            list.Add(new KeyOption("Ctrl + A", "selectAll", "media", 16, 1, 4, 0));

            // Multimedia
            list.Add(new KeyOption("playPause", "playPause", "media", 48, 205, 0, 0));
            list.Add(new KeyOption("mute", "mute", "media", 48, 226, 0, 0));
            list.Add(new KeyOption("stopPlaying", "stopPlaying", "media", 48, 183, 0, 0));
            list.Add(new KeyOption("previousTrack", "previousTrack", "media", 48, 182, 0, 0));
            list.Add(new KeyOption("nextTrack", "nextTrack", "media", 48, 181, 0, 0));
            list.Add(new KeyOption("volumeUp", "volumeUp", "media", 48, 233, 0, 0));
            list.Add(new KeyOption("volumeDown", "volumeDown", "media", 48, 234, 0, 0));
            list.Add(new KeyOption("multimedia", "multimedia", "media", 48, 131, 1, 0));

            // System & Browser
            list.Add(new KeyOption("screenBrightnessUp", "screenBrightnessUp", "system", 48, 111, 0, 0));
            list.Add(new KeyOption("screenBrightnessDown", "screenBrightnessDown", "system", 48, 112, 0, 0));
            list.Add(new KeyOption("browserHomePage", "browserHomePage", "system", 48, 35, 2, 0));
            list.Add(new KeyOption("browserRefresh", "browserRefresh", "system", 48, 39, 2, 0));
            list.Add(new KeyOption("browserStop", "browserStop", "system", 48, 38, 2, 0));
            list.Add(new KeyOption("browserForward", "browserForward", "system", 48, 37, 2, 0));
            list.Add(new KeyOption("browserBackward", "browserBackward", "system", 48, 36, 2, 0));
            list.Add(new KeyOption("browserSearch", "browserSearch", "system", 48, 33, 2, 0));
            list.Add(new KeyOption("calculator", "calculator", "system", 48, 146, 1, 0));
            list.Add(new KeyOption("myComputer", "myComputer", "system", 48, 148, 1, 0));
            list.Add(new KeyOption("mailbox", "mailbox", "system", 48, 138, 1, 0));
            list.Add(new KeyOption("Win + D", "hideShowDesktop", "system", 16, 8, 7, 0));
            list.Add(new KeyOption("Win + E", "fileExplorer", "system", 16, 8, 8, 0));
            list.Add(new KeyOption("Win + L", "lockScreen", "system", 16, 8, 15, 0));
            list.Add(new KeyOption("Win + Tab", "taskbar", "system", 16, 8, 43, 0));
            list.Add(new KeyOption("Ctrl + Shift + Esc", "taskManager", "system", 16, 3, 41, 0));
            list.Add(new KeyOption("Alt + Tab", "appSwitcher", "system", 16, 4, 43, 0));
            list.Add(new KeyOption("Alt + F4", "endApp", "system", 16, 4, 61, 0));

            return list;
        }

        public static string DescribeKeyTuple(byte type, byte code1, byte code2, byte code3, Func<string, string> translate)
        {
            for (int i = 0; i < AllKeyOptions.Count; i++)
            {
                KeyOption opt = AllKeyOptions[i];
                if (opt.Type == type && opt.Code1 == code1 && opt.Code2 == code2 && opt.Code3 == code3)
                    return translate(opt.LangKey);
            }
            if (type == 16)
            {
                List<string> parts = new List<string>();
                if ((code1 & 1) != 0 || (code1 & 16) != 0) parts.Add("CTRL");
                if ((code1 & 8) != 0 || (code1 & 128) != 0) parts.Add("WIN");
                if ((code1 & 4) != 0 || (code1 & 64) != 0) parts.Add("ALT");
                if ((code1 & 2) != 0 || (code1 & 32) != 0) parts.Add("SHIFT");
                string keyLabel = HidUsageToDisplayName(code2);
                if (!string.IsNullOrEmpty(keyLabel)) parts.Add(keyLabel);
                return parts.Count > 0 ? string.Join(" + ", parts.ToArray()) : ("HID #" + code2);
            }
            if (type == 112)
            {
                return translate("macro") + " #" + (code1 + 1);
            }
            return string.Format("({0}, {1}, {2}, {3})", type, code1, code2, code3);
        }

        public static string HidUsageToDisplayName(byte usage)
        {
            if (usage >= 4 && usage <= 29) return ((char)('A' + (usage - 4))).ToString();
            if (usage >= 30 && usage <= 38) return ((char)('1' + (usage - 30))).ToString();
            if (usage == 39) return "0";
            if (usage >= 58 && usage <= 69) return "F" + (usage - 57);
            if (usage >= 104 && usage <= 115) return "F" + (usage - 91);
            switch (usage)
            {
                case 40: return "ENTER";
                case 41: return "ESC";
                case 42: return "BACKSPACE";
                case 43: return "TAB";
                case 44: return "SPACE";
                case 45: return "-";
                case 46: return "=";
                case 47: return "[";
                case 48: return "]";
                case 49: return "\\";
                case 51: return ";";
                case 52: return "'";
                case 53: return "`";
                case 54: return ",";
                case 55: return ".";
                case 56: return "/";
                case 57: return "CAPS";
                case 70: return "PRTSC";
                case 71: return "SCRLK";
                case 72: return "PAUSE";
                case 73: return "INSERT";
                case 74: return "HOME";
                case 75: return "PGUP";
                case 76: return "DELETE";
                case 77: return "END";
                case 78: return "PGDN";
                case 79: return "RIGHT";
                case 80: return "LEFT";
                case 81: return "DOWN";
                case 82: return "UP";
                case 83: return "NUMLOCK";
                case 84: return "NUM /";
                case 85: return "NUM *";
                case 86: return "NUM -";
                case 87: return "NUM +";
                case 88: return "NUM ENTER";
                case 89: return "NUM 1";
                case 90: return "NUM 2";
                case 91: return "NUM 3";
                case 92: return "NUM 4";
                case 93: return "NUM 5";
                case 94: return "NUM 6";
                case 95: return "NUM 7";
                case 96: return "NUM 8";
                case 97: return "NUM 9";
                case 98: return "NUM 0";
                case 99: return "NUM .";
                case 101: return "MENU";
                default: return "Key#" + usage;
            }
        }
    }
}
