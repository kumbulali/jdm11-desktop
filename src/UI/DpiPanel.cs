using System;
using System.Drawing;
using System.Windows.Forms;
using Jdm11Control.Protocol;
using Jdm11Control.Storage;

namespace Jdm11Control.UI
{
    public class DpiPanel : UserControl
    {
        private MouseProfile _profile;
        private Action<MouseConfig> _onConfigChanged;
        private Action _onColorChanged;

        private Label _lblStageCount;
        private Label _lblTips;
        private readonly Button[] _countButtons = new Button[6];
        private readonly Panel[] _stageCards = new Panel[6];
        private readonly Label[] _stageTitleLabels = new Label[6];
        private readonly Label[] _stageValueLabels = new Label[6];
        private readonly Panel[] _colorSwatches = new Panel[6];

        private TrackBar _slider;
        private NumericUpDown _numDpi;
        private Button _btnPickColor;
        private bool _updatingUi;

        public DpiPanel(Action<MouseConfig> onConfigChanged, Action onColorChanged)
        {
            _onConfigChanged = onConfigChanged;
            _onColorChanged = onColorChanged;
            Dock = DockStyle.Fill;
            BackColor = Theme.BgDark;
            Padding = new Padding(12);
            BuildUi();
        }

        private void BuildUi()
        {
            Panel mainCard = Theme.CreateCardPanel();
            mainCard.Dock = DockStyle.Fill;
            mainCard.Padding = new Padding(18);
            Controls.Add(mainCard);

            // Top: Stage count selector
            Panel topBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Theme.Card };
            mainCard.Controls.Add(topBar);

            _lblStageCount = Theme.CreateLabel("", Theme.FontTitle, Theme.TextPrimary);
            _lblStageCount.Location = new Point(0, 12);
            topBar.Controls.Add(_lblStageCount);

            FlowLayoutPanel countFlow = new FlowLayoutPanel { Location = new Point(220, 8), Width = 360, Height = 40, BackColor = Theme.Card };
            for (int i = 0; i < 6; i++)
            {
                int countVal = i + 1;
                Button b = Theme.CreateButton(countVal.ToString());
                b.Width = 44;
                b.Height = 32;
                b.Margin = new Padding(4);
                b.Click += delegate { SetStageCount(countVal); };
                _countButtons[i] = b;
                countFlow.Controls.Add(b);
            }
            topBar.Controls.Add(countFlow);

            // Middle: 6 stage cards
            TableLayoutPanel stagesGrid = new TableLayoutPanel();
            stagesGrid.Dock = DockStyle.Top;
            stagesGrid.Height = 140;
            stagesGrid.ColumnCount = 6;
            stagesGrid.RowCount = 1;
            stagesGrid.Padding = new Padding(0, 12, 0, 12);
            for (int i = 0; i < 6; i++)
                stagesGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.66f));
            mainCard.Controls.Add(stagesGrid);
            stagesGrid.BringToFront();

            for (int i = 0; i < 6; i++)
            {
                int stageIdx = i;
                Panel card = new Panel();
                card.Dock = DockStyle.Fill;
                card.Margin = new Padding(6);
                card.BackColor = Theme.Surface;
                card.Cursor = Cursors.Hand;
                card.Click += delegate { SelectStage(stageIdx); };

                Label title = Theme.CreateLabel("", Theme.FontBold, Theme.TextMuted);
                title.Location = new Point(10, 10);
                title.Click += delegate { SelectStage(stageIdx); };

                Label valLbl = Theme.CreateLabel("800", Theme.FontTitle, Theme.TextPrimary);
                valLbl.Location = new Point(10, 42);
                valLbl.Click += delegate { SelectStage(stageIdx); };

                Panel swatch = new Panel();
                swatch.Size = new Size(34, 10);
                swatch.Location = new Point(10, 86);
                swatch.BackColor = Color.DodgerBlue;
                swatch.Click += delegate { SelectStage(stageIdx); };

                card.Controls.Add(title);
                card.Controls.Add(valLbl);
                card.Controls.Add(swatch);
                _stageCards[i] = card;
                _stageTitleLabels[i] = title;
                _stageValueLabels[i] = valLbl;
                _colorSwatches[i] = swatch;
                stagesGrid.Controls.Add(card, i, 0);
            }

            // Bottom: DPI Slider + NumericUpDown + Color picker + Tips
            Panel editPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(0, 18, 0, 0) };
            mainCard.Controls.Add(editPanel);
            editPanel.BringToFront();

            _slider = new TrackBar();
            _slider.Minimum = 200;
            _slider.Maximum = 24000;
            _slider.SmallChange = 50;
            _slider.LargeChange = 500;
            _slider.TickFrequency = 2000;
            _slider.Dock = DockStyle.Top;
            _slider.ValueChanged += delegate
            {
                if (_updatingUi) return;
                int snapped = SnapDpi(_slider.Value);
                _updatingUi = true;
                _numDpi.Value = snapped;
                _updatingUi = false;
                UpdateStageValuePreview(snapped);
            };
            _slider.MouseUp += delegate { CommitActiveDpi(SnapDpi(_slider.Value)); };
            _slider.KeyUp += delegate { CommitActiveDpi(SnapDpi(_slider.Value)); };
            editPanel.Controls.Add(_slider);

            FlowLayoutPanel numRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(0, 8, 0, 0), BackColor = Theme.Card };
            _numDpi = new NumericUpDown();
            _numDpi.Minimum = 200;
            _numDpi.Maximum = 24000;
            _numDpi.Increment = 50;
            _numDpi.Value = 800;
            _numDpi.Width = 110;
            _numDpi.Font = Theme.FontTitle;
            _numDpi.BackColor = Theme.Surface;
            _numDpi.ForeColor = Theme.TextPrimary;
            _numDpi.ValueChanged += delegate
            {
                if (_updatingUi) return;
                int snapped = SnapDpi((int)_numDpi.Value);
                _updatingUi = true;
                _slider.Value = snapped;
                _updatingUi = false;
                CommitActiveDpi(snapped);
            };

            _btnPickColor = Theme.CreateButton("");
            _btnPickColor.Margin = new Padding(16, 0, 0, 0);
            _btnPickColor.Click += delegate { PickColorForActiveStage(); };

            numRow.Controls.Add(_numDpi);
            numRow.Controls.Add(_btnPickColor);
            editPanel.Controls.Add(numRow);
            numRow.BringToFront();

            _lblTips = Theme.CreateLabel("", Theme.FontBase, Theme.TextMuted);
            _lblTips.Dock = DockStyle.Bottom;
            editPanel.Controls.Add(_lblTips);

            RefreshLocalization();
        }

        private static int SnapDpi(int val)
        {
            if (val < 200) return 200;
            if (val > 24000) return 24000;
            int rem = val % 50;
            return rem >= 25 ? Math.Min(24000, val + (50 - rem)) : (val - rem);
        }

        public void BindState(MouseProfile profile)
        {
            _profile = profile;
            RefreshView();
        }

        public void UpdateLiveDpiIndex(int index)
        {
            if (_profile == null || _profile.Config == null) return;
            if (index >= 0 && index < _profile.Config.DpiCount)
            {
                _profile.Config.DpiIndex = index;
                RefreshView();
            }
        }

        private void SetStageCount(int count)
        {
            if (_profile == null || _profile.Config == null) return;
            _profile.Config.DpiCount = count;
            if (_profile.Config.DpiIndex >= count) _profile.Config.DpiIndex = count - 1;
            RefreshView();
            if (_onConfigChanged != null) _onConfigChanged(_profile.Config);
        }

        private void SelectStage(int idx)
        {
            if (_profile == null || _profile.Config == null) return;
            if (idx >= _profile.Config.DpiCount) return;
            _profile.Config.DpiIndex = idx;
            RefreshView();
            if (_onConfigChanged != null) _onConfigChanged(_profile.Config);
        }

        private void UpdateStageValuePreview(int dpi)
        {
            if (_profile == null || _profile.Config == null) return;
            int idx = _profile.Config.DpiIndex;
            if (idx >= 0 && idx < 6) _stageValueLabels[idx].Text = dpi + " DPI";
        }

        private void CommitActiveDpi(int dpi)
        {
            if (_profile == null || _profile.Config == null) return;
            int idx = _profile.Config.DpiIndex;
            if (idx < 0 || idx >= 6) return;
            if (_profile.Config.DpiValues[idx] == dpi) return;
            _profile.Config.DpiValues[idx] = dpi;
            RefreshView();
            if (_onConfigChanged != null) _onConfigChanged(_profile.Config);
        }

        private void PickColorForActiveStage()
        {
            if (_profile == null || _profile.Config == null) return;
            int idx = _profile.Config.DpiIndex;
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.FullOpen = true;
                dlg.Color = Theme.ParseHexColor(_profile.DpiColors[idx], Color.DodgerBlue);
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    _profile.DpiColors[idx] = Theme.ToHexColor(dlg.Color);
                    RefreshView();
                    if (_onColorChanged != null) _onColorChanged();
                }
            }
        }

        private void RefreshView()
        {
            if (_profile == null || _profile.Config == null) return;
            MouseConfig cfg = _profile.Config;

            for (int i = 0; i < 6; i++)
            {
                _countButtons[i].BackColor = (cfg.DpiCount == i + 1) ? Theme.Accent : Theme.Surface;
                bool activeStage = (i == cfg.DpiIndex);
                bool enabledStage = (i < cfg.DpiCount);
                Color stageColor = Theme.ParseHexColor(_profile.DpiColors[i], Color.DodgerBlue);

                _stageCards[i].Enabled = enabledStage;
                _stageCards[i].BackColor = !enabledStage ? Theme.BgDark : (activeStage ? Theme.CardHover : Theme.Surface);
                _stageTitleLabels[i].Text = activeStage ? ("★ #" + (i + 1) + " " + Localization.T("currentDpi")) : ("#" + (i + 1));
                _stageTitleLabels[i].ForeColor = activeStage ? stageColor : Theme.TextMuted;
                _stageValueLabels[i].Text = cfg.DpiValues[i] + " DPI";
                _stageValueLabels[i].ForeColor = enabledStage ? Theme.TextPrimary : Theme.TextMuted;
                _colorSwatches[i].BackColor = enabledStage ? stageColor : Theme.Border;
            }

            int activeVal = Math.Max(200, Math.Min(24000, SnapDpi(cfg.DpiValues[cfg.DpiIndex])));
            _updatingUi = true;
            _slider.Value = activeVal;
            _numDpi.Value = activeVal;
            _updatingUi = false;
        }

        public void RefreshLocalization()
        {
            _lblStageCount.Text = Localization.T("dpiLevel");
            _btnPickColor.Text = Localization.T("pickColor");
            _lblTips.Text = Localization.T("dpiTips");
            RefreshView();
        }
    }
}
