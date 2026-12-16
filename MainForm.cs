using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace PortfolioBacktester
{
    public class MainForm : Form
    {
        private readonly DataStore _store;
        private readonly MarketDataService _market;
        private AppData _data;

        private TabControl _tabs;
        private ComboBox _scenarioCombo;
        private ComboBox _rebalanceCombo;
        private ComboBox _chartModeCombo;
        private CheckedListBox _portfolioChecks;
        private Button _runButton;
        private Button _refreshButton;
        private Button _optimizeButton;
        private Button _cancelOptimizeButton;
        private Button _selectAllButton;
        private Button _clearAllButton;
        private Label _statusLabel;
        private Chart _chart;
        private DataGridView _metricsGrid;
        private Button _saveChartButton;
        private Button _exportCsvButton;

        private ListBox _portfolioList;
        private TextBox _portfolioName;
        private DataGridView _holdingsGrid;
        private Label _allocationLabel;
        private Label _portfolioEditorTitle;
        private Button _savePortfolioButton;
        private Button _deletePortfolioButton;
        private Button _newPortfolioButton;

        private ListBox _scenarioList;
        private TextBox _scenarioName;
        private DateTimePicker _scenarioStart;
        private DateTimePicker _scenarioEnd;
        private Label _scenarioEditorTitle;
        private Button _saveScenarioButton;
        private Button _deleteScenarioButton;
        private Button _newScenarioButton;

        private bool _suppressUi;
        private bool _running;
        private bool _checksInitialized;
        private bool _portfolioDirty;
        private bool _scenarioDirty;
        private int _portfolioSelectionIndex = -1;
        private int _scenarioSelectionIndex = -1;
        private Portfolio _editingPortfolio;
        private Scenario _editingScenario;
        private List<PortfolioResult> _lastResults;
        private Scenario _lastScenario;
        private RebalanceFrequency _lastFrequency;
        private DateTime _lastRunAt;
        private bool _closing;
        private CancellationTokenSource _optimizeCancellation;

        private static readonly Color[] ChartColors = new Color[]
        {
            Color.FromArgb(37, 99, 235),
            Color.FromArgb(220, 38, 38),
            Color.FromArgb(5, 150, 105),
            Color.FromArgb(217, 119, 6),
            Color.FromArgb(124, 58, 237),
            Color.FromArgb(8, 145, 178),
            Color.FromArgb(219, 39, 119),
            Color.FromArgb(75, 85, 99),
            Color.FromArgb(101, 163, 13),
            Color.FromArgb(234, 88, 12)
        };

        public MainForm()
        {
            _store = new DataStore();
            _data = _store.Load();
            _market = new MarketDataService(_store.CacheFolder);
            _lastResults = new List<PortfolioResult>();

            Text = "Portfolio Backtester";
            try
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1380, 880);
            MinimumSize = new Size(1120, 720);
            BackColor = Ui.Page;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;
            KeyPreview = true;

            BuildUi();
            WireEvents();
            BindData();
            FillMetrics(new List<PortfolioResult>());
            ReRenderChart();
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 2;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);

            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Font = new Font("Segoe UI", 9.75f);
            _tabs.Padding = new Point(16, 7);
            _tabs.Margin = new Padding(12, 0, 12, 12);
            root.Controls.Add(_tabs, 0, 1);

            TabPage backtest = new TabPage("Backtest");
            backtest.BackColor = Ui.Page;
            backtest.Padding = new Padding(16);
            _tabs.TabPages.Add(backtest);
            BuildBacktestTab(backtest);

            TabPage portfolios = new TabPage("Portfolios");
            portfolios.BackColor = Ui.Page;
            portfolios.Padding = new Padding(16);
            _tabs.TabPages.Add(portfolios);
            BuildPortfoliosTab(portfolios);

            TabPage scenarios = new TabPage("Scenarios");
            scenarios.BackColor = Ui.Page;
            scenarios.Padding = new Padding(16);
            _tabs.TabPages.Add(scenarios);
            BuildScenariosTab(scenarios);
        }

        private Control BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Ui.Ink;
            header.Margin = new Padding(0);
            header.Padding = new Padding(24, 0, 24, 0);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 2;
            layout.RowCount = 1;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(layout);

            Panel titles = new Panel();
            titles.Dock = DockStyle.Fill;
            titles.Margin = new Padding(0);
            layout.Controls.Add(titles, 0, 0);

            Label title = Ui.Label("Portfolio Backtester", 19f, FontStyle.Bold, Color.White);
            title.Location = new Point(0, 15);
            titles.Controls.Add(title);

            Label subtitle = Ui.Label(
                "Build allocations, save scenarios, and compare historical portfolio performance.",
                9.5f,
                FontStyle.Regular,
                Color.FromArgb(148, 163, 184));
            subtitle.Location = new Point(1, 49);
            titles.Controls.Add(subtitle);

            Label dataNote = Ui.Label(
                "Adjusted daily prices  |  Local portfolios and scenarios",
                8.75f,
                FontStyle.Regular,
                Color.FromArgb(148, 163, 184));
            dataNote.Dock = DockStyle.Right;
            dataNote.TextAlign = ContentAlignment.MiddleRight;
            dataNote.AutoSize = false;
            dataNote.Width = 360;
            dataNote.Margin = new Padding(0);
            layout.Controls.Add(dataNote, 1, 0);

            return header;
        }

        private void BuildBacktestTab(TabPage page)
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 96f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.Margin = new Padding(0);
            page.Controls.Add(layout);

            CardPanel toolbar = new CardPanel();
            toolbar.Dock = DockStyle.Fill;
            toolbar.Margin = new Padding(0, 0, 0, 12);
            toolbar.Padding = new Padding(14, 8, 14, 6);
            layout.Controls.Add(toolbar, 0, 0);

            TableLayoutPanel toolbarLayout = new TableLayoutPanel();
            toolbarLayout.Dock = DockStyle.Fill;
            toolbarLayout.ColumnCount = 1;
            toolbarLayout.RowCount = 2;
            toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            toolbarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            toolbarLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            toolbarLayout.Margin = new Padding(0);
            toolbar.Controls.Add(toolbarLayout);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.WrapContents = false;
            flow.AutoScroll = false;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.Margin = new Padding(0);
            toolbarLayout.Controls.Add(flow, 0, 0);

            Label scenarioLabel = Ui.Label("SCENARIO", 8.25f, FontStyle.Bold, Ui.Muted);
            scenarioLabel.Margin = new Padding(0, 12, 8, 0);
            flow.Controls.Add(scenarioLabel);

            _scenarioCombo = new ComboBox();
            _scenarioCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _scenarioCombo.Font = new Font("Segoe UI", 9.25f);
            _scenarioCombo.Width = 300;
            _scenarioCombo.Margin = new Padding(0, 5, 18, 0);
            flow.Controls.Add(_scenarioCombo);

            Label rebalanceLabel = Ui.Label("REBALANCE", 8.25f, FontStyle.Bold, Ui.Muted);
            rebalanceLabel.Margin = new Padding(0, 12, 8, 0);
            flow.Controls.Add(rebalanceLabel);

            _rebalanceCombo = new ComboBox();
            _rebalanceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _rebalanceCombo.Font = new Font("Segoe UI", 9.25f);
            _rebalanceCombo.Width = 140;
            _rebalanceCombo.Margin = new Padding(0, 5, 18, 0);
            _rebalanceCombo.Items.AddRange(new object[]
            {
                "Monthly",
                "Quarterly",
                "Annually",
                "Buy & hold",
                "Daily"
            });
            flow.Controls.Add(_rebalanceCombo);

            _runButton = Ui.PrimaryButton("Run backtest");
            _runButton.Width = 124;
            _runButton.Margin = new Padding(0, 3, 8, 0);
            flow.Controls.Add(_runButton);

            _refreshButton = Ui.SecondaryButton("Refresh prices");
            _refreshButton.Width = 112;
            _refreshButton.Height = 36;
            _refreshButton.Margin = new Padding(0, 3, 8, 0);
            flow.Controls.Add(_refreshButton);

            _optimizeButton = Ui.SecondaryButton("Optimize...");
            _optimizeButton.Width = 100;
            _optimizeButton.Height = 36;
            _optimizeButton.Margin = new Padding(0, 3, 14, 0);
            flow.Controls.Add(_optimizeButton);

            // Only shown while an optimization is running.
            _cancelOptimizeButton = Ui.SecondaryButton("Cancel");
            _cancelOptimizeButton.Width = 80;
            _cancelOptimizeButton.Height = 36;
            _cancelOptimizeButton.Margin = new Padding(0, 3, 14, 0);
            _cancelOptimizeButton.Visible = false;
            flow.Controls.Add(_cancelOptimizeButton);

            _statusLabel = new Label();
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.AutoSize = false;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.ForeColor = Ui.Muted;
            _statusLabel.Font = new Font("Segoe UI", 9f);
            _statusLabel.AutoEllipsis = true;
            _statusLabel.Margin = new Padding(0);
            toolbarLayout.Controls.Add(_statusLabel, 0, 1);

            SplitContainer content = new SplitContainer();
            content.Size = new Size(1200, 650);
            content.Dock = DockStyle.Fill;
            content.Orientation = Orientation.Vertical;
            content.SplitterDistance = 312;
            content.SplitterWidth = 12;
            content.Panel1MinSize = 270;
            content.Panel2MinSize = 620;
            content.BackColor = Ui.Page;
            content.Margin = new Padding(0);
            layout.Controls.Add(content, 0, 1);

            CardPanel portfolioCard = new CardPanel();
            portfolioCard.Dock = DockStyle.Fill;
            portfolioCard.Padding = new Padding(14, 12, 14, 12);
            content.Panel1.Controls.Add(portfolioCard);

            Label compareHint = Ui.MutedLabel("Check any number of saved portfolios.");
            compareHint.Dock = DockStyle.Top;
            compareHint.Height = 24;
            compareHint.AutoSize = false;
            portfolioCard.Controls.Add(compareHint);

            Label compareTitle = Ui.SectionTitle("Portfolios to compare");
            compareTitle.Dock = DockStyle.Top;
            compareTitle.Height = 28;
            compareTitle.AutoSize = false;
            portfolioCard.Controls.Add(compareTitle);

            Panel checkFooter = new Panel();
            checkFooter.Dock = DockStyle.Bottom;
            checkFooter.Height = 48;
            portfolioCard.Controls.Add(checkFooter);

            FlowLayoutPanel checkButtons = new FlowLayoutPanel();
            checkButtons.Dock = DockStyle.Fill;
            checkButtons.FlowDirection = FlowDirection.LeftToRight;
            checkButtons.WrapContents = false;
            checkButtons.Padding = new Padding(0, 8, 0, 0);
            checkFooter.Controls.Add(checkButtons);

            _selectAllButton = Ui.SecondaryButton("Select all");
            _selectAllButton.Width = 104;
            _selectAllButton.Margin = new Padding(0, 0, 8, 0);
            checkButtons.Controls.Add(_selectAllButton);

            _clearAllButton = Ui.SecondaryButton("Clear");
            _clearAllButton.Width = 76;
            checkButtons.Controls.Add(_clearAllButton);

            _portfolioChecks = new CheckedListBox();
            _portfolioChecks.Dock = DockStyle.Fill;
            _portfolioChecks.BorderStyle = BorderStyle.None;
            _portfolioChecks.CheckOnClick = true;
            _portfolioChecks.IntegralHeight = false;
            _portfolioChecks.Font = new Font("Segoe UI", 10f);
            _portfolioChecks.BackColor = Color.White;
            portfolioCard.Controls.Add(_portfolioChecks);
            _portfolioChecks.BringToFront();

            SplitContainer rightSplit = new SplitContainer();
            rightSplit.Size = new Size(880, 650);
            rightSplit.Dock = DockStyle.Fill;
            rightSplit.Orientation = Orientation.Horizontal;
            rightSplit.SplitterDistance = 438;
            rightSplit.SplitterWidth = 12;
            rightSplit.Panel1MinSize = 280;
            rightSplit.Panel2MinSize = 180;
            rightSplit.BackColor = Ui.Page;
            content.Panel2.Controls.Add(rightSplit);

            CardPanel chartCard = new CardPanel();
            chartCard.Dock = DockStyle.Fill;
            chartCard.Padding = new Padding(14, 10, 14, 12);
            rightSplit.Panel1.Controls.Add(chartCard);

            TableLayoutPanel chartHeader = new TableLayoutPanel();
            chartHeader.Dock = DockStyle.Top;
            chartHeader.Height = 38;
            chartHeader.ColumnCount = 2;
            chartHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            chartHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            chartHeader.Margin = new Padding(0);
            chartCard.Controls.Add(chartHeader);

            Label chartTitle = Ui.SectionTitle("Performance");
            chartTitle.Dock = DockStyle.Fill;
            chartTitle.AutoSize = false;
            chartTitle.TextAlign = ContentAlignment.MiddleLeft;
            chartHeader.Controls.Add(chartTitle, 0, 0);

            FlowLayoutPanel chartTools = new FlowLayoutPanel();
            chartTools.AutoSize = true;
            chartTools.WrapContents = false;
            chartTools.FlowDirection = FlowDirection.LeftToRight;
            chartTools.Margin = new Padding(0);
            chartHeader.Controls.Add(chartTools, 1, 0);

            _chartModeCombo = new ComboBox();
            _chartModeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _chartModeCombo.Font = new Font("Segoe UI", 9f);
            _chartModeCombo.Width = 172;
            _chartModeCombo.Margin = new Padding(0, 3, 8, 0);
            _chartModeCombo.Items.AddRange(new object[]
            {
                "Growth of $10,000",
                "Cumulative return %",
                "Drawdown %"
            });
            _chartModeCombo.SelectedIndex = 0;
            chartTools.Controls.Add(_chartModeCombo);

            _saveChartButton = Ui.SecondaryButton("Save chart");
            _saveChartButton.Width = 92;
            _saveChartButton.Margin = new Padding(0, 5, 0, 0);
            chartTools.Controls.Add(_saveChartButton);

            _chart = BuildChart();
            chartCard.Controls.Add(_chart);
            _chart.BringToFront();

            CardPanel metricsCard = new CardPanel();
            metricsCard.Dock = DockStyle.Fill;
            metricsCard.Padding = new Padding(14, 10, 14, 12);
            rightSplit.Panel2.Controls.Add(metricsCard);

            TableLayoutPanel metricsHeader = new TableLayoutPanel();
            metricsHeader.Dock = DockStyle.Top;
            metricsHeader.Height = 36;
            metricsHeader.ColumnCount = 2;
            metricsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            metricsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            metricsHeader.Margin = new Padding(0);
            metricsCard.Controls.Add(metricsHeader);

            Label metricsTitle = Ui.SectionTitle("Metrics");
            metricsTitle.Dock = DockStyle.Fill;
            metricsTitle.AutoSize = false;
            metricsTitle.TextAlign = ContentAlignment.MiddleLeft;
            metricsHeader.Controls.Add(metricsTitle, 0, 0);

            _exportCsvButton = Ui.SecondaryButton("Export CSV");
            _exportCsvButton.Width = 92;
            _exportCsvButton.Margin = new Padding(0, 2, 0, 0);
            metricsHeader.Controls.Add(_exportCsvButton, 1, 0);

            _metricsGrid = BuildMetricsGrid();
            metricsCard.Controls.Add(_metricsGrid);
            _metricsGrid.BringToFront();
        }

        private Chart BuildChart()
        {
            Chart chart = new Chart();
            chart.Dock = DockStyle.Fill;
            chart.BackColor = Color.White;
            chart.BorderlineDashStyle = ChartDashStyle.NotSet;
            chart.BorderWidth = 0;
            chart.AntiAliasing = AntiAliasingStyles.All;
            chart.TextAntiAliasingQuality = TextAntiAliasingQuality.High;
            chart.Palette = ChartColorPalette.None;

            ChartArea area = new ChartArea("Main");
            area.BackColor = Color.White;
            area.BorderColor = Ui.Border;
            area.BorderDashStyle = ChartDashStyle.Solid;
            area.AxisX.LineColor = Ui.Border;
            area.AxisX.LabelStyle.Font = new Font("Segoe UI", 8.5f);
            area.AxisX.LabelStyle.ForeColor = Ui.Muted;
            area.AxisX.MajorGrid.LineColor = Color.FromArgb(241, 245, 249);
            area.AxisX.MajorTickMark.Enabled = false;
            area.AxisX.MinorTickMark.Enabled = false;
            area.AxisX.IsMarginVisible = false;
            area.AxisY.LineColor = Ui.Border;
            area.AxisY.LabelStyle.Font = new Font("Segoe UI", 8.5f);
            area.AxisY.LabelStyle.ForeColor = Ui.Muted;
            area.AxisY.MajorGrid.LineColor = Color.FromArgb(241, 245, 249);
            area.AxisY.MajorTickMark.Enabled = false;
            area.AxisY.MinorTickMark.Enabled = false;
            area.AxisY.IsStartedFromZero = false;
            area.AxisX.TitleFont = new Font("Segoe UI", 8.5f);
            area.AxisY.TitleFont = new Font("Segoe UI", 8.5f);
            area.AxisX.TitleForeColor = Ui.Muted;
            area.AxisY.TitleForeColor = Ui.Muted;
            chart.ChartAreas.Add(area);

            Legend legend = new Legend("Legend");
            legend.Docking = Docking.Top;
            legend.Alignment = StringAlignment.Near;
            legend.LegendStyle = LegendStyle.Row;
            legend.Font = new Font("Segoe UI", 9f);
            legend.ForeColor = Ui.Ink;
            legend.BackColor = Color.White;
            legend.IsTextAutoFit = true;
            chart.Legends.Add(legend);

            return chart;
        }

        private DataGridView BuildMetricsGrid()
        {
            DataGridView grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToOrderColumns = false;
            Ui.StyleGrid(grid);
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

            DataGridViewTextBoxColumn name = new DataGridViewTextBoxColumn();
            name.Name = "Portfolio";
            name.HeaderText = "Portfolio";
            name.FillWeight = 26;
            name.MinimumWidth = 150;
            name.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(name);

            DataGridViewTextBoxColumn period = new DataGridViewTextBoxColumn();
            period.Name = "Period";
            period.HeaderText = "Period";
            period.FillWeight = 29;
            period.MinimumWidth = 190;
            period.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(period);

            DataGridViewTextBoxColumn total = new DataGridViewTextBoxColumn();
            total.Name = "Total";
            total.HeaderText = "Total return";
            total.FillWeight = 12;
            total.MinimumWidth = 92;
            total.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            total.DefaultCellStyle.Format = "+0.00%;-0.00%;0.00%";
            total.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(total);

            DataGridViewTextBoxColumn cagr = new DataGridViewTextBoxColumn();
            cagr.Name = "Cagr";
            cagr.HeaderText = "CAGR";
            cagr.FillWeight = 10;
            cagr.MinimumWidth = 72;
            cagr.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            cagr.DefaultCellStyle.Format = "+0.00%;-0.00%;0.00%";
            cagr.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(cagr);

            DataGridViewTextBoxColumn volatility = new DataGridViewTextBoxColumn();
            volatility.Name = "Volatility";
            volatility.HeaderText = "Volatility";
            volatility.FillWeight = 10;
            volatility.MinimumWidth = 75;
            volatility.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            volatility.DefaultCellStyle.Format = "0.00%";
            volatility.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(volatility);

            DataGridViewTextBoxColumn drawdown = new DataGridViewTextBoxColumn();
            drawdown.Name = "Drawdown";
            drawdown.HeaderText = "Max drawdown";
            drawdown.FillWeight = 12;
            drawdown.MinimumWidth = 100;
            drawdown.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            drawdown.DefaultCellStyle.Format = "0.00%";
            drawdown.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(drawdown);

            DataGridViewTextBoxColumn sharpe = new DataGridViewTextBoxColumn();
            sharpe.Name = "Sharpe";
            sharpe.HeaderText = "Sharpe";
            sharpe.FillWeight = 8;
            sharpe.MinimumWidth = 62;
            sharpe.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            sharpe.DefaultCellStyle.Format = "0.00";
            sharpe.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(sharpe);

            DataGridViewTextBoxColumn days = new DataGridViewTextBoxColumn();
            days.Name = "Days";
            days.HeaderText = "Days";
            days.FillWeight = 7;
            days.MinimumWidth = 54;
            days.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            days.DefaultCellStyle.Format = "N0";
            days.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.Add(days);

            return grid;
        }

        private void BuildPortfoliosTab(TabPage page)
        {
            SplitContainer split = new SplitContainer();
            split.Size = new Size(1200, 650);
            split.Dock = DockStyle.Fill;
            split.Orientation = Orientation.Vertical;
            split.SplitterDistance = 312;
            split.SplitterWidth = 12;
            split.Panel1MinSize = 260;
            split.Panel2MinSize = 640;
            split.BackColor = Ui.Page;
            page.Controls.Add(split);

            CardPanel listCard = new CardPanel();
            listCard.Dock = DockStyle.Fill;
            listCard.Padding = new Padding(14, 12, 14, 12);
            split.Panel1.Controls.Add(listCard);

            Label listHint = Ui.MutedLabel("Select a portfolio to edit it.");
            listHint.Dock = DockStyle.Top;
            listHint.Height = 24;
            listHint.AutoSize = false;
            listCard.Controls.Add(listHint);

            Label listTitle = Ui.SectionTitle("Saved portfolios");
            listTitle.Dock = DockStyle.Top;
            listTitle.Height = 30;
            listTitle.AutoSize = false;
            listCard.Controls.Add(listTitle);

            Panel listFooter = new Panel();
            listFooter.Dock = DockStyle.Bottom;
            listFooter.Height = 82;
            listCard.Controls.Add(listFooter);

            FlowLayoutPanel listButtons = new FlowLayoutPanel();
            listButtons.Dock = DockStyle.Top;
            listButtons.Height = 40;
            listButtons.WrapContents = false;
            listButtons.Padding = new Padding(0, 6, 0, 0);
            listFooter.Controls.Add(listButtons);

            _newPortfolioButton = Ui.SecondaryButton("New");
            _newPortfolioButton.Width = 88;
            _newPortfolioButton.Margin = new Padding(0, 0, 8, 0);
            listButtons.Controls.Add(_newPortfolioButton);

            _deletePortfolioButton = Ui.SecondaryButton("Delete");
            _deletePortfolioButton.Width = 88;
            listButtons.Controls.Add(_deletePortfolioButton);

            Label storageNote = Ui.MutedLabel("Stored locally in your Windows app data folder.");
            storageNote.Dock = DockStyle.Bottom;
            storageNote.Height = 34;
            storageNote.AutoSize = false;
            storageNote.Padding = new Padding(0, 10, 0, 0);
            listFooter.Controls.Add(storageNote);

            _portfolioList = new ListBox();
            _portfolioList.Dock = DockStyle.Fill;
            _portfolioList.BorderStyle = BorderStyle.None;
            _portfolioList.Font = new Font("Segoe UI", 10.5f);
            _portfolioList.IntegralHeight = false;
            _portfolioList.ItemHeight = 30;
            listCard.Controls.Add(_portfolioList);
            _portfolioList.BringToFront();

            CardPanel editorCard = new CardPanel();
            editorCard.Dock = DockStyle.Fill;
            editorCard.Padding = new Padding(18, 14, 18, 14);
            split.Panel2.Controls.Add(editorCard);

            TableLayoutPanel editor = new TableLayoutPanel();
            editor.Dock = DockStyle.Fill;
            editor.ColumnCount = 1;
            editor.RowCount = 6;
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 50f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
            editor.Margin = new Padding(0);
            editorCard.Controls.Add(editor);

            TableLayoutPanel editorHeader = new TableLayoutPanel();
            editorHeader.Dock = DockStyle.Fill;
            editorHeader.ColumnCount = 2;
            editorHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            editorHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            editorHeader.Margin = new Padding(0);
            editor.Controls.Add(editorHeader, 0, 0);

            _portfolioEditorTitle = Ui.SectionTitle("Portfolio details");
            _portfolioEditorTitle.Dock = DockStyle.Fill;
            _portfolioEditorTitle.AutoSize = false;
            _portfolioEditorTitle.TextAlign = ContentAlignment.MiddleLeft;
            editorHeader.Controls.Add(_portfolioEditorTitle, 0, 0);

            _savePortfolioButton = Ui.PrimaryButton("Save portfolio");
            _savePortfolioButton.Width = 136;
            _savePortfolioButton.Margin = new Padding(0, 1, 0, 0);
            editorHeader.Controls.Add(_savePortfolioButton, 1, 0);

            TableLayoutPanel nameRow = new TableLayoutPanel();
            nameRow.Dock = DockStyle.Fill;
            nameRow.ColumnCount = 2;
            nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72f));
            nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            nameRow.Margin = new Padding(0, 6, 0, 0);
            editor.Controls.Add(nameRow, 0, 1);

            Label nameLabel = Ui.Label("Name", 9.25f, FontStyle.Bold, Ui.Ink);
            nameLabel.Dock = DockStyle.Fill;
            nameLabel.TextAlign = ContentAlignment.MiddleLeft;
            nameRow.Controls.Add(nameLabel, 0, 0);

            _portfolioName = new TextBox();
            _portfolioName.Dock = DockStyle.Fill;
            _portfolioName.Font = new Font("Segoe UI", 10f);
            _portfolioName.Margin = new Padding(0, 4, 0, 4);
            nameRow.Controls.Add(_portfolioName, 1, 0);

            TableLayoutPanel holdingsHeading = new TableLayoutPanel();
            holdingsHeading.Dock = DockStyle.Fill;
            holdingsHeading.ColumnCount = 2;
            holdingsHeading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            holdingsHeading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            holdingsHeading.Margin = new Padding(0);
            editor.Controls.Add(holdingsHeading, 0, 2);

            Label holdingsTitle = Ui.Label("Holdings", 9.25f, FontStyle.Bold, Ui.Ink);
            holdingsTitle.Margin = new Padding(0, 8, 12, 0);
            holdingsHeading.Controls.Add(holdingsTitle, 0, 0);

            Label holdingsHint = Ui.MutedLabel("Ticker symbols and target allocation percentages.");
            holdingsHint.Margin = new Padding(0, 8, 0, 0);
            holdingsHeading.Controls.Add(holdingsHint, 1, 0);

            _holdingsGrid = new DataGridView();
            _holdingsGrid.Dock = DockStyle.Fill;
            _holdingsGrid.EditMode = DataGridViewEditMode.EditOnEnter;
            _holdingsGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            Ui.StyleGrid(_holdingsGrid);
            _holdingsGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            _holdingsGrid.MultiSelect = true;
            _holdingsGrid.RowTemplate.Height = 34;

            DataGridViewTextBoxColumn tickerColumn = new DataGridViewTextBoxColumn();
            tickerColumn.Name = "Ticker";
            tickerColumn.HeaderText = "Ticker";
            tickerColumn.FillWeight = 55;
            tickerColumn.MinimumWidth = 160;
            tickerColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
            _holdingsGrid.Columns.Add(tickerColumn);

            DataGridViewTextBoxColumn weightColumn = new DataGridViewTextBoxColumn();
            weightColumn.Name = "Weight";
            weightColumn.HeaderText = "Allocation %";
            weightColumn.FillWeight = 35;
            weightColumn.MinimumWidth = 130;
            weightColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            weightColumn.DefaultCellStyle.Format = "0.##";
            weightColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
            _holdingsGrid.Columns.Add(weightColumn);

            _holdingsGrid.Columns[0].ToolTipText =
                "Enter a ticker such as SPY, QQQ, AAPL, or CASH.";
            _holdingsGrid.Columns[1].ToolTipText =
                "Percent of the portfolio. All allocations must add up to 100%.";
            editor.Controls.Add(_holdingsGrid, 0, 3);

            TableLayoutPanel holdingsFooter = new TableLayoutPanel();
            holdingsFooter.Dock = DockStyle.Fill;
            holdingsFooter.ColumnCount = 2;
            holdingsFooter.RowCount = 1;
            holdingsFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            holdingsFooter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220f));
            holdingsFooter.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            holdingsFooter.Margin = new Padding(0);
            editor.Controls.Add(holdingsFooter, 0, 4);

            FlowLayoutPanel holdingButtons = new FlowLayoutPanel();
            holdingButtons.Dock = DockStyle.Fill;
            holdingButtons.WrapContents = false;
            holdingButtons.Padding = new Padding(0, 9, 0, 0);
            holdingsFooter.Controls.Add(holdingButtons, 0, 0);

            Button addHolding = Ui.SecondaryButton("+ Add holding");
            addHolding.Width = 110;
            addHolding.Margin = new Padding(0, 0, 8, 0);
            addHolding.Name = "AddHolding";
            holdingButtons.Controls.Add(addHolding);

            Button removeHolding = Ui.SecondaryButton("Remove");
            removeHolding.Width = 82;
            removeHolding.Margin = new Padding(0, 0, 8, 0);
            removeHolding.Name = "RemoveHolding";
            holdingButtons.Controls.Add(removeHolding);

            Button normalize = Ui.SecondaryButton("Normalize to 100%");
            normalize.Width = 138;
            normalize.Name = "NormalizeHoldings";
            holdingButtons.Controls.Add(normalize);

            _allocationLabel = new Label();
            _allocationLabel.AutoSize = false;
            _allocationLabel.Dock = DockStyle.Fill;
            _allocationLabel.TextAlign = ContentAlignment.MiddleRight;
            _allocationLabel.Font = new Font("Segoe UI Semibold", 10f);
            _allocationLabel.ForeColor = Ui.Positive;
            _allocationLabel.Padding = new Padding(0, 8, 0, 0);
            holdingsFooter.Controls.Add(_allocationLabel, 1, 0);

            Label methodNote = Ui.MutedLabel(
                "Prices are daily adjusted closes (dividends and splits included). Use CASH for an uninvested sleeve.");
            methodNote.Dock = DockStyle.Fill;
            methodNote.AutoSize = false;
            methodNote.TextAlign = ContentAlignment.BottomLeft;
            methodNote.Padding = new Padding(0, 0, 0, 2);
            editor.Controls.Add(methodNote, 0, 5);

            addHolding.Click += delegate { AddHoldingRow(); };
            removeHolding.Click += delegate { RemoveHoldingRows(); };
            normalize.Click += delegate { NormalizeHoldings(); };
        }

        private void BuildScenariosTab(TabPage page)
        {
            SplitContainer split = new SplitContainer();
            split.Size = new Size(1200, 650);
            split.Dock = DockStyle.Fill;
            split.Orientation = Orientation.Vertical;
            split.SplitterDistance = 312;
            split.SplitterWidth = 12;
            split.Panel1MinSize = 260;
            split.Panel2MinSize = 640;
            split.BackColor = Ui.Page;
            page.Controls.Add(split);

            CardPanel listCard = new CardPanel();
            listCard.Dock = DockStyle.Fill;
            listCard.Padding = new Padding(14, 12, 14, 12);
            split.Panel1.Controls.Add(listCard);

            Label listHint = Ui.MutedLabel("A scenario is a historical date range.");
            listHint.Dock = DockStyle.Top;
            listHint.Height = 24;
            listHint.AutoSize = false;
            listCard.Controls.Add(listHint);

            Label listTitle = Ui.SectionTitle("Saved scenarios");
            listTitle.Dock = DockStyle.Top;
            listTitle.Height = 30;
            listTitle.AutoSize = false;
            listCard.Controls.Add(listTitle);

            Panel listFooter = new Panel();
            listFooter.Dock = DockStyle.Bottom;
            listFooter.Height = 46;
            listCard.Controls.Add(listFooter);

            FlowLayoutPanel listButtons = new FlowLayoutPanel();
            listButtons.Dock = DockStyle.Fill;
            listButtons.WrapContents = false;
            listButtons.Padding = new Padding(0, 6, 0, 0);
            listFooter.Controls.Add(listButtons);

            _newScenarioButton = Ui.SecondaryButton("New");
            _newScenarioButton.Width = 88;
            _newScenarioButton.Margin = new Padding(0, 0, 8, 0);
            listButtons.Controls.Add(_newScenarioButton);

            _deleteScenarioButton = Ui.SecondaryButton("Delete");
            _deleteScenarioButton.Width = 88;
            listButtons.Controls.Add(_deleteScenarioButton);

            _scenarioList = new ListBox();
            _scenarioList.Dock = DockStyle.Fill;
            _scenarioList.BorderStyle = BorderStyle.None;
            _scenarioList.Font = new Font("Segoe UI", 10.5f);
            _scenarioList.IntegralHeight = false;
            _scenarioList.ItemHeight = 30;
            listCard.Controls.Add(_scenarioList);
            _scenarioList.BringToFront();

            CardPanel editorCard = new CardPanel();
            editorCard.Dock = DockStyle.Fill;
            editorCard.Padding = new Padding(18, 14, 18, 14);
            split.Panel2.Controls.Add(editorCard);

            TableLayoutPanel editor = new TableLayoutPanel();
            editor.Dock = DockStyle.Fill;
            editor.ColumnCount = 1;
            editor.RowCount = 6;
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 50f));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            editor.Margin = new Padding(0);
            editorCard.Controls.Add(editor);

            TableLayoutPanel editorHeader = new TableLayoutPanel();
            editorHeader.Dock = DockStyle.Fill;
            editorHeader.ColumnCount = 2;
            editorHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            editorHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            editorHeader.Margin = new Padding(0);
            editor.Controls.Add(editorHeader, 0, 0);

            _scenarioEditorTitle = Ui.SectionTitle("Scenario details");
            _scenarioEditorTitle.Dock = DockStyle.Fill;
            _scenarioEditorTitle.AutoSize = false;
            _scenarioEditorTitle.TextAlign = ContentAlignment.MiddleLeft;
            editorHeader.Controls.Add(_scenarioEditorTitle, 0, 0);

            _saveScenarioButton = Ui.PrimaryButton("Save scenario");
            _saveScenarioButton.Width = 130;
            _saveScenarioButton.Margin = new Padding(0, 1, 0, 0);
            editorHeader.Controls.Add(_saveScenarioButton, 1, 0);

            TableLayoutPanel nameRow = BuildFormRow("Name");
            _scenarioName = new TextBox();
            _scenarioName.Dock = DockStyle.Fill;
            _scenarioName.Font = new Font("Segoe UI", 10f);
            _scenarioName.Margin = new Padding(0, 4, 0, 4);
            nameRow.Controls.Add(_scenarioName, 1, 0);
            editor.Controls.Add(nameRow, 0, 1);

            TableLayoutPanel startRow = BuildFormRow("Start date");
            _scenarioStart = BuildDatePicker();
            _scenarioStart.Margin = new Padding(0, 4, 0, 4);
            startRow.Controls.Add(_scenarioStart, 1, 0);
            editor.Controls.Add(startRow, 0, 2);

            TableLayoutPanel endRow = BuildFormRow("End date");
            _scenarioEnd = BuildDatePicker();
            _scenarioEnd.Margin = new Padding(0, 4, 0, 4);
            endRow.Controls.Add(_scenarioEnd, 1, 0);
            editor.Controls.Add(endRow, 0, 3);

            FlowLayoutPanel quick = new FlowLayoutPanel();
            quick.Dock = DockStyle.Fill;
            quick.WrapContents = false;
            quick.Padding = new Padding(0, 9, 0, 0);
            editor.Controls.Add(quick, 0, 4);

            Label quickLabel = Ui.MutedLabel("Quick set:");
            quickLabel.Margin = new Padding(0, 9, 10, 0);
            quick.Controls.Add(quickLabel);

            AddQuickScenarioButton(quick, "YTD", "YTD");
            AddQuickScenarioButton(quick, "1Y", "1Y");
            AddQuickScenarioButton(quick, "3Y", "3Y");
            AddQuickScenarioButton(quick, "5Y", "5Y");
            AddQuickScenarioButton(quick, "10Y", "10Y");

            Panel notePanel = new Panel();
            notePanel.Dock = DockStyle.Fill;
            notePanel.Padding = new Padding(0, 22, 0, 0);
            editor.Controls.Add(notePanel, 0, 5);

            Label note = new Label();
            note.Dock = DockStyle.Top;
            note.AutoSize = false;
            note.Height = 88;
            note.BackColor = Color.FromArgb(248, 250, 252);
            note.ForeColor = Ui.Muted;
            note.Font = new Font("Segoe UI", 9f);
            note.Padding = new Padding(12, 10, 12, 10);
            note.Text =
                "Scenarios are reusable date ranges. The backtest starts at the first trading day " +
                "on or after the start date and ends at the last available trading day on or before " +
                "the end date. A portfolio's actual period is shown in the metrics table.";
            notePanel.Controls.Add(note);
        }

        private static TableLayoutPanel BuildFormRow(string labelText)
        {
            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.ColumnCount = 2;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.Margin = new Padding(0, 6, 0, 0);

            Label label = Ui.Label(labelText, 9.25f, FontStyle.Bold, Ui.Ink);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            row.Controls.Add(label, 0, 0);
            return row;
        }

        private static DateTimePicker BuildDatePicker()
        {
            DateTimePicker picker = new DateTimePicker();
            picker.Format = DateTimePickerFormat.Custom;
            picker.CustomFormat = "yyyy-MM-dd";
            picker.Font = new Font("Segoe UI", 10f);
            picker.Width = 190;
            picker.MinDate = new DateTime(1900, 1, 1);
            picker.MaxDate = DateTime.Today;
            picker.Dock = DockStyle.Left;
            return picker;
        }

        private void AddQuickScenarioButton(FlowLayoutPanel panel, string text, string mode)
        {
            Button button = Ui.SecondaryButton(text);
            button.Width = 54;
            button.Height = 28;
            button.Margin = new Padding(0, 4, 6, 0);
            button.Tag = mode;
            button.Click += delegate { ApplyQuickScenario(mode); };
            panel.Controls.Add(button);
        }

        private void WireEvents()
        {
            _runButton.Click += RunButton_Click;
            _refreshButton.Click += RefreshButton_Click;
            _optimizeButton.Click += OptimizeButton_Click;
            _cancelOptimizeButton.Click += delegate { CancelOptimization(); };
            _selectAllButton.Click += delegate { SetAllChecks(true); };
            _clearAllButton.Click += delegate { SetAllChecks(false); };
            _portfolioChecks.ItemCheck += delegate
            {
                if (_suppressUi)
                {
                    return;
                }
                if (IsHandleCreated)
                {
                    BeginInvoke(new Action(UpdateRunEnabled));
                }
                else
                {
                    UpdateRunEnabled();
                }
            };
            _scenarioCombo.SelectedIndexChanged += ScenarioCombo_SelectedIndexChanged;
            _rebalanceCombo.SelectedIndexChanged += RebalanceCombo_SelectedIndexChanged;
            _chartModeCombo.SelectedIndexChanged += delegate { ReRenderChart(); };
            _saveChartButton.Click += delegate { SaveChartImage(); };
            _exportCsvButton.Click += delegate { ExportCsv(); };
            _metricsGrid.CellFormatting += MetricsGrid_CellFormatting;

            _portfolioList.SelectedIndexChanged += PortfolioList_SelectedIndexChanged;
            _portfolioName.TextChanged += delegate { MarkPortfolioDirty(); };
            _holdingsGrid.CellValueChanged += HoldingsGrid_CellValueChanged;
            _holdingsGrid.CurrentCellDirtyStateChanged += delegate
            {
                if (_holdingsGrid.IsCurrentCellDirty)
                {
                    _holdingsGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };
            _holdingsGrid.CellEndEdit += HoldingsGrid_CellEndEdit;
            _holdingsGrid.CellValidating += HoldingsGrid_CellValidating;
            _holdingsGrid.DataError += HoldingsGrid_DataError;
            _savePortfolioButton.Click += delegate { SavePortfolioEditor(true); };
            _newPortfolioButton.Click += delegate { NewPortfolio(); };
            _deletePortfolioButton.Click += delegate { DeletePortfolio(); };

            _scenarioList.SelectedIndexChanged += ScenarioList_SelectedIndexChanged;
            _scenarioName.TextChanged += delegate { MarkScenarioDirty(); };
            _scenarioStart.ValueChanged += delegate { MarkScenarioDirty(); };
            _scenarioEnd.ValueChanged += delegate { MarkScenarioDirty(); };
            _saveScenarioButton.Click += delegate { SaveScenarioEditor(true); };
            _newScenarioButton.Click += delegate { NewScenario(); };
            _deleteScenarioButton.Click += delegate { DeleteScenario(); };

            FormClosing += MainForm_FormClosing;
        }

        private void BindData()
        {
            _suppressUi = true;

            _rebalanceCombo.SelectedItem = _data.Rebalance;
            if (_rebalanceCombo.SelectedIndex < 0)
            {
                _rebalanceCombo.SelectedItem = "Monthly";
            }

            RefreshPortfolioList(null);
            RefreshPortfolioChecks();
            RefreshScenarioList(null);
            RefreshScenarioCombo(_data.LastScenarioId);

            _suppressUi = false;
            SetStatus("Ready. Choose a scenario and run a backtest.", false);
            UpdateRunEnabled();
        }

        private void RefreshPortfolioList(string selectId)
        {
            string wanted = selectId;
            if (wanted == null && _editingPortfolio != null)
            {
                wanted = _editingPortfolio.Id;
            }

            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _portfolioList.BeginUpdate();
            _portfolioList.Items.Clear();
            int selectedIndex = -1;
            for (int i = 0; i < _data.Portfolios.Count; i++)
            {
                Portfolio p = _data.Portfolios[i];
                _portfolioList.Items.Add(p);
                if (wanted != null && p.Id == wanted)
                {
                    selectedIndex = i;
                }
            }
            if (selectedIndex < 0 && _portfolioList.Items.Count > 0)
            {
                selectedIndex = 0;
            }
            _portfolioList.SelectedIndex = selectedIndex;
            _portfolioSelectionIndex = selectedIndex;
            _portfolioList.EndUpdate();

            if (selectedIndex >= 0)
            {
                LoadPortfolioEditor((Portfolio)_portfolioList.Items[selectedIndex]);
            }
            else
            {
                ClearPortfolioEditor();
            }

            _suppressUi = oldSuppress;
        }

        private void RefreshPortfolioChecks()
        {
            HashSet<string> checkedIds = new HashSet<string>();
            foreach (object item in _portfolioChecks.Items)
            {
                PortfolioChoice choice = item as PortfolioChoice;
                int index = _portfolioChecks.Items.IndexOf(item);
                if (choice != null && _portfolioChecks.GetItemChecked(index))
                {
                    checkedIds.Add(choice.Portfolio.Id);
                }
            }

            bool firstLoad = !_checksInitialized;
            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _portfolioChecks.BeginUpdate();
            _portfolioChecks.Items.Clear();
            for (int i = 0; i < _data.Portfolios.Count; i++)
            {
                Portfolio p = _data.Portfolios[i];
                PortfolioChoice choice = new PortfolioChoice(p);
                int index = _portfolioChecks.Items.Add(choice);
                bool shouldCheck = firstLoad || checkedIds.Contains(p.Id);
                _portfolioChecks.SetItemChecked(index, shouldCheck);
            }
            _portfolioChecks.EndUpdate();
            _checksInitialized = true;
            _suppressUi = oldSuppress;
            UpdateRunEnabled();
        }

        private void RefreshScenarioList(string selectId)
        {
            string wanted = selectId;
            if (wanted == null && _editingScenario != null)
            {
                wanted = _editingScenario.Id;
            }

            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _scenarioList.BeginUpdate();
            _scenarioList.Items.Clear();
            int selectedIndex = -1;
            for (int i = 0; i < _data.Scenarios.Count; i++)
            {
                Scenario s = _data.Scenarios[i];
                _scenarioList.Items.Add(s);
                if (wanted != null && s.Id == wanted)
                {
                    selectedIndex = i;
                }
            }
            if (selectedIndex < 0 && _scenarioList.Items.Count > 0)
            {
                selectedIndex = 0;
            }
            _scenarioList.SelectedIndex = selectedIndex;
            _scenarioSelectionIndex = selectedIndex;
            _scenarioList.EndUpdate();

            if (selectedIndex >= 0)
            {
                LoadScenarioEditor((Scenario)_scenarioList.Items[selectedIndex]);
            }
            else
            {
                ClearScenarioEditor();
            }

            _suppressUi = oldSuppress;
        }

        private void RefreshScenarioCombo(string selectId)
        {
            string wanted = selectId;
            if (wanted == null && _scenarioCombo.SelectedItem != null)
            {
                wanted = ((Scenario)_scenarioCombo.SelectedItem).Id;
            }

            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _scenarioCombo.BeginUpdate();
            _scenarioCombo.Items.Clear();
            int selectedIndex = -1;
            for (int i = 0; i < _data.Scenarios.Count; i++)
            {
                Scenario s = _data.Scenarios[i];
                _scenarioCombo.Items.Add(s);
                if (wanted != null && s.Id == wanted)
                {
                    selectedIndex = i;
                }
            }
            if (selectedIndex < 0 && _scenarioCombo.Items.Count > 0)
            {
                selectedIndex = 0;
            }
            _scenarioCombo.SelectedIndex = selectedIndex;
            _scenarioCombo.EndUpdate();
            _suppressUi = oldSuppress;
            UpdateRunEnabled();
        }

        private void LoadPortfolioEditor(Portfolio portfolio)
        {
            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _editingPortfolio = portfolio;
            _portfolioName.Text = portfolio.Name;
            _portfolioName.Enabled = true;
            _holdingsGrid.Enabled = true;
            _savePortfolioButton.Enabled = true;
            _holdingsGrid.Rows.Clear();
            foreach (Holding h in portfolio.Holdings)
            {
                _holdingsGrid.Rows.Add(h.Ticker, h.Weight);
            }
            if (_holdingsGrid.Rows.Count == 0)
            {
                _holdingsGrid.Rows.Add("", 0d);
            }
            _portfolioEditorTitle.Text = "Portfolio details";
            _savePortfolioButton.Text = "Save portfolio";
            _portfolioDirty = false;
            UpdateAllocationTotal();
            _suppressUi = oldSuppress;
        }

        private void ClearPortfolioEditor()
        {
            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _editingPortfolio = null;
            _portfolioName.Text = "";
            _portfolioName.Enabled = false;
            _holdingsGrid.Rows.Clear();
            _holdingsGrid.Enabled = false;
            _savePortfolioButton.Enabled = false;
            _portfolioEditorTitle.Text = "No portfolio selected";
            _allocationLabel.Text = "";
            _portfolioDirty = false;
            _suppressUi = oldSuppress;
        }

        private void LoadScenarioEditor(Scenario scenario)
        {
            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _editingScenario = scenario;
            _scenarioName.Text = scenario.Name;
            DateTime start = scenario.Start.Date;
            DateTime end = scenario.End.Date;
            if (start < _scenarioStart.MinDate) start = _scenarioStart.MinDate;
            if (start > _scenarioStart.MaxDate) start = _scenarioStart.MaxDate;
            if (end < _scenarioEnd.MinDate) end = _scenarioEnd.MinDate;
            if (end > _scenarioEnd.MaxDate) end = _scenarioEnd.MaxDate;
            _scenarioStart.Value = start;
            _scenarioEnd.Value = end;
            _scenarioName.Enabled = true;
            _scenarioStart.Enabled = true;
            _scenarioEnd.Enabled = true;
            _saveScenarioButton.Enabled = true;
            _scenarioEditorTitle.Text = "Scenario details";
            _saveScenarioButton.Text = "Save scenario";
            _scenarioDirty = false;
            _suppressUi = oldSuppress;
        }

        private void ClearScenarioEditor()
        {
            bool oldSuppress = _suppressUi;
            _suppressUi = true;
            _editingScenario = null;
            _scenarioName.Text = "";
            _scenarioName.Enabled = false;
            _scenarioStart.Enabled = false;
            _scenarioEnd.Enabled = false;
            _saveScenarioButton.Enabled = false;
            _scenarioEditorTitle.Text = "No scenario selected";
            _scenarioDirty = false;
            _suppressUi = oldSuppress;
        }

        private void PortfolioList_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressUi)
            {
                return;
            }

            int newIndex = _portfolioList.SelectedIndex;
            if (newIndex < 0 || newIndex == _portfolioSelectionIndex)
            {
                return;
            }

            if (_portfolioDirty)
            {
                DialogResult answer = MessageBox.Show(
                    "Discard the unsaved changes to \"" + _editingPortfolio.Name + "\"?",
                    "Unsaved changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    _suppressUi = true;
                    _portfolioList.SelectedIndex = _portfolioSelectionIndex;
                    _suppressUi = false;
                    return;
                }
            }

            _portfolioSelectionIndex = newIndex;
            LoadPortfolioEditor((Portfolio)_portfolioList.Items[newIndex]);
        }

        private void ScenarioList_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressUi)
            {
                return;
            }

            int newIndex = _scenarioList.SelectedIndex;
            if (newIndex < 0 || newIndex == _scenarioSelectionIndex)
            {
                return;
            }

            if (_scenarioDirty)
            {
                DialogResult answer = MessageBox.Show(
                    "Discard the unsaved changes to \"" + _editingScenario.Name + "\"?",
                    "Unsaved changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    _suppressUi = true;
                    _scenarioList.SelectedIndex = _scenarioSelectionIndex;
                    _suppressUi = false;
                    return;
                }
            }

            _scenarioSelectionIndex = newIndex;
            LoadScenarioEditor((Scenario)_scenarioList.Items[newIndex]);
        }

        private void NewPortfolio()
        {
            if (_portfolioDirty)
            {
                DialogResult answer = MessageBox.Show(
                    "Discard the unsaved changes to the current portfolio?",
                    "Unsaved changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    return;
                }
            }

            Portfolio p = new Portfolio(UniquePortfolioName("New portfolio"));
            p.Holdings.Add(new Holding("SPY", 100));
            _data.Portfolios.Add(p);
            try
            {
                _store.Save(_data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the new portfolio.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            RefreshPortfolioList(p.Id);
            RefreshPortfolioChecks();
            _portfolioName.Focus();
            _portfolioName.SelectAll();
            SetStatus("Created a new portfolio. Edit its holdings and click Save portfolio.", false);
        }

        private void DeletePortfolio()
        {
            if (_editingPortfolio == null)
            {
                return;
            }
            DialogResult answer = MessageBox.Show(
                "Delete \"" + _editingPortfolio.Name + "\"? This cannot be undone.",
                "Delete portfolio",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            string deletedId = _editingPortfolio.Id;
            Portfolio found = null;
            foreach (Portfolio p in _data.Portfolios)
            {
                if (p.Id == deletedId)
                {
                    found = p;
                    break;
                }
            }
            if (found != null)
            {
                _data.Portfolios.Remove(found);
            }

            try
            {
                _store.Save(_data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete the portfolio.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _portfolioDirty = false;
            RefreshPortfolioList(null);
            RefreshPortfolioChecks();
            _lastResults = new List<PortfolioResult>();
            FillMetrics(_lastResults);
            ReRenderChart();
            SetStatus("Portfolio deleted.", false);
        }

        private bool SavePortfolioEditor(bool showStatus)
        {
            if (_editingPortfolio == null)
            {
                return false;
            }

            string name;
            List<Holding> holdings;
            string error;
            if (!TryReadPortfolioEditor(out name, out holdings, out error))
            {
                MessageBox.Show(error, "Check the portfolio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            foreach (Portfolio p in _data.Portfolios)
            {
                if (p.Id != _editingPortfolio.Id &&
                    string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Another portfolio is already named \"" + name + "\". Choose a different name.",
                        "Duplicate name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            _editingPortfolio.Name = name;
            _editingPortfolio.Holdings = holdings;

            try
            {
                _store.Save(_data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the portfolio.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            string id = _editingPortfolio.Id;
            _portfolioDirty = false;
            RefreshPortfolioList(id);
            RefreshPortfolioChecks();
            if (showStatus)
            {
                SetStatus("Saved \"" + name + "\".", false);
            }
            return true;
        }

        private bool TryReadPortfolioEditor(out string name, out List<Holding> holdings, out string error)
        {
            name = _portfolioName.Text.Trim();
            holdings = new List<Holding>();
            error = "";

            if (name.Length == 0)
            {
                error = "Give the portfolio a name.";
                return false;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            double total = 0;
            for (int i = 0; i < _holdingsGrid.Rows.Count; i++)
            {
                DataGridViewRow row = _holdingsGrid.Rows[i];
                string ticker = Convert.ToString(row.Cells[0].Value, CultureInfo.InvariantCulture).Trim().ToUpperInvariant();
                string weightText = Convert.ToString(row.Cells[1].Value, CultureInfo.InvariantCulture).Trim();

                if (ticker.Length == 0 && weightText.Length == 0)
                {
                    continue;
                }
                if (ticker.Length == 0)
                {
                    error = "Row " + (i + 1).ToString(CultureInfo.InvariantCulture) + " has an allocation but no ticker.";
                    return false;
                }
                if (ticker.Any(char.IsWhiteSpace))
                {
                    error = "Ticker \"" + ticker + "\" contains a space. Use the symbol exactly as Yahoo Finance lists it.";
                    return false;
                }
                if (!seen.Add(ticker))
                {
                    error = ticker + " appears more than once. Combine it into a single row.";
                    return false;
                }

                double weight;
                if (!TryParseWeight(weightText, out weight))
                {
                    error = "The allocation for " + ticker + " is not a valid number.";
                    return false;
                }
                if (weight <= 0)
                {
                    error = "The allocation for " + ticker + " must be greater than zero.";
                    return false;
                }
                if (weight > 100)
                {
                    error = "The allocation for " + ticker + " cannot exceed 100%.";
                    return false;
                }

                holdings.Add(new Holding(ticker, weight));
                total += weight;
            }

            if (holdings.Count == 0)
            {
                error = "Add at least one holding.";
                return false;
            }
            if (Math.Abs(total - 100.0) > 0.011)
            {
                error = "The allocations add up to " + total.ToString("0.##", CultureInfo.CurrentCulture) +
                    "%. They must add up to exactly 100%.";
                return false;
            }

            return true;
        }

        private void MarkPortfolioDirty()
        {
            if (_suppressUi || _editingPortfolio == null)
            {
                return;
            }
            _portfolioDirty = true;
            _portfolioEditorTitle.Text = "Portfolio details  *";
            _savePortfolioButton.Text = "Save portfolio *";
        }

        private void AddHoldingRow()
        {
            int index = _holdingsGrid.Rows.Add("", 0d);
            MarkPortfolioDirty();
            _holdingsGrid.CurrentCell = _holdingsGrid.Rows[index].Cells[0];
            _holdingsGrid.BeginEdit(true);
        }

        private void RemoveHoldingRows()
        {
            if (_holdingsGrid.SelectedCells.Count == 0)
            {
                MessageBox.Show("Select the holding row you want to remove.", "Remove holding",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<int> rows = new List<int>();
            foreach (DataGridViewCell cell in _holdingsGrid.SelectedCells)
            {
                if (!rows.Contains(cell.RowIndex))
                {
                    rows.Add(cell.RowIndex);
                }
            }
            rows.Sort();
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                _holdingsGrid.Rows.RemoveAt(rows[i]);
            }
            MarkPortfolioDirty();
            UpdateAllocationTotal();
        }

        private void NormalizeHoldings()
        {
            double total = 0;
            List<double> weights = new List<double>();
            for (int i = 0; i < _holdingsGrid.Rows.Count; i++)
            {
                string ticker = Convert.ToString(_holdingsGrid.Rows[i].Cells[0].Value, CultureInfo.InvariantCulture).Trim();
                string text = Convert.ToString(_holdingsGrid.Rows[i].Cells[1].Value, CultureInfo.InvariantCulture).Trim();
                if (ticker.Length == 0 && text.Length == 0)
                {
                    weights.Add(0);
                    continue;
                }
                double w;
                if (!TryParseWeight(text, out w) || w <= 0)
                {
                    MessageBox.Show("Every holding needs a valid allocation greater than zero before it can be normalized.",
                        "Normalize allocations", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                weights.Add(w);
                total += w;
            }

            if (total <= 0 || weights.Count == 0)
            {
                MessageBox.Show("There are no allocations to normalize.", "Normalize allocations",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            double running = 0;
            int lastPositive = -1;
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] > 0)
                {
                    lastPositive = i;
                }
            }

            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] <= 0)
                {
                    continue;
                }
                double scaled = Math.Round(weights[i] / total * 100.0, 2);
                if (i == lastPositive)
                {
                    scaled = Math.Round(100.0 - running, 2);
                }
                _holdingsGrid.Rows[i].Cells[1].Value = scaled;
                running += scaled;
            }

            MarkPortfolioDirty();
            UpdateAllocationTotal();
        }

        private void UpdateAllocationTotal()
        {
            double total = 0;
            int validRows = 0;
            for (int i = 0; i < _holdingsGrid.Rows.Count; i++)
            {
                string text = Convert.ToString(_holdingsGrid.Rows[i].Cells[1].Value, CultureInfo.InvariantCulture).Trim();
                double weight;
                if (TryParseWeight(text, out weight))
                {
                    total += weight;
                    validRows++;
                }
            }

            _allocationLabel.Text = "Allocated: " + total.ToString("0.##", CultureInfo.CurrentCulture) + "%" +
                (validRows == 0 ? "" : (Math.Abs(total - 100.0) <= 0.011 ? "  ready" : "  need 100%"));
            _allocationLabel.ForeColor = (Math.Abs(total - 100.0) <= 0.011 && validRows > 0)
                ? Ui.Positive
                : Ui.Negative;
        }

        private void HoldingsGrid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_suppressUi || e.RowIndex < 0)
            {
                return;
            }
            MarkPortfolioDirty();
            UpdateAllocationTotal();
        }

        private void HoldingsGrid_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }
            if (e.ColumnIndex == 0)
            {
                string ticker = Convert.ToString(_holdingsGrid.Rows[e.RowIndex].Cells[0].Value,
                    CultureInfo.InvariantCulture).Trim().ToUpperInvariant();
                _holdingsGrid.Rows[e.RowIndex].Cells[0].Value = ticker;
            }
            else if (e.ColumnIndex == 1)
            {
                string text = Convert.ToString(_holdingsGrid.Rows[e.RowIndex].Cells[1].Value,
                    CultureInfo.InvariantCulture).Trim();
                double weight;
                if (TryParseWeight(text, out weight))
                {
                    _holdingsGrid.Rows[e.RowIndex].Cells[1].Value = weight;
                }
            }
        }

        private void HoldingsGrid_CellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.ColumnIndex != 1 || e.RowIndex < 0)
            {
                return;
            }
            string text = Convert.ToString(e.FormattedValue, CultureInfo.InvariantCulture).Trim();
            if (text.Length == 0)
            {
                return;
            }
            double weight;
            if (!TryParseWeight(text, out weight) || weight < 0 || weight > 100)
            {
                _holdingsGrid.Rows[e.RowIndex].ErrorText = "Enter a percentage between 0 and 100.";
                e.Cancel = true;
            }
            else
            {
                _holdingsGrid.Rows[e.RowIndex].ErrorText = "";
            }
        }

        private void HoldingsGrid_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
            e.Cancel = true;
            SetStatus("The allocation value could not be read. Enter a number such as 60 or 12.5.", true);
        }

        private static bool TryParseWeight(string text, out double value)
        {
            value = 0;
            if (text == null)
            {
                return false;
            }
            string cleaned = text.Trim();
            if (cleaned.EndsWith("%", StringComparison.Ordinal))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - 1).Trim();
            }
            if (cleaned.Length == 0)
            {
                return false;
            }
            if (double.TryParse(cleaned, NumberStyles.Float | NumberStyles.AllowThousands,
                CultureInfo.CurrentCulture, out value))
            {
                return true;
            }
            return double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private void ApplyQuickScenario(string mode)
        {
            DateTime end = DateTime.Today;
            DateTime start = end.AddYears(-1);
            if (mode == "YTD")
            {
                start = new DateTime(end.Year, 1, 1);
            }
            else if (mode == "1Y")
            {
                start = end.AddYears(-1);
            }
            else if (mode == "3Y")
            {
                start = end.AddYears(-3);
            }
            else if (mode == "5Y")
            {
                start = end.AddYears(-5);
            }
            else if (mode == "10Y")
            {
                start = end.AddYears(-10);
            }
            _scenarioStart.Value = start;
            _scenarioEnd.Value = end;
        }

        private void MarkScenarioDirty()
        {
            if (_suppressUi || _editingScenario == null)
            {
                return;
            }
            _scenarioDirty = true;
            _scenarioEditorTitle.Text = "Scenario details  *";
            _saveScenarioButton.Text = "Save scenario *";
        }

        private void NewScenario()
        {
            if (_scenarioDirty)
            {
                DialogResult answer = MessageBox.Show(
                    "Discard the unsaved changes to the current scenario?",
                    "Unsaved changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    return;
                }
            }

            Scenario s = new Scenario(UniqueScenarioName("New scenario"), DateTime.Today.AddYears(-1), DateTime.Today);
            _data.Scenarios.Add(s);
            try
            {
                _store.Save(_data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the new scenario.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            RefreshScenarioList(s.Id);
            RefreshScenarioCombo(s.Id);
            _scenarioName.Focus();
            _scenarioName.SelectAll();
            SetStatus("Created a new scenario. Choose its dates and click Save scenario.", false);
        }

        private void DeleteScenario()
        {
            if (_editingScenario == null)
            {
                return;
            }
            DialogResult answer = MessageBox.Show(
                "Delete \"" + _editingScenario.Name + "\"? This cannot be undone.",
                "Delete scenario",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            string deletedId = _editingScenario.Id;
            Scenario found = null;
            foreach (Scenario s in _data.Scenarios)
            {
                if (s.Id == deletedId)
                {
                    found = s;
                    break;
                }
            }
            if (found != null)
            {
                _data.Scenarios.Remove(found);
            }
            if (_data.LastScenarioId == deletedId)
            {
                _data.LastScenarioId = "";
            }

            try
            {
                _store.Save(_data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete the scenario.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _scenarioDirty = false;
            RefreshScenarioList(null);
            RefreshScenarioCombo(null);
            SetStatus("Scenario deleted.", false);
        }

        private bool SaveScenarioEditor(bool showStatus)
        {
            if (_editingScenario == null)
            {
                return false;
            }

            string name = _scenarioName.Text.Trim();
            DateTime start = _scenarioStart.Value.Date;
            DateTime end = _scenarioEnd.Value.Date;
            if (name.Length == 0)
            {
                MessageBox.Show("Give the scenario a name.", "Check the scenario",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (end <= start)
            {
                MessageBox.Show("The end date must be after the start date.", "Check the scenario",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            foreach (Scenario s in _data.Scenarios)
            {
                if (s.Id != _editingScenario.Id &&
                    string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Another scenario is already named \"" + name + "\". Choose a different name.",
                        "Duplicate name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            _editingScenario.Name = name;
            _editingScenario.Start = start;
            _editingScenario.End = end;

            try
            {
                _store.Save(_data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the scenario.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            string id = _editingScenario.Id;
            _scenarioDirty = false;
            _data.LastScenarioId = id;
            RefreshScenarioList(id);
            RefreshScenarioCombo(id);
            if (showStatus)
            {
                SetStatus("Saved scenario \"" + name + "\".", false);
            }
            return true;
        }

        private string UniquePortfolioName(string baseName)
        {
            string name = baseName;
            int suffix = 2;
            while (_data.Portfolios.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                name = baseName + " " + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }
            return name;
        }

        private string UniqueScenarioName(string baseName)
        {
            string name = baseName;
            int suffix = 2;
            while (_data.Scenarios.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                name = baseName + " " + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }
            return name;
        }

        private void ScenarioCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressUi)
            {
                return;
            }
            Scenario s = _scenarioCombo.SelectedItem as Scenario;
            if (s != null)
            {
                _data.LastScenarioId = s.Id;
                SetStatus("Scenario: " + s.Name + ".", false);
            }
        }

        private void RebalanceCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressUi)
            {
                return;
            }
            string value = Convert.ToString(_rebalanceCombo.SelectedItem);
            if (value.Length > 0)
            {
                _data.Rebalance = value;
                SetStatus("Rebalance assumption: " + value + ". Run the backtest to apply it.", false);
            }
        }

        private void SetAllChecks(bool isChecked)
        {
            for (int i = 0; i < _portfolioChecks.Items.Count; i++)
            {
                _portfolioChecks.SetItemChecked(i, isChecked);
            }
            UpdateRunEnabled();
        }

        private void UpdateRunEnabled()
        {
            bool hasScenario = _scenarioCombo.SelectedItem is Scenario;
            bool hasPortfolio = false;
            for (int i = 0; i < _portfolioChecks.Items.Count; i++)
            {
                if (_portfolioChecks.GetItemChecked(i))
                {
                    hasPortfolio = true;
                    break;
                }
            }
            _runButton.Enabled = !_running && hasScenario && hasPortfolio;
            _refreshButton.Enabled = !_running && hasScenario && hasPortfolio;
            _optimizeButton.Enabled = !_running && hasScenario && _data.Portfolios.Count > 0;
        }

        private List<Portfolio> GetSelectedPortfolios()
        {
            List<Portfolio> selected = new List<Portfolio>();
            for (int i = 0; i < _portfolioChecks.Items.Count; i++)
            {
                if (_portfolioChecks.GetItemChecked(i))
                {
                    PortfolioChoice choice = _portfolioChecks.Items[i] as PortfolioChoice;
                    if (choice != null)
                    {
                        selected.Add(choice.Portfolio);
                    }
                }
            }
            return selected;
        }

        private static RebalanceFrequency ParseRebalance(string text)
        {
            if (text == "Daily") return RebalanceFrequency.Daily;
            if (text == "Quarterly") return RebalanceFrequency.Quarterly;
            if (text == "Annually") return RebalanceFrequency.Annually;
            if (text == "Buy & hold") return RebalanceFrequency.BuyAndHold;
            return RebalanceFrequency.Monthly;
        }

        private async void RunButton_Click(object sender, EventArgs e)
        {
            await RunBacktestAsync(false);
        }

        private async void RefreshButton_Click(object sender, EventArgs e)
        {
            await RunBacktestAsync(true);
        }

        private async void OptimizeButton_Click(object sender, EventArgs e)
        {
            await OptimizePortfolioAsync();
        }

        private async Task OptimizePortfolioAsync()
        {
            await OptimizePortfolioAsync(null);
        }

        private async Task OptimizePortfolioAsync(OptimizationRequest request)
        {
            if (_running)
            {
                return;
            }

            Portfolio portfolio;
            Scenario scenario;
            string rebalanceText;
            OptimizationObjective objective;
            double minWeight;
            double maxWeight;

            if (request != null)
            {
                portfolio = request.Portfolio;
                scenario = request.Scenario;
                rebalanceText = request.RebalanceText;
                objective = request.Objective;
                minWeight = request.MinWeight;
                maxWeight = request.MaxWeight;
            }
            else
            {
                Scenario currentScenario = _scenarioCombo.SelectedItem as Scenario;
                if (_data.Portfolios.Count == 0)
                {
                    MessageBox.Show("Create a portfolio before opening the optimizer.",
                        "Optimize allocations", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (currentScenario == null)
                {
                    MessageBox.Show("Choose a scenario first.", "Optimize allocations",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                rebalanceText = Convert.ToString(_rebalanceCombo.SelectedItem);
                OptimizeForm dialog = new OptimizeForm(
                    _data.Portfolios,
                    _data.Scenarios,
                    currentScenario.Id,
                    GetDefaultOptimizePortfolioId(),
                    rebalanceText);
                DialogResult result = dialog.ShowDialog(this);
                portfolio = dialog.SelectedPortfolio;
                scenario = dialog.SelectedScenario;
                objective = dialog.Objective;
                minWeight = dialog.MinWeightPercent / 100.0;
                maxWeight = dialog.MaxWeightPercent / 100.0;
                dialog.Dispose();

                if (result != DialogResult.OK || portfolio == null || scenario == null)
                {
                    return;
                }
            }

            if (portfolio == null || scenario == null)
            {
                return;
            }

            SelectScenarioInCombo(scenario.Id);
            RebalanceFrequency frequency = ParseRebalance(rebalanceText);
            _running = true;
            SetBusy(true);
            Stopwatch stopwatch = Stopwatch.StartNew();

            CancellationTokenSource cancellation = new CancellationTokenSource();
            _optimizeCancellation = cancellation;
            SetCancelVisible(true);
            CancellationToken token = cancellation.Token;

            try
            {
                SortedSet<string> tickers = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Holding h in portfolio.Holdings)
                {
                    string ticker = (h.Ticker ?? "").Trim().ToUpperInvariant();
                    if (ticker.Length > 0 && ticker != "CASH" && h.Weight > 0)
                    {
                        tickers.Add(ticker);
                    }
                }

                Dictionary<string, PriceSeries> seriesMap = new Dictionary<string, PriceSeries>(
                    StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> tickerErrors = new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase);
                int tickerIndex = 0;
                foreach (string ticker in tickers)
                {
                    token.ThrowIfCancellationRequested();
                    tickerIndex++;
                    SetStatus("Loading " + ticker + " for optimization (" +
                        tickerIndex.ToString(CultureInfo.InvariantCulture) + " of " +
                        tickers.Count.ToString(CultureInfo.InvariantCulture) + ")...", false);
                    await Task.Yield();
                    try
                    {
                        seriesMap[ticker] = await _market.GetSeriesAsync(ticker, false);
                    }
                    catch (Exception ex)
                    {
                        tickerErrors[ticker] = ex.Message;
                    }
                    await Task.Delay(50);
                }

                SetStatus("Optimizing " + portfolio.Name + "...", false);
                await Task.Yield();

                OptimizationDataset dataset = OptimizationEngine.BuildDataset(
                    portfolio,
                    scenario,
                    seriesMap,
                    tickerErrors);
                OptimizationOptions options = new OptimizationOptions();
                options.Objective = objective;
                options.MinWeight = minWeight;
                options.MaxWeight = maxWeight;
                options.Frequency = frequency;
                options.CancellationToken = token;

                string progressName = portfolio.Name;
                Progress<int> progress = new Progress<int>(delegate(int evaluations)
                {
                    SetStatus("Optimizing " + progressName + ": " +
                        evaluations.ToString("N0", CultureInfo.CurrentCulture) +
                        " allocations evaluated...", false);
                });

                OptimizationResult optimized = await Task.Run(delegate
                {
                    return OptimizationEngine.Optimize(dataset, options, progress);
                }, token);

                // Nothing below may save a portfolio once the user cancelled.
                token.ThrowIfCancellationRequested();

                // Refuse to save weights that do not add up to 100%, break the
                // requested bounds, or fail to reproduce the reported score.
                OptimizationEngine.ValidateResult(
                    dataset, optimized, minWeight, maxWeight, frequency, objective);

                Portfolio optimizedPortfolio = BuildOptimizedPortfolio(
                    portfolio,
                    optimized,
                    objective,
                    minWeight * 100.0,
                    maxWeight * 100.0);
                _data.Portfolios.Add(optimizedPortfolio);

                try
                {
                    _store.Save(_data);
                }
                catch (Exception ex)
                {
                    _data.Portfolios.Remove(optimizedPortfolio);
                    throw new InvalidOperationException("The optimized portfolio could not be saved. " + ex.Message, ex);
                }

                RefreshPortfolioList(optimizedPortfolio.Id);
                RefreshPortfolioChecks();
                SetPortfolioChecks(new string[] { optimizedPortfolio.Id }, true);
                UpdateRunEnabled();

                stopwatch.Stop();
                SetStatus("Created " + optimizedPortfolio.Name + " in " +
                    stopwatch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture) +
                    "s. It is checked in Backtest.", false);

                List<OptimizationOutcome> outcomes = new List<OptimizationOutcome>();
                outcomes.Add(new OptimizationOutcome(portfolio, optimizedPortfolio, optimized, maxWeight));
                if (request == null || request.ShowSummary)
                {
                    ShowOptimizationSummary(outcomes, new List<string>(), scenario, objective);
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("Optimization cancelled. No portfolio was saved.", false);
            }
            catch (Exception ex)
            {
                SetStatus("Optimization failed: " + ex.Message, true);
                if (request == null || request.ShowSummary)
                {
                    MessageBox.Show("The optimization could not be completed.\n\n" + ex.Message,
                        "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _optimizeCancellation = null;
                cancellation.Dispose();
                SetCancelVisible(false);
                _running = false;
                SetBusy(false);
            }
        }

        private string GetDefaultOptimizePortfolioId()
        {
            List<Portfolio> selected = GetSelectedPortfolios();
            if (selected.Count > 0)
            {
                return selected[0].Id;
            }
            return _data.Portfolios.Count > 0 ? _data.Portfolios[0].Id : "";
        }

        private Portfolio BuildOptimizedPortfolio(
            Portfolio source,
            OptimizationResult optimized,
            OptimizationObjective objective,
            double minPercent,
            double maxPercent)
        {
            List<Holding> usable = source.Holdings
                .Where(h => h.Weight > 0 && !string.IsNullOrWhiteSpace(h.Ticker))
                .ToList();
            if (usable.Count != optimized.Weights.Length)
            {
                throw new InvalidOperationException("The optimizer returned an unexpected number of weights.");
            }

            // Rounds onto whole hundredths that total 100% inside the requested range.
            double[] percentages = OptimizationEngine.RoundToPercentGrid(
                optimized.Weights, minPercent, maxPercent);

            string objectiveName = objective == OptimizationObjective.TotalReturn ? "Return" : "Sharpe";
            string name = UniquePortfolioName(source.Name + " (Optimized - " + objectiveName + ")");
            Portfolio result = new Portfolio(name);
            for (int i = 0; i < usable.Count; i++)
            {
                if (percentages[i] > 0)
                {
                    result.Holdings.Add(new Holding(usable[i].Ticker, percentages[i]));
                }
            }

            if (result.Holdings.Count == 0)
            {
                throw new InvalidOperationException("The optimizer produced no allocations above zero.");
            }

            double savedTotal = result.Holdings.Sum(h => h.Weight);
            if (Math.Abs(savedTotal - 100.0) > 0.0051)
            {
                throw new InvalidOperationException("The optimized allocations add up to " +
                    savedTotal.ToString("0.##", CultureInfo.CurrentCulture) + "%, not 100%.");
            }

            return result;
        }

        private void SelectScenarioInCombo(string scenarioId)
        {
            for (int i = 0; i < _scenarioCombo.Items.Count; i++)
            {
                Scenario s = _scenarioCombo.Items[i] as Scenario;
                if (s != null && s.Id == scenarioId)
                {
                    bool oldSuppress = _suppressUi;
                    _suppressUi = true;
                    _scenarioCombo.SelectedIndex = i;
                    _suppressUi = oldSuppress;
                    _data.LastScenarioId = scenarioId;
                    return;
                }
            }
        }

        private void SetPortfolioChecks(ICollection<string> portfolioIds, bool isChecked)
        {
            HashSet<string> ids = new HashSet<string>(portfolioIds);
            for (int i = 0; i < _portfolioChecks.Items.Count; i++)
            {
                PortfolioChoice choice = _portfolioChecks.Items[i] as PortfolioChoice;
                if (choice != null && ids.Contains(choice.Portfolio.Id))
                {
                    _portfolioChecks.SetItemChecked(i, isChecked);
                }
            }
            UpdateRunEnabled();
        }

        private void ShowOptimizationSummary(
            List<OptimizationOutcome> outcomes,
            List<string> errors,
            Scenario scenario,
            OptimizationObjective objective)
        {
            StringBuilder summary = new StringBuilder();
            summary.AppendLine("Optimized for " +
                (objective == OptimizationObjective.TotalReturn ? "total return" : "Sharpe ratio") +
                " over " + scenario.Name + ".");
            summary.AppendLine();

            foreach (OptimizationOutcome outcome in outcomes)
            {
                summary.AppendLine(outcome.Optimized.Name);
                summary.AppendLine("  Weights: " + FormatOptimizedWeights(outcome.Optimized));
                summary.AppendLine("  Historical total return: " +
                    outcome.Result.Score.TotalReturn.ToString("P2", CultureInfo.CurrentCulture) +
                    "   Sharpe: " + outcome.Result.Score.Sharpe.ToString("0.00", CultureInfo.CurrentCulture));
                summary.AppendLine();
            }

            if (errors.Count > 0)
            {
                summary.AppendLine("Not created:");
                foreach (string error in errors)
                {
                    summary.AppendLine("  " + error);
                }
                summary.AppendLine();
            }

            summary.AppendLine("The new portfolio is checked in the Backtest tab. Choose any scenario and click Run backtest to plot it against other portfolios.");
            MessageBox.Show(summary.ToString(), "Optimization complete",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static string FormatOptimizedWeights(Portfolio portfolio)
        {
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < portfolio.Holdings.Count; i++)
            {
                if (i >= 8)
                {
                    text.Append(", ...");
                    break;
                }
                if (i > 0) text.Append(", ");
                Holding h = portfolio.Holdings[i];
                text.Append(h.Ticker);
                text.Append(" ");
                text.Append(h.Weight.ToString("0.##", CultureInfo.CurrentCulture));
                text.Append("%");
            }
            return text.ToString();
        }

        private async Task RunBacktestAsync(bool forceRefresh)
        {
            if (_running)
            {
                return;
            }

            Scenario scenario = _scenarioCombo.SelectedItem as Scenario;
            List<Portfolio> portfolios = GetSelectedPortfolios();
            if (scenario == null)
            {
                MessageBox.Show("Choose a scenario first.", "Run backtest",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (portfolios.Count == 0)
            {
                MessageBox.Show("Select at least one portfolio.", "Run backtest",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            RebalanceFrequency frequency = ParseRebalance(Convert.ToString(_rebalanceCombo.SelectedItem));
            _running = true;
            SetBusy(true);
            Stopwatch stopwatch = Stopwatch.StartNew();

            try
            {
                SortedSet<string> tickers = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Portfolio p in portfolios)
                {
                    foreach (Holding h in p.Holdings)
                    {
                        string ticker = (h.Ticker ?? "").Trim().ToUpperInvariant();
                        if (ticker.Length > 0 && ticker != "CASH")
                        {
                            tickers.Add(ticker);
                        }
                    }
                }

                if (tickers.Count == 0)
                {
                    MessageBox.Show("The selected portfolios contain only CASH. Add at least one market ticker.",
                        "Run backtest", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Dictionary<string, PriceSeries> seriesMap = new Dictionary<string, PriceSeries>(
                    StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> errors = new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase);
                int index = 0;
                int staleCount = 0;

                foreach (string ticker in tickers)
                {
                    index++;
                    SetStatus((forceRefresh ? "Refreshing " : "Loading ") + ticker +
                        " (" + index.ToString(CultureInfo.InvariantCulture) + " of " +
                        tickers.Count.ToString(CultureInfo.InvariantCulture) + ")...", false);
                    await Task.Yield();
                    try
                    {
                        PriceSeries series = await _market.GetSeriesAsync(ticker, forceRefresh);
                        seriesMap[ticker] = series;
                        if (series.FromStaleCache)
                        {
                            staleCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        errors[ticker] = ex.Message;
                    }
                    await Task.Delay(60);
                }

                SetStatus("Calculating portfolio performance...", false);
                await Task.Yield();

                List<PortfolioResult> results = new List<PortfolioResult>();
                foreach (Portfolio p in portfolios)
                {
                    results.Add(BacktestEngine.Run(p, scenario, frequency, seriesMap, errors));
                }

                _lastResults = results;
                _lastScenario = scenario;
                _lastFrequency = frequency;
                _lastRunAt = DateTime.Now;
                FillMetrics(results);
                ReRenderChart();

                int valid = results.Count(r => r.IsValid);
                int failed = results.Count - valid;
                stopwatch.Stop();
                string summary = valid.ToString(CultureInfo.InvariantCulture) + " portfolio" +
                    (valid == 1 ? "" : "s") + " plotted in " +
                    stopwatch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture) + "s";
                if (failed > 0)
                {
                    summary += "  |  " + failed.ToString(CultureInfo.InvariantCulture) + " could not be plotted";
                }
                if (staleCount > 0)
                {
                    summary += "  |  " + staleCount.ToString(CultureInfo.InvariantCulture) +
                        " used an older cached price history";
                }
                SetStatus(summary + ".", failed > 0);
            }
            catch (Exception ex)
            {
                SetStatus("Backtest failed: " + ex.Message, true);
                MessageBox.Show("The backtest could not be completed.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _running = false;
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _scenarioCombo.Enabled = !busy;
            _rebalanceCombo.Enabled = !busy;
            _portfolioChecks.Enabled = !busy;
            _selectAllButton.Enabled = !busy;
            _clearAllButton.Enabled = !busy;
            _runButton.Enabled = !busy;
            _refreshButton.Enabled = !busy;
            _optimizeButton.Enabled = !busy;
            UseWaitCursor = busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            if (!busy)
            {
                UpdateRunEnabled();
            }
        }

        /// <summary>Shows or hides the Cancel button next to Optimize....</summary>
        private void SetCancelVisible(bool visible)
        {
            if (_cancelOptimizeButton == null)
            {
                return;
            }
            _cancelOptimizeButton.Text = "Cancel";
            _cancelOptimizeButton.Enabled = visible;
            _cancelOptimizeButton.Visible = visible;
        }

        private void CancelOptimization()
        {
            CancellationTokenSource cancellation = _optimizeCancellation;
            if (cancellation == null || cancellation.IsCancellationRequested)
            {
                return;
            }

            _cancelOptimizeButton.Enabled = false;
            _cancelOptimizeButton.Text = "Cancelling...";
            SetStatus("Cancelling optimization...", false);
            cancellation.Cancel();
        }

        private void SetStatus(string message, bool isError)
        {
            if (_statusLabel == null)
            {
                return;
            }
            _statusLabel.Text = message;
            _statusLabel.ForeColor = isError ? Ui.Negative : Ui.Muted;
        }

        private void FillMetrics(List<PortfolioResult> results)
        {
            _metricsGrid.Rows.Clear();
            bool anyValid = false;

            foreach (PortfolioResult result in results)
            {
                string name = result.Portfolio == null ? "Portfolio" : result.Portfolio.Name;
                int rowIndex;
                if (!result.IsValid)
                {
                    rowIndex = _metricsGrid.Rows.Add(
                        name,
                        result.Error,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null);
                    _metricsGrid.Rows[rowIndex].Tag = result;
                    _metricsGrid.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(254, 242, 242);
                    _metricsGrid.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                    _metricsGrid.Rows[rowIndex].Cells["Period"].ToolTipText = result.Error;
                    _metricsGrid.Rows[rowIndex].Cells["Portfolio"].ToolTipText = result.Error;
                }
                else
                {
                    anyValid = true;
                    rowIndex = _metricsGrid.Rows.Add(
                        name,
                        result.Start.ToString("MMM d, yyyy") + " to " + result.End.ToString("MMM d, yyyy"),
                        result.TotalReturn,
                        result.Cagr,
                        result.Volatility,
                        result.MaxDrawdown,
                        result.Sharpe,
                        result.TradingDays);
                    _metricsGrid.Rows[rowIndex].Tag = result;

                    StringBuilder holdingsText = new StringBuilder();
                    foreach (Holding h in result.Portfolio.Holdings)
                    {
                        if (holdingsText.Length > 0)
                        {
                            holdingsText.Append("   |   ");
                        }
                        holdingsText.Append(h.Ticker);
                        holdingsText.Append(" ");
                        holdingsText.Append(h.Weight.ToString("0.##", CultureInfo.CurrentCulture));
                        holdingsText.Append("%");
                    }
                    _metricsGrid.Rows[rowIndex].Cells["Portfolio"].ToolTipText =
                        result.Portfolio.Name + "\n" + holdingsText.ToString();
                    _metricsGrid.Rows[rowIndex].Cells["Period"].ToolTipText =
                        result.TradingDays.ToString("N0", CultureInfo.CurrentCulture) + " trading days";
                }
            }

            _saveChartButton.Enabled = anyValid;
            _exportCsvButton.Enabled = anyValid;
        }

        private void MetricsGrid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Value == null)
            {
                return;
            }
            PortfolioResult result = _metricsGrid.Rows[e.RowIndex].Tag as PortfolioResult;
            if (result == null || !result.IsValid)
            {
                return;
            }

            string column = _metricsGrid.Columns[e.ColumnIndex].Name;
            if (column == "Total" || column == "Cagr" || column == "Drawdown")
            {
                double value;
                if (double.TryParse(Convert.ToString(e.Value, CultureInfo.InvariantCulture),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    e.CellStyle.ForeColor = value < 0 ? Ui.Negative : Ui.Positive;
                    if (column == "Drawdown" && value < 0)
                    {
                        e.CellStyle.ForeColor = Ui.Negative;
                    }
                }
            }
        }

        private void ReRenderChart()
        {
            if (_chart == null)
            {
                return;
            }

            _chart.Series.Clear();
            _chart.Titles.Clear();
            ChartArea area = _chart.ChartAreas[0];
            area.AxisX.Title = "";
            area.AxisY.Title = "";
            area.AxisY.LabelStyle.Format = "";

            List<PortfolioResult> valid = _lastResults == null
                ? new List<PortfolioResult>()
                : _lastResults.Where(r => r.IsValid).ToList();

            if (valid.Count == 0)
            {
                Title emptyTitle = new Title("Run a backtest to see portfolio performance");
                emptyTitle.Font = new Font("Segoe UI", 11f, FontStyle.Regular);
                emptyTitle.ForeColor = Ui.Muted;
                emptyTitle.Docking = Docking.Top;
                _chart.Titles.Add(emptyTitle);
                _saveChartButton.Enabled = false;
                _exportCsvButton.Enabled = false;
                return;
            }

            int mode = _chartModeCombo.SelectedIndex;
            if (mode < 0)
            {
                mode = 0;
            }

            DateTime minDate = DateTime.MaxValue;
            DateTime maxDate = DateTime.MinValue;
            for (int s = 0; s < valid.Count; s++)
            {
                PortfolioResult result = valid[s];
                Series series = new Series(result.Portfolio.Name);
                series.ChartType = SeriesChartType.Line;
                series.BorderWidth = 3;
                series.Color = ChartColors[s % ChartColors.Length];
                series.XValueType = ChartValueType.DateTime;
                series.YValueType = ChartValueType.Double;
                series.IsVisibleInLegend = true;
                series.Legend = "Legend";
                series.ToolTip = "#SERIESNAME\n#VALX{MMM d, yyyy}\n#VALY{0.00}";

                List<ChartSample> samples = new List<ChartSample>();
                double peak = 0;
                for (int i = 0; i < result.Points.Count; i++)
                {
                    ResultPoint point = result.Points[i];
                    double value;
                    if (mode == 0)
                    {
                        value = point.Index * 100.0;
                    }
                    else if (mode == 1)
                    {
                        value = point.Index - 100.0;
                    }
                    else
                    {
                        if (point.Index > peak)
                        {
                            peak = point.Index;
                        }
                        value = peak > 0 ? (point.Index / peak - 1.0) * 100.0 : 0;
                    }
                    samples.Add(new ChartSample(point.Date, value));
                }

                int step = Math.Max(1, (int)Math.Ceiling(samples.Count / 1600.0));
                for (int i = 0; i < samples.Count; i += step)
                {
                    series.Points.AddXY(samples[i].Date, samples[i].Value);
                }
                if (samples.Count > 0 && (samples.Count - 1) % step != 0)
                {
                    series.Points.AddXY(samples[samples.Count - 1].Date, samples[samples.Count - 1].Value);
                }

                _chart.Series.Add(series);
                if (result.Start < minDate) minDate = result.Start;
                if (result.End > maxDate) maxDate = result.End;
            }

            if (mode == 0)
            {
                area.AxisY.Title = "Growth of $10,000";
                area.AxisY.LabelStyle.Format = "$#,##0";
            }
            else if (mode == 1)
            {
                area.AxisY.Title = "Cumulative return";
                area.AxisY.LabelStyle.Format = "0.0'%'";
            }
            else
            {
                area.AxisY.Title = "Drawdown";
                area.AxisY.LabelStyle.Format = "0.0'%'";
            }

            double spanDays = maxDate > minDate ? (maxDate - minDate).TotalDays : 0;
            area.AxisX.LabelStyle.Format = spanDays > 700 ? "MMM yy" : (spanDays > 140 ? "MMM d" : "MMM d");
            area.AxisX.IntervalAutoMode = IntervalAutoMode.VariableCount;
            area.AxisX.Interval = 0;
            area.AxisY.IsStartedFromZero = false;
            area.AxisX.IsMarginVisible = false;
            _chart.ChartAreas[0].RecalculateAxesScale();
            _chart.Invalidate();
        }

        private void SaveChartImage()
        {
            if (_chart == null || _chart.Series.Count == 0)
            {
                MessageBox.Show("Run a backtest first so there is a chart to save.", "Save chart",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string scenarioName = _lastScenario == null ? "backtest" : _lastScenario.Name;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "PNG image|*.png";
                dialog.DefaultExt = "png";
                dialog.AddExtension = true;
                dialog.FileName = SafeFileName("portfolio-chart-" + scenarioName) + ".png";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        _chart.SaveImage(dialog.FileName, ChartImageFormat.Png);
                        SetStatus("Chart saved to " + dialog.FileName + ".", false);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Could not save the chart.\n\n" + ex.Message,
                            "Save chart", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void ExportCsv()
        {
            List<PortfolioResult> valid = _lastResults == null
                ? new List<PortfolioResult>()
                : _lastResults.Where(r => r.IsValid).ToList();
            if (valid.Count == 0)
            {
                MessageBox.Show("Run a backtest first so there are results to export.", "Export CSV",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string scenarioName = _lastScenario == null ? "backtest" : _lastScenario.Name;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "CSV file|*.csv";
                dialog.DefaultExt = "csv";
                dialog.AddExtension = true;
                dialog.FileName = SafeFileName("portfolio-results-" + scenarioName) + ".csv";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    StringBuilder csv = new StringBuilder();
                    csv.AppendLine("Portfolio Backtester");
                    csv.AppendLine("Scenario," + Csv(scenarioName));
                    csv.AppendLine("Requested start," + Csv(_lastScenario.Start.ToString("yyyy-MM-dd")));
                    csv.AppendLine("Requested end," + Csv(_lastScenario.End.ToString("yyyy-MM-dd")));
                    csv.AppendLine("Rebalance," + Csv(_lastFrequency.ToString()));
                    csv.AppendLine("Price basis,Adjusted daily close (dividends and splits included)");
                    csv.AppendLine("Generated," + Csv(_lastRunAt.ToString("yyyy-MM-dd HH:mm:ss")));
                    csv.AppendLine();

                    SortedSet<DateTime> dates = new SortedSet<DateTime>();
                    List<Dictionary<DateTime, double>> values = new List<Dictionary<DateTime, double>>();
                    for (int i = 0; i < valid.Count; i++)
                    {
                        Dictionary<DateTime, double> map = new Dictionary<DateTime, double>();
                        foreach (ResultPoint point in valid[i].Points)
                        {
                            map[point.Date] = point.Index;
                            dates.Add(point.Date);
                        }
                        values.Add(map);
                    }

                    csv.Append("Date");
                    foreach (PortfolioResult result in valid)
                    {
                        csv.Append(',');
                        csv.Append(Csv(result.Portfolio.Name + " (index)"));
                    }
                    csv.AppendLine();
                    foreach (DateTime date in dates)
                    {
                        csv.Append(date.ToString("yyyy-MM-dd"));
                        for (int i = 0; i < valid.Count; i++)
                        {
                            double index;
                            csv.Append(',');
                            if (values[i].TryGetValue(date, out index))
                            {
                                csv.Append(index.ToString("0.000000", CultureInfo.InvariantCulture));
                            }
                        }
                        csv.AppendLine();
                    }

                    csv.AppendLine();
                    csv.AppendLine("Summary");
                    csv.AppendLine("Portfolio,Start,End,Total return,CAGR,Volatility,Max drawdown,Sharpe,Trading days");
                    foreach (PortfolioResult result in valid)
                    {
                        csv.Append(Csv(result.Portfolio.Name));
                        csv.Append(',');
                        csv.Append(result.Start.ToString("yyyy-MM-dd"));
                        csv.Append(',');
                        csv.Append(result.End.ToString("yyyy-MM-dd"));
                        csv.Append(',');
                        csv.Append(result.TotalReturn.ToString("0.000000", CultureInfo.InvariantCulture));
                        csv.Append(',');
                        csv.Append(result.Cagr.ToString("0.000000", CultureInfo.InvariantCulture));
                        csv.Append(',');
                        csv.Append(result.Volatility.ToString("0.000000", CultureInfo.InvariantCulture));
                        csv.Append(',');
                        csv.Append(result.MaxDrawdown.ToString("0.000000", CultureInfo.InvariantCulture));
                        csv.Append(',');
                        csv.Append(result.Sharpe.ToString("0.000000", CultureInfo.InvariantCulture));
                        csv.Append(',');
                        csv.Append(result.TradingDays.ToString(CultureInfo.InvariantCulture));
                        csv.AppendLine();
                    }

                    File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(true));
                    SetStatus("Results exported to " + dialog.FileName + ".", false);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not export the results.\n\n" + ex.Message,
                        "Export CSV", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private static string Csv(string value)
        {
            if (value == null)
            {
                return "";
            }
            if (value.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0)
            {
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }
            return value;
        }

        private static string SafeFileName(string value)
        {
            StringBuilder safe = new StringBuilder();
            char[] invalid = Path.GetInvalidFileNameChars();
            foreach (char c in value)
            {
                if (Array.IndexOf(invalid, c) >= 0)
                {
                    safe.Append('-');
                }
                else
                {
                    safe.Append(c);
                }
            }
            string text = safe.ToString().Trim();
            return text.Length == 0 ? "portfolio" : text;
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_closing)
            {
                return;
            }
            if (_running)
            {
                DialogResult runningAnswer = MessageBox.Show(
                    "A backtest is still running. Exit anyway?",
                    "Exit",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (runningAnswer != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }

                if (_optimizeCancellation != null)
                {
                    _optimizeCancellation.Cancel();
                }
            }

            if (_portfolioDirty || _scenarioDirty)
            {
                DialogResult answer = MessageBox.Show(
                    "There are unsaved changes. Exit without saving them?",
                    "Unsaved changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }

            _closing = true;
            try
            {
                Scenario selected = _scenarioCombo.SelectedItem as Scenario;
                if (selected != null)
                {
                    _data.LastScenarioId = selected.Id;
                }
                string rebalance = Convert.ToString(_rebalanceCombo.SelectedItem);
                if (rebalance.Length > 0)
                {
                    _data.Rebalance = rebalance;
                }
                _store.Save(_data);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save your settings on exit.\n\n" + ex.Message,
                    "Portfolio Backtester", MessageBoxButtons.OK, MessageBoxIcon.Error);
                e.Cancel = true;
                _closing = false;
            }
        }

        private class PortfolioChoice
        {
            public Portfolio Portfolio { get; private set; }

            public PortfolioChoice(Portfolio portfolio)
            {
                Portfolio = portfolio;
            }

            public override string ToString()
            {
                return Portfolio.Name;
            }
        }

        // Staged for a future batch-optimize flow: it lets a caller drive the
        // optimizer without opening OptimizeForm and collect several outcomes for
        // one summary. Nothing constructs it today; the single-portfolio path below
        // uses it implicitly by passing null.
        private class OptimizationRequest
        {
            public Portfolio Portfolio { get; private set; }
            public Scenario Scenario { get; private set; }
            public OptimizationObjective Objective { get; private set; }
            public double MinWeight { get; private set; }
            public double MaxWeight { get; private set; }
            public string RebalanceText { get; private set; }
            public bool ShowSummary { get; private set; }

            public OptimizationRequest(
                Portfolio portfolio,
                Scenario scenario,
                OptimizationObjective objective,
                double minWeight,
                double maxWeight,
                string rebalanceText,
                bool showSummary = true)
            {
                Portfolio = portfolio;
                Scenario = scenario;
                Objective = objective;
                MinWeight = minWeight;
                MaxWeight = maxWeight;
                RebalanceText = rebalanceText;
                ShowSummary = showSummary;
            }
        }

        // Companion to OptimizationRequest: one row of the batch summary dialog.
        private class OptimizationOutcome
        {
            public Portfolio Source { get; private set; }
            public Portfolio Optimized { get; private set; }
            public OptimizationResult Result { get; private set; }
            public double MaxWeight { get; private set; }

            public OptimizationOutcome(
                Portfolio source,
                Portfolio optimized,
                OptimizationResult result,
                double maxWeight)
            {
                Source = source;
                Optimized = optimized;
                Result = result;
                MaxWeight = maxWeight;
            }
        }

        private struct ChartSample
        {
            public DateTime Date;
            public double Value;

            public ChartSample(DateTime date, double value)
            {
                Date = date;
                Value = value;
            }
        }
    }
}
