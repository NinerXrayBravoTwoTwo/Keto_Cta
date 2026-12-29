namespace DataMiner.TitleGrammar;

/// <summary>
/// Fit metadata carried on a parsed title. <see cref="Offset"/> is null for a
/// standard fit. A present offset is signed unless <see cref="Unsigned"/> is true.
/// <see cref="FitLibrary"/> turns this into a library call.
/// </summary>
public sealed record FitSpec(FitModel Model, double? Offset = null, bool Unsigned = false)
{
    public static FitSpec Linear { get; } = new(FitModel.Linear);
}
