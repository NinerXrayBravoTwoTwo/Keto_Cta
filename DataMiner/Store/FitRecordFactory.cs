using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DataMiner.TitleGrammar;
using LinearRegression;

namespace DataMiner.Store;

public static class FitRecordFactory
{
    public static FitRecord FromDust(Dust dust, string runId, string groupId, int nRaw)
    {
        var parsed = TitleLanguage.Parse(dust.RegressionName);
        var regression = dust.Regression;
        var record = new FitRecord
        {
            FitId = StoreIds.FitId(parsed.TitleId, groupId, runId),
            RunId = runId,
            TitleId = parsed.TitleId,
            Title = parsed.CanonicalTitle,
            BaseTitle = parsed.CanonicalBaseTitle,
            BaseTitleId = parsed.BaseTitleId,
            Model = FitModifiers.ModelName(parsed.Fit.Model),
            Transform = TransformOf(parsed.Fit),
            LrVersion = typeof(RegressionPvalue).Assembly.GetName().Version?.ToString(),
            GroupId = groupId,
            Status = StatusOf(regression),
            NGroup = nRaw,
            NRaw = nRaw,
            N = (int)regression.N,
            NExcluded = Math.Max(0, nRaw - (int)regression.N),
            Parameters = ParametersOf(parsed.Fit, regression),
            Linearized = new FitLinearized
            {
                Slope = Finite(regression.Slope),
                Intercept = Finite(regression.YIntercept),
                SlopeSE = Finite(regression.SlopeStandardError),
                InterceptSE = Finite(regression.InterceptStandardError),
                SlopeP = Finite(regression.PValue),
                InterceptP = Finite(regression.InterceptPValue),
                R = Finite(regression.Correlation),
                RSquared = Finite(regression.RSquared),
                AdjRSquared = Finite(regression.AdjustedRSquared),
                ResidualSE = Finite(regression.ResidualStandardError),
                Rmse = Finite(regression.RootMeanSquareError)
            },
            Sums = new FitSums
            {
                Sx = Finite(regression.Sx),
                Sy = Finite(regression.Sy),
                Sxx = Finite(regression.Sx2),
                Syy = Finite(regression.Sy2),
                Sxy = Finite(regression.Sxy),
                MinX = Finite(regression.MinX),
                MaxX = Finite(regression.MaxX),
                MinY = Finite(regression.MinY),
                MaxY = Finite(regression.MaxY)
            }
        };
        record.ResultHash = ResultHash(record);
        return record;
    }

    public static FitRecord Failed(string title, string runId, string groupId, string status, string message, int nRaw)
    {
        string titleId;
        string canonical;
        try
        {
            var parsed = TitleLanguage.Parse(title);
            titleId = parsed.TitleId;
            canonical = parsed.CanonicalTitle;
        }
        catch (ParseError)
        {
            titleId = "";
            canonical = title;
        }

        return new FitRecord
        {
            FitId = titleId.Length == 0 ? "" : StoreIds.FitId(titleId, groupId, runId),
            RunId = runId,
            TitleId = titleId,
            Title = canonical,
            BaseTitle = canonical,
            BaseTitleId = titleId,
            Model = "linear",
            Transform = "(x, y)",
            GroupId = groupId,
            Status = status,
            Message = message,
            NGroup = nRaw,
            NRaw = 0,
            N = 0,
            NExcluded = nRaw
        };
    }

    public static double? Finite(double value) => double.IsFinite(value) ? value : null;

    private static string TransformOf(FitSpec fit)
        => fit.Offset is null
            ? FitModifiers.TransformName(fit.Model)
            : FitLibrary.Transform(fit).Name;

    private static FitParameter[] ParametersOf(FitSpec fit, RegressionPvalue regression)
    {
        if (fit.Model == FitModel.Linear)
        {
            return
            [
                new FitParameter { Name = "slope", Value = Finite(regression.Slope), Space = "original" },
                new FitParameter { Name = "intercept", Value = Finite(regression.YIntercept), Space = "original" }
            ];
        }

        if (fit.Offset is not null)
        {
            return
            [
                new FitParameter { Name = "intercept", Value = Finite(regression.YIntercept), Space = "linearized" },
                new FitParameter { Name = "m", Value = Finite(regression.CurveM), Space = "linearized" }
            ];
        }

        return
        [
            new FitParameter { Name = "b", Value = Finite(regression.CurveB), Space = "original" },
            new FitParameter { Name = "m", Value = Finite(regression.CurveM), Space = "linearized" }
        ];
    }

    private static string StatusOf(RegressionPvalue regression)
    {
        if (regression.N < 3)
            return "tooFewPoints";
        if (regression.MinX == regression.MaxX)
            return "constantX";
        if (regression.MinY == regression.MaxY)
            return "constantY";
        return "ok";
    }

    private static string ResultHash(FitRecord record)
    {
        var text = string.Join("|",
            record.N.ToString(CultureInfo.InvariantCulture),
            Format(record.Linearized?.Slope),
            Format(record.Linearized?.Intercept),
            Format(record.Linearized?.SlopeP),
            Format(record.Linearized?.RSquared));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    private static string Format(double? value)
        => value is null ? "null" : value.Value.ToString("G17", CultureInfo.InvariantCulture);
}
