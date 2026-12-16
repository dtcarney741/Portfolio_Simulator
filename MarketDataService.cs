using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PortfolioBacktester
{
    public class MarketDataService
    {
        private readonly string _cacheFolder;
        private readonly Dictionary<string, PriceSeries> _memoryCache;
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(12);
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public MarketDataService(string cacheFolder)
        {
            _cacheFolder = cacheFolder;
            _memoryCache = new Dictionary<string, PriceSeries>(StringComparer.OrdinalIgnoreCase);
        }

        public async Task<PriceSeries> GetSeriesAsync(string ticker, bool forceRefresh)
        {
            string symbol = (ticker ?? "").Trim().ToUpperInvariant();
            if (symbol.Length == 0)
            {
                throw new ArgumentException("Ticker symbol is empty.");
            }

            PriceSeries memory;
            if (!forceRefresh && _memoryCache.TryGetValue(symbol, out memory))
            {
                if (DateTime.UtcNow - memory.FetchedAt < CacheLifetime)
                {
                    return memory;
                }
            }

            PriceSeries cached = TryReadCache(symbol);
            if (!forceRefresh && cached != null && DateTime.UtcNow - cached.FetchedAt < CacheLifetime)
            {
                _memoryCache[symbol] = cached;
                return cached;
            }

            string fetchError = "";
            try
            {
                PriceSeries fresh = await DownloadAsync(symbol);
                WriteCache(fresh);
                _memoryCache[symbol] = fresh;
                return fresh;
            }
            catch (Exception ex)
            {
                fetchError = ex.Message;
            }

            if (cached != null)
            {
                cached.FromStaleCache = true;
                _memoryCache[symbol] = cached;
                return cached;
            }

            throw new InvalidOperationException("Could not load " + symbol + ". " + fetchError);
        }

        private async Task<PriceSeries> DownloadAsync(string symbol)
        {
            string[] hosts = new string[]
            {
                "query1.finance.yahoo.com",
                "query2.finance.yahoo.com"
            };

            Exception lastError = null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                string host = hosts[attempt % hosts.Length];
                long end = (long)(DateTime.UtcNow.AddDays(2) - Epoch).TotalSeconds;
                string url = "https://" + host + "/v8/finance/chart/" +
                    Uri.EscapeDataString(symbol) +
                    "?period1=0&period2=" + end.ToString(CultureInfo.InvariantCulture) +
                    "&interval=1d&events=div%2Csplits&includeAdjustedClose=true";

                bool retry = false;
                try
                {
                    string json = await Task.Factory.StartNew(
                        delegate { return DownloadString(url); },
                        TaskCreationOptions.LongRunning);

                    return ParseResponse(symbol, json);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    retry = IsRetryable(ex) && attempt < 3;
                }

                if (!retry)
                {
                    break;
                }
                await Task.Delay(700 * (attempt + 1));
            }

            string message = lastError == null ? "Unknown network error." : FriendlyError(lastError);
            throw new InvalidOperationException(message, lastError);
        }

        private static string DownloadString(string url)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
                "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
            request.Accept = "application/json,text/plain,*/*";
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.Timeout = 20000;
            request.ReadWriteTimeout = 30000;
            request.KeepAlive = false;

            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }

        private static bool IsRetryable(Exception ex)
        {
            WebException web = ex as WebException;
            if (web == null)
            {
                return true;
            }
            HttpWebResponse response = web.Response as HttpWebResponse;
            if (response == null)
            {
                return true;
            }
            int code = (int)response.StatusCode;
            return code == 429 || code >= 500;
        }

        private static string FriendlyError(Exception ex)
        {
            WebException web = ex as WebException;
            if (web != null)
            {
                HttpWebResponse response = web.Response as HttpWebResponse;
                if (response != null)
                {
                    if ((int)response.StatusCode == 404)
                    {
                        return "The ticker was not found.";
                    }
                    if ((int)response.StatusCode == 429)
                    {
                        return "Yahoo Finance is rate-limiting requests. Wait a minute and try again.";
                    }
                    if ((int)response.StatusCode == 401 || (int)response.StatusCode == 403)
                    {
                        return "Yahoo Finance refused the request.";
                    }
                }
                if (web.Status == WebExceptionStatus.Timeout)
                {
                    return "The request timed out.";
                }
            }

            string text = ex.Message;
            if (text.Length > 220)
            {
                text = text.Substring(0, 220);
            }
            return text;
        }

        private static PriceSeries ParseResponse(string symbol, string json)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root =
                serializer.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null)
            {
                throw new InvalidOperationException("Yahoo Finance returned an unreadable response.");
            }

            object chartObject;
            if (!root.TryGetValue("chart", out chartObject) || chartObject == null)
            {
                throw new InvalidOperationException("Yahoo Finance returned no chart data.");
            }

            Dictionary<string, object> chart = chartObject as Dictionary<string, object>;
            if (chart == null)
            {
                throw new InvalidOperationException("Yahoo Finance returned no chart data.");
            }

            object errorObject;
            if (chart.TryGetValue("error", out errorObject) && errorObject != null)
            {
                Dictionary<string, object> error = errorObject as Dictionary<string, object>;
                if (error != null)
                {
                    string description = GetString(error, "description");
                    if (description.Length > 0)
                    {
                        throw new InvalidOperationException(description);
                    }
                }
            }

            object[] results = chart.ContainsKey("result")
                ? chart["result"] as object[]
                : null;
            if (results == null || results.Length == 0 || results[0] == null)
            {
                throw new InvalidOperationException("No price history was returned for this ticker.");
            }

            Dictionary<string, object> result = results[0] as Dictionary<string, object>;
            if (result == null)
            {
                throw new InvalidOperationException("No price history was returned for this ticker.");
            }

            PriceSeries series = new PriceSeries();
            series.Ticker = symbol;
            series.FetchedAt = DateTime.UtcNow;
            series.Name = symbol;

            Dictionary<string, object> meta = result.ContainsKey("meta")
                ? result["meta"] as Dictionary<string, object>
                : null;
            if (meta != null)
            {
                string name = GetString(meta, "longName");
                if (name.Length == 0)
                {
                    name = GetString(meta, "shortName");
                }
                if (name.Length > 0)
                {
                    series.Name = name;
                }
            }

            object[] timestamps = result.ContainsKey("timestamp")
                ? result["timestamp"] as object[]
                : null;
            if (timestamps == null || timestamps.Length == 0)
            {
                throw new InvalidOperationException("No daily prices were returned for this ticker.");
            }

            double[] prices = GetPriceArray(result);
            if (prices == null || prices.Length != timestamps.Length)
            {
                throw new InvalidOperationException("The price history was incomplete.");
            }

            for (int i = 0; i < timestamps.Length; i++)
            {
                double price = prices[i];
                if (price <= 0 || double.IsNaN(price) || double.IsInfinity(price))
                {
                    continue;
                }

                long seconds = Convert.ToInt64(timestamps[i], CultureInfo.InvariantCulture);
                DateTime date = Epoch.AddSeconds(seconds).Date;
                series.SetPrice(date, price);
            }

            if (series.Count == 0)
            {
                throw new InvalidOperationException("No usable daily prices were returned for this ticker.");
            }

            return series;
        }

        private static double[] GetPriceArray(Dictionary<string, object> result)
        {
            object indicatorsObject;
            if (!result.TryGetValue("indicators", out indicatorsObject))
            {
                return null;
            }
            Dictionary<string, object> indicators = indicatorsObject as Dictionary<string, object>;
            if (indicators == null)
            {
                return null;
            }

            double[] adjusted = ReadNestedPriceArray(indicators, "adjclose", "adjclose");
            if (adjusted != null)
            {
                return adjusted;
            }

            return ReadNestedPriceArray(indicators, "quote", "close");
        }

        private static double[] ReadNestedPriceArray(
            Dictionary<string, object> indicators,
            string groupName,
            string valueName)
        {
            object groupObject;
            if (!indicators.TryGetValue(groupName, out groupObject))
            {
                return null;
            }
            object[] groups = groupObject as object[];
            if (groups == null || groups.Length == 0 || groups[0] == null)
            {
                return null;
            }
            Dictionary<string, object> group = groups[0] as Dictionary<string, object>;
            if (group == null)
            {
                return null;
            }
            object valuesObject;
            if (!group.TryGetValue(valueName, out valuesObject))
            {
                return null;
            }
            object[] values = valuesObject as object[];
            if (values == null)
            {
                return null;
            }

            double[] parsed = new double[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == null)
                {
                    parsed[i] = double.NaN;
                }
                else
                {
                    parsed[i] = Convert.ToDouble(values[i], CultureInfo.InvariantCulture);
                }
            }
            return parsed;
        }

        private static string GetString(Dictionary<string, object> dictionary, string key)
        {
            object value;
            if (dictionary.TryGetValue(key, out value) && value != null)
            {
                return value.ToString();
            }
            return "";
        }

        private PriceSeries TryReadCache(string symbol)
        {
            string path = CachePath(symbol);
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                if (lines.Length < 3 || !lines[0].StartsWith("PortfolioBacktesterPriceCache"))
                {
                    return null;
                }

                long ticks;
                if (!long.TryParse(lines[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks))
                {
                    return null;
                }

                PriceSeries series = new PriceSeries();
                series.Ticker = symbol;
                series.Name = lines[2].Length == 0 ? symbol : lines[2];
                series.FetchedAt = new DateTime(ticks, DateTimeKind.Utc);

                for (int i = 3; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.Length == 0)
                    {
                        continue;
                    }
                    string[] parts = line.Split('\t');
                    if (parts.Length != 2)
                    {
                        continue;
                    }
                    DateTime date;
                    double price;
                    if (DateTime.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out date) &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out price) &&
                        price > 0)
                    {
                        series.SetPrice(date, price);
                    }
                }

                return series.Count > 0 ? series : null;
            }
            catch
            {
                return null;
            }
        }

        private void WriteCache(PriceSeries series)
        {
            try
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("PortfolioBacktesterPriceCache v1");
                builder.AppendLine(series.FetchedAt.Ticks.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine(series.Name.Replace("\r", " ").Replace("\n", " "));

                foreach (KeyValuePair<DateTime, double> pair in series.Prices)
                {
                    builder.Append(pair.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    builder.Append('\t');
                    builder.AppendLine(pair.Value.ToString("R", CultureInfo.InvariantCulture));
                }

                string path = CachePath(series.Ticker);
                string temp = path + ".tmp";
                File.WriteAllText(temp, builder.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(temp, path);
            }
            catch
            {
                // A cache failure must not break the backtest.
            }
        }

        private string CachePath(string symbol)
        {
            StringBuilder safe = new StringBuilder();
            foreach (char c in symbol)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.')
                {
                    safe.Append(c);
                }
                else
                {
                    safe.Append('_');
                }
            }
            return Path.Combine(_cacheFolder, safe.ToString() + ".txt");
        }
    }
}
