using System;
using System.Collections.Generic;

namespace Jdm11Control.Protocol
{
    public class MouseConfig
    {
        public int LightMode { get; set; }
        public int ReportRate { get; set; }
        public int DpiIndex { get; set; }
        public int DpiCount { get; set; }
        public int[] DpiValues { get; set; }
        public int ScrollFlag { get; set; }
        public int LodValue { get; set; }
        public int SensorFlag { get; set; }
        public int KeyRespond { get; set; }
        public int SleepLight { get; set; }
        public int HighspeedMode { get; set; }
        public int WakeupFlag { get; set; }
        public int MoveLightFlag { get; set; }

        public MouseConfig()
        {
            DpiValues = new int[6] { 800, 1600, 3600, 6400, 9600, 12000 };
        }

        public MouseConfig Clone()
        {
            MouseConfig copy = new MouseConfig();
            copy.LightMode = LightMode;
            copy.ReportRate = ReportRate;
            copy.DpiIndex = DpiIndex;
            copy.DpiCount = DpiCount;
            copy.DpiValues = (int[])DpiValues.Clone();
            copy.ScrollFlag = ScrollFlag;
            copy.LodValue = LodValue;
            copy.SensorFlag = SensorFlag;
            copy.KeyRespond = KeyRespond;
            copy.SleepLight = SleepLight;
            copy.HighspeedMode = HighspeedMode;
            copy.WakeupFlag = WakeupFlag;
            copy.MoveLightFlag = MoveLightFlag;
            return copy;
        }
    }

    public class MouseKeyMapping
    {
        public int Index { get; set; }
        public string KeyName { get; set; }
        public byte Type { get; set; }
        public byte Code1 { get; set; }
        public byte Code2 { get; set; }
        public byte Code3 { get; set; }

        public MouseKeyMapping()
        {
            KeyName = "";
        }

        public MouseKeyMapping Clone()
        {
            MouseKeyMapping copy = new MouseKeyMapping();
            copy.Index = Index;
            copy.KeyName = KeyName;
            copy.Type = Type;
            copy.Code1 = Code1;
            copy.Code2 = Code2;
            copy.Code3 = Code3;
            return copy;
        }
    }

    public class MacroAction
    {
        public int Type { get; set; }       // 1=Keyboard, 2=Delay, 3=Mouse
        public string WebCode { get; set; } // e.g. "KeyA" or "0".."4"
        public string Action { get; set; }  // "keydown","keyup","mousedown","mouseup","time"
        public int DelayMs { get; set; }

        public MacroAction()
        {
            WebCode = "";
            Action = "";
        }

        public MacroAction Clone()
        {
            MacroAction copy = new MacroAction();
            copy.Type = Type;
            copy.WebCode = WebCode;
            copy.Action = Action;
            copy.DelayMs = DelayMs;
            return copy;
        }
    }

    public class MacroDefinition
    {
        public string Name { get; set; }
        public int LoopType { get; set; }   // 0=while held, 1=until other key, 2=until same key, 3=once
        public int CycleCount { get; set; } // 1..255
        public List<MacroAction> Actions { get; set; }

        public MacroDefinition()
        {
            Name = "";
            LoopType = 0; // firmware 0 = Run once / cycle
            CycleCount = 1;
            Actions = new List<MacroAction>();
        }

        public MacroDefinition Clone()
        {
            MacroDefinition copy = new MacroDefinition();
            copy.Name = Name;
            copy.LoopType = LoopType;
            copy.CycleCount = CycleCount;
            for (int i = 0; i < Actions.Count; i++)
                copy.Actions.Add(Actions[i].Clone());
            return copy;
        }
    }

    public class MouseProfile
    {
        public string Name { get; set; }
        public bool Active { get; set; }
        public List<MouseKeyMapping> MouseKeys { get; set; }
        public MouseConfig Config { get; set; }
        public string[] DpiColors { get; set; }

        public MouseProfile()
        {
            Name = "onboardConfig";
            MouseKeys = new List<MouseKeyMapping>();
            Config = new MouseConfig();
            DpiColors = new string[] { "#0000FF", "#00FF00", "#FF0000", "#FFFF00", "#800080", "#FFFFFF" };
        }

        public MouseProfile Clone()
        {
            MouseProfile copy = new MouseProfile();
            copy.Name = Name;
            copy.Active = Active;
            copy.Config = Config != null ? Config.Clone() : new MouseConfig();
            copy.DpiColors = DpiColors != null ? (string[])DpiColors.Clone() : new string[6];
            for (int i = 0; i < MouseKeys.Count; i++)
                copy.MouseKeys.Add(MouseKeys[i].Clone());
            return copy;
        }
    }

    public class BatteryStatus
    {
        public int BatteryValue { get; set; }
        public int ChargeFlag { get; set; }
    }

    public class KeyOption
    {
        public string Name { get; set; }
        public string LangKey { get; set; }
        public string Category { get; set; }
        public byte Type { get; set; }
        public byte Code1 { get; set; }
        public byte Code2 { get; set; }
        public byte Code3 { get; set; }

        public KeyOption(string name, string langKey, string category, byte type, byte code1, byte code2, byte code3)
        {
            Name = name;
            LangKey = langKey;
            Category = category;
            Type = type;
            Code1 = code1;
            Code2 = code2;
            Code3 = code3;
        }
    }
}
