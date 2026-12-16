using System;
using System.Collections.Generic;
using System.Linq;

namespace PortfolioBacktester
{
    public static class BacktestEngine
    {
        public static PortfolioResult Run(
            Portfolio portfolio,
            Scenario scenario,
            RebalanceFrequency frequency,
            IDictionary<string, PriceSeries> seriesByTicker,
            IDictionary<string, string> tickerErrors)
        {
            PortfolioResult result = new PortfolioResult();
            result.Portfolio = portfolio;

            try
            {
                if (scenario.End.Date <= scenario.Start.Date)
                {
                    result.Error = "The scenario end date must be after its start date.";
                    return result;
                }
                if (portfolio.Holdings == null || portfolio.Holdings.Count == 0)
                {
                    result.Error = "This portfolio has no holdings.";
                    return result;
                }

                double weightTotal = 0;
                int cashIndex = -1;
                List<Holding> holdings = new List<Holding>();
                for (int i = 0; i < portfolio.Holdings.Count; i++)
                {
                    Holding source = portfolio.Holdings[i];
                    Holding h = new Holding(
                        (source.Ticker ?? "").Trim().ToUpperInvariant(),
                        source.Weight);
                    if (h.Ticker.Length == 0)
                    {
                        result.Error = "Every holding needs a ticker symbol.";
                        return result;
                    }
                    if (h.Weight <= 0)
                    {
                        result.Error = h.Ticker + " has an allocation that is not greater than zero.";
                        return result;
                    }
                    if (h.Ticker == "CASH")
                    {
                        cashIndex = holdings.Count;
                    }
                    weightTotal += h.Weight;
                    holdings.Add(h);
                }

                if (Math.Abs(weightTotal - 100.0) > 0.011)
                {
                    result.Error = "Allocations add up to " + weightTotal.ToString("0.##") +
                        "%, not 100%.";
                    return result;
                }
                if (cashIndex == holdings.Count - 1 && holdings.Count == 1)
                {
                    result.Error = "A CASH-only portfolio has no market performance to plot.";
                    return result;
                }

                DateTime requestedStart = scenario.Start.Date;
                DateTime requestedEnd = scenario.End.Date;
                DateTime effectiveStart = requestedStart;
                DateTime effectiveEnd = requestedEnd;

                for (int i = 0; i < holdings.Count; i++)
                {
                    Holding h = holdings[i];
                    if (h.Ticker == "CASH")
                    {
                        continue;
                    }

                    string tickerError;
                    if (tickerErrors != null && tickerErrors.TryGetValue(h.Ticker, out tickerError))
                    {
                        result.Error = h.Ticker + ": " + tickerError;
                        return result;
                    }

                    PriceSeries series;
                    if (seriesByTicker == null || !seriesByTicker.TryGetValue(h.Ticker, out series))
                    {
                        result.Error = h.Ticker + " has no price history.";
                        return result;
                    }

                    DateTime first;
                    DateTime last;
                    if (!series.TryGetFirstDateOnOrAfter(requestedStart, out first))
                    {
                        result.Error = h.Ticker + " has no prices on or after " +
                            requestedStart.ToString("MMM d, yyyy") + ".";
                        return result;
                    }
                    if (!series.TryGetLastDateOnOrBefore(requestedEnd, out last))
                    {
                        result.Error = h.Ticker + " has no prices on or before " +
                            requestedEnd.ToString("MMM d, yyyy") + ".";
                        return result;
                    }
                    if (first > effectiveStart)
                    {
                        effectiveStart = first;
                    }
                    if (last < effectiveEnd)
                    {
                        effectiveEnd = last;
                    }
                }

                if (effectiveEnd <= effectiveStart)
                {
                    result.Error = "The holdings do not have overlapping price history in this date range.";
                    return result;
                }

                SortedSet<DateTime> allDates = new SortedSet<DateTime>();
                for (int i = 0; i < holdings.Count; i++)
                {
                    Holding h = holdings[i];
                    if (h.Ticker == "CASH")
                    {
                        continue;
                    }
                    PriceSeries series = seriesByTicker[h.Ticker];
                    foreach (DateTime date in series.Dates)
                    {
                        if (date >= effectiveStart && date <= effectiveEnd)
                        {
                            allDates.Add(date);
                        }
                    }
                }

                if (allDates.Count < 2)
                {
                    result.Error = "There are fewer than two trading days in the effective date range.";
                    return result;
                }

                DateTime[] dates = allDates.ToArray();
                double[] weights = new double[holdings.Count];
                double[][] prices = new double[holdings.Count][];
                for (int i = 0; i < holdings.Count; i++)
                {
                    Holding h = holdings[i];
                    weights[i] = h.Weight / 100.0;
                    double[] assetPrices = new double[dates.Length];
                    if (h.Ticker == "CASH")
                    {
                        for (int t = 0; t < assetPrices.Length; t++)
                        {
                            assetPrices[t] = 1.0;
                        }
                    }
                    else if (!FillPrices(seriesByTicker[h.Ticker], dates, assetPrices, h.Ticker, result))
                    {
                        return result;
                    }
                    prices[i] = assetPrices;
                }

                SimulationResult simulation = PortfolioSimulator.Run(
                    new SimulationInput(dates, prices, weights), frequency, true);

                result.Start = dates[0];
                result.End = dates[dates.Length - 1];
                for (int t = 0; t < dates.Length; t++)
                {
                    result.Points.Add(new ResultPoint(dates[t], simulation.Index[t]));
                }
                result.TradingDays = simulation.TradingDays;
                result.TotalReturn = simulation.TotalReturn;
                result.Cagr = simulation.Cagr;
                result.Volatility = simulation.Volatility;
                result.MaxDrawdown = simulation.MaxDrawdown;
                result.Sharpe = simulation.Sharpe;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }
        }

        /// <summary>
        /// Copies a price series onto the shared trading calendar, carrying the last
        /// known price forward onto dates the ticker did not trade.
        /// </summary>
        private static bool FillPrices(
            PriceSeries series,
            DateTime[] dates,
            double[] target,
            string ticker,
            PortfolioResult result)
        {
            DateTime[] keys = series.Dates;
            double[] values = series.Values;
            if (keys.Length == 0)
            {
                result.Error = ticker + " has no price history.";
                return false;
            }

            int pointer = 0;
            while (pointer + 1 < keys.Length && keys[pointer + 1] <= dates[0])
            {
                pointer++;
            }

            for (int t = 0; t < dates.Length; t++)
            {
                while (pointer + 1 < keys.Length && keys[pointer + 1] <= dates[t])
                {
                    pointer++;
                }
                double price = values[pointer];
                if (!(price > 0) || double.IsNaN(price) || double.IsInfinity(price))
                {
                    result.Error = "Missing a price for " + ticker + " on " +
                        dates[t].ToString("MMM d, yyyy") + ".";
                    return false;
                }
                target[t] = price;
            }
            return true;
        }
    }
}
