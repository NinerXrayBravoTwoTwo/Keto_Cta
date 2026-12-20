namespace KetoCtaTest;

using Keto_Cta;


public class SerializationJsonTest(ITestOutputHelper testOutputHelper)
{
    private readonly ITestOutputHelper _testOutputHelper = testOutputHelper;
    // use MineRegressionsWithGoldMiner to generate attributes for Json serialization tests

    #region Visit Serialization Tests
    [Fact]
    public void SerializeVisit()
    {
        // Qangio, Heartflow, and Years are passed as finite values so the default
        // JSON serializer can write the visit. NaN still needs named floating literals.
        var visit = new Visit("123", DateTime.Now, 10, 20, 30.5, 40.5, 50.5, 0, 0, 0);
        var json = System.Text.Json.JsonSerializer.Serialize(visit);
        _testOutputHelper.WriteLine(json);
        Assert.NotNull(json);
        Assert.Contains("123", json);

    }
    #endregion

}