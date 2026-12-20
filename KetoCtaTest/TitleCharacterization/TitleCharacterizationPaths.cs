using System.Security.Cryptography;

namespace KetoCtaTest.TitleCharacterization;

internal static class TitleCharacterizationPaths
{
    public const string GoldenFileName = "title-characterization-golden.tsv";
    public const string CatalogFileName = "title-characterization-catalog.tsv";
    public const string ReadmeFileName = "title-characterization-README.md";

    public static string QuantCsv() => FindExisting(
        Path.Combine(AppContext.BaseDirectory, "TestData", "keto-cta-quant-and-semi-quant.csv"),
        Path.Combine("TestData", "keto-cta-quant-and-semi-quant.csv"),
        RepoFile("KetoCtaRegressions", "TestData", "keto-cta-quant-and-semi-quant.csv"),
        RepoFile("KetoCtaTest", "TestData", "keto-cta-quant-and-semi-quant.csv"));

    public static string QangioCsv() => FindExisting(
        Path.Combine(AppContext.BaseDirectory, "TestData", "keto-cta-qangio.csv"),
        Path.Combine("TestData", "keto-cta-qangio.csv"),
        RepoFile("KetoCtaTest", "TestData", "keto-cta-qangio.csv"),
        RepoFile("KetoCtaRegressions", "TestData", "keto-cta-qangio.csv"));

    public static string GoldenFile() => FindExisting(
        Path.Combine(AppContext.BaseDirectory, "TestData", GoldenFileName),
        Path.Combine("TestData", GoldenFileName),
        RepoFile("KetoCtaTest", "TestData", GoldenFileName));

    public static string CatalogFile() => FindExisting(
        Path.Combine(AppContext.BaseDirectory, "TestData", CatalogFileName),
        Path.Combine("TestData", CatalogFileName),
        RepoFile("KetoCtaTest", "TestData", CatalogFileName));

    public static string GoldenWritePath()
        => RepoFile("KetoCtaTest", "TestData", GoldenFileName)
           ?? Path.Combine(AppContext.BaseDirectory, "TestData", GoldenFileName);

    public static string CatalogWritePath()
        => RepoFile("KetoCtaTest", "TestData", CatalogFileName)
           ?? Path.Combine(AppContext.BaseDirectory, "TestData", CatalogFileName);

    public static string Sha256Hex(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static string FindExisting(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        throw new FileNotFoundException(
            "Could not find a required characterization file. Looked in: " +
            string.Join(", ", candidates.Where(c => !string.IsNullOrWhiteSpace(c))));
    }

    private static string? RepoFile(params string[] parts)
    {
        foreach (var root in RepoRoots())
        {
            var candidate = Path.Combine(new[] { root }.Concat(parts).ToArray());
            if (Directory.Exists(Path.Combine(root, parts[0])))
                return candidate;
        }

        return null;
    }

    private static IEnumerable<string> RepoRoots()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Keto_Cta.sln")))
                    yield return dir.FullName;
                dir = dir.Parent;
            }
        }
    }
}
