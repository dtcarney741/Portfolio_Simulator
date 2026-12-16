using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using PortfolioBacktester;

// Console test harness for the pure engine layer (no WinForms, no network).
// Run it with test.cmd from the repository root.
internal static class TestHarness
{
    private static int _passed;
    private static readonly List<string> Failures = new List<string>();

    private static int Main()
    {
        Run("forward-fill on the union trading calendar", ForwardFillOnUnionCalendar);
        Run("monthly rebalance happens at the close of the first trading day", MonthlyRebalanceAtPeriodStart);
        Run("quarterly and annual rebalance follow the same period rule", PeriodRebalanceBoundaries);
        Run("buy & hold never rebalances", BuyAndHoldNeverRebalances);
        Run("CASH sleeve behaves as a unit-price asset", CashSleeveIsUnitPrice);
        Run("CASH matches a synthetic constant-1 ticker", CashMatchesConstantTicker);
        Run("constant growth: total return, zero volatility, zero drawdown", ConstantGrowthMetrics);
        Run("max drawdown measures the largest peak-to-trough decline", MaxDrawdownMetric);
        Run("Sharpe ratio and volatility use 252-day annualization", SharpeAndVolatilityMetrics);
        Run("CAGR annualizes over calendar days", CagrUsesCalendarDays);
        Run("metrics expose the actual first and last trading day", MetricsExposeActualPeriod);
        Run("price lookups search the sorted series and follow SetPrice", PriceLookupSemantics);
        Run("bounded-simplex projection sums to one and respects bounds", ProjectionProperties);
        Run("bounded-simplex projection rejects infeasible bounds", ProjectionRejectsInfeasibleBounds);
        Run("optimizer output: weights sum to 1 and respect min/max (Sharpe)", OptimizerRespectsBoundsSharpe);
        Run("optimizer output: weights sum to 1 and respect min/max (return)", OptimizerRespectsBoundsReturn);
        Run("optimizer output: tight bounds on three holdings", OptimizerRespectsTightBounds);
        Run("optimizer score reproduces through the backtest engine", OptimizerScoreReproduces);
        Run("percent rounding lands on a 100% grid inside the bounds", PercentGridRounding);
        Run("optimizer validation rejects tampered results", OptimizerValidationRejectsBadResults);
        Run("optimizer stops when its cancellation token fires", OptimizerCancellation);

        Console.WriteLine();
        if (Failures.Count == 0)
        {
            Console.WriteLine("All " + _passed + " tests passed.");
            return 0;
        }
        Console.WriteLine(_passed + " passed, " + Failures.Count + " failed.");
        foreach (string failure in Failures)
        {
            Console.WriteLine("  FAILED: " + failure);
        }
        return 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine("PASS  " + name);
        }
        catch (Exception ex)
        {
            Failures.Add(name + ": " + ex.Message);
            Console.WriteLine("FAIL  " + name + ": " + ex.Message);
        }
    }

    // ---------------------------------------------------------------- fixtures

    private static DateTime D(string text)
    {
        return DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static PriceSeries Series(string ticker, string[] dates, double[] prices)
    {
        if (dates.Length != prices.Length)
        {
            throw new ArgumentException("Every price needs a date.");
        }
        PriceSeries series = new PriceSeries();
        series.Ticker = ticker;
        series.Name = ticker;
        series.FetchedAt = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < dates.Length; i++)
        {
            series.SetPrice(D(dates[i]), prices[i]);
        }
        return series;
    }

    private static Dictionary<string, PriceSeries> Map(params PriceSeries[] series)
    {
        Dictionary<string, PriceSeries> map = new Dictionary<string, PriceSeries>(StringComparer.OrdinalIgnoreCase);
        foreach (PriceSeries s in series)
        {
            map[s.Ticker] = s;
        }
        return map;
    }

    private static Portfolio PortfolioOf(params object[] tickerWeightPairs)
    {
        Portfolio p = new Portfolio("test portfolio");
        for (int i = 0; i < tickerWeightPairs.Length; i += 2)
        {
            p.Holdings.Add(new Holding(
                Convert.ToString(tickerWeightPairs[i], CultureInfo.InvariantCulture),
                Convert.ToDouble(tickerWeightPairs[i + 1], CultureInfo.InvariantCulture)));
        }
        return p;
    }

    /// <summary>Deterministic weekday price walk driven by a simple LCG.</summary>
    private static PriceSeries Walk(string ticker, int seed, DateTime start, int days, double drift, double vol)
    {
        PriceSeries series = new PriceSeries();
        series.Ticker = ticker;
        series.Name = ticker;
        series.FetchedAt = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        uint state = (uint)seed;
        double price = 100.0;
        DateTime date = start;
        int added = 0;
        while (added < days)
        {
            if (date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday)
            {
                state = state * 1664525u + 1013904223u;
                double uniform = (state >> 8) / 16777216.0;
                double shock = (uniform - 0.5) * 2.0 * vol;
                price = price * (1.0 + drift + shock);
                if (price < 1.0) price = 1.0;
                series.SetPrice(date, price);
                added++;
            }
            date = date.AddDays(1);
        }
        return series;
    }

    private static PortfolioResult RunBacktest(
        Portfolio portfolio, Scenario scenario, RebalanceFrequency frequency, Dictionary<string, PriceSeries> map)
    {
        PortfolioResult result = BacktestEngine.Run(
            portfolio, scenario, frequency, map, new Dictionary<string, string>());
        if (!result.IsValid)
        {
            throw new Exception("Backtest failed: " + result.Error);
        }
        return result;
    }

    // ---------------------------------------------------------------- asserts

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }

    private static void Close(double expected, double actual, double tolerance, string label)
    {
        if (double.IsNaN(actual) || Math.Abs(expected - actual) > tolerance)
        {
            throw new Exception(label + ": expected " + expected.ToString("R", CultureInfo.InvariantCulture) +
                " but got " + actual.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    private static void Sequence(double[] expected, IList<ResultPoint> actual, double tolerance, string label)
    {
        Check(expected.Length == actual.Count,
            label + ": expected " + expected.Length + " points but got " + actual.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Close(expected[i], actual[i].Index, tolerance, label + " at point " + i);
        }
    }

    private static void Throws<T>(Action action, string label) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new Exception(label + ": expected " + typeof(T).Name + " but got " + ex.GetType().Name);
        }
        throw new Exception(label + ": expected " + typeof(T).Name + " but nothing was thrown");
    }

    // ------------------------------------------------------------------ tests

    // Two assets with different trading calendars must be measured on the union of
    // their dates, with each series carried forward onto the other's dates.
    private static void ForwardFillOnUnionCalendar()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-02", "2020-01-03", "2020-01-06", "2020-01-07" },
            new double[] { 100, 101, 102, 103 });
        PriceSeries b = Series("BBB",
            new string[] { "2020-01-02", "2020-01-06", "2020-01-07" },
            new double[] { 50, 55, 60 });

        Scenario scenario = new Scenario("union", D("2020-01-01"), D("2020-01-31"));
        PortfolioResult result = RunBacktest(
            PortfolioOf("AAA", 50, "BBB", 50), scenario, RebalanceFrequency.BuyAndHold, Map(a, b));

        DateTime[] expectedDates = new DateTime[]
        {
            D("2020-01-02"), D("2020-01-03"), D("2020-01-06"), D("2020-01-07")
        };
        Check(result.Points.Count == expectedDates.Length,
            "expected the union calendar (4 points) but got " + result.Points.Count);
        for (int i = 0; i < expectedDates.Length; i++)
        {
            Check(result.Points[i].Date == expectedDates[i],
                "point " + i + " should be " + expectedDates[i].ToString("yyyy-MM-dd") +
                " but was " + result.Points[i].Date.ToString("yyyy-MM-dd"));
        }

        // 01-03 only AAA trades: BBB is carried forward at 50.
        Sequence(new double[] { 100.0, 100.5, 106.0, 111.5 }, result.Points, 1e-9, "forward-filled values");
    }

    // Rebalancing restores targets at the close of the first trading day of the
    // period, so the drift inside the new month is applied to the new weights.
    private static void MonthlyRebalanceAtPeriodStart()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-31", "2020-02-03", "2020-02-04", "2020-02-05" },
            new double[] { 100, 200, 200, 100 });
        PriceSeries b = Series("BBB",
            new string[] { "2020-01-31", "2020-02-03", "2020-02-04", "2020-02-05" },
            new double[] { 100, 100, 100, 100 });
        Scenario scenario = new Scenario("rebalance", D("2020-01-01"), D("2020-02-29"));

        PortfolioResult monthly = RunBacktest(
            PortfolioOf("AAA", 50, "BBB", 50), scenario, RebalanceFrequency.Monthly, Map(a, b));
        PortfolioResult hold = RunBacktest(
            PortfolioOf("AAA", 50, "BBB", 50), scenario, RebalanceFrequency.BuyAndHold, Map(a, b));

        // 150 is rebalanced to 50/50 at the 02-03 close, so the fall back to 100
        // costs only a quarter of the portfolio.
        Sequence(new double[] { 100.0, 150.0, 150.0, 112.5 }, monthly.Points, 1e-9, "monthly");
        Sequence(new double[] { 100.0, 150.0, 150.0, 100.0 }, hold.Points, 1e-9, "buy & hold");
    }

    private static void PeriodRebalanceBoundaries()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-31", "2020-02-03", "2020-03-02", "2020-04-01" },
            new double[] { 100, 200, 100, 200 });
        PriceSeries b = Series("BBB",
            new string[] { "2020-01-31", "2020-02-03", "2020-03-02", "2020-04-01" },
            new double[] { 100, 100, 100, 100 });
        Scenario scenario = new Scenario("periods", D("2020-01-01"), D("2020-04-30"));

        // No quarter or year boundary inside the window, so both must not trade.
        Sequence(new double[] { 100.0, 150.0, 100.0, 150.0 },
            RunBacktest(PortfolioOf("AAA", 50, "BBB", 50), scenario,
                RebalanceFrequency.Quarterly, Map(a, b)).Points,
            1e-9, "quarterly");

        Sequence(new double[] { 100.0, 150.0, 100.0, 150.0 },
            RunBacktest(PortfolioOf("AAA", 50, "BBB", 50), scenario,
                RebalanceFrequency.Annually, Map(a, b)).Points,
            1e-9, "annually");

        // Monthly rebalances at the 02-03, 03-02 and 04-01 closes.
        // 02-03: 150 -> 0.375 AAA + 0.75 BBB; 03-02: 37.5 + 75 = 112.5 -> 56.25/56.25.
        // 04-01: 112.5 + 56.25 = 168.75.
        Sequence(new double[] { 100.0, 150.0, 112.5, 168.75 },
            RunBacktest(PortfolioOf("AAA", 50, "BBB", 50), scenario,
                RebalanceFrequency.Monthly, Map(a, b)).Points,
            1e-9, "monthly");
    }

    private static void BuyAndHoldNeverRebalances()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-02", "2020-06-01", "2021-01-04" },
            new double[] { 100, 300, 300 });
        PriceSeries b = Series("BBB",
            new string[] { "2020-01-02", "2020-06-01", "2021-01-04" },
            new double[] { 100, 100, 100 });
        Scenario scenario = new Scenario("hold", D("2020-01-01"), D("2021-12-31"));

        // Start 50/50: value goes 100 -> 200 -> 200 and never rebalances, even
        // across the year boundary.
        Sequence(new double[] { 100.0, 200.0, 200.0 },
            RunBacktest(PortfolioOf("AAA", 50, "BBB", 50), scenario,
                RebalanceFrequency.BuyAndHold, Map(a, b)).Points,
            1e-9, "buy & hold");
    }

    private static void CashSleeveIsUnitPrice()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-02", "2020-01-03", "2020-02-03" },
            new double[] { 100, 200, 100 });
        Scenario scenario = new Scenario("cash", D("2020-01-01"), D("2020-03-31"));

        PortfolioResult result = RunBacktest(
            PortfolioOf("CASH", 50, "AAA", 50), scenario, RebalanceFrequency.Monthly, Map(a));

        // CASH never moves: 50 stays 50 while AAA doubles and then halves.
        Sequence(new double[] { 100.0, 150.0, 100.0 }, result.Points, 1e-9, "cash sleeve");
        Close(0.0, result.TotalReturn, 1e-12, "total return of the round trip");
    }

    private static void CashMatchesConstantTicker()
    {
        string[] dates = new string[] { "2020-01-02", "2020-01-03", "2020-02-03", "2020-03-02" };
        double[] prices = new double[] { 100, 140, 90, 120 };
        PriceSeries a = Series("AAA", dates, prices);
        PriceSeries flat = Series("FLAT", dates, new double[] { 1, 1, 1, 1 });
        Scenario scenario = new Scenario("cash equivalence", D("2020-01-01"), D("2020-03-31"));

        PortfolioResult withCash = RunBacktest(
            PortfolioOf("CASH", 30, "AAA", 70), scenario, RebalanceFrequency.Monthly, Map(a));
        PortfolioResult withFlat = RunBacktest(
            PortfolioOf("FLAT", 30, "AAA", 70), scenario, RebalanceFrequency.Monthly, Map(a, flat));

        Check(withCash.Points.Count == withFlat.Points.Count, "both runs need the same calendar");
        for (int i = 0; i < withCash.Points.Count; i++)
        {
            Close(withFlat.Points[i].Index, withCash.Points[i].Index, 1e-9, "cash vs unit-price asset at " + i);
        }
    }

    private static void ConstantGrowthMetrics()
    {
        int count = 11;
        string[] dates = new string[count];
        double[] prices = new double[count];
        DateTime date = D("2020-01-02");
        for (int i = 0; i < count; i++)
        {
            dates[i] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            prices[i] = 100.0 * Math.Pow(1.01, i);
            date = date.AddDays(1);
        }

        Scenario scenario = new Scenario("growth", D("2020-01-01"), D("2020-02-15"));
        PortfolioResult result = RunBacktest(
            PortfolioOf("AAA", 100), scenario, RebalanceFrequency.Monthly, Map(Series("AAA", dates, prices)));

        Close(Math.Pow(1.01, 10) - 1.0, result.TotalReturn, 1e-12, "total return");
        Close(0.0, result.Volatility, 1e-12, "volatility");
        Close(0.0, result.MaxDrawdown, 1e-12, "max drawdown");

        // A riskless series has no meaningful Sharpe ratio. The shared simulator
        // reports the bounded sentinel value instead of dividing by zero noise.
        Close(1000000.0, result.Sharpe, 1e-9, "sharpe of a riskless series");
        Check(result.TradingDays == 10, "expected 10 trading days, got " + result.TradingDays);
    }

    private static void MaxDrawdownMetric()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-02", "2020-01-03", "2020-01-06", "2020-01-07" },
            new double[] { 100, 120, 90, 100 });
        Scenario scenario = new Scenario("drawdown", D("2020-01-01"), D("2020-01-31"));

        PortfolioResult result = RunBacktest(
            PortfolioOf("AAA", 100), scenario, RebalanceFrequency.BuyAndHold, Map(a));

        Close(-0.25, result.MaxDrawdown, 1e-12, "max drawdown");
        Close(0.0, result.TotalReturn, 1e-12, "total return");
    }

    private static void SharpeAndVolatilityMetrics()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-02", "2020-01-03", "2020-01-06" },
            new double[] { 100, 102, 102 });
        Scenario scenario = new Scenario("vol", D("2020-01-01"), D("2020-01-31"));

        PortfolioResult result = RunBacktest(
            PortfolioOf("AAA", 100), scenario, RebalanceFrequency.BuyAndHold, Map(a));

        // Returns are +2% and 0%: sample standard deviation of the two returns.
        double mean = 0.01;
        double stdDev = Math.Sqrt((Math.Pow(0.02 - mean, 2) + Math.Pow(0.0 - mean, 2)) / 1.0);
        double expectedVolatility = stdDev * Math.Sqrt(252.0);
        double expectedSharpe = mean / stdDev * Math.Sqrt(252.0);

        Close(expectedVolatility, result.Volatility, 1e-12, "annualized volatility");
        Close(expectedSharpe, result.Sharpe, 1e-12, "sharpe ratio");
    }

    private static void CagrUsesCalendarDays()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-02", "2020-12-31" },
            new double[] { 100, 121 });
        Scenario scenario = new Scenario("cagr", D("2020-01-01"), D("2021-01-31"));

        PortfolioResult result = RunBacktest(
            PortfolioOf("AAA", 100), scenario, RebalanceFrequency.BuyAndHold, Map(a));

        double days = (result.End - result.Start).TotalDays;
        Check(days == 364, "expected 364 calendar days, got " + days);
        Close(Math.Pow(1.21, 365.25 / days) - 1.0, result.Cagr, 1e-12, "cagr");
    }

    private static void MetricsExposeActualPeriod()
    {
        PriceSeries a = Series("AAA",
            new string[] { "2020-01-15", "2020-01-20", "2020-01-25" },
            new double[] { 100, 110, 120 });
        Scenario scenario = new Scenario("clipping", D("2020-01-01"), D("2020-01-31"));

        PortfolioResult result = RunBacktest(
            PortfolioOf("AAA", 100), scenario, RebalanceFrequency.BuyAndHold, Map(a));

        Check(result.Start == D("2020-01-15"),
            "start should be the first available trading day, was " + result.Start.ToString("yyyy-MM-dd"));
        Check(result.End == D("2020-01-25"),
            "end should be the last available trading day, was " + result.End.ToString("yyyy-MM-dd"));
    }

    private static void PriceLookupSemantics()
    {
        PriceSeries series = Series("AAA",
            new string[] { "2020-01-02", "2020-01-05", "2020-01-09", "2020-01-12" },
            new double[] { 10, 20, 30, 40 });

        Check(series.Count == 4, "expected four prices");
        Check(series.FirstDate == D("2020-01-02"), "first date");
        Check(series.LastDate == D("2020-01-12"), "last date");
        Check(series.Dates.Length == 4 && series.Values.Length == 4, "dates and values must align");

        double price;
        Check(!series.TryGetPriceAtOrBefore(D("2020-01-01"), out price), "no price before the first date");

        double[][] expectations = new double[][]
        {
            new double[] { 2, 10 }, new double[] { 3, 10 }, new double[] { 5, 20 },
            new double[] { 8, 20 }, new double[] { 9, 30 }, new double[] { 12, 40 },
            new double[] { 31, 40 }
        };
        foreach (double[] expectation in expectations)
        {
            DateTime probe = new DateTime(2020, 1, (int)expectation[0]);
            Check(series.TryGetPriceAtOrBefore(probe, out price),
                "expected a price at or before " + probe.ToString("yyyy-MM-dd"));
            Close(expectation[1], price, 1e-12, "price at or before " + probe.ToString("yyyy-MM-dd"));
        }

        DateTime found;
        Check(series.TryGetFirstDateOnOrAfter(D("2020-01-03"), out found) && found == D("2020-01-05"),
            "first date on or after 01-03 should be 01-05");
        Check(!series.TryGetFirstDateOnOrAfter(D("2020-01-13"), out found),
            "no date on or after the last price");
        Check(series.TryGetLastDateOnOrBefore(D("2020-01-08"), out found) && found == D("2020-01-05"),
            "last date on or before 01-08 should be 01-05");
        Check(!series.TryGetLastDateOnOrBefore(D("2020-01-01"), out found),
            "no date on or before the first price");

        // Adding a price must refresh the cached snapshot used by the lookups.
        series.SetPrice(D("2020-01-07"), 25);
        Check(series.Count == 5, "the new price should be counted");
        Check(series.Dates.Length == 5, "the snapshot should be rebuilt after SetPrice");
        Check(series.TryGetPriceAtOrBefore(D("2020-01-08"), out price), "lookup after SetPrice");
        Close(25, price, 1e-12, "price after SetPrice");
    }

    private static void ProjectionProperties()
    {
        double[][] inputs = new double[][]
        {
            new double[] { 0.5, 0.5, 0.5, 0.5 },
            new double[] { 10, 0, 0 },
            new double[] { -5, 2, 0.1, 100 },
            new double[] { 0, 0, 0 },
            new double[] { 1 }
        };
        double[] minimums = new double[] { 0.1, 0.2, 0.0, 0.0, 1.0 };
        double[] maximums = new double[] { 0.4, 0.6, 0.7, 1.0, 1.0 };

        for (int k = 0; k < inputs.Length; k++)
        {
            double[] projected = OptimizationEngine.ProjectToBoundedSimplex(
                inputs[k], minimums[k], maximums[k]);
            double sum = projected.Sum();
            Close(1.0, sum, 1e-9, "projection sum for case " + k);
            for (int i = 0; i < projected.Length; i++)
            {
                Check(projected[i] >= minimums[k] - 1e-12,
                    "case " + k + " weight " + i + " is below the minimum");
                Check(projected[i] <= maximums[k] + 1e-12,
                    "case " + k + " weight " + i + " is above the maximum");
            }
        }
    }

    private static void ProjectionRejectsInfeasibleBounds()
    {
        Throws<InvalidOperationException>(delegate
        {
            OptimizationEngine.ProjectToBoundedSimplex(new double[] { 1, 1, 1 }, 0.5, 0.6);
        }, "minimums above 100%");

        Throws<InvalidOperationException>(delegate
        {
            OptimizationEngine.ProjectToBoundedSimplex(new double[] { 1, 1, 1 }, 0.0, 0.3);
        }, "maximums below 100%");

        Throws<InvalidOperationException>(delegate
        {
            OptimizationEngine.ProjectToBoundedSimplex(new double[] { 1, 1, 1 }, 0.6, 0.4);
        }, "minimum above maximum");
    }

    private static void OptimizerRespectsBoundsSharpe()
    {
        OptimizerCase(OptimizationObjective.SharpeRatio, 0.05, 0.60, 4);
    }

    private static void OptimizerRespectsBoundsReturn()
    {
        OptimizerCase(OptimizationObjective.TotalReturn, 0.05, 0.60, 4);
    }

    private static void OptimizerRespectsTightBounds()
    {
        OptimizerCase(OptimizationObjective.SharpeRatio, 0.30, 0.40, 3);
    }

    private static void OptimizerScoreReproduces()
    {
        OptimizationDataset dataset;
        OptimizationResult result;
        Scenario scenario;
        Dictionary<string, PriceSeries> map;
        BuildOptimizerFixture(4, out dataset, out scenario, out map);
        result = OptimizationEngine.Optimize(dataset, Options(OptimizationObjective.TotalReturn, 0.05, 0.60), null);

        Portfolio replayed = new Portfolio("replay");
        for (int i = 0; i < dataset.AssetCount; i++)
        {
            replayed.Holdings.Add(new Holding(dataset.Tickers[i], result.Weights[i] * 100.0));
        }
        PortfolioResult backtest = RunBacktest(replayed, scenario, RebalanceFrequency.Monthly, map);

        Close(result.Score.TotalReturn, backtest.TotalReturn, 1e-9, "total return of the optimized weights");
        Close(result.Score.Sharpe, backtest.Sharpe, 1e-9, "sharpe of the optimized weights");

        // The score must also be reproducible from the optimizer's own evaluator.
        OptimizationScore direct = OptimizationEngine.EvaluateWeights(
            dataset, result.Weights, RebalanceFrequency.Monthly, OptimizationObjective.TotalReturn);
        Close(result.Score.TotalReturn, direct.TotalReturn, 1e-12, "evaluated total return");
        Close(result.Score.Objective, direct.Objective, 1e-12, "evaluated objective");
    }

    private static OptimizationOptions Options(OptimizationObjective objective, double min, double max)
    {
        OptimizationOptions options = new OptimizationOptions();
        options.Objective = objective;
        options.MinWeight = min;
        options.MaxWeight = max;
        options.Frequency = RebalanceFrequency.Monthly;
        return options;
    }

    private static void OptimizerCase(OptimizationObjective objective, double min, double max, int assets)
    {
        OptimizationDataset dataset;
        Scenario scenario;
        Dictionary<string, PriceSeries> map;
        BuildOptimizerFixture(assets, out dataset, out scenario, out map);

        OptimizationResult result = OptimizationEngine.Optimize(dataset, Options(objective, min, max), null);

        Check(result.Weights.Length == assets,
            "expected " + assets + " weights, got " + result.Weights.Length);
        Close(1.0, result.Weights.Sum(), 1e-9, "weights sum");
        for (int i = 0; i < result.Weights.Length; i++)
        {
            Check(result.Weights[i] >= min - 1e-9,
                "weight " + i + " (" + result.Weights[i].ToString("R", CultureInfo.InvariantCulture) +
                ") is below the minimum " + min);
            Check(result.Weights[i] <= max + 1e-9,
                "weight " + i + " (" + result.Weights[i].ToString("R", CultureInfo.InvariantCulture) +
                ") is above the maximum " + max);
        }
        Check(result.Evaluations > 0, "the optimizer should report evaluations");

        // Replaying the weights through the backtest engine must reproduce the score.
        Portfolio replayed = new Portfolio("replay");
        for (int i = 0; i < dataset.AssetCount; i++)
        {
            replayed.Holdings.Add(new Holding(dataset.Tickers[i], result.Weights[i] * 100.0));
        }
        PortfolioResult backtest = RunBacktest(replayed, scenario, RebalanceFrequency.Monthly, map);
        Check(backtest.IsValid, "the optimized portfolio must backtest cleanly: " + backtest.Error);
        Close(result.Score.TotalReturn, backtest.TotalReturn, 1e-9, "replayed total return");
    }

    private sealed class InlineProgress : IProgress<int>
    {
        public Action<int> Handler;

        public void Report(int value)
        {
            if (Handler != null)
            {
                Handler(value);
            }
        }
    }

    private static void OptimizerCancellation()
    {
        OptimizationDataset dataset;
        Scenario scenario;
        Dictionary<string, PriceSeries> map;
        BuildOptimizerFixture(4, out dataset, out scenario, out map);

        CancellationTokenSource cancellation = new CancellationTokenSource();
        OptimizationOptions options = Options(OptimizationObjective.SharpeRatio, 0.05, 0.60);
        options.CancellationToken = cancellation.Token;

        InlineProgress progress = new InlineProgress();
        progress.Handler = delegate(int evaluations)
        {
            if (evaluations >= 1000)
            {
                cancellation.Cancel();
            }
        };

        Throws<OperationCanceledException>(delegate
        {
            OptimizationEngine.Optimize(dataset, options, progress);
        }, "cancelling mid-search");

        CancellationTokenSource alreadyCancelled = new CancellationTokenSource();
        alreadyCancelled.Cancel();
        OptimizationOptions early = Options(OptimizationObjective.SharpeRatio, 0.05, 0.60);
        early.CancellationToken = alreadyCancelled.Token;
        Throws<OperationCanceledException>(delegate
        {
            OptimizationEngine.Optimize(dataset, early, null);
        }, "an already cancelled token");
    }

    private static void PercentGridRounding()
    {
        double[][] weightSets = new double[][]
        {
            new double[] { 1.0 / 3.0, 1.0 / 3.0, 1.0 / 3.0 },
            new double[] { 0.5, 0.5 },
            new double[] { 0.02, 0.48, 0.50 },
            new double[] { 0.125, 0.125, 0.125, 0.125, 0.125, 0.125, 0.125, 0.125 },
            new double[] { 0.0001, 0.0001, 0.0001, 0.9997 },
            new double[] { 1.0 }
        };
        double[] minimums = new double[] { 0.0, 40.0, 5.0, 0.0, 0.0, 100.0 };
        double[] maximums = new double[] { 100.0, 60.0, 90.0, 100.0, 100.0, 100.0 };

        for (int k = 0; k < weightSets.Length; k++)
        {
            double[] rounded = OptimizationEngine.RoundToPercentGrid(weightSets[k], minimums[k], maximums[k]);
            Check(rounded.Length == weightSets[k].Length, "case " + k + ": wrong number of allocations");
            Close(100.0, rounded.Sum(), 1e-9, "case " + k + ": rounded total");
            for (int i = 0; i < rounded.Length; i++)
            {
                double hundredths = rounded[i] * 100.0;
                Check(Math.Abs(hundredths - Math.Round(hundredths)) < 1e-9,
                    "case " + k + ": " + rounded[i] + "% is not on the 0.01% grid");
                Check(rounded[i] >= minimums[k] - 1e-9 && rounded[i] <= maximums[k] + 1e-9,
                    "case " + k + ": " + rounded[i] + "% is outside the requested range");
            }
        }

        // A 40%-60% band on two holdings has exactly one solution.
        double[] pinned = OptimizationEngine.RoundToPercentGrid(new double[] { 0.5, 0.5 }, 40, 60);
        Close(50.0, pinned[0], 1e-9, "pinned first weight");
        Close(50.0, pinned[1], 1e-9, "pinned second weight");
    }

    private static void OptimizerValidationRejectsBadResults()
    {
        OptimizationDataset dataset;
        Scenario scenario;
        Dictionary<string, PriceSeries> map;
        BuildOptimizerFixture(3, out dataset, out scenario, out map);

        OptimizationResult result = OptimizationEngine.Optimize(
            dataset, Options(OptimizationObjective.SharpeRatio, 0.10, 0.50), null);

        // A real result must validate cleanly.
        OptimizationEngine.ValidateResult(dataset, result, 0.10, 0.50,
            RebalanceFrequency.Monthly, OptimizationObjective.SharpeRatio);

        double[] scaled = (double[])result.Weights.Clone();
        for (int i = 0; i < scaled.Length; i++)
        {
            scaled[i] *= 1.01;
        }
        Throws<InvalidOperationException>(delegate
        {
            OptimizationEngine.ValidateResult(dataset,
                new OptimizationResult() { Weights = scaled, Score = result.Score },
                0.10, 0.50, RebalanceFrequency.Monthly, OptimizationObjective.SharpeRatio);
        }, "weights that do not add up to 100%");

        double[] belowMinimum = (double[])result.Weights.Clone();
        double removed = belowMinimum[0] - 0.01;
        belowMinimum[0] = 0.01;
        belowMinimum[1] += removed;
        Throws<InvalidOperationException>(delegate
        {
            OptimizationEngine.ValidateResult(dataset,
                new OptimizationResult() { Weights = belowMinimum, Score = result.Score },
                0.10, 0.50, RebalanceFrequency.Monthly, OptimizationObjective.SharpeRatio);
        }, "a weight below the minimum");

        OptimizationScore inflated = new OptimizationScore();
        inflated.TotalReturn = result.Score.TotalReturn + 0.5;
        inflated.Sharpe = result.Score.Sharpe;
        inflated.Objective = result.Score.Objective;
        Throws<InvalidOperationException>(delegate
        {
            OptimizationEngine.ValidateResult(dataset,
                new OptimizationResult() { Weights = (double[])result.Weights.Clone(), Score = inflated },
                0.10, 0.50, RebalanceFrequency.Monthly, OptimizationObjective.SharpeRatio);
        }, "a score that does not reproduce");
    }

    private static void BuildOptimizerFixture(
        int assets,
        out OptimizationDataset dataset,
        out Scenario scenario,
        out Dictionary<string, PriceSeries> map)
    {
        DateTime start = D("2019-01-02");
        string[] tickers = new string[assets];
        PriceSeries[] series = new PriceSeries[assets];
        Portfolio portfolio = new Portfolio("optimizer fixture");
        for (int i = 0; i < assets; i++)
        {
            tickers[i] = "SYN" + i.ToString(CultureInfo.InvariantCulture);
            series[i] = Walk(tickers[i], 1000 + i * 77, start, 620,
                0.0002 + 0.00004 * i, 0.008 + 0.003 * i);
            portfolio.Holdings.Add(new Holding(tickers[i], 100.0 / assets));
        }

        map = Map(series);
        DateTime end = DateTime.MinValue;
        foreach (PriceSeries s in series)
        {
            if (s.LastDate > end) end = s.LastDate;
        }
        scenario = new Scenario("optimizer fixture", start, end);
        dataset = OptimizationEngine.BuildDataset(
            portfolio, scenario, map, new Dictionary<string, string>());
    }
}
