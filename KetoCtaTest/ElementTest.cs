using Keto_Cta;

namespace KetoCtaTest;

public class ElementTest(ITestOutputHelper testOutputHelper)
{
    private readonly ITestOutputHelper _testOutputHelper = testOutputHelper;

    [Fact]
    public void Participant_Constructor_ValidParameters_ShouldCreateInstance()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 0, 0, 0, ncpv0: 9.3, ncpv1: 18.8, pav0: 0.004, pav1: 0.007);
        Assert.NotNull(element);
        Assert.Equal("d4e5f", element.Id);
        Assert.Equal(2, element.VisitCount);
        _testOutputHelper.WriteLine(element.ToString());
    }

    [Fact]
    public void Participant_Constructor_VisitsLessThanTwo_ShouldThrowArgumentException()
    {
        var values = SlotMap.Current.Allocate(1);
        var exception = Assert.Throws<ArgumentException>(() => Subject.Create("d4e5f", 1, values));
        Assert.Contains("visits 0 and 1", exception.Message);
    }

    [Fact]
    public void Participant_Constructor_NullValues_ShouldThrowArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => Subject.Create("d4e5f", 2, null!));
        Assert.Equal("Value cannot be null. (Parameter 'values')", exception.Message);
    }

    [Fact]
    public void ToString_ValidData_ShouldReturnExpectedString()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 0, 0, 0, ncpv0: 9.3, ncpv1: 18.8, pav0: 0.004, pav1: 0.007);
        _testOutputHelper.WriteLine(element.ToString());

        var result = element.ToString();
        Assert.Contains("Id: d4e5f", result);
        Assert.Equal(2, element.VisitCount);
    }

    [Fact]
    public void Participant_Constructor_NullParticipantId_ShouldThrowArgumentNullException()
    {
        var subject = SubjectTestHelper.TwoVisit("d4e5f", 0, 0, 0, 0, ncpv0: 9.3, ncpv1: 18.8, pav0: 0.004, pav1: 0.007);
        var exception = Assert.Throws<ArgumentNullException>(() => Subject.Create(null!, 2, subject.Values));
        Assert.Equal("Value cannot be null. (Parameter 'id')", exception.Message);
    }

    [Fact]
    public void IsZeta_ValidData_ShouldReturnTrue()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 1, 1, 0, 0, ncpv0: 9.3, ncpv1: 18.8, pav0: 0.004, pav1: 0.007);
        Assert.True(element.IsZeta);
    }

    [Fact]
    public void IsZeta_InvalidData_ShouldReturnFalse()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 0, 1, 1, ncpv0: 18.8, ncpv1: 19.3, pav0: 0.002, pav1: 0.007);
        Assert.False(element.IsZeta);
    }

    [Fact]
    public void ElementIsBetaSetIfAllCleerlyValuesAreZero()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 0, 0, 0, ncpv0: 0, ncpv1: 0);
        Assert.True(element.IsGamma, $"Element should be in Gamma set when all values are zero. {element.MemberSet}");
    }

    [Fact]
    public void IsAlpha_ZetaFalse_AlphaTrue()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 0, 0, 0, ncpv0: 0, ncpv1: 0);
        _testOutputHelper.WriteLine(element.ToString());
        Assert.False(element.IsZeta, "Is not supposed to be Zeta");
    }

    [Fact]
    public void IsGammaLimit_ReturnTrue()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 21, 0, 21, ncpv0: 0, ncpv1: 0);
        _testOutputHelper.WriteLine(element.ToString());

        Assert.False(element.IsGamma, "Is not supposed to be Gamma");
        Assert.Equal(0, element.Get("Cac", 1) - element.Get("Cac", 0));

        var lowTpc = RandomGen.Next(0, 10);
        element = SubjectTestHelper.TwoVisit("d4e5f", lowTpc, 0, RandomGen.Next(lowTpc, 10), 0, ncpv0: 0, ncpv1: 0);
        _testOutputHelper.WriteLine(element.ToString());

        Assert.True(element.IsGamma, " Expected both visits to have CAC = 0");
    }

    [Fact]
    public void IsBetaLimit_ReturnTrue()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 21, 0, 21, ncpv0: 0, ncpv1: 0);
        _testOutputHelper.WriteLine(element.ToString());

        Assert.False(element.IsGamma, "Is not supposed to be Gamma");
        Assert.Equal(0, element.Get("Cac", 1) - element.Get("Cac", 0));
    }

    [Fact]
    public void IsEtaLimit_ReturnTrue()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 21, 0, 32, ncpv0: 0, ncpv1: 0);
        _testOutputHelper.WriteLine(element.ToString());

        Assert.True(element.IsEta, "Expected result to belong to Eta");
        Assert.Equal(11, element.Get("Cac", 1) - element.Get("Cac", 0));
    }

    [Fact]
    public void IsThetaLimit_ReturnTrue()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 21, 0, 31, ncpv0: 0, ncpv1: 0);
        _testOutputHelper.WriteLine(element.ToString());
        Assert.True(element.MemberSet == LeafSetName.Theta, "Expected result to belong to Theta");
        Assert.True(element.IsTheta, "Expected result to belong to Theta");
        Assert.Equal(10, element.Get("Cac", 1) - element.Get("Cac", 0));
    }

    [Fact]
    public void IsThetaLimit_ReturnFalse()
    {
        var element = SubjectTestHelper.TwoVisit("d4e5f", 0, 21, 0, 32, ncpv0: 0, ncpv1: 0);
        _testOutputHelper.WriteLine(element.ToString());
        Assert.False(element.MemberSet == LeafSetName.Theta, "element.MemberSet == SetName.Theta");
        Assert.False(element.IsTheta, "element is supposed to be Beta");
        Assert.Equal(11, element.Get("Cac", 1) - element.Get("Cac", 0));
    }
}
