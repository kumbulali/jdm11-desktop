using System;
using System.Drawing;
using System.Windows.Forms;
using Jdm11Control.Protocol;
using Jdm11Control.Storage;

namespace Jdm11Control.UI
{
    public class PerformancePanel : UserControl
    {
        private MouseProfile _profile;
        private bool _isWired;
        private Action<MouseConfig> _onConfigChanged;

        private Label _lblPollingTitle, _lblPollingTip;
        private Label _lblScrollTitle, _lblScrollTip;
        private readonly Button[] _rateButtons = new Button[4];
        private readonly Button[] _scrollButtons = new Button[2];
        private static readonly int[] Rates = new int[] { 125, 250, 500, 1000 };

        public PerformancePanel(Action<MouseConfig> onConfigChanged)
        {
            _onConfigChanged = onConfigChanged;
            Dock = DockStyle.Fill;
            BackColor = Theme.BgDark;
            Padding = new Padding(12);
            BuildUi();
        }

        private void BuildUi()
        {
            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Top;
            grid.Height = 250;
            grid.ColumnCount = 2;
            grid.RowCount = 1;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            Controls.Add(grid);

            // Polling Rate Card
            Panel rateCard = Theme.CreateCardPanel();
            rateCard.Dock = DockStyle.Fill;
            rateCard.Margin = new Padding(0, 0, 8, 0);
            rateCard.Padding = new Padding(18);
            grid.Controls.Add(rateCard, 0, 0);

            _lblPollingTitle = Theme.CreateLabel("", Theme.FontTitle, Theme.TextPrimary);
            _lblPollingTitle.Location = new Point(18, 18);
            _lblPollingTip = Theme.CreateLabel("", Theme.FontBase, Theme.TextMuted);
            _lblPollingTip.Location = new Point(18, 50);
            _lblPollingTip.MaximumSize = new Size(380, 0);

            FlowLayoutPanel rateFlow = new FlowLayoutPanel { Location = new Point(18, 120), Size = new Size(380, 50), BackColor = Theme.Card };
            for (int i = 0; i < 4; i++)
            {
                int rateIdx = i;
                Button b = Theme.CreateButton(Rates[i] + " Hz");
                b.Width = 84;
                b.Height = 38;
                b.Margin = new Padding(0, 0, 8, 0);
                b.Click += delegate { SetPollingRate(rateIdx); };
                _rateButtons[i] = b;
                rateFlow.Controls.Add(b);
            }
            rateCard.Controls.Add(_lblPollingTitle);
            rateCard.Controls.Add(_lblPollingTip);
            rateCard.Controls.Add(rateFlow);

            // Scroll Direction Card
            Panel scrollCard = Theme.CreateCardPanel();
            scrollCard.Dock = DockStyle.Fill;
            scrollCard.Margin = new Padding(8, 0, 0, 0);
            scrollCard.Padding = new Padding(18);
            grid.Controls.Add(scrollCard, 1, 0);

            _lblScrollTitle = Theme.CreateLabel("", Theme.FontTitle, Theme.TextPrimary);
            _lblScrollTitle.Location = new Point(18, 18);
            _lblScrollTip = Theme.CreateLabel("", Theme.FontBase, Theme.TextMuted);
            _lblScrollTip.Location = new Point(18, 50);
            _lblScrollTip.MaximumSize = new Size(380, 0);

            FlowLayoutPanel scrollFlow = new FlowLayoutPanel { Location = new Point(18, 120), Size = new Size(380, 50), BackColor = Theme.Card };
            for (int i = 0; i < 2; i++)
            {
                int flag = i;
                Button b = Theme.CreateButton("");
                b.Width = 150;
                b.Height = 38;
                b.Margin = new Padding(0, 0, 10, 0);
                b.Click += delegate { SetScrollFlag(flag); };
                _scrollButtons[i] = b;
                scrollFlow.Controls.Add(b);
            }
            scrollCard.Controls.Add(_lblScrollTitle);
            scrollCard.Controls.Add(_lblScrollTip);
            scrollCard.Controls.Add(scrollFlow);

            RefreshLocalization();
        }

        public void BindState(MouseProfile profile, bool isWired)
        {
            _profile = profile;
            _isWired = isWired;
            RefreshView();
        }

        public void UpdateLiveReportRate(int rate)
        {
            if (_profile == null || _profile.Config == null) return;
            if (rate >= 0 && rate <= 3)
            {
                _profile.Config.ReportRate = rate;
                RefreshView();
            }
        }

        private void SetPollingRate(int rateIdx)
        {
            if (_isWired || _profile == null || _profile.Config == null) return;
            _profile.Config.ReportRate = rateIdx;
            RefreshView();
            if (_onConfigChanged != null) _onConfigChanged(_profile.Config);
        }

        private void SetScrollFlag(int flag)
        {
            if (_profile == null || _profile.Config == null) return;
            _profile.Config.ScrollFlag = flag;
            RefreshView();
            if (_onConfigChanged != null) _onConfigChanged(_profile.Config);
        }

        private void RefreshView()
        {
            int curRate = (_profile != null && _profile.Config != null) ? _profile.Config.ReportRate : 3;
            int curScroll = (_profile != null && _profile.Config != null) ? _profile.Config.ScrollFlag : 0;

            for (int i = 0; i < 4; i++)
            {
                if (_isWired)
                {
                    _rateButtons[i].Enabled = (i == 3);
                    _rateButtons[i].BackColor = (i == 3) ? Theme.Accent : Theme.BgDark;
                }
                else
                {
                    _rateButtons[i].Enabled = true;
                    _rateButtons[i].BackColor = (curRate == i) ? Theme.Accent : Theme.Surface;
                }
            }

            _scrollButtons[0].BackColor = (curScroll == 0) ? Theme.Accent : Theme.Surface;
            _scrollButtons[1].BackColor = (curScroll == 1) ? Theme.Accent : Theme.Surface;
        }

        public void RefreshLocalization()
        {
            _lblPollingTitle.Text = Localization.T("pollingRateSetting");
            _lblPollingTip.Text = Localization.T("pollingTip");
            _lblScrollTitle.Text = Localization.T("rollerDirection");
            _lblScrollTip.Text = Localization.T("rollerDirectionTip");
            _scrollButtons[0].Text = Localization.T("forwardDirection");
            _scrollButtons[1].Text = Localization.T("reverseDirection");
            RefreshView();
        }
    }
}
