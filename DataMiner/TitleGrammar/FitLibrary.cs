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

        if (fit.HasOffset)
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
        if (fit.HasOffset)
            return Transform(fit);
        return CurveTransform.For(StandardCurve(fit.Model));
    }

    public static CurveTransform Transform(FitSpec fit)
    {
        ArgumentNullException.ThrowIfNull(fit);
        if (!fit.HasOffset)
            throw new ArgumentException("A library CurveTransform offset call needs an offset.", nameof(fit));

        return (fit.Model, fit.Unsigned) switch
        {
            (FitModel.Exp, false) => CurveTransform.SignedLogY(Require(fit.OffsetY, fit)),
            (FitModel.Log, false) => CurveTransform.SignedLogX(Require(fit.OffsetX, fit)),
            (FitModel.Power, false) => PowerTransform(fit, signed: true),
            (FitModel.Exp, true) => CurveTransform.UnsignedLogY(Require(fit.OffsetY, fit)),
            (FitModel.Log, true) => CurveTransform.UnsignedLogX(Require(fit.OffsetX, fit)),
            (FitModel.Power, true) => PowerTransform(fit, signed: false),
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

    private static CurveTransform PowerTransform(FitSpec fit, bool signed)
    {
        var ax = Require(fit.OffsetX, fit);
        var ay = Require(fit.OffsetY, fit);
        if (ax == ay)
            return signed ? CurveTransform.SignedLogXY(ax) : CurveTransform.UnsignedLogXY(ax);
        return signed ? CurveTransform.SignedLogXY(ax, ay) : CurveTransform.UnsignedLogXY(ax, ay);
    }

    private static double Require(double? value, FitSpec fit)
        => value ?? throw new ArgumentException(
            "A library CurveTransform offset call needs an offset on every logged axis.",
            FitModifiers.Describe(fit));
}
