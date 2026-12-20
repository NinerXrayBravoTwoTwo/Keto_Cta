using DataMiner;
using Keto_Cta;

namespace KetoCtaTest.TitleCharacterization;

/// <summary>
/// Evaluates a title the same way <see cref="GoldMiner.AuDust"/> does, except
/// NaN and Infinity are kept. AuDust drops those points before the fit.
/// Rank titles use <see cref="RankSelector.DataPoints"/>, which is what AuDust fits.
/// </summary>
internal static class TitleCharacterizationPipeline
{
    public static GoldMiner LoadMiner()
        => new(TitleCharacterizationPaths.QuantCsv(), TitleCharacterizationPaths.QangioCsv());

    public static Element[] SetData(GoldMiner miner, SetName set) => set switch
    {
        SetName.Omega => miner.Omega,
        SetName.Alpha => miner.Alpha,
        SetName.Beta => miner.Beta,
        SetName.Zeta => miner.Zeta,
        SetName.Gamma => miner.Gamma,
        SetName.Eta => miner.Eta,
        SetName.Theta => miner.Theta,
        SetName.BetaUZeta => miner.BetaUZeta,
        _ => throw new ArgumentOutOfRangeException(nameof(set), set, "Unknown set")
    };

    public static TitleEvaluation Evaluate(GoldMiner miner, SetName set, string title)
    {
        var data = SetData(miner, set);
        CreateSelector selector;
        try
        {
            selector = new CreateSelector(title);
        }
        catch (Exception ex)
        {
            return TitleEvaluation.Failed(title, set, ex);
        }

        try
        {
            (string id, double x, double y)[] points;
            if (selector.IsDepRegByRank)
            {
                var ranked = new RankSelector(selector, data);
                points = ranked.DataPoints;
            }
            else
            {
                points = data.Select(selector.Selector).ToArray();
            }

            return TitleEvaluation.Ok(title, set, points);
        }
        catch (Exception ex)
        {
            return TitleEvaluation.Failed(title, set, ex);
        }
    }
}

internal sealed class TitleEvaluation
{
    public required string Title { get; init; }
    public required SetName Set { get; init; }
    public required string Status { get; init; }
    public string ErrorType { get; init; } = "";
    public string ErrorMessage { get; init; } = "";
    public (string id, double x, double y)[] Points { get; set; } = [];

    public static TitleEvaluation Ok(string title, SetName set, (string id, double x, double y)[] points)
        => new()
        {
            Title = title,
            Set = set,
            Status = "ok",
            Points = points
        };

    public static TitleEvaluation Failed(string title, SetName set, Exception ex)
        => new()
        {
            Title = title,
            Set = set,
            Status = "error",
            ErrorType = ex.GetType().FullName ?? ex.GetType().Name,
            ErrorMessage = ex.Message.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')
        };
}
