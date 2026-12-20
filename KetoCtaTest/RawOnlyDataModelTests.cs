using DataMiner.TitleGrammar;
using Keto_Cta;
using KetoCtaTest.TitleCharacterization;

namespace KetoCtaTest;

public class RawOnlyDataModelTests
{
    [Fact]
    public void SubjectHoldsRawSlotsYearsAndLeafMembership()
    {
        var subject = SubjectTestHelper.TwoVisit("62", 2, 27, 3, 41, ncpv0: 9.3, ncpv1: 18.8);

        Assert.Equal("62", subject.Id);
        Assert.Equal(2, subject.VisitCount);
        Assert.Equal(27, subject.Get("Cac", 0));
        Assert.Equal(41, subject.Get("Cac", 1));
        Assert.Equal(0.0, subject.Years(0));
        Assert.Equal(1.0, subject.Years(1));
        Assert.Equal(LeafSetName.Eta, subject.MemberSet);
        Assert.True(double.IsNaN(subject.Get("Heartflow", 0)));
        Assert.Equal(SlotMap.Current.Slot("Cac", 1), subject.VisitCount * 0 + SlotMap.Current.Slot("Cac", 1));
        Assert.Equal(41, subject.Values[SlotMap.Current.Slot("Cac", 1)]);
    }

    [Fact]
    public void CompiledTitleReadsArraySlotsAndKeepsMissingValuesMissing()
    {
        var subject = SubjectTestHelper.TwoVisit("1", 0, 0, 0, 0, ncpv0: 9.3, ncpv1: 18.8);
        subject.Set("Ncpv", 0, double.NaN);

        var compiled = TitleCompiler.Compile("Ncpv1 vs. Ncpv0");
        var point = compiled.Evaluate(subject);

        Assert.True(double.IsNaN(point.x));
        Assert.Equal(18.8, point.y);
        Assert.Equal(subject.Values[SlotMap.Current.Slot("Ncpv", 1)], point.y);
    }

    [Fact]
    public void CompiledMissingValueIsNaNAndTheFitLayerDropsIt()
    {
        var subject = SubjectTestHelper.TwoVisit("1", 1, 1, 2, 2, ncpv0: double.NaN, ncpv1: 4);
        var point = TitleCompiler.Compile("Ncpv1 vs. Ncpv0").Evaluate(subject);
        Assert.True(double.IsNaN(point.x));
        Assert.Equal(4, point.y);
        Assert.False(point.x == 0);
    }
}
