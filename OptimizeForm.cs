using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PortfolioBacktester
{
    public class OptimizeForm : Form
    {
        private readonly IList<Portfolio> _portfolios;
        private ComboBox _portfolioCombo;
        private ComboBox _scenarioCombo;
        private ComboBox _objectiveCombo;
        private NumericUpDown _minWeight;
        private NumericUpDown _maxWeight;
        private Button _optimizeButton;

        public Portfolio SelectedPortfolio { get; private set; }
        public Scenario SelectedScenario { get; private set; }
        public OptimizationObjective Objective { get; private set; }
        public double MinWeightPercent { get; private set; }
        public double MaxWeightPercent { get; private set; }

        public OptimizeForm(
            IList<Portfolio> portfolios,
            IList<Scenario> scenarios,
            string selectedScenarioId,
            string defaultPortfolioId,
            string rebalanceText)
        {
            _portfolios = portfolios;
            Objective = OptimizationObjective.SharpeRatio;
            MinWeightPercent = 0;
            MaxWeightPercent = 100;

            Text = "Optimize allocations";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(580, 600);
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            BackColor = Ui.Page;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62f));
            root.Margin = new Padding(0);
            Controls.Add(root);

            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Ui.Ink;
            header.Padding = new Padding(20, 0, 20, 0);
            root.Controls.Add(header, 0, 0);

            Label title = Ui.Label("Optimize portfolio", 16f, FontStyle.Bold, Color.White);
            title.Location = new Point(20, 13);
            header.Controls.Add(title);

            Label subtitle = Ui.Label(
                "Adjust one portfolio's target allocations to maximize a historical objective.",
                9f,
                FontStyle.Regular,
                Color.FromArgb(148, 163, 184));
            subtitle.Location = new Point(21, 44);
            header.Controls.Add(subtitle);

            CardPanel body = new CardPanel();
            body.Dock = DockStyle.Fill;
            body.Margin = new Padding(16, 12, 16, 12);
            body.Padding = new Padding(18, 14, 18, 14);
            root.Controls.Add(body, 0, 1);

            TableLayoutPanel fields = new TableLayoutPanel();
            fields.Dock = DockStyle.Fill;
            fields.ColumnCount = 2;
            fields.RowCount = 8;
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 178f));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
            fields.Margin = new Padding(0);
            body.Controls.Add(fields);

            AddFieldLabel(fields, "Portfolio", 0);

            _portfolioCombo = new ComboBox();
            _portfolioCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _portfolioCombo.Font = new Font("Segoe UI", 9.25f);
            _portfolioCombo.Dock = DockStyle.Fill;
            _portfolioCombo.Margin = new Padding(0, 5, 0, 5);
            for (int i = 0; i < portfolios.Count; i++)
            {
                _portfolioCombo.Items.Add(portfolios[i]);
                if (portfolios[i].Id == defaultPortfolioId)
                {
                    _portfolioCombo.SelectedIndex = i;
                }
            }
            if (_portfolioCombo.SelectedIndex < 0 && _portfolioCombo.Items.Count > 0)
            {
                _portfolioCombo.SelectedIndex = 0;
            }
            fields.Controls.Add(_portfolioCombo, 1, 0);

            AddFieldLabel(fields, "Scenario", 1);

            _scenarioCombo = new ComboBox();
            _scenarioCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _scenarioCombo.Font = new Font("Segoe UI", 9.25f);
            _scenarioCombo.Dock = DockStyle.Fill;
            _scenarioCombo.Margin = new Padding(0, 5, 0, 5);
            for (int i = 0; i < scenarios.Count; i++)
            {
                _scenarioCombo.Items.Add(scenarios[i]);
                if (scenarios[i].Id == selectedScenarioId)
                {
                    _scenarioCombo.SelectedIndex = i;
                }
            }
            if (_scenarioCombo.SelectedIndex < 0 && _scenarioCombo.Items.Count > 0)
            {
                _scenarioCombo.SelectedIndex = 0;
            }
            fields.Controls.Add(_scenarioCombo, 1, 1);

            AddFieldLabel(fields, "Maximize", 2);

            _objectiveCombo = new ComboBox();
            _objectiveCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _objectiveCombo.Font = new Font("Segoe UI", 9.25f);
            _objectiveCombo.Dock = DockStyle.Fill;
            _objectiveCombo.Margin = new Padding(0, 5, 0, 5);
            _objectiveCombo.Items.AddRange(new object[] { "Total return", "Sharpe ratio" });
            _objectiveCombo.SelectedIndex = 1;
            fields.Controls.Add(_objectiveCombo, 1, 2);

            AddFieldLabel(fields, "Minimum per holding", 3);

            Panel minRow = new Panel();
            minRow.Dock = DockStyle.Fill;
            minRow.Margin = new Padding(0);
            fields.Controls.Add(minRow, 1, 3);

            _minWeight = BuildWeightInput();
            minRow.Controls.Add(_minWeight);

            AddPercentSign(minRow);
            AddHint(minRow, "Every holding keeps at least this much.");

            AddFieldLabel(fields, "Maximum per holding", 4);

            Panel maxRow = new Panel();
            maxRow.Dock = DockStyle.Fill;
            maxRow.Margin = new Padding(0);
            fields.Controls.Add(maxRow, 1, 4);

            _maxWeight = BuildWeightInput();
            _maxWeight.Value = 100;
            _maxWeight.Increment = 5;
            maxRow.Controls.Add(_maxWeight);

            AddPercentSign(maxRow);
            AddHint(maxRow, "Caps any single holding.");

            AddFieldLabel(fields, "Rebalance", 5);

            Label rebalanceValue = new Label();
            rebalanceValue.Text = rebalanceText + "  (same as the Backtest tab)";
            rebalanceValue.Dock = DockStyle.Fill;
            rebalanceValue.TextAlign = ContentAlignment.MiddleLeft;
            rebalanceValue.ForeColor = Ui.Muted;
            fields.Controls.Add(rebalanceValue, 1, 5);

            Panel explanation = new Panel();
            explanation.Dock = DockStyle.Fill;
            explanation.BackColor = Color.FromArgb(248, 250, 252);
            explanation.Padding = new Padding(12, 9, 12, 9);
            explanation.Margin = new Padding(0, 6, 0, 8);
            fields.Controls.Add(explanation, 0, 6);
            fields.SetColumnSpan(explanation, 2);

            Label explanationText = new Label();
            explanationText.Dock = DockStyle.Fill;
            explanationText.ForeColor = Ui.Muted;
            explanationText.Font = new Font("Segoe UI", 8.75f);
            explanationText.Text =
                "The optimizer keeps the selected portfolio's tickers and changes only their target weights. " +
                "Every weight stays between the minimum and maximum, and totals 100%. " +
                "The result is saved as a new \"Optimized\" portfolio.";
            explanation.Controls.Add(explanationText);

            Label warning = new Label();
            warning.Text =
                "This is an in-sample optimization: the weights are fitted to the selected historical period. " +
                "Results in other periods can differ.";
            warning.Dock = DockStyle.Fill;
            warning.ForeColor = Color.FromArgb(146, 64, 14);
            warning.Font = new Font("Segoe UI", 8.75f, FontStyle.Italic);
            warning.TextAlign = ContentAlignment.MiddleLeft;
            fields.Controls.Add(warning, 0, 7);
            fields.SetColumnSpan(warning, 2);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.Padding = new Padding(16, 0, 16, 12);
            root.Controls.Add(footer, 0, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.WrapContents = false;
            buttons.Padding = new Padding(0, 10, 0, 0);
            footer.Controls.Add(buttons);

            _optimizeButton = Ui.PrimaryButton("Run optimization");
            _optimizeButton.Width = 142;
            _optimizeButton.Margin = new Padding(8, 0, 0, 0);
            buttons.Controls.Add(_optimizeButton);

            Button cancel = Ui.SecondaryButton("Cancel");
            cancel.Width = 88;
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Margin = new Padding(0, 2, 0, 0);
            buttons.Controls.Add(cancel);

            AcceptButton = _optimizeButton;
            CancelButton = cancel;
            _optimizeButton.Click += OptimizeButton_Click;
        }

        private static void AddFieldLabel(TableLayoutPanel fields, string text, int row)
        {
            Label label = new Label();
            label.Text = text;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Font = new Font("Segoe UI Semibold", 9.25f);
            label.ForeColor = Ui.Ink;
            fields.Controls.Add(label, 0, row);
        }

        private static NumericUpDown BuildWeightInput()
        {
            NumericUpDown input = new NumericUpDown();
            input.DecimalPlaces = 2;
            input.Minimum = 0;
            input.Maximum = 100;
            input.Value = 0;
            input.Increment = 1;
            input.Font = new Font("Segoe UI", 9.25f);
            input.Width = 82;
            input.Location = new Point(0, 6);
            return input;
        }

        private static void AddPercentSign(Panel row)
        {
            Label percent = new Label();
            percent.Text = "%";
            percent.AutoSize = true;
            percent.Location = new Point(88, 10);
            percent.ForeColor = Ui.Ink;
            row.Controls.Add(percent);
        }

        private static void AddHint(Panel row, string text)
        {
            Label hint = new Label();
            hint.Text = text;
            hint.AutoSize = true;
            hint.Location = new Point(118, 10);
            hint.ForeColor = Ui.Muted;
            row.Controls.Add(hint);
        }

        private void OptimizeButton_Click(object sender, EventArgs e)
        {
            Portfolio portfolio = _portfolioCombo.SelectedItem as Portfolio;
            Scenario scenario = _scenarioCombo.SelectedItem as Scenario;
            if (portfolio == null)
            {
                MessageBox.Show("Choose a portfolio.", "Optimize allocations",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (scenario == null)
            {
                MessageBox.Show("Choose a scenario.", "Optimize allocations",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int holdings = portfolio.Holdings.Count(
                h => h.Weight > 0 && !string.IsNullOrWhiteSpace(h.Ticker));
            if (holdings == 0)
            {
                MessageBox.Show("The selected portfolio has no holdings to optimize.",
                    "Optimize allocations", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            double minWeight = (double)_minWeight.Value;
            double maxWeight = (double)_maxWeight.Value;
            if (minWeight > maxWeight + 0.0001)
            {
                MessageBox.Show("The minimum allocation cannot exceed the maximum allocation.",
                    "Optimize allocations", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (minWeight * holdings > 100.0 + 0.0001)
            {
                MessageBox.Show(
                    "A " + minWeight.ToString("0.##", CultureInfo.CurrentCulture) +
                    "% minimum is too high for " + holdings.ToString(CultureInfo.InvariantCulture) +
                    " holdings. The minimums would add up to more than 100%.",
                    "Optimize allocations", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (maxWeight * holdings < 100.0 - 0.0001)
            {
                double minimum = Math.Ceiling(100.0 / holdings * 100.0) / 100.0;
                MessageBox.Show(
                    "A " + maxWeight.ToString("0.##", CultureInfo.CurrentCulture) +
                    "% maximum cannot add up to 100% for " + holdings.ToString(CultureInfo.InvariantCulture) +
                    " holdings. The maximum needs to be at least " +
                    minimum.ToString("0.##", CultureInfo.CurrentCulture) + "%.",
                    "Optimize allocations", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SelectedPortfolio = portfolio;
            SelectedScenario = scenario;
            Objective = _objectiveCombo.SelectedIndex == 0
                ? OptimizationObjective.TotalReturn
                : OptimizationObjective.SharpeRatio;
            MinWeightPercent = minWeight;
            MaxWeightPercent = maxWeight;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
