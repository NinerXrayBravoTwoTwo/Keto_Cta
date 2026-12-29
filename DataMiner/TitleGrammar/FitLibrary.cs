using LinearRegression;

namespace DataMiner.TitleGrammar;

/// <summary>
/// One mapping from a title <see cref="FitSpec"/> onto the regression library.
/// Offset math stays in <see cref="CurveTransform"/>; this type only chooses
/// the factory and always drops out-of-domain points.
/// </summary>
public static class FitLibrary
{
    public static RegressionPvalue Fit(List<(string id, double x, double y)> points, FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(fit);

        if (fit.Model == FitModel.Linear)
            return new RegressionPvalue(points);

        if (fit.Offset is not null)
            return new RegressionPvalue(points, Transform(fit), OutOfDomainPoints.Drop);

        return new RegressionPvalue(points, StandardCurve(fit.Model), OutOfDomainPoints.Drop);
    }

    /// <summary>
    /// Library transform for any fit, including standard curves through
    /// <see cref="CurveTransform.For(CurveFit)"/>. Linear is the identity.
    /// </summary>
    public static CurveTransform Curve(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        if (fit.Model == FitModel.Linear)
            return CurveTransform.Linear;
        if (fit.Offset is not null)
            return Transform(fit);
        return CurveTransform.For(StandardCurve(fit.Model));
    }

    public static CurveTransform Transform(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        if (fit.Offset is not double a)
            throw new ArgumentException("A library CurveTransform offset call needs +a.", nameof(fit));

        return (fit.Model, fit.Unsigned) switch
        {
            (FitModel.Exp, false) => CurveTransform.SignedLogY(a),
            (FitModel.Log, false) => CurveTransform.SignedLogX(a),
            (FitModel.Power, false) => CurveTransform.SignedLogXY(a),
            (FitModel.Exp, true) => CurveTransform.UnsignedLogY(a),
            (FitModel.Log, true) => CurveTransform.UnsignedLogX(a),
            (FitModel.Power, true) => CurveTransform.UnsignedLogXY(a),
            _ => throw new ArgumentOutOfRangeException(nameof(fit), FitModifiers.Describe(fit), null)
        };
    }

    public static CurveFit StandardCurve(FitModel fit) => fit switch
    {
        FitModel.Linear => CurveFit.Linear,
        FitModel.Exp => CurveFit.Exponential,
        FitModel.Power => CurveFit.Power,
        FitModel.Log => CurveFit.Logarithmic,
        _ => throw new ArgumentOutOfRangeException(nameof(fit), fit, null)
    };
}
