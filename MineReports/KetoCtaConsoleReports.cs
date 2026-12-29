using DataMiner;
using Keto_Cta;

namespace MineReports;

/// <summary>
/// Console tables that used to live on <see cref="GoldMiner"/>. Output is
/// unchanged; the methods moved so the miner is only a front door.
/// </summary>
public static class KetoCtaConsoleReports
{
    public static string[] PrintKetoCtaTd(GoldMiner miner, SetName[] setNames)
    {
        ArgumentNullException.ThrowIfNull(miner);

        var set = setNames.Length == 0 ? SetName.Omega : setNames[0];
        if (Array.IndexOf(SetRules.AnalysisSets, set) < 0)
            throw new KeyNotFoundException($"The given key '{set}' was not present in the dictionary.");
        var elements = miner.SetMembers(set);

        const string headerFormat = "{0,-4}{1,8}" +
                                    "{2,7:F0}{3,7:F0}{4,9:F4}" + // Cac0, Cac1, CacPred
                                    "{5,7:F0}{6,7:F0}{7,9:F4}" + // Cac0, Cac1, CacPred
                                    "{8,7:F4}{9,10:F4}{10,12:F4}" + // Ncpv0, Ncpv1, NcpvPred
                                    "{11,14:F3}{12,17:F3}{13,15:F3}{14,15:F3}"; // Td-Cac-years, Td-Tps-years, Td-Ncpv-years, Td-QAngio-yrs,
        const string rowFormat = headerFormat;

        var reportBuffer = new List<string>
        {
            string.Format(
                headerFormat,
                "Id",
                "Set",
                "Cac0",
                "Cac1",
                "CacPred",
                "Tps0",
                "Tps1",
                "TpsPred",
                "Ncpv0",
                "Ncpv1",
                "NcpvPred",
                "Td-Cac-years",
                "Td-Tps-years",
                "Td-Ncpv-years",
                "Td-QAngio-yrs")
        };

        foreach (var element in elements.OrderByDescending(e => TdOf(e, "Cac")))
        {
            reportBuffer.Add(string.Format(
                rowFormat,
                element.Id, // 0
                element.MemberSet,
                FormatNumber(element.Get("Cac", 0), 0),
                FormatNumber(element.Get("Cac", 1), 0),
                FormatNumber(PredictOf(element, "Cac"), 2), // 4

                FormatNumber(element.Get("Tps", 0), 0),
                FormatNumber(element.Get("Tps", 1), 0),
                FormatNumber(PredictOf(element, "Tps"), 2), // 7

                FormatNumber(element.Get("Ncpv", 0), 1),
                FormatNumber(element.Get("Ncpv", 1), 1),
                FormatNumber(PredictOf(element, "Ncpv"), 2), // 10

                FormatNumber(TdOf(element, "Cac").Td, 5),
                FormatNumber(TdOf(element, "Tps").Td, 5),
                FormatNumber(TdOf(element, "Ncpv").Td, 5),
                FormatNumber(TdOf(element, "Qangio").Td, 5) //14
            ));
        }

        return reportBuffer.ToArray();
    }

    public static string[] HalfLife(GoldMiner miner, SetName[] resultSetNames)
    {
        ArgumentNullException.ThrowIfNull(miner);

        // convert SetName into LeafSetName
        LeafSetName[] leafSetNames = resultSetNames.Select(setName => setName switch
            {
                SetName.Zeta => LeafSetName.Zeta,
                SetName.Gamma => LeafSetName.Gamma,
                SetName.Eta => LeafSetName.Eta,
                SetName.Theta => LeafSetName.Theta,
                _ => throw new ArgumentOutOfRangeException(nameof(resultSetNames), $"Unknown SetName: {setName}")
            })
            .ToArray();

        List<string> myData =
        [
            "Id,subSet,Cac 0,Cac 1,Tps 0,Tps 1,Ncpv 0,Ncpv 1"
        ];

        myData.AddRange(from element in miner.Elements
                        where IsSetNameMatch(element.MemberSet, leafSetNames)
                        select $"{element.Id},{element.MemberSet},{element.Get("Cac", 0)},{element.Get("Cac", 1)},{element.Get("Tps", 0)},{element.Get("Tps", 1)},{element.Get("Ncpv", 0)},{element.Get("Ncpv", 1)}");

        var Id = (from element in miner.Elements where IsSetNameMatch(element.MemberSet, leafSetNames) select element.Id)
            .ToList();

        var Cac0 = (from element in miner.Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Cac", 0)).ToList();
        var Cac1 = (from element in miner.Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Cac", 1)).ToList();
        var Tps0 = (from element in miner.Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Tps", 0)).ToList();
        var Tps1 = (from element in miner.Elements
                    where IsSetNameMatch(element.MemberSet, leafSetNames)
                    select element.Get("Tps", 1)).ToList();
        var Ncpv0 = (from element in miner.Elements
                     where IsSetNameMatch(element.MemberSet, leafSetNames)
                     select element.Get("Ncpv", 0)).ToList();
        var Ncpv1 = (from element in miner.Elements
                     where IsSetNameMatch(element.MemberSet, leafSetNames)
                     select element.Get("Ncpv", 1)).ToList();

        myData.AddRange(
        [
            "\n\n# Input dataset\ndata = {",
            "\t\"Id\": [" + string.Join(',', Id) + "],",
            "\t\"Cac0\": [" + string.Join(',', Cac0) + "],",
            "\t\"Cac1\": [" + string.Join(',', Cac1) + "],",
            "\t\"Tps0\": [" + string.Join(',', Tps0) + "],",
            "\t\"Tps1\": [" + string.Join(',', Tps1) + "],",
            "\t\"Ncpv0\": [" + string.Join(',', Ncpv0) + "],",
            "\t\"Ncpv1\": [" + string.Join(',', Ncpv1) + "]\n}"

        ]);

        return myData.ToArray();
    }

    private static (double Td, bool isInfinite) TdOf(Subject subject, string measure)
        => MathUtils.Td(subject.Get(measure, 0), subject.Get(measure, 1));

    private static double PredictOf(Subject subject, string measure)
        => MathUtils.DblPredict(TdOf(subject, measure), subject.Get(measure, 1), 1);

    private static string FormatNumber(double value, int precision)
    {
        if (double.IsNaN(value))
        {
            return "NaN".PadLeft(precision + 2); // +2 for decimal point and sign
        }

        if (double.IsInfinity(value))
        {
            return (value > 0 ? "Inf" : "-Inf").PadLeft(precision + 2);
        }

        return value.ToString($"F{precision}").PadLeft(precision + 2);
    }

    private static bool IsSetNameMatch(LeafSetName dustSetName, LeafSetName[] setNames)
    {
        return setNames.Length == 0 || setNames.Contains(dustSetName);
    }
}
