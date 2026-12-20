using LinearRegression;

namespace DataMiner.TitleGrammar;

/// <summary>
/// Maps a title fit modifier onto the library curve. The library owns
/// out-of-domain dropping for curve fits.
/// </summary>
public static class FitCurveMap
{
    public static CurveFit ToCurveFit(FitModel fit) => fit switch
    {
        FitModel.Linear => CurveFit.Linear,
        FitModel.Exp => CurveFit.Exponential,
        FitModel.Power => CurveFit.Power,
        FitModel.Log => CurveFit.Logarithmic,
        _ => throw new ArgumentOutOfRangeException(nameof(fit), fit, null)
    };
}
