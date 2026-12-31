using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;
using MineReports;
using System.Text;
using System.Text.RegularExpressions;
using static System.Text.RegularExpressions.Regex;

var ctaDataPath = "TestData/keto-cta-quant-and-semi-quant.csv";
var ctaQangioPath = "TestData/keto-cta-qangio.csv";
var goldMiner = new GoldMiner(ctaDataPath, ctaQangioPath);
var miner = new MineRegressionsWithGold(goldMiner);

if (OffsetReportConsole.TryRunProcess(goldMiner, args, out var profileExit))
{
    Environment.ExitCode = profileExit;
    return;
}

RegressionNamesProcessor? nameProcessor = null;
GoldDustProcessor? dustProcessor = null;

void StartMining()
{
    if (nameProcessor is not null)
    {
        Console.WriteLine("Mining is already running.");
        return;
    }

    nameProcessor = new RegressionNamesProcessor(goldMiner, goldMiner.RegressionNameQueue);
    dustProcessor = new GoldDustProcessor(goldMiner, goldMiner.DustQueue);
    goldMiner.ActiveRun ??= new DataMiner.Store.MiningRun(
        goldMiner,
        new DataMiner.Store.MemoryResultStore(),
        purpose: null,
        app: "console",
        saved: false);
    Console.WriteLine("Mining started.");
}

void StopMining()
{
    if (nameProcessor is null || dustProcessor is null)
    {
        Console.WriteLine("Mining is already stopped. Type 'start' to resume.");
        return;
    }

    Console.WriteLine($"Total Regressions: {goldMiner.DustDictionary.Count} Queued Names: {goldMiner.RegressionNameQueue.Count} Queued Dusts: {goldMiner.DustQueue.Count}");
    nameProcessor.Stop();
    dustProcessor.Stop();
    goldMiner.ActiveRun?.Finish();
    goldMiner.ActiveRun = null;
    nameProcessor = null;
    dustProcessor = null;
    Console.WriteLine("Mining stopped. Type 'start' to resume.");
}

StartMining();

#region Chart Specific Regression

void DustsToCvs(IEnumerable<Dust> dust)
{
    foreach (var dust1 in dust)
    {
        var target = dust1.Regression;
        var parts = Split(dust1.RegressionName, @"\s+vs.\s*");
        if (parts.Length < 2) continue; // Handle invalid titles
        var regressor = parts[1];
        var dependent = parts[0];
        var ids = dust1.Regression.IdPoints.ToArray();

        string metadata;
        if (dust1.RegToken is RankKind.RankA or RankKind.RankD
            && dust1.DepToken is not (RankKind.RankA or RankKind.RankD))
        {
            metadata = MetaDataY(target);
        }
        else if (dust1.DepToken is RankKind.RankA or RankKind.RankD)
        {
            metadata = MetaDataX(target);
        }
        else
        {
            metadata = MetaDataX(target);
        }

        Console.WriteLine($"\n-,-,{dust1.RegressionName} - {dust1.SetName}" +
                          $"\n-,-," + metadata);

        Console.WriteLine($"Id, {regressor}, {dependent}");
        var n = 0;
        foreach (var point in target.DataPoints)
        {
            Console.WriteLine($"{ids[n++]}, {point.x}, {point.y}");
        }
    }
}

string MetaDataX(RegressionPvalue regr)
{
    var moe = regr.MarginOfError();
    return $"MeanX: {moe.Mean:F4} moeX: {moe.MarginOfError:F4} StdDevX: {regr.StdDevX:F4} Slope: {regr.Slope:F4} StdErr: {regr.ConfidenceIntervalPlus().StandardError:F4} p-value: {regr.PValue:F6} N={regr.N}";
}

string MetaDataY(RegressionPvalue regr)
{
    var moe = regr.MarginOfError(true);
    return $"MeanY: {moe.Mean:F4} moeY: {moe.MarginOfError:F4} StdDevY: {regr.StdDevY:F4} Slope: {regr.Slope:F4} StdErr: {regr.ConfidenceIntervalPlus().StandardError:F4} p-value: {regr.PValue:F6} N={regr.N}";
}

#endregion

var vsPattern = @"^.+\s+vs\.?\s+.+$";

// Wait for user input before closing the console window
Console.WriteLine("\nPress Enter to exit or type a Chart Title to view its regression data (e.g., 'Cac0 vs. Cac1'):");

// Preload a small set
//miner.AddRange(goldMiner.RootAllSetMatrix());
var regressionList = new DustRegressionList(RegressionReport.PValue);

while (true)
{
    Console.Write("> ");
    var command = Console.ReadLine()?.Trim();
    if (string.IsNullOrEmpty(command)) continue;

    // Check for exit commands
    if (IsMatch(command, @"^(exit|quit|end|q)$", RegexOptions.IgnoreCase))
        break;

    if (string.IsNullOrWhiteSpace(command)) continue;

    if (IsMatch(command, @"^title\s?", RegexOptions.IgnoreCase))
    {
        // parse filters and limit
        var result = new CommandParser("title").Parse(command);

        // Regression names
        var names =
            new Dictionary<string, (string title, int n, double sumPvalue, double minPvalue, RankKind depToken, RankKind regToken)>();

        // load dust strings
        foreach (var dust in goldMiner.DustDictionary.Values)
        {
            var key = dust.RegressionName.ToLower();
            if (names.ContainsKey(key))
            {
                var pv = double.IsNaN(dust.PValue)
                    ? 1
                    : dust.PValue;

                var rec = names[key];
                rec.n += 1;
                rec.minPvalue = double.Min(rec.minPvalue, pv);
                rec.sumPvalue += Math.Abs(pv - 1) < 0.999999 ? 0 : pv;
                names[key] = rec;
            }
            else
            {
                var pValue = double.IsNaN(dust.PValue) ? 1 : dust.PValue;
                names.Add(key, (dust.RegressionName, 1, pValue, pValue, dust.DepToken, dust.RegToken));
            }
        }

        var uniqueName = 0;
        var reportBuffer = new List<string>();

        foreach (var item in names.Values.OrderByDescending(l => l.minPvalue))
        {
            if (result.SearchTerms.Length == 0 && result is { DependentToken: RankKind.None, RegressionToken: RankKind.None }
                || PassesFilters(item.title, result.SearchTerms)
                && FilterTokens(item.depToken, item.regToken, result.DependentToken, result.RegressionToken))
            {
                var sb = new StringBuilder();
                sb.Append($"{item.title}".PadRight(47));
                sb.Append($"{item.depToken} vs {item.regToken}".PadRight(24));
                sb.Append($"{item.sumPvalue / item.n:F4}".PadRight(14));
                sb.Append($"{item.minPvalue:F6}".PadRight(14));
                reportBuffer.Add(sb.ToString());

                uniqueName++;
            }

            continue;

            bool PassesFilters(string thisTitle, string[]? findMe)
            {
                var isPass = true;

                if (findMe != null)
                    foreach (var token in findMe)
                        if (!thisTitle.Contains(token, StringComparison.OrdinalIgnoreCase))
                            isPass = false;

                return isPass;
            }
            bool FilterTokens(RankKind itemDepToken, RankKind itemRegToken, RankKind depToken, RankKind regToken)
            {
                return (depToken == RankKind.None || itemDepToken == depToken)
                       && (regToken == RankKind.None || itemRegToken == regToken);
            }
        }

        Console.WriteLine("regression".PadRight(47) +
                          "token".PadRight(24) +
                          "avg p-value".PadRight(14) +
                          "min p-value".PadRight(14)
        );
        var count = 0;
        foreach (var row in reportBuffer)
        {
            count++;
            if (reportBuffer.Count < count + result.Limit)
                Console.WriteLine(row);
        }

        Console.WriteLine(result.ToString());
        Console.WriteLine($"Unique regression names:{uniqueName}");
    }
    else if (IsMatch(command, @"^Ele\w+ (\d{1,3}|\w*)", RegexOptions.IgnoreCase))
    {
        Match match = Regex.Match(command, @"^Ele\w+ (\d{1,3}|\w*)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            List<LeafSetName> leafSets = [];

            //Element Id ?
            var isElementId = int.TryParse(match.Groups[1].Value, out int elementId);
            if (!isElementId)
            {
                // Or phenotype/leafSet name

                var inst = match.Groups[1].Value.ToLower();

                // Scan decorations for set names
                foreach (var item in Enum.GetNames(typeof(LeafSetName)))
                {
                    if (inst.Contains(item.ToLower()))
                    {
                        if (Enum.TryParse(item, true, out LeafSetName result))
                            leafSets.Add(result);

                        break;
                    }
                }
            }

            IEnumerable<Subject> elements;
            if (match.Groups[1].Value.Contains("ang"))
            {
                elements = goldMiner.Elements.Where(e => !double.IsNaN(e.Get("Qangio", 1) - e.Get("Qangio", 0))).OrderBy(e => e.MemberSet);
            }
            else
            {
                // Id lookup includes Ignore rows so a discarded record can still
                // be inspected. Leaf listing uses AllSubjects so Ignore is visible
                // without putting those rows into Omega or any regression set.
                elements = isElementId
                    ? goldMiner.AllSubjects.Where(e => e.Id.Equals(elementId.ToString()))
                    : goldMiner.AllSubjects.Where(e => e.MemberSet.Equals(leafSets.FirstOrDefault()));
            }

            var elem = elements as Subject[] ?? elements.ToArray();
            if (elem.Any())
            {
                foreach (var item in elem)
                    Console.WriteLine(item + "\n");
            }
            else
            {
                var msg = isElementId
                    ? $"Element with ID {elementId} not found."
                    : $"Only leaf sets 'zeta', 'gamma', 'theta', 'eta', 'ignore' can be requested here. Plus QAngino, for temporarily testing.";
                Console.WriteLine(msg);
            }
        }
    }
    else if (IsMatch(command, @"^mine", RegexOptions.IgnoreCase))
    {
        var result = new CommandParser("mine").Parse(command);

        if (!result.IsSuccess)
        {
            Console.WriteLine("Command dust syntax error; Try 'dust' 50 or 'dust Cac 30'");
        }
        else
        {
            if (miner.Success)
                Console.WriteLine("Woooa!  Cool yer jets there Haus, these regressions already are running.\n" +
                                  " If you want to start over type 'Clear' which will erase all computed data and clear the queues");

            miner.DredgeOperation();
            foreach (var line in regressionList.Build(
                         goldMiner.DustDictionary.Values, result.SearchTerms,
                         result.DependentToken, result.RegressionToken, result.SetNames,
                         result.Limit, true))
            {
                Console.WriteLine(line);
            }
            Console.WriteLine($"Total Regressions: {goldMiner.DustDictionary.Count} Queued Names: {goldMiner.RegressionNameQueue.Count} Queued Dusts: {goldMiner.DustQueue.Count}");
        }
    }
    else if (IsMatch(command, @"^clear*", RegexOptions.IgnoreCase))
    {
        goldMiner.Clear();
        miner.Clear();
    }
    else if (IsMatch(command, @"^matrix\s*", RegexOptions.IgnoreCase))
    {
        var result = new CommandParser("matrix").Parse(command);
        IEnumerable<string> newFilterTerms = [];

        if (result.SearchTerms is { Length: 0 })
            Console.WriteLine($"No matrix mining operations were requested, 'fitstudy', 'visit', 'Delta' 'cool' 'LnStudy' 'mono', 'mine', 'whycac', 'ncpvvscac'");

        // var myDusts = new List<Dust>();
        foreach (var filter in result.SearchTerms)
        {
            // get regression matrix list
            // Push matrix into GoldMiner regressionNameQueue
            // turn matrix into AuDust
            // Create a histogram or regression list report

            switch (filter.ToLower())
            {
                case "fitstudy":
                    miner.FitStudy()
                        .ToList()
                        .ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("fitstudy", StringComparison.OrdinalIgnoreCase));
                    break;

                case "ncpvvscac":
                    miner.PermutationsNcpvVsCac().ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("ncpvvscac", StringComparison.OrdinalIgnoreCase));
                    break;

                case "whycac":
                    miner.PermutationsNcpvVsCac().ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("whycac", StringComparison.OrdinalIgnoreCase));
                    break;

                case "visit":
                    miner.V1vsV0matrix()
                        .ToList()
                        .ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("visit", StringComparison.OrdinalIgnoreCase));
                    break;

                case "delta":
                    miner.RatioVsDelta()
                        .ToList()
                        .ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));

                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("ratiovsdelta", StringComparison.OrdinalIgnoreCase));
                    break;

                case "cool":
                    miner.CoolMatrix()
                        .ToList()
                        .ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("cool", StringComparison.OrdinalIgnoreCase));
                    break;

                case "lnstudy":
                    miner.LnStudy()
                        .ToList()
                        .ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("lnstudy", StringComparison.OrdinalIgnoreCase));
                    break;

                case "mono":
                    miner.ElemMono()
                        .ToList()
                        .ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
                    newFilterTerms = result.SearchTerms.Where(s => !s.Contains("mono", StringComparison.OrdinalIgnoreCase));
                    break;

                default:
                    newFilterTerms = result.SearchTerms;
                    break;
            }
        }

        if (goldMiner.DustDictionary.Count == 0)

            Console.WriteLine("No dust to report.");
        else
        {
            var report = regressionList.Build(
                goldMiner.DustDictionary.Values, newFilterTerms.ToArray(),
                result.DependentToken, result.RegressionToken,
                result.SetNames, result.Limit, true);

            if (report.Length < 2)
                Console.WriteLine(result);

            foreach (var row in report)
                Console.WriteLine(row);

            Console.WriteLine($"Total Regressions: {goldMiner.DustDictionary.Count} Queued Names: {goldMiner.RegressionNameQueue.Count} Queued Dusts: {goldMiner.DustQueue.Count}");
        }
    }
    else if (IsMatch(command, @"^keto", RegexOptions.IgnoreCase))
    {
        var result = new CommandParser("keto").Parse(command);

        if (result.SearchTerms is { Length: 0 })
            Console.WriteLine("Keto-CTA data report options: Extended, growth, HalfLife ");

        foreach (var filter in result.SearchTerms)
        {
            string[] reportRows = [];
            switch (filter.ToLower())
            {
                case "halflife":
                    reportRows = KetoCtaConsoleReports.HalfLife(goldMiner, result.SetNames);
                    break;

                case "growth":
                    reportRows = KetoCtaConsoleReports.PrintKetoCtaTd(goldMiner, result.SetNames);
                    break;
            }

            foreach (var row in reportRows)
                Console.WriteLine(row);
        }
    }
    else if (IsMatch(command, @"^dust", RegexOptions.IgnoreCase))
    {
        var result = new CommandParser("dust").Parse(command);

        foreach (var item in result.SearchTerms)
        {
            if (item.Contains("pvalue", StringComparison.InvariantCulture))
                regressionList = new DustRegressionList(RegressionReport.PValue);
            else if (item.Contains("conf", StringComparison.InvariantCulture))
                regressionList = new DustRegressionList(RegressionReport.ConfInterval);
        }

        if (!result.IsSuccess)
        {
            Console.WriteLine("Command dust syntax error; Dust Report options 'ConfInterval or pvalue' Try 'dust' 50 or 'dust Cac 30'");
        }
        else
        {
            foreach (var line in regressionList.Build(
                         goldMiner.DustDictionary.Values, result.SearchTerms,
                         result.DependentToken, result.RegressionToken, result.SetNames,
                         result.Limit, true))
            {
                Console.WriteLine(line);
            }
            Console.WriteLine($"Total Regressions: {goldMiner.DustDictionary.Count} Queued Names: {goldMiner.RegressionNameQueue.Count} Queued Dusts: {goldMiner.DustQueue.Count}");
        }
    }
    else if (IsMatch(command, @"^hist", RegexOptions.IgnoreCase))
    {
        var report = DustsPvalueHistogram.Build(goldMiner.DustDictionary.Values.ToArray());

        foreach (var line in report)
            Console.WriteLine(line);

        Console.WriteLine($"Total Regressions: {goldMiner.DustDictionary.Count} Queued Names: {goldMiner.RegressionNameQueue.Count} Queued Dusts: {goldMiner.DustQueue.Count}");

    }
    else if (IsMatch(command, @"^profile\b", RegexOptions.IgnoreCase))
    {
        try
        {
            Console.Write(OffsetReportConsole.RunCommand(goldMiner, command));
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
        {
            Console.WriteLine(ex.Message);
        }
    }
    else if (IsMatch(command, @"help", RegexOptions.IgnoreCase))
    {
        Console.WriteLine(
            "Possible Commands: 'independent vs. regressor', dust Search  1 (prints thousands of lines, ,01 = 10, mine takes a minite, matrix, " +
            "keto, clear, histogram, Element, start, stop, profile <set> [axis] [min] [max] -- <title>, q|exit|quit|end|help");
    }
    else if (IsMatch(command, @"^stop", RegexOptions.IgnoreCase))
    {
        StopMining();
    }
    else if (IsMatch(command, @"^start", RegexOptions.IgnoreCase))
    {
        var purpose = command.Length > 5 ? command[5..].Trim() : "";
        if (purpose.Length > 0)
        {
            if (nameProcessor is not null)
                StopMining();
            var storePath = Environment.GetEnvironmentVariable("KETO_CTA_STORE_PATH");
            if (string.IsNullOrWhiteSpace(storePath))
                storePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".keto-cta", "store");
            goldMiner.ActiveRun = new DataMiner.Store.MiningRun(
                goldMiner,
                new DataMiner.Store.JsonLinesResultStore(storePath),
                purpose,
                app: "console",
                saved: true);
            Console.WriteLine($"Saving this run to {storePath}");
        }

        StartMining();
    }

    // Explore the regression for a single regression title across sub-phenotypes Zeta, Gamma, Theta, Eta
    else if (IsMatch(command, vsPattern, RegexOptions.IgnoreCase))
    {
        // Parse for subset name, if none default to Queued Dusts: {goldMiner.DustQueue.Count}
        var tokens = Match(command, vsPattern, RegexOptions.IgnoreCase);
        string[] title = SplitTitleAndSet(command);

        if (!tokens.Success)
        {
            Console.WriteLine(
                $"Please submit regressions in the form of 'Dependent vs Regressor' for example 'Cac1 vs Cac0 - (Omega|Beta|Theta|...)'");
            continue;
        }

        IEnumerable<Dust> dusts;
        try
        {
            dusts = goldMiner.GoldDust(title[0]);
        }
        catch (Exception error)
        {
            Console.WriteLine($"Error generating regression for '{title[0]}': {error.Message}");
            throw;
        }

        dusts.ToList().ForEach(item => goldMiner.DustQueue.Enqueue(item));

        List<SetName> useSets = [];

        // User wants specific LMHR sub phenotype set

        var inst = title.Length > 1 ? title[1].ToLower() : string.Empty;
        var isAllPhenotypes = inst.Contains("all");

        // Scan decorations for set names
        foreach (var item in Enum.GetNames(typeof(SetName)))
        {
            if (inst != null && isAllPhenotypes | inst.Contains(item.ToLower()))
            {
                if (Enum.TryParse(item, true, out SetName result))
                    useSets.Add(result);
            }
        }

        // Look up existing chart
        if (dusts.Any())
        {
            foreach (var item in useSets)
                DustsToCvs(dusts.Where(d => d.SetName.Equals(item))); // ** Majic **

            foreach (var row in regressionList.Build(dusts.ToArray()))
                Console.WriteLine(row);

            Console.WriteLine("Enter another Chart Title or 'exit' to quit:");
        }
        else // create new dusts
        {
            Console.WriteLine("You have requested a regression I have no data definition for, or a possible timing conflict error on Regression-Dictionary? Try Again.");
        }
    }
}

static string[] SplitTitleAndSet(string command)
{
    var marker = command.LastIndexOf(" - ", StringComparison.Ordinal);
    if (marker < 0)
        return [command];

    var maybeSet = command[(marker + 3)..].Trim();
    if (Enum.GetNames<Keto_Cta.SetName>().Any(name => maybeSet.Contains(name, StringComparison.OrdinalIgnoreCase))
        || maybeSet.Contains("all", StringComparison.OrdinalIgnoreCase))
        return [command[..marker].Trim(), maybeSet];

    return [command];
}

