using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PortfolioBacktester
{
    public enum OptimizationObjective
    {
        TotalReturn,
        SharpeRatio
    }

    public class OptimizationOptions
    {
        public OptimizationObjective Objective { get; set; }
        public double MinWeight { get; set; }
        public double MaxWeight { get; set; }
        public RebalanceFrequency Frequency { get; set; }
        public CancellationToken CancellationToken { get; set; }

        public OptimizationOptions()
        {
            Objective = OptimizationObjective.SharpeRatio;
            MinWeight = 0.0;
            MaxWeight = 1.0;
            Frequency = RebalanceFrequency.Monthly;
            CancellationToken = CancellationToken.None;
        }
    }

    public class OptimizationScore
    {
        public double TotalReturn { get; set; }
        public double Sharpe { get; set; }
        public double Objective { get; set; }
    }

    public class OptimizationResult
    {
        public double[] Weights { get; set; }
        public OptimizationScore Score { get; set; }
        public int Evaluations { get; set; }
    }

    public class OptimizationDataset
    {
        public List<string> Tickers { get; set; }
        public List<string> Names { get; set; }
        public double[] StartingWeights { get; set; }
        public DateTime[] Dates { get; set; }
        public double[][] Prices { get; set; }

        public int AssetCount
        {
            get { return Tickers.Count; }
        }

        public OptimizationDataset()
        {
            Tickers = new List<string>();
            Names = new List<string>();
            StartingWeights = new double[0];
            Dates = new DateTime[0];
            Prices = new double[0][];
        }
    }

    public static class OptimizationEngine
    {
        private const double WeightTolerance = 0.000000001;

        public static OptimizationDataset BuildDataset(
            Portfolio portfolio,
            Scenario scenario,
            IDictionary<string, PriceSeries> seriesByTicker,
            IDictionary<string, string> tickerErrors)
        {
            if (scenario.End.Date <= scenario.Start.Date)
            {
                throw new InvalidOperationException("The scenario end date must be after its start date.");
            }
            if (portfolio.Holdings == null || portfolio.Holdings.Count == 0)
            {
                throw new InvalidOperationException("The portfolio has no holdings.");
            }

            List<Holding> holdings = new List<Holding>();
            double weightTotal = 0;
            foreach (Holding h in portfolio.Holdings)
            {
                string ticker = (h.Ticker ?? "").Trim().ToUpperInvariant();
                if (ticker.Length == 0 || h.Weight <= 0)
                {
                    continue;
                }
                holdings.Add(new Holding(ticker, h.Weight));
                weightTotal += h.Weight;
            }
            if (holdings.Count == 0)
            {
                throw new InvalidOperationException("The portfolio has no usable holdings.");
            }

            DateTime requestedStart = scenario.Start.Date;
            DateTime requestedEnd = scenario.End.Date;
            DateTime effectiveStart = requestedStart;
            DateTime effectiveEnd = requestedEnd;
            bool hasMarketHolding = false;

            foreach (Holding h in holdings)
            {
                if (h.Ticker == "CASH")
                {
                    continue;
                }
                hasMarketHolding = true;

                string tickerError;
                if (tickerErrors != null && tickerErrors.TryGetValue(h.Ticker, out tickerError))
                {
                    throw new InvalidOperationException(h.Ticker + ": " + tickerError);
                }

                PriceSeries series;
                if (seriesByTicker == null || !seriesByTicker.TryGetValue(h.Ticker, out series))
                {
                    throw new InvalidOperationException(h.Ticker + " has no price history.");
                }

                DateTime first;
                DateTime last;
                if (!series.TryGetFirstDateOnOrAfter(requestedStart, out first))
                {
                    throw new InvalidOperationException(h.Ticker + " has no prices on or after " +
                        requestedStart.ToString("MMM d, yyyy") + ".");
                }
                if (!series.TryGetLastDateOnOrBefore(requestedEnd, out last))
                {
                    throw new InvalidOperationException(h.Ticker + " has no prices on or before " +
                        requestedEnd.ToString("MMM d, yyyy") + ".");
                }
                if (first > effectiveStart) effectiveStart = first;
                if (last < effectiveEnd) effectiveEnd = last;
            }

            if (!hasMarketHolding)
            {
                throw new InvalidOperationException("Add at least one market ticker besides CASH.");
            }
            if (effectiveEnd <= effectiveStart)
            {
                throw new InvalidOperationException("The holdings do not have overlapping price history in this scenario.");
            }

            SortedSet<DateTime> allDates = new SortedSet<DateTime>();
            foreach (Holding h in holdings)
            {
                if (h.Ticker == "CASH") continue;
                foreach (DateTime date in seriesByTicker[h.Ticker].Dates)
                {
                    if (date >= effectiveStart && date <= effectiveEnd)
                    {
                        allDates.Add(date);
                    }
                }
            }
            if (allDates.Count < 2)
            {
                throw new InvalidOperationException("There are fewer than two trading days in the effective date range.");
            }

            OptimizationDataset dataset = new OptimizationDataset();
            dataset.Dates = allDates.ToArray();

            for (int i = 0; i < holdings.Count; i++)
            {
                Holding h = holdings[i];
                dataset.Tickers.Add(h.Ticker);
                dataset.Names.Add(h.Ticker);
                if (h.Ticker == "CASH")
                {
                    dataset.Names[i] = "Cash";
                }
                else
                {
                    dataset.Names[i] = seriesByTicker[h.Ticker].Name;
                }
            }

            dataset.StartingWeights = new double[holdings.Count];
            for (int i = 0; i < holdings.Count; i++)
            {
                dataset.StartingWeights[i] = weightTotal > 0
                    ? holdings[i].Weight / weightTotal
                    : 1.0 / holdings.Count;
            }

            dataset.Prices = new double[holdings.Count][];
            for (int i = 0; i < holdings.Count; i++)
            {
                Holding h = holdings[i];
                double[] prices = new double[dataset.Dates.Length];
                if (h.Ticker == "CASH")
                {
                    for (int t = 0; t < prices.Length; t++)
                    {
                        prices[t] = 1.0;
                    }
                }
                else
                {
                    PriceSeries series = seriesByTicker[h.Ticker];
                    DateTime[] keys = series.Dates;
                    double[] values = series.Values;
                    int pointer = 0;
                    while (pointer + 1 < keys.Length && keys[pointer + 1] <= effectiveStart)
                    {
                        pointer++;
                    }
                    if (keys.Length == 0 || keys[pointer] > effectiveStart)
                    {
                        throw new InvalidOperationException("Could not determine the starting price for " + h.Ticker + ".");
                    }

                    for (int t = 0; t < dataset.Dates.Length; t++)
                    {
                        while (pointer + 1 < keys.Length && keys[pointer + 1] <= dataset.Dates[t])
                        {
                            pointer++;
                        }
                        prices[t] = values[pointer];
                    }
                }
                dataset.Prices[i] = prices;
            }

            return dataset;
        }

        public static OptimizationResult Optimize(
            OptimizationDataset dataset,
            OptimizationOptions options,
            IProgress<int> progress)
        {
            if (dataset == null || dataset.AssetCount == 0)
            {
                throw new InvalidOperationException("There are no assets to optimize.");
            }

            int n = dataset.AssetCount;
            double minWeight = Math.Max(0.0, Math.Min(1.0, options.MinWeight));
            double maxWeight = Math.Max(0.0, Math.Min(1.0, options.MaxWeight));
            if (minWeight > maxWeight + WeightTolerance)
            {
                throw new InvalidOperationException("The minimum allocation cannot exceed the maximum allocation.");
            }
            if (minWeight * n > 1.0 + WeightTolerance)
            {
                throw new InvalidOperationException(
                    "A minimum allocation of " + (minWeight * 100).ToString("0.##") +
                    "% is too high for " + n + " holdings. The minimums would exceed 100%.");
            }
            if (maxWeight * n < 1.0 - WeightTolerance)
            {
                throw new InvalidOperationException(
                    "A maximum allocation of " + (maxWeight * 100).ToString("0.##") +
                    "% cannot add up to 100% across " + n + " holdings.");
            }

            if (n == 1)
            {
                double[] only = new double[] { 1.0 };
                OptimizationScore score = Evaluate(dataset, only, options.Frequency, options.Objective);
                return new OptimizationResult()
                {
                    Weights = only,
                    Score = score,
                    Evaluations = 1
                };
            }

            Evaluator evaluator = new Evaluator(dataset, options, progress);
            double[] start = ProjectToBoundedSimplex(dataset.StartingWeights, minWeight, maxWeight);
            double[] equal = ProjectToBoundedSimplex(Enumerable.Repeat(1.0, n).ToArray(), minWeight, maxWeight);

            List<Candidate> seeds = new List<Candidate>();
            seeds.Add(evaluator.Candidate(start));
            seeds.Add(evaluator.Candidate(equal));

            for (int i = 0; i < n; i++)
            {
                double[] raw = new double[n];
                raw[i] = 1.0;
                seeds.Add(evaluator.Candidate(ProjectToBoundedSimplex(raw, minWeight, maxWeight)));
            }

            int randomSamples;
            if (n <= 4) randomSamples = 4000;
            else if (n <= 8) randomSamples = 3000;
            else if (n <= 12) randomSamples = 2000;
            else randomSamples = 1200;

            Random random = new Random(20117 + n * 97 + (int)options.Objective * 37);
            for (int sample = 0; sample < randomSamples; sample++)
            {
                double[] raw = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double u = Math.Max(0.0000000001, random.NextDouble());
                    raw[i] = -Math.Log(u);
                }
                seeds.Add(evaluator.Candidate(ProjectToBoundedSimplex(raw, minWeight, maxWeight)));
            }

            seeds.Sort(delegate(Candidate a, Candidate b)
            {
                return b.Score.Objective.CompareTo(a.Score.Objective);
            });

            int refineCount = n <= 6 ? 5 : (n <= 10 ? 3 : 2);
            List<Candidate> finalists = new List<Candidate>();
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < seeds.Count && finalists.Count < refineCount; i++)
            {
                string key = WeightKey(seeds[i].Weights);
                if (seen.Add(key))
                {
                    finalists.Add(seeds[i]);
                }
            }

            Candidate best = finalists[0];
            foreach (Candidate seed in finalists)
            {
                Candidate refined = Refine(dataset, seed, minWeight, maxWeight, options, evaluator);
                if (refined.Score.Objective > best.Score.Objective)
                {
                    best = refined;
                }
            }

            // One last local pass from the winner at the finest step catches boundary improvements.
            best = Refine(dataset, best, minWeight, maxWeight, options, evaluator);

            return new OptimizationResult()
            {
                Weights = best.Weights,
                Score = best.Score,
                Evaluations = evaluator.Evaluations
            };
        }

        public static OptimizationScore EvaluateWeights(
            OptimizationDataset dataset,
            double[] weights,
            RebalanceFrequency frequency,
            OptimizationObjective objective)
        {
            return Evaluate(dataset, weights, frequency, objective);
        }

        /// <summary>
        /// Re-checks an optimization result before it is saved: the weights must add
        /// up to 100% inside the requested bounds and the reported score must be
        /// reproducible through the shared simulator.
        /// </summary>
        public static void ValidateResult(
            OptimizationDataset dataset,
            OptimizationResult result,
            double minWeight,
            double maxWeight,
            RebalanceFrequency frequency,
            OptimizationObjective objective)
        {
            if (dataset == null || result == null || result.Weights == null)
            {
                throw new InvalidOperationException("The optimizer did not return any weights.");
            }
            if (result.Weights.Length != dataset.AssetCount)
            {
                throw new InvalidOperationException("The optimizer returned " +
                    result.Weights.Length + " weights for " + dataset.AssetCount + " holdings.");
            }

            double total = 0;
            for (int i = 0; i < result.Weights.Length; i++)
            {
                double weight = result.Weights[i];
                if (double.IsNaN(weight) || double.IsInfinity(weight))
                {
                    throw new InvalidOperationException("The optimizer returned an invalid weight.");
                }
                if (weight < minWeight - WeightTolerance || weight > maxWeight + WeightTolerance)
                {
                    throw new InvalidOperationException("The optimizer returned a weight outside the requested range.");
                }
                total += weight;
            }
            if (Math.Abs(total - 1.0) > WeightTolerance)
            {
                throw new InvalidOperationException("The optimized weights add up to " +
                    (total * 100.0).ToString("0.####") + "%, not 100%.");
            }

            OptimizationScore replay = Evaluate(dataset, result.Weights, frequency, objective);
            if (!Reproduces(result.Score.TotalReturn, replay.TotalReturn) ||
                !Reproduces(result.Score.Sharpe, replay.Sharpe) ||
                !Reproduces(result.Score.Objective, replay.Objective))
            {
                throw new InvalidOperationException("The reported optimization score could not be reproduced.");
            }
        }

        /// <summary>
        /// Converts fractional weights into percentages rounded to whole hundredths
        /// that total exactly 100% and stay inside [minPercent, maxPercent].
        /// </summary>
        public static double[] RoundToPercentGrid(double[] weights, double minPercent, double maxPercent)
        {
            if (weights == null || weights.Length == 0)
            {
                throw new InvalidOperationException("There are no weights to round.");
            }

            int count = weights.Length;
            double[] percentages = new double[count];
            int largestIndex = 0;
            for (int i = 0; i < count; i++)
            {
                double value = Math.Round(weights[i] * 100.0, 2);
                if (value < minPercent) value = minPercent;
                if (value > maxPercent) value = maxPercent;
                percentages[i] = Math.Max(0, value);
                if (percentages[i] > percentages[largestIndex]) largestIndex = i;
            }

            if (percentages.Sum() <= 0)
            {
                percentages[largestIndex] = maxPercent;
            }

            // Work in whole hundredths so the displayed percentages total 100% and
            // stay inside the requested floor and cap.
            double difference = 100.0 - percentages.Sum();
            for (int pass = 0; pass < 1000 && Math.Abs(difference) >= 0.005; pass++)
            {
                bool changed = false;
                for (int offset = 0; offset < count && Math.Abs(difference) >= 0.005; offset++)
                {
                    int i = (largestIndex + offset) % count;
                    if (difference > 0 && maxPercent - percentages[i] >= 0.01)
                    {
                        percentages[i] = Math.Round(percentages[i] + 0.01, 2);
                        difference -= 0.01;
                        changed = true;
                    }
                    else if (difference < 0 && percentages[i] - minPercent >= 0.01)
                    {
                        percentages[i] = Math.Round(percentages[i] - 0.01, 2);
                        difference += 0.01;
                        changed = true;
                    }
                }
                if (!changed)
                {
                    break;
                }
            }

            double total = percentages.Sum();
            if (Math.Abs(total - 100.0) > 0.0051)
            {
                throw new InvalidOperationException("The rounded allocations add up to " +
                    total.ToString("0.##") + "%, not 100%.");
            }
            for (int i = 0; i < count; i++)
            {
                if (percentages[i] < minPercent - 0.0001 || percentages[i] > maxPercent + 0.0001)
                {
                    throw new InvalidOperationException("A rounded allocation fell outside the requested range.");
                }
            }

            return percentages;
        }

        private static bool Reproduces(double reported, double replayed)
        {
            double scale = Math.Max(1.0, Math.Max(Math.Abs(reported), Math.Abs(replayed)));
            return Math.Abs(reported - replayed) <= 1e-9 * scale;
        }

        private static Candidate Refine(
            OptimizationDataset dataset,
            Candidate start,
            double minWeight,
            double maxWeight,
            OptimizationOptions options,
            Evaluator evaluator)
        {
            double[] current = (double[])start.Weights.Clone();
            OptimizationScore currentScore = start.Score;
            double[] steps = new double[] { 0.20, 0.10, 0.05, 0.025, 0.0125, 0.006, 0.003, 0.0015, 0.00075 };
            double tolerance = options.Objective == OptimizationObjective.SharpeRatio ? 0.00000001 : 0.0000000001;
            int n = current.Length;

            for (int stepIndex = 0; stepIndex < steps.Length; stepIndex++)
            {
                double step = steps[stepIndex];
                bool improvedAtStep = true;
                int guard = 0;
                while (improvedAtStep && guard < 40)
                {
                    guard++;
                    improvedAtStep = false;
                    Candidate bestMove = null;
                    double bestGain = tolerance;

                    for (int i = 0; i < n; i++)
                    {
                        for (int j = i + 1; j < n; j++)
                        {
                            double iToJ = Math.Min(step, Math.Min(current[i] - minWeight, maxWeight - current[j]));
                            if (iToJ > WeightTolerance)
                            {
                                double[] candidate = (double[])current.Clone();
                                candidate[i] -= iToJ;
                                candidate[j] += iToJ;
                                Candidate evaluated = evaluator.Candidate(candidate);
                                double gain = evaluated.Score.Objective - currentScore.Objective;
                                if (gain > bestGain)
                                {
                                    bestGain = gain;
                                    bestMove = evaluated;
                                }
                            }

                            double jToI = Math.Min(step, Math.Min(current[j] - minWeight, maxWeight - current[i]));
                            if (jToI > WeightTolerance)
                            {
                                double[] candidate = (double[])current.Clone();
                                candidate[j] -= jToI;
                                candidate[i] += jToI;
                                Candidate evaluated = evaluator.Candidate(candidate);
                                double gain = evaluated.Score.Objective - currentScore.Objective;
                                if (gain > bestGain)
                                {
                                    bestGain = gain;
                                    bestMove = evaluated;
                                }
                            }
                        }
                    }

                    if (bestMove != null)
                    {
                        current = bestMove.Weights;
                        currentScore = bestMove.Score;
                        improvedAtStep = true;
                    }
                }
            }

            return new Candidate(current, currentScore);
        }

        /// <summary>
        /// Scores one weight vector through the same simulation the Backtest tab
        /// uses (PortfolioSimulator), so an optimized score always reproduces there.
        /// </summary>
        private static OptimizationScore Evaluate(
            OptimizationDataset dataset,
            double[] weights,
            RebalanceFrequency frequency,
            OptimizationObjective objective)
        {
            SimulationResult simulation = PortfolioSimulator.Run(
                new SimulationInput(dataset.Dates, dataset.Prices, weights), frequency, false);

            return new OptimizationScore()
            {
                TotalReturn = simulation.TotalReturn,
                Sharpe = simulation.Sharpe,
                Objective = objective == OptimizationObjective.TotalReturn
                    ? simulation.TotalReturn
                    : simulation.Sharpe
            };
        }

        internal static double[] ProjectToBoundedSimplex(
            double[] raw,
            double minWeight,
            double maxWeight)
        {
            int n = raw.Length;
            if (n == 0)
            {
                return new double[0];
            }

            double min = Math.Max(0.0, Math.Min(1.0, minWeight));
            double max = Math.Max(0.0, Math.Min(1.0, maxWeight));
            if (min > max + WeightTolerance)
            {
                throw new InvalidOperationException("The minimum allocation cannot exceed the maximum allocation.");
            }
            if (min * n > 1.0 + WeightTolerance)
            {
                throw new InvalidOperationException(
                    "The minimum allocations add up to more than 100%.");
            }
            if (max * n < 1.0 - WeightTolerance)
            {
                throw new InvalidOperationException(
                    "The maximum allocation is too low for the number of holdings.");
            }

            double[] weights = new double[n];
            for (int i = 0; i < n; i++)
            {
                weights[i] = Math.Max(min, Math.Min(max, raw[i]));
            }

            for (int pass = 0; pass < 200; pass++)
            {
                double sum = 0;
                for (int i = 0; i < n; i++) sum += weights[i];
                if (Math.Abs(sum - 1.0) <= 0.000000000001)
                {
                    break;
                }

                if (sum < 1.0)
                {
                    double deficit = 1.0 - sum;
                    double capacity = 0;
                    for (int i = 0; i < n; i++)
                    {
                        capacity += Math.Max(0, max - weights[i]);
                    }
                    if (capacity <= WeightTolerance)
                    {
                        break;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        double room = Math.Max(0, max - weights[i]);
                        if (room > 0)
                        {
                            weights[i] += deficit * (room / capacity);
                            if (weights[i] > max) weights[i] = max;
                        }
                    }
                }
                else
                {
                    double excess = sum - 1.0;
                    double capacity = 0;
                    for (int i = 0; i < n; i++)
                    {
                        capacity += Math.Max(0, weights[i] - min);
                    }
                    if (capacity <= WeightTolerance)
                    {
                        break;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        double room = Math.Max(0, weights[i] - min);
                        if (room > 0)
                        {
                            weights[i] -= excess * (room / capacity);
                            if (weights[i] < min) weights[i] = min;
                        }
                    }
                }
            }

            double finalSum = 0;
            for (int i = 0; i < n; i++) finalSum += weights[i];
            double residual = 1.0 - finalSum;
            if (Math.Abs(residual) > 0.000000000001)
            {
                for (int i = 0; i < n && Math.Abs(residual) > 0.000000000001; i++)
                {
                    if (residual > 0 && weights[i] < max - WeightTolerance)
                    {
                        double amount = Math.Min(residual, max - weights[i]);
                        weights[i] += amount;
                        residual -= amount;
                    }
                    else if (residual < 0 && weights[i] > min + WeightTolerance)
                    {
                        double amount = Math.Min(-residual, weights[i] - min);
                        weights[i] -= amount;
                        residual += amount;
                    }
                }
            }

            return weights;
        }

        private static string WeightKey(double[] weights)
        {
            return string.Join("|", weights.Select(w => Math.Round(w, 7).ToString("0.0000000",
                System.Globalization.CultureInfo.InvariantCulture)).ToArray());
        }

        private class Candidate
        {
            public double[] Weights;
            public OptimizationScore Score;

            public Candidate(double[] weights, OptimizationScore score)
            {
                Weights = weights;
                Score = score;
            }
        }

        private class Evaluator
        {
            private readonly OptimizationDataset _dataset;
            private readonly OptimizationOptions _options;
            private readonly IProgress<int> _progress;

            public int Evaluations { get; private set; }

            public Evaluator(OptimizationDataset dataset, OptimizationOptions options, IProgress<int> progress)
            {
                _dataset = dataset;
                _options = options;
                _progress = progress;
            }

            public Candidate Candidate(double[] weights)
            {
                Evaluations++;
                if ((Evaluations & 127) == 0)
                {
                    _options.CancellationToken.ThrowIfCancellationRequested();
                }
                if (_progress != null && Evaluations % 1000 == 0)
                {
                    _progress.Report(Evaluations);
                }

                OptimizationScore score = Evaluate(_dataset, weights, _options.Frequency, _options.Objective);
                return new Candidate(weights, score);
            }
        }
    }
}
