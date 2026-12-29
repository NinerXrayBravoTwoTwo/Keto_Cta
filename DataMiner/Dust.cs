using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DataMiner;

public class Dust
{
    public Dust(SetName set, string title, RegressionPvalue regression, RankKind depToken, RankKind regToken)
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

        var hashMe = $"{RegressionName}{SetName}{regression.RSquared:F7}".ToLower(); // lowercase for uniqueness, R^2 less math overhead
        Key = GenerateGuidMd5(Regex.Replace(hashMe, @"\s*", string.Empty)); // Remove whitespace
        DepToken = depToken;
        RegToken = regToken;
    }

    public RankKind RegToken { get; private set; }

    public RankKind DepToken { get; private set; }

    public Dust(SetName set, string title)
    {
        SetName = set;
        RegressionName = title;
        Regression = new RegressionPvalue(); // Initialize with a default value
    }

    public readonly SetName SetName;
    public readonly string RegressionName;
    public RegressionPvalue Regression;
    public bool IsInteresting => Regression is { N: >= 3 };
    public Guid Key = Guid.Empty;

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
        return $"{RegressionName},{SetName} {Regression.N},Slope {Regression.Slope:F5}," +
               $"p-value: {Regression.PValue:F3}";
    }
}