using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Jdm11Control.Protocol;
using Jdm11Control.Storage;

namespace Jdm11Control.UI
{
    public class MacroPanel : UserControl
    {
        private IList<MacroDefinition> _macros = new List<MacroDefinition>();
        private Action _onMacrosChangedAndUpload;
        private Action _onMacrosChangedLocalOnly;
        private Action<int> _onMacroDeleted;
        private Action<string, bool> _notify;

        private ListBox _lstMacros;
        private ListBox _lstSteps;
        private ComboBox _cmbLoopType;
        private Button _btnNew, _btnRename, _btnDelete, _btnUpload;
        private Button _btnRecord, _btnAddKey, _btnAddMouse, _btnAddDelay, _btnDelStep;
        private Control _leftBtnsPanel, _stepBtnsPanel;
        private Label _lblRecordTip;

        private bool _isRecording;
        private Stopwatch _recWatch = new Stopwatch();
        private MacroInputFilter _filter;

        public Rectangle UploadButtonBounds { get { return _btnUpload.Bounds; } }
        public int UploadButtonContainerClientHeight { get { return _leftBtnsPanel.ClientSize.Height; } }
        public Rectangle DeleteStepButtonBounds { get { return _btnDelStep.Bounds; } }
        public int StepButtonsContainerClientHeight { get { return _stepBtnsPanel.ClientSize.Height; } }

        public MacroPanel(Action onMacrosChangedAndUpload, Action onMacrosChangedLocalOnly, Action<int> onMacroDeleted, Action<string, bool> notify)
        {
            _onMacrosChangedAndUpload = onMacrosChangedAndUpload;
            _onMacrosChangedLocalOnly = onMacrosChangedLocalOnly;
            _onMacroDeleted = onMacroDeleted;
            _notify = notify;
            Dock = DockStyle.Fill;
            BackColor = Theme.BgDark;
            Padding = new Padding(8);
            BuildUi();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) StopRecording();
            base.Dispose(disposing);
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66f));
            Controls.Add(root);

            // Left: Macro list + CRUD + Save to Mouse
            Panel left = Theme.CreateCardPanel();
            left.Dock = DockStyle.Fill;
            left.Margin = new Padding(0, 0, 8, 0);
            root.Controls.Add(left, 0, 0);

            _lstMacros = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Surface,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.FontBase
            };
            _lstMacros.SelectedIndexChanged += delegate { RefreshStepsList(); };
            left.Controls.Add(_lstMacros);

            TableLayoutPanel leftBtns = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 92,
                ColumnCount = 3,
                RowCount = 2,
                BackColor = Theme.Card,
                Padding = new Padding(0, 8, 0, 0)
            };
            leftBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            leftBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            leftBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));
            leftBtns.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
            leftBtns.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
            _leftBtnsPanel = leftBtns;

            _btnNew = Theme.CreateButton("", false);
            _btnNew.Dock = DockStyle.Fill;
            _btnNew.Margin = new Padding(0, 0, 4, 4);
            _btnNew.Click += delegate { CreateMacro(); };

            _btnRename = Theme.CreateButton("", false);
            _btnRename.Dock = DockStyle.Fill;
            _btnRename.Margin = new Padding(0, 0, 4, 4);
            _btnRename.Click += delegate { RenameSelectedMacro(); };

            _btnDelete = Theme.CreateButton("", false);
            _btnDelete.Dock = DockStyle.Fill;
            _btnDelete.Margin = new Padding(0, 0, 0, 4);
            _btnDelete.Click += delegate { DeleteSelectedMacro(); };

            _btnUpload = Theme.CreateButton("", true);
            _btnUpload.Dock = DockStyle.Fill;
            _btnUpload.Margin = new Padding(0, 4, 0, 0);
            _btnUpload.Click += delegate
            {
                StopRecording();
                if (_onMacrosChangedAndUpload != null) _onMacrosChangedAndUpload();
            };

            leftBtns.Controls.Add(_btnNew, 0, 0);
            leftBtns.Controls.Add(_btnRename, 1, 0);
            leftBtns.Controls.Add(_btnDelete, 2, 0);
            leftBtns.Controls.Add(_btnUpload, 0, 1);
            leftBtns.SetColumnSpan(_btnUpload, 3);
            left.Controls.Add(leftBtns);

            // Right: Loop type, recording bar, steps list, manual adders
            Panel right = Theme.CreateCardPanel();
            right.Dock = DockStyle.Fill;
            root.Controls.Add(right, 1, 0);

            FlowLayoutPanel topBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Card };
            _cmbLoopType = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 230,
                BackColor = Theme.Surface,
                ForeColor = Theme.TextPrimary,
                Margin = new Padding(0, 6, 10, 0)
            };
            _cmbLoopType.SelectedIndexChanged += delegate
            {
                MacroDefinition m = SelectedMacro;
                int idx = _cmbLoopType.SelectedIndex;
                if (m != null && idx >= 0 && idx < Jdm11Constants.MacroLoopFirmwareValues.Length)
                {
                    int fwVal = Jdm11Constants.MacroLoopFirmwareValues[idx];
                    if (m.LoopType != fwVal)
                    {
                        m.LoopType = fwVal;
                        if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
                    }
                }
            };

            _btnRecord = Theme.CreateButton("", true);
            _btnRecord.Width = 140;
            _btnRecord.Click += delegate { ToggleRecording(); };

            topBar.Controls.AddRange(new Control[] { _cmbLoopType, _btnRecord });
            right.Controls.Add(topBar);

            _lblRecordTip = Theme.CreateLabel("", Theme.FontSmall, Theme.TextMuted);
            _lblRecordTip.Dock = DockStyle.Top;
            _lblRecordTip.Padding = new Padding(0, 2, 0, 6);
            right.Controls.Add(_lblRecordTip);
            _lblRecordTip.BringToFront();

            _lstSteps = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Surface,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9.5f)
            };
            right.Controls.Add(_lstSteps);
            _lstSteps.BringToFront();

            TableLayoutPanel stepBtns = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Theme.Card,
                Padding = new Padding(0, 8, 0, 0)
            };
            for (int c = 0; c < 4; c++) stepBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            stepBtns.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _stepBtnsPanel = stepBtns;

            _btnAddKey = Theme.CreateButton("", false); _btnAddKey.Dock = DockStyle.Fill; _btnAddKey.Margin = new Padding(0, 0, 4, 0); _btnAddKey.Click += delegate { AddManualKey(); };
            _btnAddMouse = Theme.CreateButton("", false); _btnAddMouse.Dock = DockStyle.Fill; _btnAddMouse.Margin = new Padding(0, 0, 4, 0); _btnAddMouse.Click += delegate { AddManualMouse(); };
            _btnAddDelay = Theme.CreateButton("", false); _btnAddDelay.Dock = DockStyle.Fill; _btnAddDelay.Margin = new Padding(0, 0, 4, 0); _btnAddDelay.Click += delegate { AddManualDelay(); };
            _btnDelStep = Theme.CreateButton("", false); _btnDelStep.Dock = DockStyle.Fill; _btnDelStep.Margin = new Padding(0); _btnDelStep.Click += delegate { DeleteSelectedStep(); };
            stepBtns.Controls.Add(_btnAddKey, 0, 0);
            stepBtns.Controls.Add(_btnAddMouse, 1, 0);
            stepBtns.Controls.Add(_btnAddDelay, 2, 0);
            stepBtns.Controls.Add(_btnDelStep, 3, 0);
            right.Controls.Add(stepBtns);

            RefreshLocalization();
        }

        private MacroDefinition SelectedMacro
        {
            get
            {
                int idx = _lstMacros.SelectedIndex;
                if (idx >= 0 && idx < _macros.Count) return _macros[idx];
                return null;
            }
        }

        public void BindState(IList<MacroDefinition> macros)
        {
            StopRecording();
            _macros = macros ?? new List<MacroDefinition>();
            RefreshMacroList(0);
        }

        private void RefreshMacroList(int selectIndex)
        {
            _lstMacros.BeginUpdate();
            _lstMacros.Items.Clear();
            for (int i = 0; i < _macros.Count; i++)
                _lstMacros.Items.Add(string.Format("{0}. {1} ({2})", i + 1, _macros[i].Name, _macros[i].Actions.Count));
            if (_lstMacros.Items.Count > 0)
                _lstMacros.SelectedIndex = Math.Max(0, Math.Min(_lstMacros.Items.Count - 1, selectIndex));
            _lstMacros.EndUpdate();
            RefreshStepsList();
        }

        private void RefreshStepsList()
        {
            _lstSteps.BeginUpdate();
            _lstSteps.Items.Clear();
            MacroDefinition m = SelectedMacro;
            if (m != null)
            {
                int uiIdx = Jdm11Constants.FirmwareLoopTypeToUiIndex(m.LoopType);
                if (uiIdx >= 0 && uiIdx < _cmbLoopType.Items.Count)
                    _cmbLoopType.SelectedIndex = uiIdx;
                for (int i = 0; i < m.Actions.Count; i++)
                {
                    MacroAction a = m.Actions[i];
                    if (a.Type == 2)
                        _lstSteps.Items.Add(string.Format("#{0:00}  [DELAY]  {1} ms", i + 1, a.DelayMs));
                    else if (a.Type == 3)
                        _lstSteps.Items.Add(string.Format("#{0:00}  [MOUSE]  {1}  btn={2}", i + 1, a.Action, a.WebCode));
                    else
                        _lstSteps.Items.Add(string.Format("#{0:00}  [KEY]    {1}  {2}", i + 1, a.Action, a.WebCode));
                }
            }
            _lstSteps.EndUpdate();
        }

        private void CreateMacro()
        {
            if (_macros.Count >= 32)
            {
                if (_notify != null) _notify("Max 32 macros", true);
                return;
            }
            string name = PromptText(Localization.T("newMacro"), "Macro " + (_macros.Count + 1));
            if (string.IsNullOrEmpty(name)) return;
            _macros.Add(new MacroDefinition { Name = name, LoopType = 0, CycleCount = 1 });
            if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(_macros.Count - 1);
        }

        private void RenameSelectedMacro()
        {
            MacroDefinition m = SelectedMacro;
            if (m == null) return;
            string name = PromptText(Localization.T("rename"), m.Name);
            if (string.IsNullOrEmpty(name)) return;
            m.Name = name;
            if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(_lstMacros.SelectedIndex);
        }

        private void DeleteSelectedMacro()
        {
            int idx = _lstMacros.SelectedIndex;
            if (idx < 0 || idx >= _macros.Count) return;
            _macros.RemoveAt(idx);
            if (_onMacroDeleted != null) _onMacroDeleted(idx);
            else if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(Math.Max(0, idx - 1));
        }

        private void ToggleRecording()
        {
            if (SelectedMacro == null) CreateMacro();
            if (SelectedMacro == null) return;

            if (_isRecording) StopRecording();
            else StartRecording();
        }

        private void StartRecording()
        {
            _isRecording = true;
            _recWatch.Restart();
            _btnRecord.Text = Localization.T("stopRecording");
            _btnRecord.BackColor = Theme.Warning;
            _filter = new MacroInputFilter(this, _btnRecord);
            Application.AddMessageFilter(_filter);
        }

        private void StopRecording()
        {
            if (!_isRecording) return;
            _isRecording = false;
            _recWatch.Stop();
            if (_filter != null)
            {
                Application.RemoveMessageFilter(_filter);
                _filter = null;
            }
            _btnRecord.Text = Localization.T("startRecording");
            _btnRecord.BackColor = Theme.Accent;
            if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(_lstMacros.SelectedIndex);
        }

        internal void RecordKeyEvent(Keys key, bool isDown)
        {
            MacroDefinition m = SelectedMacro;
            if (!_isRecording || m == null) return;
            string jsCode = Theme.WinFormsKeyToJsCode(key);
            if (string.IsNullOrEmpty(jsCode) || !Jdm11Constants.JsCodeToHidUsage.ContainsKey(jsCode)) return;

            AppendDelayIfNeeded(m);
            m.Actions.Add(new MacroAction { Type = 1, WebCode = jsCode, Action = isDown ? "keydown" : "keyup" });
            RefreshStepsList();
        }

        internal void RecordMouseEvent(string btnCode, bool isDown)
        {
            MacroDefinition m = SelectedMacro;
            if (!_isRecording || m == null) return;
            AppendDelayIfNeeded(m);
            m.Actions.Add(new MacroAction { Type = 3, WebCode = btnCode, Action = isDown ? "mousedown" : "mouseup" });
            RefreshStepsList();
        }

        private void AppendDelayIfNeeded(MacroDefinition m)
        {
            int elapsed = (int)_recWatch.ElapsedMilliseconds;
            _recWatch.Restart();
            if (m.Actions.Count > 0 && elapsed > 0)
            {
                m.Actions.Add(new MacroAction { Type = 2, Action = "time", DelayMs = Math.Min(16000, elapsed) });
            }
        }

        private void AddManualKey()
        {
            MacroDefinition m = SelectedMacro;
            if (m == null) return;
            string code = PromptText("JS Key Code (e.g. KeyA, Space, Enter)", "KeyA");
            if (string.IsNullOrEmpty(code) || !Jdm11Constants.JsCodeToHidUsage.ContainsKey(code))
            {
                if (_notify != null) _notify("Invalid key code: " + code, true);
                return;
            }
            m.Actions.Add(new MacroAction { Type = 1, WebCode = code, Action = "keydown" });
            m.Actions.Add(new MacroAction { Type = 2, Action = "time", DelayMs = 20 });
            m.Actions.Add(new MacroAction { Type = 1, WebCode = code, Action = "keyup" });
            if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(_lstMacros.SelectedIndex);
        }

        private void AddManualMouse()
        {
            MacroDefinition m = SelectedMacro;
            if (m == null) return;
            string btn = PromptText("Mouse button (0=Left, 1=Mid, 2=Right, 3=Back, 4=Fwd)", "0");
            if (btn != "0" && btn != "1" && btn != "2" && btn != "3" && btn != "4") return;
            m.Actions.Add(new MacroAction { Type = 3, WebCode = btn, Action = "mousedown" });
            m.Actions.Add(new MacroAction { Type = 2, Action = "time", DelayMs = 20 });
            m.Actions.Add(new MacroAction { Type = 3, WebCode = btn, Action = "mouseup" });
            if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(_lstMacros.SelectedIndex);
        }

        private void AddManualDelay()
        {
            MacroDefinition m = SelectedMacro;
            if (m == null) return;
            string msStr = PromptText("Delay (ms, 1-16000)", "50");
            int ms;
            if (!int.TryParse(msStr, out ms) || ms < 1 || ms > 16000) return;
            m.Actions.Add(new MacroAction { Type = 2, Action = "time", DelayMs = ms });
            if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(_lstMacros.SelectedIndex);
        }

        private void DeleteSelectedStep()
        {
            MacroDefinition m = SelectedMacro;
            int idx = _lstSteps.SelectedIndex;
            if (m == null || idx < 0 || idx >= m.Actions.Count) return;
            m.Actions.RemoveAt(idx);
            if (_onMacrosChangedLocalOnly != null) _onMacrosChangedLocalOnly();
            RefreshMacroList(_lstMacros.SelectedIndex);
        }

        private static string PromptText(string title, string initial)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = title;
                dlg.Size = new Size(360, 145);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Theme.BgDark;
                dlg.ForeColor = Theme.TextPrimary;

                TextBox tb = new TextBox { Text = initial ?? "", Left = 14, Top = 16, Width = 316, BackColor = Theme.Surface, ForeColor = Theme.TextPrimary };
                Button ok = Theme.CreateButton("OK", true); ok.Left = 160; ok.Top = 58; ok.Width = 80; ok.DialogResult = DialogResult.OK;
                Button cancel = Theme.CreateButton("Cancel", false); cancel.Left = 250; cancel.Top = 58; cancel.Width = 80; cancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.AddRange(new Control[] { tb, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                return dlg.ShowDialog() == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }

        public void RefreshLocalization()
        {
            _btnNew.Text = Localization.T("newMacro");
            _btnRename.Text = Localization.T("rename");
            _btnDelete.Text = Localization.T("delete");
            _btnUpload.Text = Localization.T("saveToMouse");
            _btnRecord.Text = _isRecording ? Localization.T("stopRecording") : Localization.T("startRecording");
            _lblRecordTip.Text = Localization.T("macroRecordTip");
            _btnAddKey.Text = Localization.T("insertKeyboard");
            _btnAddMouse.Text = Localization.T("insertMouse");
            _btnAddDelay.Text = Localization.T("insertDelay");
            _btnDelStep.Text = Localization.T("deleteStep");

            int prevLoop = _cmbLoopType.SelectedIndex;
            _cmbLoopType.Items.Clear();
            _cmbLoopType.Items.Add(Localization.T("cycleWhileHolding"));
            _cmbLoopType.Items.Add(Localization.T("loopOtherKeysPressed"));
            _cmbLoopType.Items.Add(Localization.T("loopSameKeysPressed"));
            _cmbLoopType.Items.Add(Localization.T("onceMacro"));
            _cmbLoopType.SelectedIndex = prevLoop >= 0 ? prevLoop : 3;
        }

        private class MacroInputFilter : IMessageFilter
        {
            private readonly MacroPanel _owner;
            private readonly Control _stopBtn;

            public MacroInputFilter(MacroPanel owner, Control stopBtn)
            {
                _owner = owner;
                _stopBtn = stopBtn;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (Form.ActiveForm == null || !_owner.Visible) return false;

                const int WM_KEYDOWN = 0x0100;
                const int WM_KEYUP = 0x0101;
                const int WM_SYSKEYDOWN = 0x0104;
                const int WM_SYSKEYUP = 0x0105;
                const int WM_LBUTTONDOWN = 0x0201;
                const int WM_LBUTTONUP = 0x0202;
                const int WM_RBUTTONDOWN = 0x0204;
                const int WM_RBUTTONUP = 0x0205;
                const int WM_MBUTTONDOWN = 0x0207;
                const int WM_MBUTTONUP = 0x0208;

                if (m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN)
                {
                    _owner.RecordKeyEvent((Keys)(int)m.WParam, true);
                    return true;
                }
                if (m.Msg == WM_KEYUP || m.Msg == WM_SYSKEYUP)
                {
                    _owner.RecordKeyEvent((Keys)(int)m.WParam, false);
                    return true;
                }

                // Never swallow clicks on the Stop Recording button!
                if (m.HWnd == _stopBtn.Handle) return false;

                if (m.Msg == WM_LBUTTONDOWN) { _owner.RecordMouseEvent("0", true); return true; }
                if (m.Msg == WM_LBUTTONUP) { _owner.RecordMouseEvent("0", false); return true; }
                if (m.Msg == WM_MBUTTONDOWN) { _owner.RecordMouseEvent("1", true); return true; }
                if (m.Msg == WM_MBUTTONUP) { _owner.RecordMouseEvent("1", false); return true; }
                if (m.Msg == WM_RBUTTONDOWN) { _owner.RecordMouseEvent("2", true); return true; }
                if (m.Msg == WM_RBUTTONUP) { _owner.RecordMouseEvent("2", false); return true; }

                return false;
            }
        }
    }
}
