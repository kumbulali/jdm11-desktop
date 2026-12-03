using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Jdm11Control.Protocol;
using Jdm11Control.Storage;

namespace Jdm11Control.UI
{
    public class DevicePanel : UserControl
    {
        private AppDataState _state;
        private ProfileStore _store;
        private Action _onProfilesChanged;
        private Action _onFactoryReset;
        private Action<string, bool> _notify;
        private Action<bool> _onAutoStartChanged;

        private Label _lblMouseFw, _lblDongleFw;
        private Label _lblProfilesTitle, _lblResetTitle, _lblResetTip;
        private Label _lblBgTitle, _lblBgHint;
        private CheckBox _chkAutoStart;
        private bool _suppressAutoStartEvent;
        private ListBox _lstProfiles;
        private Button _btnNewProf, _btnRenameProf, _btnDelProf, _btnImport, _btnExport, _btnFactoryReset;

        public DevicePanel(ProfileStore store, Action onProfilesChanged, Action onFactoryReset, Action<string, bool> notify, Action<bool> onAutoStartChanged = null)
        {
            _store = store;
            _onProfilesChanged = onProfilesChanged;
            _onFactoryReset = onFactoryReset;
            _notify = notify;
            _onAutoStartChanged = onAutoStartChanged;
            Dock = DockStyle.Fill;
            BackColor = Theme.BgDark;
            Padding = new Padding(8);
            BuildUi();
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            Controls.Add(root);

            // Left: Firmware & Factory Reset
            Panel left = Theme.CreateCardPanel();
            left.Dock = DockStyle.Fill;
            left.Margin = new Padding(0, 0, 8, 0);
            left.Padding = new Padding(18);
            root.Controls.Add(left, 0, 0);

            PictureBox pic = new PictureBox
            {
                Dock = DockStyle.Top,
                Height = 145,
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = Theme.LoadEmbeddedMouseImage()
            };
            left.Controls.Add(pic);

            _lblMouseFw = Theme.CreateLabel("Mouse Firmware: --", Theme.FontBold, Theme.TextPrimary);
            _lblMouseFw.Dock = DockStyle.Top;
            _lblMouseFw.Padding = new Padding(0, 8, 0, 4);
            left.Controls.Add(_lblMouseFw);
            _lblMouseFw.BringToFront();

            _lblDongleFw = Theme.CreateLabel("Receiver Firmware: --", Theme.FontBold, Theme.TextPrimary);
            _lblDongleFw.Dock = DockStyle.Top;
            _lblDongleFw.Padding = new Padding(0, 4, 0, 14);
            left.Controls.Add(_lblDongleFw);
            _lblDongleFw.BringToFront();

            _lblResetTitle = Theme.CreateLabel("", Theme.FontTitle, Theme.TextPrimary);
            _lblResetTitle.Dock = DockStyle.Top;
            left.Controls.Add(_lblResetTitle);
            _lblResetTitle.BringToFront();

            _lblResetTip = Theme.CreateLabel("", Theme.FontBase, Theme.TextMuted);
            _lblResetTip.Dock = DockStyle.Top;
            _lblResetTip.MaximumSize = new Size(360, 0);
            _lblResetTip.Padding = new Padding(0, 6, 0, 10);
            left.Controls.Add(_lblResetTip);
            _lblResetTip.BringToFront();

            _btnFactoryReset = Theme.CreateButton("", true);
            _btnFactoryReset.Dock = DockStyle.Top;
            _btnFactoryReset.Height = 38;
            _btnFactoryReset.Click += delegate
            {
                if (MessageBox.Show(Localization.T("resetConfirm"), Localization.T("restoreFactorySetting"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    if (_onFactoryReset != null) _onFactoryReset();
                }
            };
            left.Controls.Add(_btnFactoryReset);
            _btnFactoryReset.BringToFront();

            _lblBgTitle = Theme.CreateLabel("", Theme.FontBold, Theme.TextPrimary);
            _lblBgTitle.Dock = DockStyle.Top;
            _lblBgTitle.Padding = new Padding(0, 16, 0, 4);
            left.Controls.Add(_lblBgTitle);
            _lblBgTitle.BringToFront();

            _chkAutoStart = new CheckBox
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ForeColor = Theme.TextPrimary,
                BackColor = Theme.Card,
                Font = Theme.FontBase,
                Padding = new Padding(0, 2, 0, 2),
                Checked = StartupManager.IsEnabled()
            };
            _chkAutoStart.CheckedChanged += delegate
            {
                if (_suppressAutoStartEvent) return;
                if (_onAutoStartChanged != null) _onAutoStartChanged(_chkAutoStart.Checked);
            };
            left.Controls.Add(_chkAutoStart);
            _chkAutoStart.BringToFront();

            _lblBgHint = Theme.CreateLabel("", Theme.FontSmall, Theme.TextMuted);
            _lblBgHint.Dock = DockStyle.Top;
            _lblBgHint.MaximumSize = new Size(360, 0);
            _lblBgHint.Padding = new Padding(0, 4, 0, 0);
            left.Controls.Add(_lblBgHint);
            _lblBgHint.BringToFront();

            // Right: Profile Manager
            Panel right = Theme.CreateCardPanel();
            right.Dock = DockStyle.Fill;
            right.Padding = new Padding(18);
            root.Controls.Add(right, 1, 0);

            _lblProfilesTitle = Theme.CreateLabel("", Theme.FontTitle, Theme.TextPrimary);
            _lblProfilesTitle.Dock = DockStyle.Top;
            _lblProfilesTitle.Padding = new Padding(0, 0, 0, 10);
            right.Controls.Add(_lblProfilesTitle);

            _lstProfiles = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Surface,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.FontBase
            };
            right.Controls.Add(_lstProfiles);
            _lstProfiles.BringToFront();

            FlowLayoutPanel btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 90, BackColor = Theme.Card, Padding = new Padding(0, 10, 0, 0) };
            _btnNewProf = Theme.CreateButton("", true); _btnNewProf.Width = 120; _btnNewProf.Click += delegate { CreateProfile(); };
            _btnRenameProf = Theme.CreateButton("", false); _btnRenameProf.Width = 130; _btnRenameProf.Click += delegate { RenameProfile(); };
            _btnDelProf = Theme.CreateButton("", false); _btnDelProf.Width = 90; _btnDelProf.Click += delegate { DeleteProfile(); };
            _btnImport = Theme.CreateButton("", false); _btnImport.Width = 120; _btnImport.Click += delegate { ImportProfile(); };
            _btnExport = Theme.CreateButton("", false); _btnExport.Width = 120; _btnExport.Click += delegate { ExportProfile(); };
            btns.Controls.AddRange(new Control[] { _btnNewProf, _btnRenameProf, _btnDelProf, _btnImport, _btnExport });
            right.Controls.Add(btns);

            RefreshLocalization();
        }

        public void BindState(AppDataState state, string mouseFw, string dongleFw)
        {
            _state = state;
            _lblMouseFw.Text = string.Format("{0} {1}", Localization.T("mouseFirmwareVersion"), string.IsNullOrEmpty(mouseFw) ? "--" : mouseFw);
            _lblDongleFw.Text = string.Format("{0} {1}", Localization.T("receiverFirmwareVersion"), string.IsNullOrEmpty(dongleFw) ? "--" : dongleFw);
            RefreshProfilesList();
        }

        private void RefreshProfilesList()
        {
            _lstProfiles.BeginUpdate();
            _lstProfiles.Items.Clear();
            if (_state != null && _state.Profiles != null)
            {
                for (int i = 0; i < _state.Profiles.Count; i++)
                {
                    MouseProfile p = _state.Profiles[i];
                    _lstProfiles.Items.Add((p.Active ? "★ " : "   ") + p.Name);
                }
                if (_lstProfiles.Items.Count > 0) _lstProfiles.SelectedIndex = 0;
            }
            _lstProfiles.EndUpdate();
        }

        private void CreateProfile()
        {
            if (_state == null || _state.Profiles.Count >= 6)
            {
                if (_notify != null) _notify("Max 6 profiles", true);
                return;
            }
            string name = PromptName(Localization.T("createProfile"), "Profile " + (_state.Profiles.Count + 1));
            if (string.IsNullOrEmpty(name)) return;
            MouseProfile active = _state.Profiles.Find(delegate(MouseProfile p) { return p.Active; }) ?? _state.Profiles[0];
            MouseProfile copy = active.Clone();
            copy.Name = name;
            copy.Active = false;
            _state.Profiles.Add(copy);
            RefreshProfilesList();
            if (_onProfilesChanged != null) _onProfilesChanged();
        }

        private void RenameProfile()
        {
            int idx = _lstProfiles.SelectedIndex;
            if (_state == null || idx < 0 || idx >= _state.Profiles.Count) return;
            string name = PromptName(Localization.T("rename"), _state.Profiles[idx].Name);
            if (string.IsNullOrEmpty(name)) return;
            _state.Profiles[idx].Name = name;
            RefreshProfilesList();
            if (_onProfilesChanged != null) _onProfilesChanged();
        }

        private void DeleteProfile()
        {
            int idx = _lstProfiles.SelectedIndex;
            if (_state == null || idx < 0 || idx >= _state.Profiles.Count) return;
            if (_state.Profiles.Count <= 1 || _state.Profiles[idx].Active)
            {
                if (_notify != null) _notify("Active or last profile cannot be deleted", true);
                return;
            }
            _state.Profiles.RemoveAt(idx);
            RefreshProfilesList();
            if (_onProfilesChanged != null) _onProfilesChanged();
        }

        private void ExportProfile()
        {
            int idx = _lstProfiles.SelectedIndex;
            if (_state == null || idx < 0 || idx >= _state.Profiles.Count) return;
            using (SaveFileDialog sfd = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = _state.Profiles[idx].Name + ".json" })
            {
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    _store.ExportProfile(_state.Profiles[idx], sfd.FileName);
                    if (_notify != null) _notify(Localization.T("savedMsg"), false);
                }
            }
        }

        private void ImportProfile()
        {
            if (_state == null || _state.Profiles.Count >= 6)
            {
                if (_notify != null) _notify("Max 6 profiles", true);
                return;
            }
            using (OpenFileDialog ofd = new OpenFileDialog { Filter = "JSON (*.json)|*.json" })
            {
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        MouseProfile imported = _store.ImportProfile(ofd.FileName);
                        imported.Active = false;
                        _state.Profiles.Add(imported);
                        RefreshProfilesList();
                        if (_onProfilesChanged != null) _onProfilesChanged();
                    }
                    catch (Exception ex)
                    {
                        if (_notify != null) _notify(ex.Message, true);
                    }
                }
            }
        }

        private static string PromptName(string title, string initial)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = title;
                dlg.Size = new Size(340, 140);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Theme.BgDark;
                dlg.ForeColor = Theme.TextPrimary;

                TextBox tb = new TextBox { Text = initial ?? "", MaxLength = 20, Left = 14, Top = 16, Width = 296, BackColor = Theme.Surface, ForeColor = Theme.TextPrimary };
                Button ok = Theme.CreateButton("OK", true); ok.Left = 140; ok.Top = 56; ok.Width = 80; ok.DialogResult = DialogResult.OK;
                Button cancel = Theme.CreateButton("Cancel", false); cancel.Left = 230; cancel.Top = 56; cancel.Width = 80; cancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.AddRange(new Control[] { tb, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                if (dlg.ShowDialog() != DialogResult.OK) return null;
                string v = tb.Text.Trim();
                return v.Length >= 1 && v.Length <= 20 ? v : null;
            }
        }

        public void SyncAutoStartState(bool enabled)
        {
            if (_chkAutoStart == null || _chkAutoStart.Checked == enabled) return;
            _suppressAutoStartEvent = true;
            _chkAutoStart.Checked = enabled;
            _suppressAutoStartEvent = false;
        }

        public void RefreshLocalization()
        {
            _lblProfilesTitle.Text = Localization.T("profiles");
            _lblResetTitle.Text = Localization.T("restoreFactorySetting");
            _lblResetTip.Text = Localization.T("restoreFactoryTip");
            _btnFactoryReset.Text = Localization.T("restoreFactorySetting");
            _lblBgTitle.Text = Localization.T("trayBackgroundSection");
            _chkAutoStart.Text = Localization.T("trayAutoStartLabel");
            _lblBgHint.Text = Localization.T("trayCloseToTrayHint");
            _btnNewProf.Text = Localization.T("createProfile");
            _btnRenameProf.Text = Localization.T("rename");
            _btnDelProf.Text = Localization.T("delete");
            _btnImport.Text = Localization.T("import");
            _btnExport.Text = Localization.T("export");
        }
    }
}
