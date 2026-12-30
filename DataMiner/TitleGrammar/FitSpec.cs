namespace DataMiner.TitleGrammar;

/// <summary>
/// Fit metadata carried on a parsed title. <see cref="OffsetX"/> and
/// <see cref="OffsetY"/> are null for a standard fit. A present offset is
/// signed unless <see cref="Unsigned"/> is true. <see cref="FitLibrary"/>
/// turns this into a library call.
/// </summary>
public sealed record FitSpec(
    FitModel Model,
    double? OffsetX = null,
    double? OffsetY = null,
    bool Unsigned = false)
{
    public static FitSpec Linear { get; } = new(FitModel.Linear);

    /// <summary>True when any logged axis carries an offset.</summary>
    public bool HasOffset => OffsetX is not null || OffsetY is not null;
}
