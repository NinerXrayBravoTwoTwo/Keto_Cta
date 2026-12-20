using DataMiner;
using Keto_Cta;

namespace KetoCtaTest.TitleCharacterization;

/// <summary>
/// Titles recorded from the legacy pipeline. Translation-table titles are
/// complete "dep vs reg" strings built from every old form in design note 2.9.
/// Preset samples are deterministic; see TestData/title-characterization-README.md.
/// </summary>
internal static class TitleCharacterizationCatalog
{
    public static readonly SetName[] Sets =
    [
        SetName.Omega,
        SetName.Alpha,
        SetName.Beta,
        SetName.Zeta,
        SetName.Gamma,
        SetName.Eta,
        SetName.Theta,
        SetName.BetaUZeta
    ];

    /// <summary>
    /// Every old form in the translation table, written as a full title the
    /// current parser accepts or, where the table says so, refuses.
    /// </summary>
    public static readonly string[] TranslationTableTitles =
    [
        // Raw visit variables
        "Ncpv1 vs. Cac0",
        // Ln-prefixed visit names
        "LnNcpv1 vs. LnCac0",
        // Ln(name), including the lowercase spelling that currently yields zeros
        "Ln(Ncpv1) vs Ln(DCac)",
        "Ln(Cac0) vs. LnDCac",
        "Ln(cac0) vs. LnDCac",
        // Subject deltas
        "DNcpv vs. DCac",
        "DTps vs. DCac",
        // Ln of deltas
        "LnDNcpv vs. LnDCac",
        "LnDTcpv vs. LnDCac",
        // Ratios, including spaces around /
        "Cac1/Cac0 vs. Ncpv1",
        "Cac0 / Ncpv1 vs. Cac1",
        // Ln of ratios
        "Ln(Tcpv1/Ncpv0) vs. Ln(Cac1/Cac0)",
        "Ln(Ncpv1/Ncpv0) vs. Ln(Cac1/Cac0)",
        // Ratio of Ln names
        "LnCac1 vs. LnCac0/LnNcpv1",
        // lnstudy Ln-of-ratio forms
        "Ln(DCac/DPav) vs. LnDCac",
        "Ln(Cac1/LnCac0) vs. LnDCac",
        // GeoMean and LnGeoMean
        "GeoMeanNcpv vs. GeoMeanCac",
        "GeoMeanQangio vs. GeoMeanCac",
        "LnGeoMeanNcpv vs. LnGeoMeanCac",
        // Td and LnTd, including the visit digit on a subject name
        "TdNcpv vs. TdCac",
        "TdQangio vs. TdCac",
        "LnTdNcpv vs. LnTdCac",
        "LnTdQAngio0 vs. LnTdCac",
        // Max/Min and their Ln forms, including the always-zero LnMaxCac
        "MaxCac vs. MinCac",
        "MaxNcpv vs. MinNcpv",
        "LnMaxCac vs. LnMinCac",
        "LnMaxNcpv vs. LnMinNcpv",
        "Cac0 vs. LnMaxCac",
        // Predict
        "NcpvPredict vs. CacPredict",
        "LnNcpvPredict vs. LnCacPredict",
        // Rank
        "DCac vs. RankA",
        "DNcpv vs. RankD",
        "RankD vs. DNcpv",
        // Bare visit names used in generated presets
        "Tps vs. RankA",
        "Tps/Tps0 vs. Cac0",
        // Subject name with a trailing digit
        "DTps0/DCac vs. DCac",
        // Out-of-range visit index and subject name with a visit digit
        "Cac0 vs. Cac2",
        "Cac0 vs. GeoMeanCac1",
        // Refused today
        "Ln(Cac1+1) vs. Ln(Cac0+1)",
        // Spelling variants of vs
        "Cac1 vs. Cac0",
        "Cac1 vs Cac0",
        "Cac1  vs.  Cac0"
    ];

    public const int LargePresetSampleCap = 24;

    public static IReadOnlyList<CatalogEntry> Build(GoldMiner miner)
    {
        var entries = new List<CatalogEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var title in TranslationTableTitles)
            Add(entries, seen, "translation-table", title, index: -1, presetSize: TranslationTableTitles.Length, stride: 1);

        AddPreset(entries, seen, miner, "whycac", SampleAll);
        AddPreset(entries, seen, miner, "visit", SampleAll);
        AddPreset(entries, seen, miner, "delta", titles => SampleLarge(titles, LargePresetSampleCap));
        AddPreset(entries, seen, miner, "cool", SampleAll);
        AddPreset(entries, seen, miner, "lnstudy", SampleAll);
        AddPreset(entries, seen, miner, "mono", SampleAll);
        AddPreset(entries, seen, miner, "ncpvvscac", SampleAll);

        AddGenerated(entries, seen, "rank",
            MineRegressionsWithGold.PermutationsRank(
                MineRegressionsWithGold.VisitAttributes,
                MineRegressionsWithGold.ElementAttributes),
            titles => SampleLarge(titles, LargePresetSampleCap));

        AddGenerated(entries, seen, "ratio",
            MineRegressionsWithGold.PermutationsA(
                MineRegressionsWithGold.VisitAttributes,
                MineRegressionsWithGold.ElementAttributes),
            titles => SampleLarge(titles, LargePresetSampleCap));

        AddGenerated(entries, seen, "permutationsB",
            MineRegressionsWithGold.PermutationsB(
                MineRegressionsWithGold.VisitAttributes,
                MineRegressionsWithGold.ElementAttributes),
            titles => SampleLarge(titles, LargePresetSampleCap));

        return entries;
    }

    public static IReadOnlyList<string> UniqueTitles(IReadOnlyList<CatalogEntry> entries)
        => entries.Select(e => e.Title).Distinct(StringComparer.Ordinal).ToArray();

    private static void AddPreset(
        List<CatalogEntry> entries,
        HashSet<string> seen,
        GoldMiner miner,
        string preset,
        Func<string[], SampleResult> sampler)
    {
        // Fresh instance: PermutationsNcpvVsCac and the other generators are one-shot.
        var titles = new MineRegressionsWithGold(miner).TitlesFor(preset);
        AddGenerated(entries, seen, preset, titles, sampler);
    }

    private static void AddGenerated(
        List<CatalogEntry> entries,
        HashSet<string> seen,
        string source,
        string[] titles,
        Func<string[], SampleResult> sampler)
    {
        var sample = sampler(titles);
        foreach (var (title, index) in sample.Items)
            Add(entries, seen, source, title, index, titles.Length, sample.Stride);
    }

    private static void Add(
        List<CatalogEntry> entries,
        HashSet<string> seen,
        string source,
        string title,
        int index,
        int presetSize,
        int stride)
    {
        entries.Add(new CatalogEntry(source, title, index, presetSize, stride, FirstRecord: seen.Add(title)));
    }

    /// <summary>Record every title. Used for presets of 64 titles or fewer.</summary>
    public static SampleResult SampleAll(string[] titles)
    {
        var items = titles.Select((title, index) => (title, index)).ToArray();
        return new SampleResult(items, Stride: 1);
    }

    /// <summary>
    /// Fixed stride ceil(n / cap), starting at index 0, then append the last
    /// title when the stride skipped it. Same inputs always yield the same sample.
    /// </summary>
    public static SampleResult SampleLarge(string[] titles, int cap)
    {
        if (titles.Length <= cap)
            return SampleAll(titles);

        var stride = (int)Math.Ceiling(titles.Length / (double)cap);
        var items = new List<(string title, int index)>();
        for (var i = 0; i < titles.Length; i += stride)
            items.Add((titles[i], i));

        if (items[^1].index != titles.Length - 1)
            items.Add((titles[^1], titles.Length - 1));

        return new SampleResult(items.ToArray(), stride);
    }

    internal readonly record struct SampleResult((string title, int index)[] Items, int Stride);

    internal readonly record struct CatalogEntry(
        string Source,
        string Title,
        int Index,
        int PresetSize,
        int Stride,
        bool FirstRecord);
}
