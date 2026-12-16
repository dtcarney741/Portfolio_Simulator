using System;
using System.Collections.Generic;

namespace PortfolioBacktester
{
    public class Holding
    {
        public string Ticker { get; set; }
        public double Weight { get; set; }

        public Holding()
        {
            Ticker = "";
        }

        public Holding(string ticker, double weight)
        {
            Ticker = ticker;
            Weight = weight;
        }

        public Holding Clone()
        {
            return new Holding(Ticker, Weight);
        }
    }

    public class Portfolio
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public List<Holding> Holdings { get; set; }

        public Portfolio()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "New portfolio";
            Holdings = new List<Holding>();
        }

        public Portfolio(string name)
            : this()
        {
            Name = name;
        }

        public Portfolio Clone()
        {
            Portfolio copy = new Portfolio();
            copy.Id = Id;
            copy.Name = Name;
            copy.Holdings = new List<Holding>();
            foreach (Holding h in Holdings)
            {
                copy.Holdings.Add(h.Clone());
            }
            return copy;
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public class Scenario
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }

        public Scenario()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "New scenario";
            End = DateTime.Today;
            Start = End.AddYears(-1);
        }

        public Scenario(string name, DateTime start, DateTime end)
            : this()
        {
            Name = name;
            Start = start.Date;
            End = end.Date;
        }

        public override string ToString()
        {
            return Name + "  (" + Start.ToString("MMM d, yyyy") + " - " + End.ToString("MMM d, yyyy") + ")";
        }
    }

    public class AppData
    {
        public int Version { get; set; }
        public List<Portfolio> Portfolios { get; set; }
        public List<Scenario> Scenarios { get; set; }
        public string LastScenarioId { get; set; }
        public string Rebalance { get; set; }

        public AppData()
        {
            Version = 1;
            Portfolios = new List<Portfolio>();
            Scenarios = new List<Scenario>();
            LastScenarioId = "";
            Rebalance = "Monthly";
        }
    }

    /// <summary>
    /// Daily adjusted closes for one ticker. Prices are read-only from the outside:
    /// add them with <see cref="SetPrice"/> so the sorted date/value snapshot used
    /// for binary-search lookups stays in sync.
    /// </summary>
    public class PriceSeries
    {
        private readonly SortedDictionary<DateTime, double> _prices;
        private DateTime[] _dates;
        private double[] _values;

        public string Ticker { get; set; }
        public string Name { get; set; }
        public DateTime FetchedAt { get; set; }
        public bool FromStaleCache { get; set; }

        public PriceSeries()
        {
            Ticker = "";
            Name = "";
            _prices = new SortedDictionary<DateTime, double>();
        }

        public IReadOnlyDictionary<DateTime, double> Prices
        {
            get { return _prices; }
        }

        public int Count
        {
            get { return _prices.Count; }
        }

        /// <summary>Sorted trading dates, cached and rebuilt after each SetPrice.</summary>
        public DateTime[] Dates
        {
            get
            {
                EnsureSnapshot();
                return _dates;
            }
        }

        /// <summary>Prices aligned with <see cref="Dates"/>.</summary>
        public double[] Values
        {
            get
            {
                EnsureSnapshot();
                return _values;
            }
        }

        public void SetPrice(DateTime date, double price)
        {
            _prices[date] = price;
            _dates = null;
            _values = null;
        }

        public DateTime FirstDate
        {
            get
            {
                EnsureSnapshot();
                return _dates.Length > 0 ? _dates[0] : DateTime.MinValue;
            }
        }

        public DateTime LastDate
        {
            get
            {
                EnsureSnapshot();
                return _dates.Length > 0 ? _dates[_dates.Length - 1] : DateTime.MinValue;
            }
        }

        /// <summary>Index of the last date at or before <paramref name="date"/>, or -1.</summary>
        public int IndexOfDateAtOrBefore(DateTime date)
        {
            EnsureSnapshot();
            int low = 0;
            int high = _dates.Length - 1;
            int found = -1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                if (_dates[middle] <= date)
                {
                    found = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }
            return found;
        }

        /// <summary>Index of the first date at or after <paramref name="date"/>, or -1.</summary>
        public int IndexOfDateAtOrAfter(DateTime date)
        {
            EnsureSnapshot();
            int low = 0;
            int high = _dates.Length - 1;
            int found = -1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                if (_dates[middle] >= date)
                {
                    found = middle;
                    high = middle - 1;
                }
                else
                {
                    low = middle + 1;
                }
            }
            return found;
        }

        public bool TryGetPriceAtOrBefore(DateTime date, out double price)
        {
            int index = IndexOfDateAtOrBefore(date);
            if (index < 0)
            {
                price = 0;
                return false;
            }
            price = _values[index];
            return price > 0;
        }

        public bool TryGetFirstDateOnOrAfter(DateTime date, out DateTime found)
        {
            int index = IndexOfDateAtOrAfter(date);
            if (index >= 0)
            {
                found = _dates[index];
                return true;
            }
            found = DateTime.MinValue;
            return false;
        }

        public bool TryGetLastDateOnOrBefore(DateTime date, out DateTime found)
        {
            int index = IndexOfDateAtOrBefore(date);
            if (index >= 0)
            {
                found = _dates[index];
                return true;
            }
            found = DateTime.MinValue;
            return false;
        }

        private void EnsureSnapshot()
        {
            if (_dates != null)
            {
                return;
            }

            DateTime[] dates = new DateTime[_prices.Count];
            double[] values = new double[_prices.Count];
            int index = 0;
            foreach (KeyValuePair<DateTime, double> pair in _prices)
            {
                dates[index] = pair.Key;
                values[index] = pair.Value;
                index++;
            }

            _values = values;
            _dates = dates;
        }
    }

    public class ResultPoint
    {
        public DateTime Date { get; set; }
        public double Index { get; set; }

        public ResultPoint(DateTime date, double index)
        {
            Date = date;
            Index = index;
        }
    }

    public class PortfolioResult
    {
        public Portfolio Portfolio { get; set; }
        public string Error { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public int TradingDays { get; set; }
        public double TotalReturn { get; set; }
        public double Cagr { get; set; }
        public double Volatility { get; set; }
        public double MaxDrawdown { get; set; }
        public double Sharpe { get; set; }
        public List<ResultPoint> Points { get; set; }

        public PortfolioResult()
        {
            Points = new List<ResultPoint>();
            Error = "";
        }

        public bool IsValid
        {
            get { return Error.Length == 0 && Points.Count > 0; }
        }
    }

    public enum RebalanceFrequency
    {
        Daily,
        Monthly,
        Quarterly,
        Annually,
        BuyAndHold
    }
}
