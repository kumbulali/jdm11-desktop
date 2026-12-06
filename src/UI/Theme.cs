using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Jdm11Control.UI
{
    public static class Theme
    {
        public static readonly Color BgDark = Color.FromArgb(19, 17, 28);        // #13111C
        public static readonly Color Surface = Color.FromArgb(29, 24, 44);       // #1D182C
        public static readonly Color Card = Color.FromArgb(36, 30, 56);          // #241E38
        public static readonly Color CardHover = Color.FromArgb(46, 38, 71);     // #2E2647
        public static readonly Color Border = Color.FromArgb(58, 49, 84);        // #3A3154
        public static readonly Color Accent = Color.FromArgb(255, 80, 25);       // #FF5019
        public static readonly Color AccentHover = Color.FromArgb(255, 115, 55);
        public static readonly Color TextPrimary = Color.FromArgb(245, 245, 250);
        public static readonly Color TextMuted = Color.FromArgb(167, 162, 189);
        public static readonly Color Success = Color.FromArgb(50, 170, 112);
        public static readonly Color Warning = Color.FromArgb(245, 156, 37);

        public static readonly Font FontBase = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        public static readonly Font FontBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font FontTitle = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular);

        private static Image _cachedMouseImage;
        private static Image _cachedLogoImage;

        public static Image LoadEmbeddedMouseImage()
        {
            if (_cachedMouseImage != null) return _cachedMouseImage;
            _cachedMouseImage = LoadEmbeddedImage("JDM11Control.mouse.png");
            return _cachedMouseImage;
        }

        public static Image LoadEmbeddedLogoImage()
        {
            if (_cachedLogoImage != null) return _cachedLogoImage;
            _cachedLogoImage = LoadEmbeddedImage("JDM11Control.logo.png");
            return _cachedLogoImage;
        }

        private static Image LoadEmbeddedImage(string resourceName)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(resourceName))
                {
                    if (s != null) return Image.FromStream(s);
                }
            }
            catch { }
            return null;
        }

        public static Icon LoadEmbeddedAppIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("JDM11Control.jd.ico"))
                {
                    if (s != null)
                        return new Icon(s);
                }
            }
            catch { }

            try
            {
                string exe = Application.ExecutablePath;
                if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                    return Icon.ExtractAssociatedIcon(exe);
            }
            catch { }
            return null;
        }

        public static Button CreateButton(string text, bool primary = false)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = primary ? 0 : 1;
            btn.FlatAppearance.BorderColor = Border;
            btn.BackColor = primary ? Accent : Card;
            btn.ForeColor = TextPrimary;
            btn.Font = primary ? FontBold : FontBase;
            btn.Cursor = Cursors.Hand;
            btn.Height = 34;
            btn.Padding = new Padding(8, 0, 8, 0);
            return btn;
        }

        public static Label CreateLabel(string text, Font font = null, Color? color = null)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            lbl.Font = font ?? FontBase;
            lbl.ForeColor = color ?? TextPrimary;
            lbl.BackColor = Color.Transparent;
            return lbl;
        }

        public static Panel CreateCardPanel()
        {
            Panel p = new Panel();
            p.BackColor = Card;
            p.Padding = new Padding(12);
            return p;
        }

        public static Color ParseHexColor(string hex, Color fallback)
        {
            try
            {
                if (string.IsNullOrEmpty(hex)) return fallback;
                return ColorTranslator.FromHtml(hex);
            }
            catch
            {
                return fallback;
            }
        }

        public static string ToHexColor(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public static string WinFormsKeyToJsCode(Keys key)
        {
            Keys k = key & Keys.KeyCode;
            if (k >= Keys.A && k <= Keys.Z) return "Key" + k.ToString();
            if (k >= Keys.D0 && k <= Keys.D9) return "Digit" + ((int)k - (int)Keys.D0);
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Numpad" + ((int)k - (int)Keys.NumPad0);
            if (k >= Keys.F1 && k <= Keys.F24) return k.ToString();
            switch (k)
            {
                case Keys.Return: return "Enter";
                case Keys.Escape: return "Escape";
                case Keys.Back: return "Backspace";
                case Keys.Tab: return "Tab";
                case Keys.Space: return "Space";
                case Keys.OemMinus: return "Minus";
                case Keys.Oemplus: return "Equal";
                case Keys.OemOpenBrackets: return "BracketLeft";
                case Keys.Oem6: return "BracketRight";
                case Keys.Oem5: return "Backslash";
                case Keys.Oem1: return "Semicolon";
                case Keys.Oem7: return "Quote";
                case Keys.Oemtilde: return "Backquote";
                case Keys.Oemcomma: return "Comma";
                case Keys.OemPeriod: return "Period";
                case Keys.OemQuestion: return "Slash";
                case Keys.Capital: return "CapsLock";
                case Keys.PrintScreen: return "PrintScreen";
                case Keys.Scroll: return "ScrollLock";
                case Keys.Pause: return "Pause";
                case Keys.Insert: return "Insert";
                case Keys.Home: return "Home";
                case Keys.PageUp: return "PageUp";
                case Keys.Delete: return "Delete";
                case Keys.End: return "End";
                case Keys.PageDown: return "PageDown";
                case Keys.Right: return "ArrowRight";
                case Keys.Left: return "ArrowLeft";
                case Keys.Down: return "ArrowDown";
                case Keys.Up: return "ArrowUp";
                case Keys.NumLock: return "NumLock";
                case Keys.Divide: return "NumpadDivide";
                case Keys.Multiply: return "NumpadMultiply";
                case Keys.Subtract: return "NumpadSubtract";
                case Keys.Add: return "NumpadAdd";
                case Keys.Decimal: return "NumpadDecimal";
                case Keys.LControlKey:
                case Keys.ControlKey: return "ControlLeft";
                case Keys.RControlKey: return "ControlRight";
                case Keys.LShiftKey:
                case Keys.ShiftKey: return "ShiftLeft";
                case Keys.RShiftKey: return "ShiftRight";
                case Keys.LMenu:
                case Keys.Menu: return "AltLeft";
                case Keys.RMenu: return "AltRight";
                case Keys.LWin: return "MetaLeft";
                case Keys.RWin: return "MetaRight";
                case Keys.Apps: return "ContextMenu";
                default: return null;
            }
        }
    }
}
