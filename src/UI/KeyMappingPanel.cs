using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Jdm11Control.Protocol;
using Jdm11Control.Storage;

namespace Jdm11Control.UI
{
    public class KeyMappingPanel : UserControl
    {
        private MouseProfile _profile;
        private IList<MacroDefinition> _macros = new List<MacroDefinition>();
        private Action<MouseKeyMapping[]> _onKeysChanged;
        private Action<string, bool> _notify;

        private int _selectedSlot = 1; // default Right/Middle editable slot (0 is locked Left)
        private readonly Button[] _slotButtons = new Button[6];
        private PictureBox _mousePic;
        private Label _lblSelectedSlot;

        private TabControl _assignTabs;
        private FlowLayoutPanel _mouseListPanel;
        private FlowLayoutPanel _mediaListPanel;
        private FlowLayoutPanel _systemListPanel;

        private CheckBox _chkCtrl, _chkShift, _chkAlt, _chkWin;
        private ComboBox _cmbKeyboardKey;
        private Button _btnAssignKey;

        private ListBox _lstMacros;
        private NumericUpDown _numMacroCycles;
        private Button _btnAssignMacro;
        private Label _lblNoMacros;

        private readonly List<KeyValuePair<string, byte>> _keyboardChoices = new List<KeyValuePair<string, byte>>();

        public KeyMappingPanel(Action<MouseKeyMapping[]> onKeysChanged, Action<string, bool> notify)
        {
            _onKeysChanged = onKeysChanged;
            _notify = notify;
            Dock = DockStyle.Fill;
            BackColor = Theme.BgDark;
            BuildUi();
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            root.Padding = new Padding(8);
            Controls.Add(root);

            // Left: Mouse image + 6 button callout buttons
            Panel leftCard = Theme.CreateCardPanel();
            leftCard.Dock = DockStyle.Fill;
            leftCard.Margin = new Padding(0, 0, 8, 0);
            root.Controls.Add(leftCard, 0, 0);

            TableLayoutPanel leftLayout = new TableLayoutPanel();
            leftLayout.Dock = DockStyle.Fill;
            leftLayout.ColumnCount = 1;
            leftLayout.RowCount = 2;
            leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
            leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));
            leftCard.Controls.Add(leftLayout);

            _mousePic = new PictureBox();
            _mousePic.Dock = DockStyle.Fill;
            _mousePic.SizeMode = PictureBoxSizeMode.Zoom;
            _mousePic.Image = Theme.LoadEmbeddedMouseImage();
            leftLayout.Controls.Add(_mousePic, 0, 0);

            TableLayoutPanel slotGrid = new TableLayoutPanel();
            slotGrid.Dock = DockStyle.Fill;
            slotGrid.ColumnCount = 2;
            slotGrid.RowCount = 3;
            slotGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            slotGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int r = 0; r < 3; r++) slotGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));
            leftLayout.Controls.Add(slotGrid, 0, 1);

            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                Button b = Theme.CreateButton("");
                b.Dock = DockStyle.Fill;
                b.Margin = new Padding(4);
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.Click += delegate { SelectSlot(idx); };
                _slotButtons[i] = b;
                slotGrid.Controls.Add(b, i % 2, i / 2);
            }

            // Right: Assignment tabs
            Panel rightCard = Theme.CreateCardPanel();
            rightCard.Dock = DockStyle.Fill;
            root.Controls.Add(rightCard, 1, 0);

            _lblSelectedSlot = Theme.CreateLabel("", Theme.FontTitle, Theme.TextPrimary);
            _lblSelectedSlot.Dock = DockStyle.Top;
            _lblSelectedSlot.Padding = new Padding(0, 0, 0, 8);
            rightCard.Controls.Add(_lblSelectedSlot);

            _assignTabs = new TabControl();
            _assignTabs.Dock = DockStyle.Fill;
            _assignTabs.Font = Theme.FontBase;
            rightCard.Controls.Add(_assignTabs);
            _assignTabs.BringToFront();

            TabPage tabMouse = CreateDarkTab("mouse");
            _mouseListPanel = CreateFlowList();
            tabMouse.Controls.Add(_mouseListPanel);
            _assignTabs.TabPages.Add(tabMouse);

            TabPage tabKey = CreateDarkTab("keyboard");
            BuildKeyboardTab(tabKey);
            _assignTabs.TabPages.Add(tabKey);

            TabPage tabMedia = CreateDarkTab("multimedia");
            _mediaListPanel = CreateFlowList();
            tabMedia.Controls.Add(_mediaListPanel);
            _assignTabs.TabPages.Add(tabMedia);

            TabPage tabSys = CreateDarkTab("system");
            _systemListPanel = CreateFlowList();
            tabSys.Controls.Add(_systemListPanel);
            _assignTabs.TabPages.Add(tabSys);

            TabPage tabMacro = CreateDarkTab("macro");
            BuildMacroTab(tabMacro);
            _assignTabs.TabPages.Add(tabMacro);

            PopulateOptionLists();
            RefreshLocalization();
        }

        private TabPage CreateDarkTab(string tag)
        {
            TabPage tp = new TabPage();
            tp.Tag = tag;
            tp.BackColor = Theme.Surface;
            tp.ForeColor = Theme.TextPrimary;
            tp.Padding = new Padding(10);
            return tp;
        }

        private static FlowLayoutPanel CreateFlowList()
        {
            FlowLayoutPanel flp = new FlowLayoutPanel();
            flp.Dock = DockStyle.Fill;
            flp.AutoScroll = true;
            flp.FlowDirection = FlowDirection.LeftToRight;
            flp.WrapContents = true;
            return flp;
        }

        private void BuildKeyboardTab(TabPage tp)
        {
            Panel box = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            tp.Controls.Add(box);

            FlowLayoutPanel mods = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Surface };
            _chkCtrl = new CheckBox { Text = "Ctrl", ForeColor = Theme.TextPrimary, AutoSize = true, Margin = new Padding(4, 10, 14, 4) };
            _chkShift = new CheckBox { Text = "Shift", ForeColor = Theme.TextPrimary, AutoSize = true, Margin = new Padding(4, 10, 14, 4) };
            _chkAlt = new CheckBox { Text = "Alt", ForeColor = Theme.TextPrimary, AutoSize = true, Margin = new Padding(4, 10, 14, 4) };
            _chkWin = new CheckBox { Text = "Win", ForeColor = Theme.TextPrimary, AutoSize = true, Margin = new Padding(4, 10, 14, 4) };
            mods.Controls.AddRange(new Control[] { _chkCtrl, _chkShift, _chkAlt, _chkWin });

            _cmbKeyboardKey = new ComboBox();
            _cmbKeyboardKey.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbKeyboardKey.BackColor = Theme.Card;
            _cmbKeyboardKey.ForeColor = Theme.TextPrimary;
            _cmbKeyboardKey.Font = Theme.FontBase;
            _cmbKeyboardKey.Width = 260;
            _cmbKeyboardKey.Location = new Point(4, 56);

            foreach (KeyValuePair<string, byte> kv in Jdm11Constants.JsCodeToHidUsage)
            {
                if (kv.Value >= 224) continue; // modifiers handled by checkboxes
                _keyboardChoices.Add(new KeyValuePair<string, byte>(Jdm11Constants.HidUsageToDisplayName(kv.Value) + " (" + kv.Key + ")", kv.Value));
            }
            _keyboardChoices.Sort(delegate(KeyValuePair<string, byte> a, KeyValuePair<string, byte> b)
            {
                return a.Value.CompareTo(b.Value);
            });
            for (int i = 0; i < _keyboardChoices.Count; i++)
                _cmbKeyboardKey.Items.Add(_keyboardChoices[i].Key);
            if (_cmbKeyboardKey.Items.Count > 0) _cmbKeyboardKey.SelectedIndex = 0;

            _btnAssignKey = Theme.CreateButton("", true);
            _btnAssignKey.Width = 260;
            _btnAssignKey.Location = new Point(4, 100);
            _btnAssignKey.Click += delegate
            {
                if (_cmbKeyboardKey.SelectedIndex < 0) return;
                byte mod = 0;
                if (_chkCtrl.Checked) mod |= 1;
                if (_chkShift.Checked) mod |= 2;
                if (_chkAlt.Checked) mod |= 4;
                if (_chkWin.Checked) mod |= 8;
                byte hid = _keyboardChoices[_cmbKeyboardKey.SelectedIndex].Value;
                AssignTuple(16, mod, hid, 0);
            };

            box.Controls.Add(mods);
            box.Controls.Add(_cmbKeyboardKey);
            box.Controls.Add(_btnAssignKey);
        }

        private void BuildMacroTab(TabPage tp)
        {
            _lblNoMacros = Theme.CreateLabel("", Theme.FontBase, Theme.TextMuted);
            _lblNoMacros.Dock = DockStyle.Top;
            tp.Controls.Add(_lblNoMacros);

            _lstMacros = new ListBox();
            _lstMacros.Dock = DockStyle.Fill;
            _lstMacros.BackColor = Theme.Card;
            _lstMacros.ForeColor = Theme.TextPrimary;
            _lstMacros.BorderStyle = BorderStyle.FixedSingle;
            _lstMacros.Font = Theme.FontBase;
            tp.Controls.Add(_lstMacros);
            _lstMacros.BringToFront();

            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 46, BackColor = Theme.Surface, Padding = new Padding(0, 8, 0, 0) };
            _numMacroCycles = new NumericUpDown { Minimum = 1, Maximum = 255, Value = 1, Width = 70, BackColor = Theme.Card, ForeColor = Theme.TextPrimary, Location = new Point(0, 10) };
            _btnAssignMacro = Theme.CreateButton("", true);
            _btnAssignMacro.Width = 210;
            _btnAssignMacro.Location = new Point(82, 6);
            _btnAssignMacro.Click += delegate
            {
                int idx = _lstMacros.SelectedIndex;
                if (idx < 0 || idx >= _macros.Count) return;
                MacroDefinition m = _macros[idx];
                byte cycles = (byte)Math.Min(255, Math.Max(1, (int)_numMacroCycles.Value));
                AssignTuple(112, (byte)idx, cycles, (byte)m.LoopType);
            };
            bottom.Controls.Add(_numMacroCycles);
            bottom.Controls.Add(_btnAssignMacro);
            tp.Controls.Add(bottom);
        }

        private void PopulateOptionLists()
        {
            _mouseListPanel.Controls.Clear();
            _mediaListPanel.Controls.Clear();
            _systemListPanel.Controls.Clear();

            for (int i = 0; i < Jdm11Constants.AllKeyOptions.Count; i++)
            {
                KeyOption opt = Jdm11Constants.AllKeyOptions[i];
                Button btn = Theme.CreateButton(Localization.T(opt.LangKey));
                btn.Tag = opt;
                btn.Width = 195;
                btn.Height = 36;
                btn.Margin = new Padding(4);
                btn.Click += delegate { AssignTuple(opt.Type, opt.Code1, opt.Code2, opt.Code3); };

                if (opt.Category == "mouse") _mouseListPanel.Controls.Add(btn);
                else if (opt.Category == "media") _mediaListPanel.Controls.Add(btn);
                else _systemListPanel.Controls.Add(btn);
            }
        }

        public void BindState(MouseProfile profile, IList<MacroDefinition> macros)
        {
            _profile = profile;
            _macros = macros ?? new List<MacroDefinition>();
            RefreshMacroList();
            RefreshSlotButtons();
        }

        public void RefreshMacroList()
        {
            _lstMacros.Items.Clear();
            for (int i = 0; i < _macros.Count; i++)
                _lstMacros.Items.Add(string.Format("{0}. {1}", i + 1, _macros[i].Name));
            if (_lstMacros.Items.Count > 0) _lstMacros.SelectedIndex = 0;
            _lblNoMacros.Visible = _macros.Count == 0;
            RefreshSlotButtons();
        }

        private void SelectSlot(int idx)
        {
            if (idx == 0)
            {
                if (_notify != null) _notify(Localization.T("leftBtnNoChange"), true);
                return;
            }
            _selectedSlot = idx;
            RefreshSlotButtons();
        }

        private void AssignTuple(byte type, byte c1, byte c2, byte c3)
        {
            if (_profile == null || _profile.MouseKeys == null || _selectedSlot <= 0 || _selectedSlot >= _profile.MouseKeys.Count)
            {
                if (_selectedSlot == 0 && _notify != null) _notify(Localization.T("leftBtnNoChange"), true);
                return;
            }

            MouseKeyMapping target = _profile.MouseKeys[_selectedSlot];
            target.Type = type;
            target.Code1 = c1;
            target.Code2 = c2;
            target.Code3 = c3;
            target.KeyName = Jdm11Constants.DescribeKeyTuple(type, c1, c2, c3, Localization.T);

            RefreshSlotButtons();
            if (_onKeysChanged != null) _onKeysChanged(_profile.MouseKeys.ToArray());
        }

        private void RefreshSlotButtons()
        {
            string[] slotNames = new string[]
            {
                Localization.T("leftButton"),
                Localization.T("rightButton"),
                Localization.T("middleButton"),
                Localization.T("backward"),
                Localization.T("forward"),
                "DPI"
            };

            for (int i = 0; i < 6; i++)
            {
                string assigned = "...";
                if (_profile != null && _profile.MouseKeys != null && i < _profile.MouseKeys.Count)
                {
                    MouseKeyMapping k = _profile.MouseKeys[i];
                    if (k.Type == 112 && k.Code1 < _macros.Count)
                        assigned = _macros[k.Code1].Name;
                    else
                        assigned = Jdm11Constants.DescribeKeyTuple(k.Type, k.Code1, k.Code2, k.Code3, Localization.T);
                }

                bool selected = (i == _selectedSlot);
                _slotButtons[i].Text = string.Format("{0}. {1}\r\n{2}", i + 1, slotNames[i], assigned);
                _slotButtons[i].BackColor = i == 0 ? Theme.Surface : (selected ? Theme.Accent : Theme.CardHover);
                _slotButtons[i].FlatAppearance.BorderColor = selected ? Theme.Accent : Theme.Border;
            }

            if (_selectedSlot >= 0 && _selectedSlot < slotNames.Length)
                _lblSelectedSlot.Text = string.Format("{0}: {1}", Localization.T("selectTargetKey"), slotNames[_selectedSlot]);
        }

        public void RefreshLocalization()
        {
            foreach (TabPage tp in _assignTabs.TabPages)
            {
                string tag = tp.Tag as string;
                if (!string.IsNullOrEmpty(tag)) tp.Text = Localization.T(tag);
            }
            UpdateOptionButtonText(_mouseListPanel);
            UpdateOptionButtonText(_mediaListPanel);
            UpdateOptionButtonText(_systemListPanel);
            _btnAssignKey.Text = Localization.T("applyKeyboardShortcut");
            _btnAssignMacro.Text = Localization.T("applyMacro");
            _lblNoMacros.Text = Localization.T("noMacrosHint");
            RefreshSlotButtons();
        }

        private static void UpdateOptionButtonText(FlowLayoutPanel panel)
        {
            foreach (Control c in panel.Controls)
            {
                Button b = c as Button;
                if (b != null && b.Tag is KeyOption)
                    b.Text = Localization.T(((KeyOption)b.Tag).LangKey);
            }
        }
    }
}
