using DataMiner;
using Keto_Cta;
using KetoCtaTest.TitleCharacterization;

namespace KetoCtaTest;

[Trait("Category", "Integration")]
public class TitleCharacterizationTests
{
    private static readonly Lazy<GoldMiner> Miner = new(TitleCharacterizationPipeline.LoadMiner);

    [Fact]
    public void CatalogMatchesCommittedSample()
    {
        MaybeWriteGolden();

        var committed = TitleCharacterizationGolden.ReadCatalog(TitleCharacterizationPaths.CatalogFile());
        Assert.Equal(TitleCharacterizationGolden.FormatId, committed.Header["format"]);
        Assert.Equal(
            TitleCharacterizationCatalog.TranslationTableTitles,
            committed.Entries.Where(e => e.Source == "translation-table").Select(e => e.Title).ToArray());

        var live = TitleCharacterizationCatalog.Build(Miner.Value);
        foreach (var entry in live.Where(e => e.Source != "translation-table"))
        {
            var parsed = DataMiner.TitleGrammar.TitleLanguage.Parse(entry.Title);
            Assert.False(string.IsNullOrWhiteSpace(parsed.CanonicalTitle));
        }
    }

    [Fact]
    public void TranslationTableTitlesAreAllCatalogued()
    {
        var catalog = TitleCharacterizationCatalog.Build(Miner.Value);
        var recorded = catalog
            .Where(e => e.Source == "translation-table")
            .Select(e => e.Title)
            .ToArray();

        Assert.Equal(TitleCharacterizationCatalog.TranslationTableTitles, recorded);
    }

    [Fact]
    public void GoldenFileCoversEveryUniqueTitleOnAllEightSets()
    {
        MaybeWriteGolden();

        var golden = TitleCharacterizationGolden.ReadGolden(TitleCharacterizationPaths.GoldenFile());
        var catalog = TitleCharacterizationGolden.ReadCatalog(TitleCharacterizationPaths.CatalogFile());
        var unique = catalog.Entries.Where(e => e.FirstRecord).Select(e => e.Title).ToArray();

        Assert.Equal(TitleCharacterizationGolden.FormatId, golden.Header["format"]);
        Assert.Equal(
            TitleCharacterizationPaths.Sha256Hex(TitleCharacterizationPaths.QuantCsv()),
            golden.Header["quant_sha256"]);
        Assert.Equal(
            TitleCharacterizationPaths.Sha256Hex(TitleCharacterizationPaths.QangioCsv()),
            golden.Header["qangio_sha256"]);

        foreach (var title in unique)
        {
            foreach (var set in TitleCharacterizationCatalog.Sets)
            {
                Assert.Contains(
                    golden.Evaluations,
                    evaluation => evaluation.Title == title && evaluation.Set == set);
            }
        }

        Assert.Equal(unique.Length * TitleCharacterizationCatalog.Sets.Length, golden.Evaluations.Count);
    }

    [Fact]
    public void CurrentPipelineMatchesGoldenXyPerSubject()
    {
        MaybeWriteGolden();

        var golden = TitleCharacterizationGolden.ReadGolden(TitleCharacterizationPaths.GoldenFile());
        var mismatches = new List<string>();

        foreach (var recorded in golden.Evaluations)
        {
            var translation = OldTitleTranslator.Translate(recorded.Title);
            if (translation.Rejected || translation.Kind != OldTitleTranslator.DifferenceKind.SameNumbers)
                continue;

            var current = TitleCharacterizationPipeline.Evaluate(Miner.Value, recorded.Set, translation.NewTitle);
            Compare(recorded, current, mismatches);
            if (mismatches.Count >= 20)
                break;
        }

        Assert.True(mismatches.Count == 0, string.Join(Environment.NewLine, mismatches));
    }

    [Fact]
    public void SetsHaveTheExpectedMembershipCounts()
    {
        var miner = Miner.Value;
        Assert.Equal(99, miner.Omega.Length);
        Assert.Equal(89, miner.Alpha.Length);
        Assert.Equal(40, miner.Beta.Length);
        Assert.Equal(10, miner.Zeta.Length);
        Assert.Equal(49, miner.Gamma.Length);
        Assert.Equal(17, miner.Eta.Length);
        Assert.Equal(23, miner.Theta.Length);
        Assert.Equal(50, miner.BetaUZeta.Length);
    }

    private static void Compare(TitleEvaluation recorded, TitleEvaluation current, List<string> mismatches)
    {
        if (recorded.Status != current.Status)
        {
            mismatches.Add($"{recorded.Title} [{recorded.Set}]: status {recorded.Status} vs {current.Status} ({current.ErrorType}: {current.ErrorMessage})");
            return;
        }

        if (recorded.Status == "error")
        {
            if (recorded.ErrorType != current.ErrorType)
                mismatches.Add($"{recorded.Title} [{recorded.Set}]: error type {recorded.ErrorType} vs {current.ErrorType}");
            return;
        }

        if (recorded.Points.Length != current.Points.Length)
        {
            mismatches.Add($"{recorded.Title} [{recorded.Set}]: {recorded.Points.Length} points vs {current.Points.Length}");
            return;
        }

        var currentById = current.Points.ToDictionary(p => p.id, p => p);
        foreach (var (id, x, y) in recorded.Points)
        {
            if (!currentById.TryGetValue(id, out var now))
            {
                mismatches.Add($"{recorded.Title} [{recorded.Set}] id {id}: missing from current pipeline");
                continue;
            }

            if (!TitleCharacterizationGolden.SameValue(x, now.x) || !TitleCharacterizationGolden.SameValue(y, now.y))
            {
                mismatches.Add(
                    $"{recorded.Title} [{recorded.Set}] id {id}: recorded ({TitleCharacterizationGolden.FormatDouble(x)}, {TitleCharacterizationGolden.FormatDouble(y)}) vs current ({TitleCharacterizationGolden.FormatDouble(now.x)}, {TitleCharacterizationGolden.FormatDouble(now.y)})");
            }
        }
    }

    /// <summary>
    /// Regenerates the committed golden files only when
    /// KETO_CTA_WRITE_TITLE_GOLDEN=1. Normal test runs only compare.
    /// </summary>
    private static void MaybeWriteGolden()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("KETO_CTA_WRITE_TITLE_GOLDEN"), "1", StringComparison.Ordinal))
            return;

        var miner = Miner.Value;
        var catalog = TitleCharacterizationCatalog.Build(miner);
        var unique = TitleCharacterizationCatalog.UniqueTitles(catalog);
        var evaluations = new List<TitleEvaluation>();
        foreach (var title in unique)
        {
            foreach (var set in TitleCharacterizationCatalog.Sets)
                evaluations.Add(TitleCharacterizationPipeline.Evaluate(miner, set, title));
        }

        var snapshot = new GoldMinerSnapshot(
            MasterCommit: "102303c20ad9dcfaf715bc85449cecfb6fc34d2e",
            QuantSha256: TitleCharacterizationPaths.Sha256Hex(TitleCharacterizationPaths.QuantCsv()),
            QangioSha256: TitleCharacterizationPaths.Sha256Hex(TitleCharacterizationPaths.QangioCsv()));

        TitleCharacterizationGolden.Write(
            TitleCharacterizationPaths.GoldenWritePath(),
            TitleCharacterizationPaths.CatalogWritePath(),
            snapshot,
            catalog,
            evaluations);
    }
}
