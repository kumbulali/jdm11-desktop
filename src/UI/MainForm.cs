using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Jdm11Control.Hid;
using Jdm11Control.Protocol;
using Jdm11Control.Storage;

namespace Jdm11Control.UI
{
    public class MainForm : Form
    {
        private readonly ProfileStore _store;
        private AppDataState _state;
        private HidDevice _hidDevice;
        private Jdm11Client _client;
        private readonly object _connLock = new object();
        private bool _forceReconnect;
        private List<HidDeviceInfo> _foundDevices = new List<HidDeviceInfo>();
        private Timer _hotplugTimer;
        private Timer _batteryPollTimer;
        private Timer _postUnplugBatteryTimer;

        private readonly bool _startMinimized;
        private bool _initialShowDone;
        private bool _initialScanStarted;
        private bool _allowExit;
        private bool _shownTrayBalloon;
        private bool _isConnectedNow;
        private bool _isWiredNow;
        private bool _wasWiredBefore;
        private bool _hasChargeBaseline;
        private bool _lastChargingState;
        private int _lastMouseStatus = -1;
        private int _lastBatteryPct = -1;
        private int _lastBatteryChg;

        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _miOpen;
        private ToolStripMenuItem _miRefresh;
        private ToolStripMenuItem _miAutoStart;
        private ToolStripMenuItem _miExit;
        private Icon _appIcon;

        public MacroPanel MacroPanelForTest { get { return _macroPanel; } }
        public void ShowMacroTabForTest() { SwitchTab(3); }
        public bool IsTrayIconInitialized { get { return _trayIcon != null; } }

        public static string FormatTrayTooltip(string appName, string modeLabel, int batteryPct, bool isCharging, bool isWired, bool isConnected, string batteryWord, string disconnectedWord)
        {
            string text;
            if (!isConnected)
            {
                text = string.Format("{0} - {1}", appName, disconnectedWord);
            }
            else if (isWired)
            {
                text = string.Format("{0} - {1} (USB)", appName, modeLabel);
            }
            else if (batteryPct >= 0)
            {
                text = string.Format("{0} - {1} | {2}: {3}%{4}", appName, modeLabel, batteryWord, batteryPct, isCharging ? " +" : "");
            }
            else
            {
                text = string.Format("{0} - {1}", appName, modeLabel);
            }
            if (text.Length > 63) text = text.Substring(0, 63);
            return text;
        }

        public static bool ShouldShowChargingNotification(bool wasCharging, bool isCharging, bool hasBaseline, int userNotificationState)
        {
            if (!hasBaseline) return false;
            if (wasCharging || !isCharging) return false;
            return userNotificationState == NativeMethods.QUNS_ACCEPTS_NOTIFICATIONS;
        }

        public static bool ShouldReconnect(bool hasConnectedClient, string currentDevicePath, string selectedDevicePath, bool forceRefresh)
        {
            if (forceRefresh || !hasConnectedClient) return true;
            return !string.Equals(currentDevicePath, selectedDevicePath, StringComparison.OrdinalIgnoreCase);
        }

        public static bool ApplyHardwareSyncIfAwake(MouseProfile localProfile, int connectStatus, bool configTimedOut, MouseKeyMapping[] hwKeys, MouseConfig hwCfg)
        {
            if (localProfile == null) return false;
            if (connectStatus == 0 && configTimedOut) return false;
            if (hwKeys != null && hwKeys.Length >= 6)
                localProfile.MouseKeys = new List<MouseKeyMapping>(hwKeys);
            if (!configTimedOut && hwCfg != null)
                localProfile.Config = hwCfg;
            return true;
        }

        private PictureBox _picLogo;
        private Label _lblTitle;
        private ComboBox _cmbDevices;
        private Button _btnRefresh;
        private Label _lblBattery;
        private ComboBox _cmbProfiles;
        private Button _btnLang;
        private Label _lblOfflineBanner;
        private Label _lblStatus;

        private readonly Button[] _navButtons = new Button[4];
        private Panel _contentHost;
        private KeyMappingPanel _keyPanel;
        private DpiPanel _dpiPanel;
        private PerformancePanel _perfPanel;
        private TabControl _macroDeviceTabs;
        private MacroPanel _macroPanel;
        private DevicePanel _devicePanel;
        private string _mouseFw = "--";
        private string _dongleFw = "--";
        private int _activeTab = 0;

        public MainForm() : this(false)
        {
        }

        public MainForm(bool startMinimized)
        {
            _startMinimized = startMinimized;
            _store = ProfileStore.CreateDefault();
            _state = _store.Load();
            Localization.CurrentLang = _state.Language;

            Text = "JAMESDONKEY JDM11 — Native Control";
            Size = new Size(1080, 720);
            MinimumSize = new Size(960, 640);
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = !startMinimized;
            BackColor = Theme.BgDark;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBase;

            _appIcon = Theme.LoadEmbeddedAppIcon();
            if (_appIcon != null) Icon = _appIcon;

            _hotplugTimer = new Timer { Interval = 350 };
            _hotplugTimer.Tick += delegate
            {
                _hotplugTimer.Stop();
                ScanAndConnectAsync();
            };

            _batteryPollTimer = new Timer { Interval = 20000 };
            _batteryPollTimer.Tick += delegate { PollBatteryAsync(); };

            _postUnplugBatteryTimer = new Timer { Interval = 4000 };
            _postUnplugBatteryTimer.Tick += delegate
            {
                _postUnplugBatteryTimer.Stop();
                PollBatteryAsync();
            };

            BuildLayout();
            BuildTrayIcon();
            BindCurrentProfile();
            RefreshLocalization();

            Shown += delegate { StartInitialScan(); };
            FormClosing += OnMainFormClosing;
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startMinimized && !_initialShowDone)
            {
                _initialShowDone = true;
                if (!IsHandleCreated) CreateHandle();
                base.SetVisibleCore(false);
                if (_trayIcon != null) _trayIcon.Visible = true;
                StartInitialScan();
                return;
            }
            base.SetVisibleCore(value);
            if (value && _trayIcon != null) _trayIcon.Visible = true;
        }

        private void StartInitialScan()
        {
            if (_initialScanStarted) return;
            _initialScanStarted = true;
            ScanAndConnectAsync();
        }

        private void OnMainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray(true);
                return;
            }
            Hide();
            if (_trayIcon != null) _trayIcon.Visible = false;
            DisconnectCurrent();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_hotplugTimer != null)
                {
                    _hotplugTimer.Dispose();
                    _hotplugTimer = null;
                }
                if (_batteryPollTimer != null)
                {
                    _batteryPollTimer.Dispose();
                    _batteryPollTimer = null;
                }
                if (_postUnplugBatteryTimer != null)
                {
                    _postUnplugBatteryTimer.Dispose();
                    _postUnplugBatteryTimer = null;
                }
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
                if (_trayMenu != null)
                {
                    _trayMenu.Dispose();
                    _trayMenu = null;
                }
                if (_appIcon != null)
                {
                    _appIcon.Dispose();
                    _appIcon = null;
                }
                DisconnectCurrent();
            }
            base.Dispose(disposing);
        }

        private MouseProfile ActiveProfile
        {
            get
            {
                for (int i = 0; i < _state.Profiles.Count; i++)
                    if (_state.Profiles[i].Active) return _state.Profiles[i];
                if (_state.Profiles.Count > 0)
                {
                    _state.Profiles[0].Active = true;
                    return _state.Profiles[0];
                }
                MouseProfile def = ProfileStore.CreateDefaultProfile();
                _state.Profiles.Add(def);
                return def;
            }
        }

        private void BuildLayout()
        {
            // Header
            Panel header = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Theme.Surface, Padding = new Padding(14, 10, 14, 10) };
            Controls.Add(header);

            Image logoImg = Theme.LoadEmbeddedLogoImage();
            if (logoImg != null)
            {
                _picLogo = new PictureBox
                {
                    Location = new Point(14, 10),
                    Size = new Size(166, 40),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = Color.Transparent,
                    Image = logoImg
                };
                header.Controls.Add(_picLogo);
            }
            else
            {
                _lblTitle = Theme.CreateLabel("JAMESDONKEY JDM11", Theme.FontTitle, Theme.TextPrimary);
                _lblTitle.Location = new Point(14, 17);
                header.Controls.Add(_lblTitle);
            }

            FlowLayoutPanel rightBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                BackColor = Theme.Surface,
                Padding = new Padding(0, 2, 0, 0)
            };
            header.Controls.Add(rightBar);

            _cmbDevices = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 170,
                BackColor = Theme.Card,
                ForeColor = Theme.TextPrimary,
                Margin = new Padding(6, 4, 6, 0)
            };
            _cmbDevices.SelectedIndexChanged += delegate
            {
                if (_cmbDevices.SelectedIndex >= 0 && _cmbDevices.SelectedIndex < _foundDevices.Count)
                {
                    HidDeviceInfo chosen = _foundDevices[_cmbDevices.SelectedIndex];
                    string curPath = _hidDevice != null ? _hidDevice.DevicePath : null;
                    bool hasClient = _client != null && _client.IsConnected;
                    bool force = _forceReconnect;
                    _forceReconnect = false;
                    if (ShouldReconnect(hasClient, curPath, chosen.DevicePath, force))
                        ConnectToDeviceAsync(chosen);
                }
            };

            _btnRefresh = Theme.CreateButton("", false);
            _btnRefresh.Width = 84;
            _btnRefresh.Margin = new Padding(4, 1, 8, 0);
            _btnRefresh.Click += delegate { _forceReconnect = true; ScanAndConnectAsync(); };

            _lblBattery = Theme.CreateLabel("-- %", Theme.FontBold, Theme.Success);
            _lblBattery.Margin = new Padding(4, 8, 12, 0);

            _cmbProfiles = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 160,
                BackColor = Theme.Card,
                ForeColor = Theme.TextPrimary,
                Margin = new Padding(4, 4, 8, 0)
            };
            _cmbProfiles.SelectedIndexChanged += delegate { OnProfileDropdownChanged(); };

            _btnLang = Theme.CreateButton("TR / EN", false);
            _btnLang.Width = 74;
            _btnLang.Margin = new Padding(4, 1, 0, 0);
            _btnLang.Click += delegate
            {
                Localization.CurrentLang = Localization.CurrentLang == "tr_TR" ? "en_US" : "tr_TR";
                _state.Language = Localization.CurrentLang;
                SaveState();
                RefreshLocalization();
            };

            rightBar.Controls.AddRange(new Control[] { _cmbDevices, _btnRefresh, _lblBattery, _cmbProfiles, _btnLang });

            // Offline Banner
            _lblOfflineBanner = new Label
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(65, 36, 22),
                ForeColor = Color.FromArgb(255, 200, 160),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.FontBold,
                Visible = true
            };
            Controls.Add(_lblOfflineBanner);
            _lblOfflineBanner.BringToFront();

            // Footer status bar
            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = Theme.Surface, Padding = new Padding(12, 5, 12, 4) };
            _lblStatus = Theme.CreateLabel("", Theme.FontSmall, Theme.TextMuted);
            _lblStatus.Dock = DockStyle.Fill;
            footer.Controls.Add(_lblStatus);
            Controls.Add(footer);

            // Body: Left Nav + Content
            Panel body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BgDark };
            Controls.Add(body);
            body.BringToFront();

            Panel nav = new Panel { Dock = DockStyle.Left, Width = 185, BackColor = Theme.Surface, Padding = new Padding(10, 14, 10, 10) };
            body.Controls.Add(nav);

            for (int i = 0; i < 4; i++)
            {
                int tabIdx = i;
                Button nb = Theme.CreateButton("");
                nb.Dock = DockStyle.Top;
                nb.Height = 44;
                nb.TextAlign = ContentAlignment.MiddleLeft;
                nb.Margin = new Padding(0, 0, 0, 8);
                nb.Click += delegate { SwitchTab(tabIdx); };
                _navButtons[i] = nb;
            }
            for (int i = 3; i >= 0; i--)
            {
                Panel spacer = new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Theme.Surface };
                nav.Controls.Add(spacer);
                nav.Controls.Add(_navButtons[i]);
            }

            _contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BgDark };
            body.Controls.Add(_contentHost);
            _contentHost.BringToFront();

            _keyPanel = new KeyMappingPanel(OnKeysEdited, ShowStatus);
            _dpiPanel = new DpiPanel(OnConfigEdited, SaveState);
            _perfPanel = new PerformancePanel(OnConfigEdited);

            _macroDeviceTabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.FontBase };
            TabPage tpMacro = new TabPage { BackColor = Theme.BgDark, ForeColor = Theme.TextPrimary };
            _macroPanel = new MacroPanel(OnMacrosUploaded, SaveAndSyncMacrosLocal, OnMacroDeleted, ShowStatus);
            tpMacro.Controls.Add(_macroPanel);

            TabPage tpDevice = new TabPage { BackColor = Theme.BgDark, ForeColor = Theme.TextPrimary };
            _devicePanel = new DevicePanel(_store, OnProfilesEdited, OnFactoryResetRequested, ShowStatus, OnAutoStartToggled);
            tpDevice.Controls.Add(_devicePanel);

            _macroDeviceTabs.TabPages.Add(tpMacro);
            _macroDeviceTabs.TabPages.Add(tpDevice);

            _contentHost.Controls.AddRange(new Control[] { _keyPanel, _dpiPanel, _perfPanel, _macroDeviceTabs });
            SwitchTab(0);
        }

        private void SwitchTab(int idx)
        {
            _activeTab = idx;
            _keyPanel.Visible = idx == 0;
            _dpiPanel.Visible = idx == 1;
            _perfPanel.Visible = idx == 2;
            _macroDeviceTabs.Visible = idx == 3;

            for (int i = 0; i < 4; i++)
            {
                _navButtons[i].BackColor = (i == idx) ? Theme.Accent : Theme.Card;
            }
        }

        private void BindCurrentProfile()
        {
            RefreshProfileCombo();
            MouseProfile prof = ActiveProfile;
            bool isWired = _client != null && _client.IsWired;
            _keyPanel.BindState(prof, _state.Macros);
            _dpiPanel.BindState(prof);
            _perfPanel.BindState(prof, isWired);
            _macroPanel.BindState(_state.Macros);
            _devicePanel.BindState(_state, _mouseFw, _dongleFw);
        }

        private void RefreshProfileCombo()
        {
            _cmbProfiles.BeginUpdate();
            _cmbProfiles.Items.Clear();
            int activeIdx = 0;
            for (int i = 0; i < _state.Profiles.Count; i++)
            {
                _cmbProfiles.Items.Add(_state.Profiles[i].Name);
                if (_state.Profiles[i].Active) activeIdx = i;
            }
            if (_cmbProfiles.Items.Count > 0) _cmbProfiles.SelectedIndex = activeIdx;
            _cmbProfiles.EndUpdate();
        }

        private void OnProfileDropdownChanged()
        {
            int idx = _cmbProfiles.SelectedIndex;
            if (idx < 0 || idx >= _state.Profiles.Count) return;
            if (_state.Profiles[idx].Active) return;

            for (int i = 0; i < _state.Profiles.Count; i++)
                _state.Profiles[i].Active = (i == idx);
            SaveState();
            BindCurrentProfile();

            MouseProfile p = ActiveProfile;
            if (_client != null && _client.IsConnected)
            {
                Task.Run(delegate
                {
                    _client.SetMouseKeys(p.MouseKeys.ToArray());
                    _client.SetMouseConfigData(p.Config);
                });
            }
        }

        private void OnKeysEdited(MouseKeyMapping[] keys)
        {
            SaveState();
            Jdm11Client client = _client;
            if (client != null && client.IsConnected)
            {
                MouseKeyMapping[] snapshot = new MouseKeyMapping[keys.Length];
                for (int i = 0; i < keys.Length; i++) snapshot[i] = keys[i].Clone();
                Task.Run(delegate
                {
                    try
                    {
                        client.SetMouseKeys(snapshot);
                        SafeUi(delegate { ShowStatus(Localization.T("savedMsg"), false); });
                    }
                    catch (Exception ex)
                    {
                        SafeUi(delegate { ShowStatus(ex.Message, true); });
                    }
                });
            }
        }

        private void OnConfigEdited(MouseConfig cfg)
        {
            SaveState();
            Jdm11Client client = _client;
            if (client != null && client.IsConnected)
            {
                MouseConfig snapshot = cfg.Clone();
                Task.Run(delegate
                {
                    try
                    {
                        client.SetMouseConfigData(snapshot);
                        SafeUi(delegate { ShowStatus(Localization.T("savedMsg"), false); });
                    }
                    catch (Exception ex)
                    {
                        SafeUi(delegate { ShowStatus(ex.Message, true); });
                    }
                });
            }
        }

        private void OnProfilesEdited()
        {
            SaveState();
            RefreshProfileCombo();
        }

        private void SaveAndSyncMacrosLocal()
        {
            SaveState();
            _keyPanel.RefreshMacroList();
        }

        private void OnMacroDeleted(int deletedIndex)
        {
            for (int i = 0; i < _state.Profiles.Count; i++)
                Jdm11Constants.ReindexBindingsOnMacroDelete(_state.Profiles[i].MouseKeys, deletedIndex, _state.Macros);
            SaveAndSyncMacrosLocal();
            Jdm11Client client = _client;
            if (client != null && client.IsConnected)
            {
                MouseKeyMapping[] keysSnapshot = ActiveProfile.MouseKeys.ToArray();
                Task.Run(delegate
                {
                    try { client.SetMouseKeys(keysSnapshot); } catch { }
                });
            }
        }

        private void OnMacrosUploaded()
        {
            SaveAndSyncMacrosLocal();
            Jdm11Client client = _client;
            if (client != null && client.IsConnected)
            {
                List<MacroDefinition> snapshot = new List<MacroDefinition>();
                for (int i = 0; i < _state.Macros.Count; i++) snapshot.Add(_state.Macros[i].Clone());
                MouseKeyMapping[] keysSnapshot = ActiveProfile.MouseKeys.ToArray();
                Task.Run(delegate
                {
                    try
                    {
                        client.SetMacro(snapshot);
                        client.SetMouseKeys(keysSnapshot);
                        SafeUi(delegate { ShowStatus(Localization.T("savedMsg"), false); });
                    }
                    catch (Exception ex)
                    {
                        SafeUi(delegate { ShowStatus(ex.Message, true); });
                    }
                });
            }
        }

        private void OnFactoryResetRequested()
        {
            MouseProfile p = ActiveProfile;
            p.MouseKeys = new List<MouseKeyMapping>(Jdm11Constants.CreateDefaultMouseKeys());
            p.Config = Jdm11Constants.CreateDefaultConfig();
            _state.Macros.Clear();
            SaveState();
            BindCurrentProfile();
            Jdm11Client client = _client;
            if (client != null && client.IsConnected)
            {
                Task.Run(delegate
                {
                    try
                    {
                        client.RestoreFactorySettings();
                        SafeUi(delegate { ShowStatus(Localization.T("resetDoneMsg"), false); });
                    }
                    catch (Exception ex)
                    {
                        SafeUi(delegate { ShowStatus(ex.Message, true); });
                    }
                });
            }
            else
            {
                ShowStatus(Localization.T("resetDoneMsg"), false);
            }
        }

        private void SaveState()
        {
            try
            {
                _store.Save(_state);
            }
            catch (Exception ex)
            {
                ShowStatus(ex.Message, true);
            }
        }

        private void ScanAndConnectAsync()
        {
            Task.Run(delegate
            {
                List<HidDeviceInfo> devices = HidDevice.EnumerateMatchingDevices();
                SafeUi(delegate
                {
                    _foundDevices = devices;
                    _cmbDevices.Items.Clear();
                    for (int i = 0; i < devices.Count; i++)
                    {
                        string mode = devices[i].IsWired ? Localization.T("wiredConnect") : Localization.T("2.4GConnect");
                        _cmbDevices.Items.Add(string.Format("{0} [{1}]", devices[i].ProductName, mode));
                    }
                    if (devices.Count == 0)
                    {
                        DisconnectCurrent();
                        _cmbDevices.Items.Add(Localization.T("disconnected"));
                        _cmbDevices.SelectedIndex = 0;
                        _lblOfflineBanner.Visible = true;
                        _lblBattery.Text = "-- %";
                        _isConnectedNow = false;
                        _isWiredNow = false;
                        _lastBatteryPct = -1;
                        _lastBatteryChg = 0;
                        _lastMouseStatus = -1;
                        _hasChargeBaseline = true;
                        _lastChargingState = false;
                        if (_batteryPollTimer != null) _batteryPollTimer.Stop();
                        if (_postUnplugBatteryTimer != null) _postUnplugBatteryTimer.Stop();
                        UpdateTrayTooltip();
                    }
                    else
                    {
                        _cmbDevices.SelectedIndex = 0;
                    }
                });
            });
        }

        private void ConnectToDeviceAsync(HidDeviceInfo info)
        {
            Task.Run(delegate
            {
                lock (_connLock)
                {
                    try
                    {
                        DisconnectCurrent();
                        HidDevice dev = HidDevice.Open(info);
                        Jdm11Client client = new Jdm11Client(dev);
                        client.LiveDpiOrRateChanged += delegate(int dpiIdx, int rate)
                        {
                            SafeUi(delegate
                            {
                                ActiveProfile.Config.ReportRate = rate;
                                _dpiPanel.UpdateLiveDpiIndex(dpiIdx);
                                _perfPanel.UpdateLiveReportRate(rate);
                            });
                        };
                        client.BatteryUpdated += delegate(int pct, int chg)
                        {
                            SafeUi(delegate { UpdateBatteryLabel(pct, chg); });
                        };
                        client.MouseStatusChanged += delegate(int status)
                        {
                            int prev = _lastMouseStatus;
                            _lastMouseStatus = status;
                            if (status != 0 && prev == 0) SyncFromHardwareAsync(client, info);
                        };

                        _hidDevice = dev;
                        _client = client;

                        SyncFromHardwareInternal(client, info);
                    }
                    catch (Exception ex)
                    {
                        DisconnectCurrent();
                        SafeUi(delegate
                        {
                            _lblOfflineBanner.Visible = true;
                            _lblBattery.Text = "-- %";
                            _isConnectedNow = false;
                            _isWiredNow = false;
                            _lastBatteryPct = -1;
                            _lastBatteryChg = 0;
                            if (_batteryPollTimer != null) _batteryPollTimer.Stop();
                            UpdateTrayTooltip();
                            ShowStatus(ex.Message, true);
                        });
                    }
                }
            });
        }

        private void SyncFromHardwareAsync(Jdm11Client client, HidDeviceInfo info)
        {
            Task.Run(delegate
            {
                lock (_connLock)
                {
                    if (_client != client || !client.IsConnected) return;
                    SyncFromHardwareInternal(client, info);
                }
            });
        }

        private void SyncFromHardwareInternal(Jdm11Client client, HidDeviceInfo info)
        {
            int connStatus = client.GetConnectStatus();
            client.GetMouseInfo();
            string mFw = client.GetVersionInfo();
            string dFw = info.IsWired ? "--" : client.GetDongleVersion();
            MouseKeyMapping[] hwKeys = client.GetMouseKeys(ActiveProfile.MouseKeys.ToArray());
            bool cfgTimedOut;
            MouseConfig hwCfg = client.GetMouseConfigInfo(out cfgTimedOut);
            BatteryStatus bat = client.GetBatteryInfo(500);

            SafeUi(delegate
            {
                bool switchedFromWiredToWireless = _wasWiredBefore && !info.IsWired;
                _wasWiredBefore = info.IsWired;
                if (connStatus != 0) _lastMouseStatus = connStatus;

                bool synced = ApplyHardwareSyncIfAwake(ActiveProfile, connStatus, cfgTimedOut, hwKeys, hwCfg);
                _lblOfflineBanner.Visible = !synced;
                _mouseFw = mFw;
                _dongleFw = dFw;
                _isConnectedNow = true;
                _isWiredNow = info.IsWired;
                if (synced) SaveState();
                BindCurrentProfile();

                if (bat != null) UpdateBatteryLabel(bat.BatteryValue, bat.ChargeFlag);
                else if (info.IsWired) UpdateBatteryLabel(_lastBatteryPct, 1);
                else UpdateTrayTooltip();

                if (_batteryPollTimer != null) _batteryPollTimer.Start();
                if (switchedFromWiredToWireless && _postUnplugBatteryTimer != null)
                {
                    _postUnplugBatteryTimer.Stop();
                    _postUnplugBatteryTimer.Start();
                }
                ShowStatus(info.IsWired ? Localization.T("wiredConnect") : Localization.T("2.4GConnect"), !synced);
            });
        }

        private void PollBatteryAsync()
        {
            Jdm11Client client = _client;
            if (client == null || !client.IsConnected) return;
            Task.Run(delegate
            {
                lock (_connLock)
                {
                    if (_client != client || !client.IsConnected) return;
                    try
                    {
                        BatteryStatus bat = client.GetBatteryInfo(500);
                        if (bat != null && (bat.BatteryValue > 0 || client.IsWired || bat.ChargeFlag != 0))
                        {
                            SafeUi(delegate { UpdateBatteryLabel(bat.BatteryValue, bat.ChargeFlag); });
                        }
                    }
                    catch { }
                }
            });
        }

        private void UpdateBatteryLabel(int pct, int chg)
        {
            _isConnectedNow = _client != null && _client.IsConnected;
            _isWiredNow = _client != null && _client.IsWired;
            if (pct > 0) _lastBatteryPct = pct;
            _lastBatteryChg = chg;

            bool isCharging = _isWiredNow || chg != 0;
            HandleChargingNotification(isCharging, _lastBatteryPct, _isWiredNow);

            if (_isWiredNow)
            {
                _lblBattery.Text = "USB ⚡ " + Localization.T("charging");
                _lblBattery.ForeColor = Theme.Success;
                UpdateTrayTooltip();
                return;
            }
            if (_lastBatteryPct <= 0)
            {
                _lblBattery.Text = "-- %";
                _lblBattery.ForeColor = Theme.TextMuted;
                UpdateTrayTooltip();
                return;
            }
            string suffix = chg != 0 ? (" ⚡ " + Localization.T("charging")) : "";
            _lblBattery.Text = string.Format("{0}: {1}%{2}", Localization.T("battery"), _lastBatteryPct, suffix);
            _lblBattery.ForeColor = _lastBatteryPct <= 20 ? Theme.Warning : Theme.Success;
            UpdateTrayTooltip();
        }

        private void HandleChargingNotification(bool isCharging, int batteryPct, bool isWired)
        {
            bool wasCharging = _lastChargingState;
            bool hadBaseline = _hasChargeBaseline;
            _hasChargeBaseline = true;
            _lastChargingState = isCharging;

            int quns = NativeMethods.QUNS_ACCEPTS_NOTIFICATIONS;
            try
            {
                int queried;
                if (NativeMethods.SHQueryUserNotificationState(out queried) == 0)
                    quns = queried;
            }
            catch { }

            if (_trayIcon != null && ShouldShowChargingNotification(wasCharging, isCharging, hadBaseline, quns))
            {
                string body;
                if (isWired)
                    body = Localization.T("chargingNotifyWired");
                else if (batteryPct > 0)
                    body = string.Format(Localization.T("chargingNotifyWithPct"), batteryPct);
                else
                    body = Localization.T("chargingNotifyText");

                _trayIcon.Visible = true;
                _trayIcon.ShowBalloonTip(3500, Localization.T("chargingNotifyTitle"), body, ToolTipIcon.Info);
            }
        }

        private void DisconnectCurrent()
        {
            _client = null;
            if (_hidDevice != null)
            {
                _hidDevice.Dispose();
                _hidDevice = null;
            }
        }

        private void SafeUi(Action act)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(act); } catch { }
        }

        private void ShowStatus(string msg, bool isWarning)
        {
            _lblStatus.ForeColor = isWarning ? Theme.Warning : Theme.TextMuted;
            _lblStatus.Text = string.Format("{0}   |   {1} {2}", msg, Localization.T("storagePath"), _store.ActiveFilePath);
        }

        public void RefreshLocalization()
        {
            Text = Localization.T("appTitle");
            _btnRefresh.Text = Localization.T("refresh");
            _lblOfflineBanner.Text = Localization.T("offlineBanner");
            _btnLang.Text = Localization.CurrentLang == "tr_TR" ? "TR" : "EN";

            _navButtons[0].Text = "  " + Localization.T("keySetting");
            _navButtons[1].Text = "  " + Localization.T("dpiSetting");
            _navButtons[2].Text = "  " + Localization.T("performanceSetting");
            _navButtons[3].Text = "  " + Localization.T("macroAndDevice");

            _keyPanel.RefreshLocalization();
            _dpiPanel.RefreshLocalization();
            _perfPanel.RefreshLocalization();
            _macroPanel.RefreshLocalization();
            _devicePanel.RefreshLocalization();
            if (_macroDeviceTabs.TabPages.Count >= 2)
            {
                _macroDeviceTabs.TabPages[0].Text = Localization.T("recordMacro");
                _macroDeviceTabs.TabPages[1].Text = Localization.T("otherSetting");
            }
            if (_miOpen != null)
            {
                _miOpen.Text = Localization.T("trayOpen");
                _miRefresh.Text = Localization.T("trayRefresh");
                _miAutoStart.Text = Localization.T("trayStartWithWindows");
                _miExit.Text = Localization.T("trayExit");
            }
            UpdateTrayTooltip();
            ShowStatus(Localization.T("appTitle"), false);
        }

        private void BuildTrayIcon()
        {
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Renderer = new DarkMenuRenderer();
            _trayMenu.BackColor = Theme.Surface;
            _trayMenu.ForeColor = Theme.TextPrimary;
            _trayMenu.Font = Theme.FontBase;

            _miOpen = new ToolStripMenuItem();
            _miOpen.Font = Theme.FontBold;
            _miOpen.Click += delegate { RestoreFromTray(); };

            _miRefresh = new ToolStripMenuItem();
            _miRefresh.Click += delegate { _forceReconnect = true; ScanAndConnectAsync(); };

            _miAutoStart = new ToolStripMenuItem();
            _miAutoStart.Checked = StartupManager.IsEnabled();
            _miAutoStart.Click += delegate { OnAutoStartToggled(!_miAutoStart.Checked); };

            _miExit = new ToolStripMenuItem();
            _miExit.Click += delegate { ExitApplication(); };

            _trayMenu.Items.AddRange(new ToolStripItem[]
            {
                _miOpen,
                _miRefresh,
                new ToolStripSeparator(),
                _miAutoStart,
                new ToolStripSeparator(),
                _miExit
            });

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon ?? SystemIcons.Application;
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) RestoreFromTray();
            };
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
            UpdateTrayTooltip();
        }

        private void OnAutoStartToggled(bool enabled)
        {
            try
            {
                StartupManager.SetEnabled(enabled);
                bool actual = StartupManager.IsEnabled();
                if (_miAutoStart != null) _miAutoStart.Checked = actual;
                if (_devicePanel != null) _devicePanel.SyncAutoStartState(actual);
                ShowStatus(Localization.T("savedMsg"), false);
            }
            catch (Exception ex)
            {
                if (_devicePanel != null) _devicePanel.SyncAutoStartState(StartupManager.IsEnabled());
                ShowStatus(ex.Message, true);
            }
        }

        private void UpdateTrayTooltip()
        {
            if (_trayIcon == null) return;
            string modeLabel = _isWiredNow ? Localization.T("wiredConnect") : Localization.T("2.4GConnect");
            _trayIcon.Text = FormatTrayTooltip(
                "JDM11 Control",
                modeLabel,
                _lastBatteryPct,
                _lastBatteryChg != 0,
                _isWiredNow,
                _isConnectedNow,
                Localization.T("battery"),
                Localization.T("disconnected"));
        }

        private void HideToTray(bool showHintBalloon)
        {
            // Hide BEFORE changing ShowInTaskbar so WinForms handle recreation happens off-screen without a blank flash
            Hide();
            if (ShowInTaskbar) ShowInTaskbar = false;
            if (_trayIcon != null)
            {
                _trayIcon.Visible = true;
                if (showHintBalloon && !_shownTrayBalloon)
                {
                    _shownTrayBalloon = true;
                    _trayIcon.ShowBalloonTip(
                        2500,
                        Localization.T("trayMinimizedBalloonTitle"),
                        Localization.T("trayMinimizedBalloonText"),
                        ToolTipIcon.Info);
                }
            }
        }

        public void RestoreFromTray()
        {
            SafeUi(delegate
            {
                _initialShowDone = true;
                if (!ShowInTaskbar) ShowInTaskbar = true;
                if (!Visible) Show();
                if (WindowState == FormWindowState.Minimized)
                    WindowState = FormWindowState.Normal;
                Activate();
                BringToFront();
            });
        }

        public void ExitApplication()
        {
            SafeUi(delegate
            {
                _allowExit = true;
                Hide();
                if (_trayIcon != null) _trayIcon.Visible = false;
                Close();
            });
        }

        private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
        {
            public DarkMenuRenderer() : base(new DarkColorTable()) { }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = Theme.TextPrimary;
                base.OnRenderItemText(e);
            }
        }

        private sealed class DarkColorTable : ProfessionalColorTable
        {
            public override Color MenuStripGradientBegin { get { return Theme.Surface; } }
            public override Color MenuStripGradientEnd { get { return Theme.Surface; } }
            public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
            public override Color MenuBorder { get { return Theme.Border; } }
            public override Color MenuItemBorder { get { return Theme.Accent; } }
            public override Color MenuItemSelected { get { return Theme.CardHover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.CardHover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.CardHover; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
            public override Color SeparatorDark { get { return Theme.Border; } }
            public override Color SeparatorLight { get { return Theme.Border; } }
            public override Color CheckBackground { get { return Theme.Accent; } }
            public override Color CheckSelectedBackground { get { return Theme.AccentHover; } }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_DEVICECHANGE && (int)m.WParam == NativeMethods.DBT_DEVNODES_CHANGED)
            {
                _forceReconnect = true;
                _hotplugTimer.Stop();
                _hotplugTimer.Start();
            }
            base.WndProc(ref m);
        }
    }
}
