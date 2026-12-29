using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DataMiner;

/// <summary>
/// One regression: one set, one title, one fit. Immutable once built.
/// Common statistics are exposed here so consumers do not have to reach
/// through <see cref="Regression"/> for p-value, slope, n, and R².
/// </summary>
public class Dust
{
    public Dust(SetName set, string title, RegressionPvalue regression, RankKind depToken, RankKind regToken, string? keyTitle = null)
    {
        SetName = set;
        RegressionName = title;
        try
        {
            Regression = regression ?? throw new ArgumentNullException(nameof(regression));
        }
        catch (Exception error)
        {
            System.Diagnostics.Debug.WriteLine($"Dust; {error.Message} {title} {set}");
            throw;
        }

        // keyTitle lets offset titles hash their canonical form (+0.50 and +0.5 are one dust);
        // titles without an offset hash as typed, so existing keys do not change.
        var hashMe = $"{keyTitle ?? RegressionName}{SetName}{regression.RSquared:F7}".ToLower(); // lowercase for uniqueness, R^2 less math overhead
        Key = GenerateGuidMd5(Regex.Replace(hashMe, @"\s*", string.Empty)); // Remove whitespace
        DepToken = depToken;
        RegToken = regToken;
    }

    public RankKind RegToken { get; }

    public RankKind DepToken { get; }

    public Dust(SetName set, string title)
    {
        SetName = set;
        RegressionName = title;
        Regression = new RegressionPvalue(); // Initialize with a default value
        Key = Guid.Empty;
    }

    public SetName SetName { get; }
    public string RegressionName { get; }
    public RegressionPvalue Regression { get; }
    public bool IsInteresting => Regression is { N: >= 3 };
    public Guid Key { get; }

    public double PValue => Regression.PValue;
    public double Slope => Regression.Slope;
    public double N => Regression.N;
    public double RSquared => Regression.RSquared;

    public static Guid GenerateGuidMd5(string hashMeHarder)
    {
        byte[] inputBytes = Encoding.UTF8.GetBytes(hashMeHarder);

        using var md5 = MD5.Create();
        byte[] hashBytes = md5.ComputeHash(inputBytes);

        // MD5 is already 16 bytes, perfect for Guid
        return new Guid(hashBytes);
    }

    public override string ToString()
    {
        return $"{RegressionName},{SetName} {N},Slope {Slope:F5}," +
               $"p-value: {PValue:F3}";
    }
}
