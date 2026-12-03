using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Jdm11Control.Installer
{
    public class SetupForm : Form
    {
        private static readonly Color BgDark = Color.FromArgb(19, 17, 28);
        private static readonly Color Surface = Color.FromArgb(29, 24, 44);
        private static readonly Color Card = Color.FromArgb(36, 30, 56);
        private static readonly Color Border = Color.FromArgb(58, 49, 84);
        private static readonly Color Accent = Color.FromArgb(255, 80, 25);
        private static readonly Color TextPrimary = Color.FromArgb(245, 245, 250);
        private static readonly Color TextMuted = Color.FromArgb(167, 162, 189);
        private static readonly Color Success = Color.FromArgb(50, 170, 112);

        private readonly bool _isUninstallMode;
        private readonly string _initialInstallDir;
        private bool _isTurkish;
        private bool _completed;

        private Label _lblHeaderTitle;
        private Label _lblHeaderSub;
        private Button _btnLang;
        private PictureBox _picIcon;

        private Label _lblPathTitle;
        private TextBox _txtPath;
        private Button _btnBrowse;

        private CheckBox _chkDesktop;
        private CheckBox _chkStartMenu;
        private CheckBox _chkStartup;
        private CheckBox _chkLaunch;
        private CheckBox _chkRemoveData;
        private Label _lblUninstallHint;

        private ProgressBar _progress;
        private Label _lblStatus;
        private Button _btnPrimary;
        private Button _btnCancel;

        public SetupForm(bool isUninstallMode, string initialDir = null)
        {
            _isUninstallMode = isUninstallMode;
            _initialInstallDir = string.IsNullOrEmpty(initialDir) ? InstallEngine.GetInstalledLocation() : initialDir;
            _isTurkish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase);

            Size = new Size(580, 460);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            Icon appIcon = LoadSetupIcon();
            if (appIcon != null) Icon = appIcon;

            BuildUi(appIcon);
            ApplyTexts();
        }

        private static Icon LoadSetupIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("JDM11Control.jd.ico"))
                {
                    if (s != null) return new Icon(s);
                }
            }
            catch { }
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            return null;
        }

        private void BuildUi(Icon appIcon)
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Surface, Padding = new Padding(18, 12, 18, 12) };
            Controls.Add(header);

            _picIcon = new PictureBox
            {
                Location = new Point(18, 14),
                Size = new Size(48, 48),
                SizeMode = PictureBoxSizeMode.Zoom
            };
            if (appIcon != null)
            {
                using (Icon large = new Icon(appIcon, 48, 48))
                    _picIcon.Image = large.ToBitmap();
            }
            header.Controls.Add(_picIcon);

            _lblHeaderTitle = new Label
            {
                Location = new Point(78, 14),
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = TextPrimary
            };
            header.Controls.Add(_lblHeaderTitle);

            _lblHeaderSub = new Label
            {
                Location = new Point(78, 42),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = TextMuted
            };
            header.Controls.Add(_lblHeaderSub);

            _btnLang = CreateButton("", false);
            _btnLang.Size = new Size(64, 30);
            _btnLang.Location = new Point(490, 22);
            _btnLang.Click += delegate
            {
                _isTurkish = !_isTurkish;
                ApplyTexts();
            };
            header.Controls.Add(_btnLang);

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Surface, Padding = new Padding(18, 12, 18, 12) };
            Controls.Add(footer);

            _btnPrimary = CreateButton("", true);
            _btnPrimary.Size = new Size(150, 36);
            _btnPrimary.Location = new Point(282, 14);
            _btnPrimary.Click += delegate { OnPrimaryClicked(); };
            footer.Controls.Add(_btnPrimary);

            _btnCancel = CreateButton("", false);
            _btnCancel.Size = new Size(110, 36);
            _btnCancel.Location = new Point(444, 14);
            _btnCancel.Click += delegate { Close(); };
            footer.Controls.Add(_btnCancel);

            Panel body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 12), BackColor = BgDark };
            Controls.Add(body);
            body.BringToFront();

            Panel card = new Panel { Dock = DockStyle.Fill, BackColor = Card, Padding = new Padding(16) };
            body.Controls.Add(card);

            if (!_isUninstallMode)
            {
                _lblPathTitle = new Label
                {
                    Location = new Point(16, 14),
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    ForeColor = TextPrimary
                };
                card.Controls.Add(_lblPathTitle);

                _txtPath = new TextBox
                {
                    Location = new Point(16, 40),
                    Width = 390,
                    Height = 28,
                    BackColor = Surface,
                    ForeColor = TextPrimary,
                    BorderStyle = BorderStyle.FixedSingle,
                    Text = InstallEngine.GetDefaultInstallDir()
                };
                card.Controls.Add(_txtPath);

                _btnBrowse = CreateButton("", false);
                _btnBrowse.Size = new Size(92, 28);
                _btnBrowse.Location = new Point(414, 38);
                _btnBrowse.Click += delegate
                {
                    using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                    {
                        fbd.SelectedPath = _txtPath.Text;
                        if (fbd.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                        {
                            string sel = fbd.SelectedPath.TrimEnd('\\');
                            if (!sel.EndsWith("JDM11Control", StringComparison.OrdinalIgnoreCase))
                                sel = Path.Combine(sel, "JDM11Control");
                            _txtPath.Text = sel;
                        }
                    }
                };
                card.Controls.Add(_btnBrowse);

                _chkDesktop = CreateCheckBox(16, 84, true);
                _chkStartMenu = CreateCheckBox(16, 114, true);
                _chkStartup = CreateCheckBox(16, 144, true);
                _chkLaunch = CreateCheckBox(16, 174, true);
                card.Controls.AddRange(new Control[] { _chkDesktop, _chkStartMenu, _chkStartup, _chkLaunch });
            }
            else
            {
                _lblUninstallHint = new Label
                {
                    Location = new Point(16, 18),
                    Size = new Size(490, 68),
                    ForeColor = TextPrimary,
                    Font = new Font("Segoe UI", 10f, FontStyle.Regular)
                };
                card.Controls.Add(_lblUninstallHint);

                _chkRemoveData = CreateCheckBox(16, 102, false);
                card.Controls.Add(_chkRemoveData);
            }

            _lblStatus = new Label
            {
                Location = new Point(16, 224),
                Size = new Size(490, 22),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular)
            };
            card.Controls.Add(_lblStatus);

            _progress = new ProgressBar
            {
                Location = new Point(16, 250),
                Size = new Size(490, 20),
                Minimum = 0,
                Maximum = 100,
                Style = ProgressBarStyle.Continuous
            };
            card.Controls.Add(_progress);
        }

        private CheckBox CreateCheckBox(int x, int y, bool checkedByDefault)
        {
            return new CheckBox
            {
                Location = new Point(x, y),
                AutoSize = true,
                Checked = checkedByDefault,
                ForeColor = TextPrimary,
                BackColor = Card,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };
        }

        private static Button CreateButton(string text, bool primary)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = primary ? 0 : 1;
            btn.FlatAppearance.BorderColor = Border;
            btn.BackColor = primary ? Accent : Card;
            btn.ForeColor = TextPrimary;
            btn.Font = new Font("Segoe UI", 9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private string T(string tr, string en)
        {
            return _isTurkish ? tr : en;
        }

        private void ApplyTexts()
        {
            _btnLang.Text = _isTurkish ? "TR" : "EN";
            if (!_isUninstallMode)
            {
                Text = T("JDM11 Control — Kurulum Sihirbazı", "JDM11 Control — Setup Wizard");
                _lblHeaderTitle.Text = "JAMESDONKEY JDM11 Control";
                _lblHeaderSub.Text = T("Masaüstü Sürücü & Arka Plan Tepsi Servisi (v1.0.0)", "Desktop Driver & Background Tray Service (v1.0.0)");
                _lblPathTitle.Text = T("Kurulum Klasörü (Program Files):", "Installation Folder (Program Files):");
                _btnBrowse.Text = T("Gözat...", "Browse...");
                _chkDesktop.Text = T("Masaüstüne JD ikonu (kısayol) ekle", "Create JD icon (shortcut) on Desktop");
                _chkStartMenu.Text = T("Başlat Menüsü kısayolu oluştur", "Create Start Menu shortcut");
                _chkStartup.Text = T("Windows açılışında servis gibi arka planda başlat (Sistem Tepsisi)", "Start automatically in background tray on Windows startup");
                _chkLaunch.Text = T("Kurulum tamamlandığında JDM11 Control'ü başlat", "Launch JDM11 Control after installation");
                if (!_completed)
                {
                    _lblStatus.Text = T("Kuruluma hazır.", "Ready to install.");
                    _btnPrimary.Text = T("Kur", "Install");
                    _btnCancel.Text = T("İptal", "Cancel");
                }
                else
                {
                    _lblStatus.Text = T("Kurulum başarıyla tamamlandı!", "Installation completed successfully!");
                    _btnPrimary.Text = T("Bitir", "Finish");
                    _btnCancel.Text = T("Kapat", "Close");
                }
            }
            else
            {
                Text = T("JDM11 Control — Kaldırma", "JDM11 Control — Uninstall");
                _lblHeaderTitle.Text = "JAMESDONKEY JDM11 Control";
                _lblHeaderSub.Text = T("Uygulama Kaldırma Sihirbazı", "Application Uninstaller");
                _lblUninstallHint.Text = T(
                    "JDM11 Control uygulamasını, arka plan başlangıç kaydını ve kısayollarını bilgisayarınızdan kaldırmak üzeresiniz.\nKlasör: " + _initialInstallDir,
                    "You are about to uninstall JDM11 Control, its background startup entry, and its shortcuts.\nFolder: " + _initialInstallDir);
                _chkRemoveData.Text = T("Kaydedilmiş profil ve makro dosyalarını da sil (%AppData%\\JDM11Control)", "Also delete saved profiles and macros (%AppData%\\JDM11Control)");
                if (!_completed)
                {
                    _lblStatus.Text = T("Kaldırmaya hazır.", "Ready to uninstall.");
                    _btnPrimary.Text = T("Kaldır", "Uninstall");
                    _btnCancel.Text = T("İptal", "Cancel");
                }
                else
                {
                    _lblStatus.Text = T("Kaldırma tamamlandı.", "Uninstallation completed.");
                    _btnPrimary.Text = T("Bitir", "Finish");
                    _btnCancel.Text = T("Kapat", "Close");
                }
            }
        }

        private void OnPrimaryClicked()
        {
            if (_completed)
            {
                if (!_isUninstallMode && _chkLaunch != null && _chkLaunch.Checked)
                    InstallEngine.LaunchInstalledApp(_txtPath.Text);
                Close();
                return;
            }

            _btnPrimary.Enabled = false;
            _btnCancel.Enabled = false;
            SetInputsEnabled(false);

            if (!_isUninstallMode)
            {
                InstallOptions opts = new InstallOptions
                {
                    InstallDir = _txtPath.Text,
                    CreateDesktopShortcut = _chkDesktop.Checked,
                    CreateStartMenuShortcut = _chkStartMenu.Checked,
                    StartWithWindows = _chkStartup.Checked,
                    LaunchAfterInstall = _chkLaunch.Checked
                };
                RunInstallAsync(opts);
            }
            else
            {
                bool removeData = _chkRemoveData != null && _chkRemoveData.Checked;
                RunUninstallAsync(_initialInstallDir, removeData);
            }
        }

        private void SetInputsEnabled(bool enabled)
        {
            if (_txtPath != null) _txtPath.Enabled = enabled;
            if (_btnBrowse != null) _btnBrowse.Enabled = enabled;
            if (_chkDesktop != null) _chkDesktop.Enabled = enabled;
            if (_chkStartMenu != null) _chkStartMenu.Enabled = enabled;
            if (_chkStartup != null) _chkStartup.Enabled = enabled;
            if (_chkLaunch != null) _chkLaunch.Enabled = enabled;
            if (_chkRemoveData != null) _chkRemoveData.Enabled = enabled;
        }

        private void RunInstallAsync(InstallOptions opts)
        {
            Task.Run(delegate
            {
                try
                {
                    using (Stream payload = InstallEngine.OpenEmbeddedPayload())
                    {
                        InstallEngine.Install(opts, payload, Application.ExecutablePath, delegate(int pct, string msg)
                        {
                            SafeUi(delegate
                            {
                                _progress.Value = Math.Max(0, Math.Min(100, pct));
                                _lblStatus.ForeColor = TextMuted;
                                _lblStatus.Text = msg;
                            });
                        });
                    }
                    SafeUi(delegate
                    {
                        _completed = true;
                        _progress.Value = 100;
                        _lblStatus.ForeColor = Success;
                        _btnPrimary.Enabled = true;
                        _btnCancel.Enabled = false;
                        ApplyTexts();
                    });
                }
                catch (Exception ex)
                {
                    SafeUi(delegate
                    {
                        _lblStatus.ForeColor = Accent;
                        _lblStatus.Text = ex.Message;
                        _btnPrimary.Enabled = true;
                        _btnCancel.Enabled = true;
                        SetInputsEnabled(true);
                        MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                }
            });
        }

        private void RunUninstallAsync(string installDir, bool removeData)
        {
            Task.Run(delegate
            {
                try
                {
                    InstallEngine.Uninstall(installDir, removeData, Application.ExecutablePath, delegate(int pct, string msg)
                    {
                        SafeUi(delegate
                        {
                            _progress.Value = Math.Max(0, Math.Min(100, pct));
                            _lblStatus.ForeColor = TextMuted;
                            _lblStatus.Text = msg;
                        });
                    });
                    SafeUi(delegate
                    {
                        _completed = true;
                        _progress.Value = 100;
                        _lblStatus.ForeColor = Success;
                        _btnPrimary.Enabled = true;
                        _btnCancel.Enabled = false;
                        ApplyTexts();
                    });
                }
                catch (Exception ex)
                {
                    SafeUi(delegate
                    {
                        _lblStatus.ForeColor = Accent;
                        _lblStatus.Text = ex.Message;
                        _btnPrimary.Enabled = true;
                        _btnCancel.Enabled = true;
                        SetInputsEnabled(true);
                        MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                }
            });
        }

        private void SafeUi(Action act)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(act); } catch { }
        }
    }
}
