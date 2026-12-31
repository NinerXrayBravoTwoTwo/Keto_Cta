using MathNet.Numerics;

namespace DataMiner;

public class MineRegressionsWithGold(GoldMiner goldMiner)
{

    public void Clear()
    {
        Success = _doneDredgeOperation = _isRatioVsDelta = _isV1vsV0matrix = _isCool = _isLnStudy = _isFitStudy = false;
    }

    private bool _doneDredgeOperation = false;

    public bool Success { get; internal set; }
    public bool DredgeOperation()
    {
        if (_doneDredgeOperation)
            return false;

        _doneDredgeOperation = true;

        PermutationsNcpvVsCac().ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
        PermutationsRank(VisitAttributes, ElementAttributes).ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
        RatioVsDelta().ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
        V1vsV0matrix().ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
        CoolMatrix().ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
        PermutationsA(VisitAttributes, ElementAttributes).ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));
        PermutationsB(VisitAttributes, ElementAttributes).ToList().ForEach(item => goldMiner.RegressionNameQueue.Enqueue(item));

        Success = true;
        return true;
    }

    private bool _isPermutationsNcpvVsCac;
    public string[] PermutationsNcpvVsCac()
    {
        if (_isPermutationsNcpvVsCac)
            return [];

        _isPermutationsNcpvVsCac = true;

        string[] names =
        [
            "Ncpv0 vs. Cac0",
            "Ncpv1 vs. Cac1",
            "Ncpv1 - Ncpv0 vs. Cac1 - Cac0",
            "(Ncpv0 * Ncpv1) ^ 0.5 vs. (Cac0 * Cac1) ^ 0.5",
            "Ncpv0/Ncpv1 vs. Cac0/Cac1",
            "Td(Ncpv0, Ncpv1, 1) vs. Td(Cac0, Cac1, 1)",

            "Qangio0 vs. Cac0",
            "Qangio1 vs. Cac1",
            "Qangio1 - Qangio0 vs. Cac1 - Cac0",
            "(Qangio0 * Qangio1) ^ 0.5 vs. (Cac0 * Cac1) ^ 0.5",
            "Qangio1/Qangio0 vs. Cac1/Cac0",
            "Td(Qangio0, Qangio1, 1) vs. Td(Cac0, Cac1, 1)",
        ];

        return names.ToArray();
    }

    public static string[] RawMeasures { get; } =
        ["Tps", "Cac", "Ncpv", "Tcpv", "Pav", "Qangio"];

    public static string[] VisitAttributes { get; } = BuildVisitAttributes();

    public static string[] ElementAttributes { get; } = BuildElementAttributes();

    public static string[] PermutationsRank(string[] visitAttributes, string[] elementAttributes)
    {
        _ = visitAttributes;
        List<string> permutations = [];

        foreach (var measure in RawMeasures)
        {
            permutations.Add($"{measure}0 vs. RankA");
            permutations.Add($"{measure}1 vs. RankA");
            permutations.Add($"Ln({measure}0) vs. RankA");
            permutations.Add($"Ln({measure}1) vs. RankA");
            permutations.Add($"{measure}0 vs. RankD");
            permutations.Add($"{measure}1 vs. RankD");
            permutations.Add($"Ln({measure}0) vs. RankD");
            permutations.Add($"Ln({measure}1) vs. RankD");
        }

        foreach (var attr in elementAttributes)
        {
            permutations.Add($"{attr} vs. RankA");
            permutations.Add($"{attr} vs. RankD");
        }

        foreach (var visit in RawMeasures)
        {
            permutations.Add($"{visit}1/{visit}0 vs. RankA");
            permutations.Add($"{visit}0/{visit}1 vs. RankA");
            permutations.Add($"Ln({visit}1/{visit}0) vs. RankA");
            permutations.Add($"Ln({visit}0/{visit}1) vs. RankA");
        }

        return permutations.ToArray();
    }

    public static string[] PermutationsA(string[] visitAttributes, string[] elementAttributes)
    {
        _ = visitAttributes;
        List<string> permutations = [];
        var ratioElements = elementAttributes.Where(attr => !attr.StartsWith("Ln(", StringComparison.Ordinal)).ToArray();

        foreach (var reg in RawMeasures)
            foreach (var num in RawMeasures)
                foreach (var den in RawMeasures)
                    for (var x = 0; x < 2; x++)
                        for (var y = 0; y < 2; y++)
                            for (var z = 0; z < 2; z++)
                                if (!$"{num}{x}".Equals($"{den}{y}"))
                                {
                                    permutations.Add($"{num}{x}/{den}{y} vs. {reg}{z}");
                                    permutations.Add($"Ln({num}{x}/{den}{y}) vs. {reg}{z}");
                                    permutations.Add($"{num}{x}/{den}{y} vs. Ln({reg}{z})");
                                    permutations.Add($"Ln({num}{x}/{den}{y}) vs. Ln({reg}{z})");
                                }

        foreach (var reg in elementAttributes)
            foreach (var num in RawMeasures)
                foreach (var den in RawMeasures)
                    for (var y = 0; y < 2; y++)
                        for (var z = 0; z < 2; z++)
                        {
                            permutations.Add($"{num}{z}/{den}{y} vs. {reg}");
                            permutations.Add($"Ln({num}{z}/{den}{y}) vs. {reg}");
                        }

        foreach (var reg in RawMeasures)
            foreach (var num in ratioElements)
                foreach (var den in ratioElements)
                    for (var z = 0; z < 2; z++)
                    {
                        if (num.Equals(den)) continue;
                        permutations.Add($"{Paren(num)}/{Paren(den)} vs. {reg}{z}");
                        permutations.Add($"Ln({Paren(num)}/{Paren(den)}) vs. {reg}{z}");
                        permutations.Add($"{Paren(num)}/{Paren(den)} vs. Ln({reg}{z})");
                        permutations.Add($"Ln({Paren(num)}/{Paren(den)}) vs. Ln({reg}{z})");
                    }

        foreach (var reg in elementAttributes)
            foreach (var num in ratioElements)
                foreach (var den in ratioElements)
                {
                    if (num.Equals(den)) continue;
                    permutations.Add($"{Paren(num)}/{Paren(den)} vs. {reg}");
                    permutations.Add($"Ln({Paren(num)}/{Paren(den)}) vs. {reg}");
                }

        foreach (var reg in elementAttributes)
            foreach (var num in RawMeasures)
                foreach (var den in ratioElements)
                    for (var y = 0; y < 2; y++)
                    {
                        permutations.Add($"{num}{y}/{Paren(den)} vs. {reg}");
                        permutations.Add($"Ln({num}{y}/{Paren(den)}) vs. {reg}");
                    }

        return permutations.ToArray();
    }

    public static string[] PermutationsB(string[] visitAttributes, string[] elementAttributes)
    {
        _ = visitAttributes;
        List<string> permutations = [];

        foreach (var depD in RawMeasures)
            foreach (var depN in RawMeasures)
                foreach (var regN in RawMeasures)
                    foreach (var regD in RawMeasures)
                        for (var x = 0; x < 2; x++)
                            for (var y = 0; y < 2; y++)
                                for (var z = 0; z < 2; z++)
                                    for (var o = 0; o < 2; o++)
                                    {
                                        if ($"{depD}{x}".Equals($"{depN}{y}") || $"{regN}{z}".Equals($"{regD}{o}"))
                                            continue;
                                        var dependent = $"{depN}{x}/{depD}{y}";
                                        var regressor = $"{regN}{z}/{regD}{o}";
                                        if (dependent.Equals(regressor)) continue;
                                        permutations.Add($"{dependent} vs. {regressor}");
                                        permutations.Add($"Ln({dependent}) vs. Ln({regressor})");
                                    }

        var ratioElements = elementAttributes.Where(attr => !attr.StartsWith("Ln(", StringComparison.Ordinal)).ToArray();
        foreach (var depD in ratioElements)
            foreach (var depN in ratioElements)
                foreach (var regN in ratioElements)
                    foreach (var regD in ratioElements)
                    {
                        if (depD.Equals(depN) || regN.Equals(regD)) continue;
                        permutations.Add($"{Paren(depN)}/{Paren(depD)} vs. {Paren(regN)}/{Paren(regD)}");
                        permutations.Add($"Ln({Paren(depN)}/{Paren(depD)}) vs. Ln({Paren(regN)}/{Paren(regD)})");
                    }

        return permutations.ToArray();
    }

    private bool _isV1vsV0matrix;
    public string[] V1vsV0matrix()
    {
        if (_isV1vsV0matrix) return [];
        _isV1vsV0matrix = true;

        var names = new List<string>();
        foreach (var measure in RawMeasures)
        {
            names.Add($"{measure}1 vs. {measure}0");
            names.Add($"Ln({measure}1) vs. Ln({measure}0)");
        }

        return names.ToArray();
    }

    private bool _isRatioVsDelta;
    public string[] RatioVsDelta()
    {
        if (_isRatioVsDelta)
            return [];
        _isRatioVsDelta = true;

        var names = new List<string>();
        foreach (var vAttr in RawMeasures)
            foreach (var eAttr in ElementAttributes.Where(e => !e.StartsWith("Ln(", StringComparison.Ordinal)))
            {
                names.Add($"{vAttr}1/{vAttr}0 vs. {eAttr}");
            }

        return names.ToArray();
    }

    private bool _isRank;
    public string[] ElemMono()
    {
        if (_isRank)
            return [];

        _isRank = true;

        var names = ElementAttributes.Select(e => $"{e} vs. RankA").ToList();
        names.AddRange(RawMeasures.Select(v => $"{v}1/{v}0 vs. RankA"));

        return names.ToArray();
    }

    private bool _isCool;
    public string[] CoolMatrix()
    {
        if (_isCool)
            return [];

        _isCool = true;

        string[] names =
        [
            "Cac1/Cac0 vs. Ncpv1/Ncpv0",
            "Cac0/Cac1 vs. Ncpv0/Ncpv1",
            "Qangio1/Qangio0 vs. Ncpv1/Ncpv0",
            "Qangio0/Qangio1 vs. Cac1/Cac0",

            "Ln(Cac1/Cac0) vs. Ln(Ncpv1/Ncpv0)",
            "Ln(Cac0/Cac1) vs. Ln(Ncpv0/Ncpv1)",
            "Ln(Qangio1/Qangio0) vs. Ln(Ncpv1/Ncpv0)",
            "Ln(Qangio0/Qangio1) vs. Ln(Cac1/Cac0)"
        ];
        return names.ToArray();
    }

    private bool _isLnStudy = false;
    public string[] LnStudy()
    {
        if (_isLnStudy)
            return [];

        _isLnStudy = true;

        string[] names =
        [
            "Cac1 vs. Cac0",
            "Cac1/Cac0 vs. Cac1 - Cac0",
            "Cac0/Cac1 vs. Cac1 - Cac0",

            "Cac1/Ln(Cac0) vs. RankA",
            "Cac0/Ln(Cac1) vs. RankA",
            "Cac1 - Cac0 vs. RankA",
            "Ln(Cac1 - Cac0) vs. RankA",
            "Td(Cac0, Cac1, 1) vs. RankA",
            "Ln(Td(Cac0, Cac1, 1)) vs. RankA",

            "Ncpv1 vs. Ncpv0",
            "Ln(Ncpv1) vs. Ln(Ncpv0)",
            "Ncpv1/Ncpv0 vs. Ncpv1 - Ncpv0",
            "Ncpv0/Ncpv1 vs. Ncpv1 - Ncpv0",

            "Ln(Pav1-Pav0) vs. Ln(Cac0)/Ln(Cac1)",
            "Ln(Pav1-Pav0) vs. Ln(Cac1)/Ln(Cac0)",
            "Ln(Pav1-Pav0) vs. Ln(Pav0)/Ln(Ncpv0)",
            "Ln(Pav1-Pav0) vs. Ln(Pav0)/Ln(Ncpv1)",
            "Ln(Pav1-Pav0) vs. Ln(Pav1)/Ln(Ncpv0)",
            "Ln(Pav1-Pav0) vs. Ln(Pav1)/Ln(Ncpv1)",
            "Ln(Pav1) vs. Ln(Pav0)/Ln(Ncpv0)",
            "Ln(Pav1) vs. Ln(Pav0)/Ln(Ncpv1)",
            "Ln(Pav1) vs. Ln(Pav1)/Ln(Ncpv0)",
            "Ln(Pav1) vs. Ln(Pav1)/Ln(Ncpv1)",
         ];
        return names.ToArray();
    }

    private bool _isFitStudy = false;
    public string[] FitStudy()
    {
        if (_isFitStudy)
            return [];

        _isFitStudy = true;
        string[] names =
        [
            "Cac1 vs. Cac0",
            "Cac0 vs. Ncpv0",
            "Cac1 vs. Ncpv1",

            "Pav1 vs. Pav0",
            "Pav0 vs. Ncpv0",
            "Tcpv1 vs. Tcpv0",
            "Qangio1 vs. Qangio0",

            "Cac1/Cac0 vs. Cac1 - Cac0",
            "Cac0/Cac1 vs. Cac1 - Cac0",
            "Ncpv1 vs. Ncpv0",
            "Ncpv1/Ncpv0 vs. Ncpv1 - Ncpv0",
            "Ncpv0/Ncpv1 vs. Ncpv1 - Ncpv0",
            "Pav1/Pav0 vs. Pav1 - Pav0",
            "Pav0/Pav1 vs. Pav1 - Pav0",
            "Qangio1/Qangio0 vs. Qangio1 - Qangio0",
            "Qangio0/Qangio1 vs. Qangio1 - Qangio0",

            "Ncpv1-Ncpv0 vs. Cac1-Cac0",
            "Pav1-Pav0 vs. Cac1-Cac0",
            "Qangio1-Qangio0 vs. Cac1-Cac0",
            "Ncpv1-Ncpv0 vs. Pav1-Pav0",
            "Qangio1-Qangio0 vs. Pav1-Pav0",
            "Ncpv1-Ncpv0 vs. Qangio1-Qangio0",

            "Ncpv1/Ncpv0 vs. Cac1/Cac0",
            "Pav1/Pav0 vs. Cac1/Cac0",
            "Qangio1/Qangio0 vs. Cac1/Cac0",
            "Ncpv1/Ncpv0 vs. Pav1/Pav0",
            "Ncpv1/Ncpv0 vs. Qangio1/Qangio0"

         ];

        //string[] fitSet =
        //    [
        //        "fit=linear",
        //        "fit=log",           "fit=power",           "fit=exp",
        //        "fit=log +1",        "fit=power +1",        "fit=exp +1",
        //        "fit=log +10",       "fit=power +10",       "fit=exp +10",
        //        "fit=log +100",      "fit=power +100",      "fit=exp +100",

        //          y offset larger than x: dependent swings bigger(e.g.Ncpv vs.Cac)
        //        "fit=power +1:10",
        //        "fit=power +1:100",
        //        "fit=power +10:100",

        //         x offset larger than y: the mirror cases, as a control
        //        "fit=power +10:1",
        //        "fit=power +100:1",
        //        "fit=power +100:10",
        //    ];

        //string[] powerOffsetSet =
        //    [
        //        // y offset larger than x: dependent swings bigger (e.g. Ncpv vs. Cac)
        //        "fit=power +1:10",
        //        "fit=power +1:100",
        //        "fit=power +10:100",

        //        // x offset larger than y: the mirror cases, as a control
        //        "fit=power +10:1",
        //        "fit=power +100:1",
        //        "fit=power +100:10",
        //    ];

        string[] fixedYSet =
    [
        // y fixed at +100: sweep x, then x untransformed
        "fit=power +1:100",
        "fit=power +3:100",
        "fit=power +10:100",
        "fit=power +30:100",
        "fit=power +100",      // equal pair, folds to +100
        "fit=power +300:100",
        "fit=power +1000:100",
        "fit=exp +100",

        // same sweep with y fixed at +10
        "fit=power +1:10",
        "fit=power +3:10",
        "fit=power +10",
        "fit=power +30:10",
        "fit=power +100:10",
        "fit=power +300:10",
        "fit=power +1000:10",
        "fit=exp +10",
    ];

        List<string> permutations = [];

        foreach (var fit in fixedYSet)
        {
            foreach (var item in names)
            {
                permutations.Add($"{item} | {fit}");

            }
        }

        return [.. permutations];
    }

    public static readonly string[] PresetNames = ["whycac", "visit", "delta", "cool", "lnstudy", "mono", "ncpvvscac", "fitstudy", "ratio"];

    public string[] TitlesFor(string name)
    {
        return (name ?? "").Trim().ToLowerInvariant() switch
        {
            "whycac" => PermutationsNcpvVsCac(),
            "visit" => V1vsV0matrix(),
            "delta" => RatioVsDelta(),
            "cool" => CoolMatrix(),
            "lnstudy" => LnStudy(),
            "mono" => ElemMono(),
            "ncpvvscac" => PermutationsNcpvVsCac(),
            "fitstudy" => FitStudy(),
            "ratio" => RatioVsDelta(),
            _ => throw new ArgumentException($"Unknown matrix '{name}'. Use {string.Join(", ", PresetNames)}.")
        };
    }

    private static string[] BuildVisitAttributes()
    {
        var names = new List<string>();
        foreach (var measure in RawMeasures)
        {
            names.Add(measure + "0");
            names.Add(measure + "1");
            names.Add($"Ln({measure}0)");
            names.Add($"Ln({measure}1)");
        }

        return names.ToArray();
    }

    private static string[] BuildElementAttributes()
    {
        var names = new List<string>();
        foreach (var measure in RawMeasures)
        {
            names.Add($"{measure}1 - {measure}0");
            names.Add($"Ln({measure}1 - {measure}0)");
            names.Add($"({measure}0 * {measure}1) ^ 0.5");
            names.Add($"Ln(({measure}0 * {measure}1) ^ 0.5)");
            names.Add($"Td({measure}0, {measure}1, 1)");
            names.Add($"Ln(Td({measure}0, {measure}1, 1))");
        }

        names.Add("Max(Ncpv0, Ncpv1)");
        names.Add("Ln(Max(Ncpv0, Ncpv1))");
        names.Add("Min(Ncpv0, Ncpv1)");
        names.Add("Ln(Min(Ncpv0, Ncpv1))");
        names.Add("Max(Cac0, Cac1)");
        names.Add("Ln(Max(Cac0, Cac1))");
        names.Add("Min(Cac0, Cac1)");
        names.Add("Ln(Min(Cac0, Cac1))");
        names.Add("Predict(Cac0, Cac1, 1, 1)");
        names.Add("Predict(Ncpv0, Ncpv1, 1, 1)");
        names.Add("Ln(Predict(Cac0, Cac1, 1, 1))");
        names.Add("Ln(Predict(Ncpv0, Ncpv1, 1, 1))");
        return names.ToArray();
    }

    /// <summary>
    /// Adds dependent-versus-regressor ratio permutations to a list.
    /// </summary>
    /// <remarks>Adds plain and natural-logarithm ratio expressions, excluding ratios with equal numerator and
    /// denominator or identical dependent and regressor expressions.</remarks>
    /// <param name="permutations">The list that receives the ratio permutations.</param>
    /// <param name="depN">The candidate dependent-variable numerators.</param>
    /// <param name="depD">The candidate dependent-variable denominators.</param>
    /// <param name="regN">The candidate regressor numerators.</param>
    /// <param name="regD">The candidate regressor denominators.</param>
    private static void AddRatioPairs(
        List<string> permutations,
        string[] depN,
        string[] depD,
        string[] regN,
        string[] regD)
    {
        foreach (var leftDen in depD)
            foreach (var leftNum in depN)
                foreach (var rightNum in regN)
                    foreach (var rightDen in regD)
                    {
                        if (leftNum.Equals(leftDen) || rightNum.Equals(rightDen))
                            continue;
                        var dependent = $"{Paren(leftNum)}/{Paren(leftDen)}";
                        var regressor = $"{Paren(rightNum)}/{Paren(rightDen)}";
                        if (dependent.Equals(regressor))
                            continue;
                        permutations.Add($"{dependent} vs. {regressor}");
                        permutations.Add($"Ln({dependent}) vs. Ln({regressor})");
                    }
    }

    private static string Paren(string expr)
        => expr.Contains(' ') || expr.Contains('^') ? "(" + expr + ")" : expr;
}
