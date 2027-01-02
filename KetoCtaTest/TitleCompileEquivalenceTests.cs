using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;
using KetoCtaTest.TitleCharacterization;

namespace KetoCtaTest;

[Collection("TitleCompilerCache")]
[Trait("Category", "Integration")]
public class TitleCompileEquivalenceTests(ITestOutputHelper output)
{
    private static readonly Lazy<GoldMiner> Miner = new(TitleCharacterizationPipeline.LoadMiner);

    [Fact]
    public void CompiledNewTitlesMatchPhase1GoldenValuesExceptListedDifferences()
    {
        var golden = TitleCharacterizationGolden.ReadGolden(TitleCharacterizationPaths.GoldenFile());
        var unique = golden.Evaluations
            .Select(evaluation => evaluation.Title)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var comparedTitles = 0;
        var comparedSubjects = 0;
        var intended = new List<string>();
        var unexplained = new List<string>();

        foreach (var oldTitle in unique)
        {
            var translation = OldTitleTranslator.Translate(oldTitle);
            foreach (var set in TitleCharacterizationCatalog.Sets)
            {
                var recorded = golden.Evaluations.Single(item => item.Title == oldTitle && item.Set == set);
                CompareOne(recorded, translation, intended, unexplained, ref comparedTitles, ref comparedSubjects);
            }
        }

        Assert.True(
            unexplained.Count == 0,
            "Unexplained differences block the switch:" + Environment.NewLine +
            string.Join(Environment.NewLine, unexplained.Take(30)) +
            Environment.NewLine +
            $"compared titles={comparedTitles} subjects={comparedSubjects} intended={intended.Count}");

        Assert.True(comparedTitles > 0);
        Assert.True(comparedSubjects > 0);
        output.WriteLine(
            $"TITLE_EQUIVALENCE uniqueTitles={unique.Length} evaluations={comparedTitles} subjects={comparedSubjects} intended={intended.Count} unexplained={unexplained.Count}");
    }

    [Fact]
    public void CompileCacheReusesCanonicalSides()
    {
        TitleCompiler.ClearCache();
        var first = TitleCompiler.Compile("Ln(Ncpv1) vs. Ln(Cac0)");
        var second = TitleCompiler.Compile("ln(ncpv1) VS ln(cac0)");
        Assert.Same(first.Dependent.Evaluate, second.Dependent.Evaluate);
        Assert.True(TitleCompiler.CachedSideCount >= 2);
    }

    [Fact]
    public void LegacyDivisionAndLnMatchKnownSubjects()
    {
        var miner = Miner.Value;
        var compiled = TitleCompiler.Compile("Ln(Cac1/Cac0) vs. Cac1 - Cac0");
        foreach (var element in miner.Omega)
        {
            var point = compiled.Evaluate(element);
            var expectedX = element.Get("Cac", 1) - element.Get("Cac", 0);
            var ratio = TitleRuntime.Divide(element.Get("Cac", 1), element.Get("Cac", 0));
            var expectedY = MathUtils.Ln(ratio);
            Assert.True(TitleCharacterizationGolden.SameValue(expectedY, point.y));
            Assert.True(TitleCharacterizationGolden.SameValue(expectedX, point.x));
        }
    }

    private static void CompareOne(
        TitleEvaluation recorded,
        OldTitleTranslator.Translation translation,
        List<string> intended,
        List<string> unexplained,
        ref int comparedTitles,
        ref int comparedSubjects)
    {
        comparedTitles++;
        var intendedDifference = translation.Kind != OldTitleTranslator.DifferenceKind.SameNumbers;

        if (translation.Rejected)
        {
            if (intendedDifference || recorded.Status == "error")
            {
                intended.Add($"{recorded.Title} [{recorded.Set}]: rejected ({translation.Reason})");
                return;
            }

            unexplained.Add($"{recorded.Title} [{recorded.Set}]: translator rejected a same-numbers title: {translation.Reason}");
            return;
        }

        CompiledTitle compiled;
        try
        {
            compiled = TitleCompiler.Compile(translation.NewTitle);
        }
        catch (ParseError error)
        {
            if (intendedDifference)
            {
                intended.Add($"{recorded.Title} [{recorded.Set}]: new parser rejected '{translation.NewTitle}': {error.Detail}");
                return;
            }

            unexplained.Add($"{recorded.Title} [{recorded.Set}]: translated '{translation.NewTitle}' failed: {error.Detail}");
            return;
        }

        var data = TitleCharacterizationPipeline.SetData(Miner.Value, recorded.Set);
        var current = Evaluate(compiled, data);
        comparedSubjects += current.Length;

        if (recorded.Status == "error")
        {
            if (intendedDifference)
            {
                intended.Add($"{recorded.Title} [{recorded.Set}]: legacy error, new title evaluated");
                return;
            }

            unexplained.Add($"{recorded.Title} [{recorded.Set}]: legacy error but translated title evaluated");
            return;
        }

        if (recorded.Points.Length != current.Length)
        {
            var message = $"{recorded.Title} [{recorded.Set}]: {recorded.Points.Length} golden points vs {current.Length} new points";
            if (intendedDifference) intended.Add(message);
            else unexplained.Add(message);
            return;
        }

        var currentById = current.ToDictionary(point => point.id, point => point);
        var mismatch = false;
        foreach (var (id, x, y) in recorded.Points)
        {
            if (!currentById.TryGetValue(id, out var now) ||
                !TitleCharacterizationGolden.SameValue(x, now.x) ||
                !TitleCharacterizationGolden.SameValue(y, now.y))
            {
                mismatch = true;
                var detail =
                    $"{recorded.Title} -> {translation.NewTitle} [{recorded.Set}] id {id}: " +
                    $"golden ({TitleCharacterizationGolden.FormatDouble(x)}, {TitleCharacterizationGolden.FormatDouble(y)}) vs " +
                    $"new ({TitleCharacterizationGolden.FormatDouble(now.x)}, {TitleCharacterizationGolden.FormatDouble(now.y)})";
                if (intendedDifference) intended.Add(detail);
                else unexplained.Add(detail);
                if (unexplained.Count >= 20)
                    return;
            }
        }

        if (mismatch && intendedDifference)
            return;
    }

    private static (string id, double x, double y)[] Evaluate(CompiledTitle compiled, Subject[] data)
    {
        var raw = data.Select(compiled.Evaluate).ToArray();
        if (!compiled.IsRank)
            return raw;

        var rankA = compiled.Dependent.Rank == RankKind.RankA || compiled.Regressor.Rank == RankKind.RankA;
        if (compiled.Regressor.IsRank)
        {
            return (rankA ? raw.OrderBy(point => point.y) : raw.OrderByDescending(point => point.y))
                .Select((point, index) => (point.id, x: (double)(index + 1), point.y))
                .ToArray();
        }

        return (rankA ? raw.OrderBy(point => point.x) : raw.OrderByDescending(point => point.x))
            .Select((point, index) => (point.id, point.x, y: (double)(index + 1)))
            .ToArray();
    }
}
