using System;

namespace PortfolioBacktester
{
    /// <summary>
    /// Everything one portfolio simulation needs: a shared trading calendar, one
    /// forward-filled price array per asset and the fractional target weights
    /// (summing to 1). A cash sleeve is an asset whose price is always 1.
    /// </summary>
    public sealed class SimulationInput
    {
        public DateTime[] Dates { get; private set; }
        public double[][] Prices { get; private set; }
        public double[] Weights { get; private set; }

        public SimulationInput(DateTime[] dates, double[][] prices, double[] weights)
        {
            Dates = dates;
            Prices = prices;
            Weights = weights;
        }
    }

    /// <summary>
    /// The daily index series (starting at 100) plus the performance metrics that
    /// both the Backtest tab and the optimizer report.
    /// </summary>
    public sealed class SimulationResult
    {
        public double[] Index { get; set; }
        public int TradingDays { get; set; }
        public double TotalReturn { get; set; }
        public double Cagr { get; set; }
        public double Volatility { get; set; }
        public double MaxDrawdown { get; set; }
        public double Sharpe { get; set; }
    }

    /// <summary>
    /// The single portfolio simulation shared by BacktestEngine (reporting) and
    /// OptimizationEngine (objective scoring). Keep the arithmetic here identical
    /// for both callers so an optimized score always reproduces in the Backtest tab.
    /// </summary>
    public static class PortfolioSimulator
    {
        // Daily standard deviation below this is treated as no volatility at all,
        // which keeps the Sharpe ratio bounded for constant-price series.
        private const double ZeroVolatilityThreshold = 0.0000000001;

        // Bounded Sharpe used when the series is (numerically) riskless.
        private const double RisklessSharpe = 1000000.0;

        public static SimulationResult Run(
            SimulationInput input,
            RebalanceFrequency frequency,
            bool keepIndex)
        {
            if (input == null)
            {
                throw new ArgumentNullException("input");
            }

            DateTime[] dates = input.Dates;
            double[][] prices = input.Prices;
            double[] weights = input.Weights;

            if (dates == null || dates.Length < 2)
            {
                throw new InvalidOperationException("Not enough data points to calculate performance.");
            }
            if (weights == null || weights.Length == 0 || prices == null || prices.Length != weights.Length)
            {
                throw new InvalidOperationException("The price data does not match the target weights.");
            }

            int assetCount = weights.Length;
            int dayCount = dates.Length;

            double[] units = new double[assetCount];
            for (int i = 0; i < assetCount; i++)
            {
                if (prices[i] == null || prices[i].Length != dayCount)
                {
                    throw new InvalidOperationException("The price data does not match the trading calendar.");
                }
                double first = prices[i][0];
                if (!(first > 0) || double.IsNaN(first) || double.IsInfinity(first))
                {
                    throw new InvalidOperationException("A holding had an invalid starting price.");
                }
                units[i] = (100.0 * weights[i]) / first;
            }

            double[] index = keepIndex ? new double[dayCount] : null;
            if (keepIndex)
            {
                index[0] = 100.0;
            }

            double previousValue = 100.0;
            double mean = 0;
            double m2 = 0;
            int returnCount = 0;
            double peak = 100.0;
            double maxDrawdown = 0;

            for (int t = 1; t < dayCount; t++)
            {
                double value = 0;
                for (int i = 0; i < assetCount; i++)
                {
                    value += units[i] * prices[i][t];
                }

                if (!(value > 0) || double.IsNaN(value) || double.IsInfinity(value))
                {
                    throw new InvalidOperationException("The portfolio value became invalid on " +
                        dates[t].ToString("MMM d, yyyy") + ".");
                }

                if (ShouldRebalance(frequency, dates[t - 1], dates[t]))
                {
                    for (int i = 0; i < assetCount; i++)
                    {
                        units[i] = (value * weights[i]) / prices[i][t];
                    }
                }

                double dailyReturn = value / previousValue - 1.0;
                returnCount++;
                double delta = dailyReturn - mean;
                mean += delta / returnCount;
                m2 += delta * (dailyReturn - mean);

                if (value > peak)
                {
                    peak = value;
                }
                double drawdown = value / peak - 1.0;
                if (drawdown < maxDrawdown)
                {
                    maxDrawdown = drawdown;
                }

                if (keepIndex)
                {
                    index[t] = value;
                }
                previousValue = value;
            }

            double lastValue = previousValue;
            double totalReturn = lastValue / 100.0 - 1.0;

            double days = (dates[dayCount - 1] - dates[0]).TotalDays;
            double cagr = 0;
            if (days > 0 && lastValue > 0)
            {
                cagr = Math.Pow(lastValue / 100.0, 365.25 / days) - 1.0;
            }

            double volatility = 0;
            double sharpe = 0;
            if (returnCount > 1)
            {
                double variance = m2 / (returnCount - 1);
                double dailyStdDev = Math.Sqrt(Math.Max(0, variance));
                volatility = dailyStdDev * Math.Sqrt(252.0);
                if (dailyStdDev > ZeroVolatilityThreshold)
                {
                    sharpe = mean / dailyStdDev * Math.Sqrt(252.0);
                }
                else if (mean > ZeroVolatilityThreshold)
                {
                    sharpe = RisklessSharpe;
                }
                else if (mean < -ZeroVolatilityThreshold)
                {
                    sharpe = -RisklessSharpe;
                }
            }

            return new SimulationResult()
            {
                Index = index,
                TradingDays = returnCount,
                TotalReturn = totalReturn,
                Cagr = cagr,
                Volatility = volatility,
                MaxDrawdown = maxDrawdown,
                Sharpe = sharpe
            };
        }

        /// <summary>
        /// Rebalancing restores the target weights at the close of the first
        /// trading day of each period.
        /// </summary>
        public static bool ShouldRebalance(
            RebalanceFrequency frequency,
            DateTime previous,
            DateTime current)
        {
            switch (frequency)
            {
                case RebalanceFrequency.Daily:
                    return true;
                case RebalanceFrequency.Monthly:
                    return previous.Year != current.Year || previous.Month != current.Month;
                case RebalanceFrequency.Quarterly:
                    return previous.Year != current.Year ||
                        ((previous.Month - 1) / 3) != ((current.Month - 1) / 3);
                case RebalanceFrequency.Annually:
                    return previous.Year != current.Year;
                default:
                    return false;
            }
        }
    }
}
