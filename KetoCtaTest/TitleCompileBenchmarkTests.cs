using System.Diagnostics;
using DataMiner.TitleGrammar;
using KetoCtaTest.TitleCharacterization;

namespace KetoCtaTest;

[Collection("TitleCompilerCache")]
[Trait("Category", "Integration")]
public class TitleCompileBenchmarkTests(ITestOutputHelper output)
{
    [Fact]
    public void CompileAndEvaluateBenchmarkOnOmega()
    {
        var miner = TitleCharacterizationPipeline.LoadMiner();
        var titles = new[]
        {
            "Cac1 vs. Cac0",
            "Ln(Ncpv1) vs. Ln(Cac0)",
            "Ln(Cac1/Cac0) vs. Ln(Ncpv1/Ncpv0)",
            "Td(Cac0, Cac1, 1) vs. Cac1 - Cac0",
            "Min(Cac0, Cac1) vs. Max(Ncpv0, Ncpv1)",
            "Predict(Cac0, Cac1, 1, 1) vs. Years1 - Years0"
        };

        TitleCompiler.ClearCache();
        var compileWatch = Stopwatch.StartNew();
        var compiled = titles.Select(title => TitleCompiler.Compile(title)).ToArray();
        compileWatch.Stop();

        var evaluateWatch = Stopwatch.StartNew();
        var points = 0;
        foreach (var title in compiled)
        {
            foreach (var element in miner.Omega)
            {
                _ = title.Evaluate(element);
                points++;
            }
        }

        evaluateWatch.Stop();

        var cachedWatch = Stopwatch.StartNew();
        foreach (var title in titles)
            _ = TitleCompiler.Compile(title);
        cachedWatch.Stop();

        // Recorded in the assertion message so a normal test run prints the numbers.
        Assert.True(
            compiled.Length == titles.Length && points == titles.Length * miner.Omega.Length,
            $"benchmark compileMs={compileWatch.Elapsed.TotalMilliseconds:F3} " +
            $"evaluateMs={evaluateWatch.Elapsed.TotalMilliseconds:F3} " +
            $"cachedCompileMs={cachedWatch.Elapsed.TotalMilliseconds:F3} " +
            $"titles={titles.Length} points={points} sides={TitleCompiler.CachedSideCount}");

        output.WriteLine(
            $"TITLE_COMPILE_BENCHMARK compileMs={compileWatch.Elapsed.TotalMilliseconds:F3} " +
            $"evaluateMs={evaluateWatch.Elapsed.TotalMilliseconds:F3} " +
            $"cachedCompileMs={cachedWatch.Elapsed.TotalMilliseconds:F3} " +
            $"titles={titles.Length} subjects={miner.Omega.Length} points={points}");
    }
}
