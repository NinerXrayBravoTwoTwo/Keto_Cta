namespace KetoCtaTest;

using Keto_Cta;

public class SerializationJsonTest(ITestOutputHelper testOutputHelper)
{
    private readonly ITestOutputHelper _testOutputHelper = testOutputHelper;

    [Fact]
    public void SerializeSubject()
    {
        var subject = SubjectTestHelper.TwoVisit("123", 10, 20, 11, 21, ncpv0: 30.5, ncpv1: 31.5, tcpv0: 40.5, tcpv1: 41.5, pav0: 50.5, pav1: 51.5, qangio0: 0, qangio1: 0);
        subject.Set("Heartflow", 0, 0);
        subject.Set("Heartflow", 1, 0);
        var json = System.Text.Json.JsonSerializer.Serialize(subject);
        _testOutputHelper.WriteLine(json);
        Assert.NotNull(json);
        Assert.Contains("123", json);
    }
}
