namespace DataMiner.TitleGrammar;

/// <summary>
/// Fit metadata carried on a parsed title. The parser currently fills only
/// <see cref="Model"/>; <see cref="Offset"/> stays null and
/// <see cref="Unsigned"/> stays false until a later title-syntax change.
/// Only <see cref="RegressionEvaluator"/> turns this into a library call.
/// </summary>
public sealed record FitSpec(FitModel Model, double? Offset = null, bool Unsigned = false)
{
    public static FitSpec Linear { get; } = new(FitModel.Linear);
}
