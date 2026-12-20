namespace Keto_Cta;

[Serializable]
public class Element
{
    /// <summary>
    /// </summary>
    /// <param name="id"></param>
    /// <param name="visits"></param>
    /// <exception cref="ArgumentException"></exception>
    /// <exception cref="ArgumentNullException"></exception>
    public Element(string id, List<Visit> visits)
    {
        ArgumentNullException.ThrowIfNull(visits);

        if (visits.Count < 2)
            throw new ArgumentException("Visits list must contain at least two visits.", nameof(visits));

        Id = id ?? throw new ArgumentNullException(nameof(id));

        Visits = visits;
        MemberSet = SetRules.ComputeSetState(visits[0], visits[1]);

        DTps = MathUtils.Diff(Visits[0].Tps, Visits[1].Tps);
        DCac = MathUtils.Diff(Visits[0].Cac, Visits[1].Cac);
        DNcpv = MathUtils.Diff(Visits[0].Ncpv, Visits[1].Ncpv);
        DTcpv = MathUtils.Diff(Visits[0].Tcpv, Visits[1].Tcpv);
        DPav = MathUtils.Diff(Visits[0].Pav, Visits[1].Pav);
        DQangio = MathUtils.Diff(Visits[0].Qangio, Visits[1].Qangio); // Handle NaN if needed

        GeoMeanTps = MathUtils.GeoMean(Visits.Select(v => v.Tps).ToArray());
        GeoMeanCac = MathUtils.GeoMean(Visits.Select(v => v.Cac).ToArray());
        GeoMeanNcpv = MathUtils.GeoMean(Visits.Select(v => v.Ncpv).ToArray());
        GeoMeanTcpv = MathUtils.GeoMean(Visits.Select(v => v.Tcpv).ToArray());
        GeoMeanPav = MathUtils.GeoMean(Visits.Select(v => v.Pav).ToArray());
        GeoMeanQangio = MathUtils.GeoMean(Visits.Select(v => v.Qangio).ToArray());

        LnDTps = MathUtils.Ln(DTps);
        LnDCac = MathUtils.Ln(DCac);
        LnDNcpv = MathUtils.Ln(DNcpv);
        LnDTcpv = MathUtils.Ln(DTcpv);
        LnDPav = MathUtils.Ln(DPav);
        LnDQangio = MathUtils.Ln(DQangio);

        LnGeoMeanTps = MathUtils.Ln(GeoMeanTps);
        LnGeoMeanCac = MathUtils.Ln(GeoMeanCac);
        LnGeoMeanNcpv = MathUtils.Ln(GeoMeanNcpv);
        LnGeoMeanTcpv = MathUtils.Ln(GeoMeanTcpv);
        LnGeoMeanPav = MathUtils.Ln(GeoMeanPav);
        LnGeoMeanQangio = MathUtils.Ln(GeoMeanQangio);

        TdTps = MathUtils.Td(Visits[0].Tps, Visits[1].Tps);
        TdCac = MathUtils.Td(Visits[0].Cac, Visits[1].Cac);
        TdNcpv = MathUtils.Td(Visits[0].Ncpv, Visits[1].Ncpv);
        TdTcpv = MathUtils.Td(Visits[0].Tcpv, Visits[1].Tcpv);
        TdPav = MathUtils.Td(Visits[0].Pav, Visits[1].Pav);
        TdQangio = MathUtils.Td(Visits[0].Qangio, Visits[1].Qangio); // Will return NaN if invalid

        LnTdTps = MathUtils.Ln(TdTps.Td);
        LnTdCac = MathUtils.Ln(TdCac.Td);
        LnTdNcpv = MathUtils.Ln(TdNcpv.Td);
        LnTdTcpv = MathUtils.Ln(TdTcpv.Td);
        LnTdPav = MathUtils.Ln(TdPav.Td);
        LnTdQangio = MathUtils.Ln(TdQangio.Td);

        MaxNcpv = MathUtils.Max(Visits.Select(v => v.Ncpv).ToArray());
        LnMaxNcpv = MathUtils.Min(Visits.Select(v => v.Ncpv).ToArray());
        MinNcpv = MathUtils.Ln(MaxNcpv);
        LnMinNcpv = MathUtils.Ln(MinNcpv);

        MaxCac = MathUtils.Min(Visits.Select(v => v.Cac).ToArray());
        LnMaxCac = MathUtils.Ln(MinCac);
        MinCac = MathUtils.Min(Visits.Select(v => v.Cac).ToArray());
        LnMinCac = MathUtils.Ln(MinCac);

        CacPredict = MathUtils.DblPredict(TdCac, Visits[1].Cac, 1);
        NcpvPredict = MathUtils.DblPredict(TdNcpv, Visits[1].Ncpv, 1);
        TpsPredict = MathUtils.DblPredict(TdTps, Visits[1].Tps, 1);
        LnTpsPredict = MathUtils.Ln(TpsPredict);
        LnCacPredict = MathUtils.Ln(CacPredict);
        LnNcpvPredict = MathUtils.Ln(NcpvPredict);
    }

    public double LnTdTps { get; init; }
    public double LnTdCac { get; init; }
    public double LnTdNcpv { get; init; }
    public double LnTdTcpv { get; init; }
    public double LnTdPav { get; init; }
    public double LnTdQangio { get; init; }

    public double CacPredict { get; init; }
    public double NcpvPredict { get; init; }
    public double LnCacPredict { get; set; }
    public double LnNcpvPredict { get; set; }
    public double TpsPredict { get; set; }
    public double LnTpsPredict { get; set; }

    public double MaxNcpv { get; init; }
    public double LnMaxNcpv { get; init; }
    public double MinNcpv { get; init; }
    public double LnMinNcpv { get; init; }

    public double MaxCac { get; init; }
    public double LnMaxCac { get; init; }
    public double MinCac { get; init; }
    public double LnMinCac { get; init; }

    public double GeoMeanTps { get; init; }
    public double GeoMeanCac { get; init; }
    public double GeoMeanNcpv { get; init; }
    public double GeoMeanTcpv { get; init; }
    public double GeoMeanPav { get; init; }
    public double GeoMeanQangio { get; init; }

    public double LnDTps { get; init; }
    public double LnDCac { get; init; }
    public double LnDNcpv { get; init; }
    public double LnDTcpv { get; init; }
    public double LnDPav { get; init; }
    public double LnDQangio { get; init; }

    public double LnGeoMeanTps { get; init; }
    public double LnGeoMeanCac { get; init; }
    public double LnGeoMeanNcpv { get; init; }
    public double LnGeoMeanTcpv { get; init; }
    public double LnGeoMeanPav { get; init; }
    public double LnGeoMeanQangio { get; init; }

    public LeafSetName MemberSet { get; init; }

    public string Id { get; init; } // The synthetic identifier for the element, based on data row number, not a personal identifier in the study data.
    public List<Visit> Visits { get; init; }

    public double DTps { get; init; }
    public double DCac { get; init; }
    public double DNcpv { get; init; }
    public double DTcpv { get; init; }
    public double DPav { get; init; }
    public double DQangio { get; init; }
    public (double Td, bool isInfinite) TdTps { get; init; }
    public (double Td, bool isInfinite) TdCac { get; set; }
    public (double Td, bool isInfinite) TdNcpv { get; init; }
    public (double Td, bool isInfinite) TdTcpv { get; init; }
    public (double Td, bool isInfinite) TdPav { get; init; }
    public (double Td, bool isInfinite) TdQangio { get; init; }

    //LnTdCac is not valid since Td vars are already Ln transformed

    public bool IsBeta => SetRules.IsBeta(this);
    public bool IsAlpha => SetRules.IsAlpha(this); // Not Plaque regression

    public bool IsZeta => SetRules.IsZeta(this);
    public bool IsGamma => SetRules.IsGamma(this);
    public bool IsTheta => SetRules.IsTheta(this); // Smaller CAC increase
    public bool IsEta => SetRules.IsEta(this); // Larger CAC increase

    public override string ToString()
    {
        // T_d values are -infinity  half life and +infinity for +0 T_d

        var repVisits = $"{Visits[0]}\n{Visits[1]}";
        return $"Id: {Id} {MemberSet}:,, DTps {DTps:F3}, DCac {DCac:F3}, DNcpv {DNcpv:F3}, DTcpv {DTcpv:F3}, DPav {DPav:F3}, DQAng {DQangio:F3}"
               + $"\nhalf-life: ,, TdCac {TdCac:F4}, TdNcpv {TdNcpv:F4}, TdTps {TdTps:f4}, TdQangio {TdQangio:F4}"
               + $"\n{repVisits}";
    }
}