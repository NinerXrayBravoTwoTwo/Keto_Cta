using Keto_Cta;

namespace KetoCtaTest;

internal static class SubjectTestHelper
{
    public static Subject TwoVisit(
        string id,
        double tps0,
        double cac0,
        double tps1,
        double cac1,
        double ncpv0 = 1,
        double ncpv1 = 1,
        double tcpv0 = 0,
        double tcpv1 = 0,
        double pav0 = 0,
        double pav1 = 0,
        double qangio0 = double.NaN,
        double qangio1 = double.NaN,
        double years0 = 0,
        double years1 = 1)
    {
        var values = SlotMap.Current.Allocate(2);
        values[SlotMap.Current.Slot("Tps", 0)] = tps0;
        values[SlotMap.Current.Slot("Cac", 0)] = cac0;
        values[SlotMap.Current.Slot("Ncpv", 0)] = ncpv0;
        values[SlotMap.Current.Slot("Tcpv", 0)] = tcpv0;
        values[SlotMap.Current.Slot("Pav", 0)] = pav0;
        values[SlotMap.Current.Slot("Qangio", 0)] = qangio0;
        values[SlotMap.Current.Slot("Years", 0)] = years0;
        values[SlotMap.Current.Slot("Tps", 1)] = tps1;
        values[SlotMap.Current.Slot("Cac", 1)] = cac1;
        values[SlotMap.Current.Slot("Ncpv", 1)] = ncpv1;
        values[SlotMap.Current.Slot("Tcpv", 1)] = tcpv1;
        values[SlotMap.Current.Slot("Pav", 1)] = pav1;
        values[SlotMap.Current.Slot("Qangio", 1)] = qangio1;
        values[SlotMap.Current.Slot("Years", 1)] = years1;
        return Subject.Create(id, 2, values);
    }
}
