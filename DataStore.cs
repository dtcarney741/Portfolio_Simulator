using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PortfolioBacktester
{
    public class DataStore
    {
        public string DataFolder { get; private set; }
        public string DataFile { get; private set; }
        public string CacheFolder { get; private set; }

        public DataStore()
        {
            string overrideFolder = Environment.GetEnvironmentVariable("PORTFOLIO_BACKTESTER_DATA");
            DataFolder = !string.IsNullOrWhiteSpace(overrideFolder)
                ? overrideFolder
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "PortfolioBacktester");
            DataFile = Path.Combine(DataFolder, "data.json");
            CacheFolder = Path.Combine(DataFolder, "cache");

            if (!Directory.Exists(DataFolder))
            {
                Directory.CreateDirectory(DataFolder);
            }
            if (!Directory.Exists(CacheFolder))
            {
                Directory.CreateDirectory(CacheFolder);
            }
        }

        public AppData Load()
        {
            if (!File.Exists(DataFile))
            {
                AppData fresh = CreateDefaults();
                Save(fresh);
                return fresh;
            }

            try
            {
                string json = File.ReadAllText(DataFile, Encoding.UTF8);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                AppData data = serializer.Deserialize<AppData>(json);

                if (data == null)
                {
                    throw new InvalidDataException("The data file is empty.");
                }
                if (data.Portfolios == null)
                {
                    data.Portfolios = new List<Portfolio>();
                }
                if (data.Scenarios == null)
                {
                    data.Scenarios = new List<Scenario>();
                }
                if (data.Rebalance == null)
                {
                    data.Rebalance = "Monthly";
                }

                foreach (Portfolio p in data.Portfolios)
                {
                    if (p.Holdings == null)
                    {
                        p.Holdings = new List<Holding>();
                    }
                    if (p.Id == null || p.Id.Length == 0)
                    {
                        p.Id = Guid.NewGuid().ToString("N");
                    }
                }
                foreach (Scenario s in data.Scenarios)
                {
                    if (s.Id == null || s.Id.Length == 0)
                    {
                        s.Id = Guid.NewGuid().ToString("N");
                    }
                }
                return data;
            }
            catch (Exception ex)
            {
                string backup = DataFile + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                try
                {
                    File.Copy(DataFile, backup, true);
                }
                catch
                {
                }

                MessageBox.Show(
                    "Your saved portfolios could not be loaded, so the app started with the sample data.\n\n" +
                    "A backup of the old file was kept at:\n" + backup +
                    "\n\nDetails: " + ex.Message,
                    "Portfolio Backtester",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                AppData fresh = CreateDefaults();
                Save(fresh);
                return fresh;
            }
        }

        public void Save(AppData data)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            string json = serializer.Serialize(data);

            string temp = DataFile + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));

            if (File.Exists(DataFile))
            {
                string backup = DataFile + ".bak";
                try
                {
                    File.Replace(temp, DataFile, backup, true);
                }
                catch
                {
                    File.Copy(temp, DataFile, true);
                    File.Delete(temp);
                }
            }
            else
            {
                File.Move(temp, DataFile);
            }
        }

        public static AppData CreateDefaults()
        {
            AppData data = new AppData();

            Portfolio sixtyForty = new Portfolio("Classic 60/40");
            sixtyForty.Holdings.Add(new Holding("SPY", 60));
            sixtyForty.Holdings.Add(new Holding("BND", 40));
            data.Portfolios.Add(sixtyForty);

            Portfolio growth = new Portfolio("US Growth");
            growth.Holdings.Add(new Holding("QQQ", 60));
            growth.Holdings.Add(new Holding("AAPL", 20));
            growth.Holdings.Add(new Holding("MSFT", 20));
            data.Portfolios.Add(growth);

            DateTime today = DateTime.Today;
            data.Scenarios.Add(new Scenario("Year to date", new DateTime(today.Year, 1, 1), today));
            data.Scenarios.Add(new Scenario("Past 1 year", today.AddYears(-1), today));
            data.Scenarios.Add(new Scenario("Past 3 years", today.AddYears(-3), today));
            data.Scenarios.Add(new Scenario("Past 5 years", today.AddYears(-5), today));
            data.Scenarios.Add(new Scenario("Past 10 years", today.AddYears(-10), today));

            data.LastScenarioId = data.Scenarios[2].Id;
            data.Rebalance = "Monthly";
            return data;
        }
    }
}
