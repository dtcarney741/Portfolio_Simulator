# Portfolio Simulator

<img src="app.png" width="72" alt="Portfolio Simulator icon">

![Portfolio Simulator screenshot](screenshot.png)

A small, self-contained Windows desktop tool for comparing historical portfolio performance.

- Build portfolios from ticker symbols and allocation percentages that add up to 100%.
- Save any number of portfolios and reusable date-range scenarios.
- Compare any number of portfolios on one chart.
- See total return, CAGR, volatility, maximum drawdown, Sharpe ratio, and the actual period used.
- Optimize any saved portfolio for total return or Sharpe ratio and save the result as a new portfolio, with a Cancel button for a run in progress.
- Export the daily performance series to CSV or save the chart as a PNG.

## Start the app

Double-click **PortfolioSimulator.exe**.

No Python, Node, or installer is required. The app uses the installed .NET Framework included with Windows. An internet connection is needed the first time a ticker is loaded; prices are then cached locally for 12 hours.

## How to use it

1. **Portfolios** tab: create or edit a portfolio. Enter a ticker in each row and its target allocation. Allocations must total exactly 100%. Use `CASH` for an uninvested cash sleeve. The **Normalize to 100%** button scales the current relative weights to 100%.
2. **Scenarios** tab: define a historical date range. `YTD`, `1Y`, `3Y`, `5Y`, and `10Y` are shortcuts.
3. **Backtest** tab: check the portfolios to compare, choose a scenario and rebalance assumption, then click **Run backtest**.
4. Switch the chart between **Growth of $10,000**, **Cumulative return %**, and **Drawdown %**.
5. Use **Export CSV** for the daily series and summary metrics, or **Save chart** for a PNG.

### Optimize allocations

1. Click **Optimize...** in the **Backtest** tab.
2. Choose the single portfolio to optimize inside the optimizer window.
3. Choose the scenario, objective (**Total return** or **Sharpe ratio**), and the minimum and maximum allocation per holding.
4. Click **Run optimization**. The result is saved as a new portfolio named like `Classic 60/40 (Optimized - Sharpe)`.
5. The new portfolio is checked for comparison and can be used in any scenario just like any other portfolio.

While an optimization runs, a **Cancel** button appears next to **Optimize...** in the Backtest tab. Cancelling stops the search immediately and saves nothing; prices already downloaded stay in the cache for the next run.

Before a result is saved, the app re-checks it: the weights must total 100%, stay inside the minimum and maximum you asked for, and reproduce the score the optimizer reported. If any check fails you get an error instead of a new portfolio.

The optimizer keeps the selected portfolio's existing tickers and changes only their target weights. It is long-only. Every weight must stay within the minimum and maximum, and the weights always total 100%. The minimum is useful for keeping every holding represented; the maximum prevents one holding from dominating. Optimization uses the rebalance assumption currently selected in the Backtest tab.

The optimizer uses a broad random search followed by local refinement. Like any historical optimization, it is fitted to the selected period and can overfit; results in other periods may differ.

Weights are rounded to whole hundredths of a percent and nudged until they total exactly 100% inside your minimum and maximum, so the saved portfolio always matches what the optimizer scored.

## Methodology

- **Prices:** Yahoo Finance daily adjusted closes. Adjusted closes include dividends and stock splits.
- **Rebalancing:** defaults to monthly. Options are daily, monthly, quarterly, annually, or buy-and-hold. Rebalancing restores the target weights at the close of the first trading day of each period.
- **Start and end dates:** each portfolio starts at the first trading day on or after the scenario start where all of its holdings have price history. It ends at the last available trading day on or before the scenario end. Missing trading days inside that period are forward-filled. Actual dates are shown in the metrics table.
- **Total return:** final index value divided by the starting value, minus 1.
- **CAGR:** annualized return based on calendar days.
- **Volatility:** standard deviation of daily returns, annualized with 252 trading days.
- **Maximum drawdown:** largest peak-to-trough decline of the portfolio index.
- **Sharpe ratio:** annualized mean daily return divided by annualized daily volatility, with a 0% risk-free rate. A portfolio with no measurable volatility (for example a constant-price series) has no meaningful Sharpe ratio; it reports a bounded sentinel value of 0 or ±1,000,000 instead of a value inflated by floating-point noise.
- **One simulation for everything:** `PortfolioSimulator` runs both the Backtest tab and the optimizer, so an optimized score always reproduces when you run the saved portfolio as a backtest.
- **Growth chart:** the starting value is normalized to $10,000.

The model does not include taxes, trading commissions, bid/ask spreads, fund expense ratios, or slippage. Historical optimization results are in-sample and are not a guarantee of future returns.

## Your data

Portfolios and scenarios are stored locally in:

```text
%APPDATA%\PortfolioSimulator\data.json
```

Price history is cached in the same folder under `cache`. Deleting `data.json` resets the app to its sample portfolios and scenarios.

That file is private. `data.json`, the `data.json.bak` backup, and the `.tmp`/`.broken-*` files the app writes are all listed in `.gitignore`, so a local copy is never committed. If the file is missing, the app recreates it with the sample portfolios on first run, which is why the repository ships without one.

## Build and test

Rebuild the release executable with:

```bat
build.cmd
```

The script runs the same .NET Framework compiler command shown below and repairs `TMP`/`TEMP` when they point at a folder that does not exist (for example when a POSIX shell passes `TMP=/tmp` to `cmd.exe`), which is the usual reason `csc.exe` fails to start.

The engine layer has a small console test harness that needs no network and no WinForms:

```bat
test.cmd
```

It compiles `tests\TestHarness.cs` together with the engine sources into `tests\bin\PortfolioSimulator.Tests.exe` and runs deterministic synthetic-price checks:

- forward-fill on the union of the holdings' trading calendars
- rebalance-at-the-close-of-the-first-trading-day semantics for daily, monthly, quarterly, annual, and buy-and-hold
- the CASH sleeve as a unit-price asset (and its equivalence to a constant-1 ticker)
- total return, CAGR, volatility, maximum drawdown, and Sharpe ratio on hand-computed series
- the actual first and last trading day used for a scenario
- price lookups on the sorted series, including snapshot refresh after `SetPrice`
- bounded-simplex projection (sum, bounds, and infeasible inputs)
- optimizer output staying inside the minimum/maximum and totalling 100%
- the optimizer's reported score reproducing through the backtest engine
- percent rounding onto the 0.01% grid and the pre-save result validation
- cancellation propagating out of the optimizer

The harness prints `PASS`/`FAIL` per test and exits non-zero on any failure, so it can gate a build.

## Source

The app is written in C# for .NET Framework 4.x using WinForms and the built-in Chart control.

```text
Program.cs              Application entry point
MainForm.cs             User interface
Models.cs               Portfolio, scenario, and result models
DataStore.cs            Local JSON storage and sample data
MarketDataService.cs    Yahoo Finance download and price cache
PortfolioSimulator.cs   Shared portfolio simulation and performance metrics
BacktestEngine.cs       Backtest validation, calendar, and reporting
OptimizationEngine.cs   Allocation search, scoring, and result validation
OptimizeForm.cs         Optimization settings dialog
UiControls.cs           Shared UI styling
build.cmd               Release build script
test.cmd                Test harness build and runner
tests\TestHarness.cs    Engine tests
app.ico                 Application icon
```

Build with the .NET Framework compiler:

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe -target:winexe -platform:anycpu ^
  -win32icon:app.ico -out:PortfolioSimulator.exe ^
  -reference:System.dll -reference:System.Core.dll -reference:System.Drawing.dll ^
  -reference:System.Windows.Forms.dll -reference:System.Windows.Forms.DataVisualization.dll ^
  -reference:System.Web.Extensions.dll -reference:System.Net.dll ^
  Program.cs Models.cs DataStore.cs MarketDataService.cs BacktestEngine.cs ^
  OptimizationEngine.cs PortfolioSimulator.cs UiControls.cs OptimizeForm.cs MainForm.cs
```
