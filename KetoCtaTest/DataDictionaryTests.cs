using Keto_Cta;

namespace KetoCtaTest;

public class DataDictionaryTests
{
    [Fact]
    public void EmbeddedDictionaryLoadsTheQuantMeasures()
    {
        var dictionary = DataDictionary.Current;

        Assert.Equal("Tps", dictionary.FindByHeaderStem("Total_Plaque_Score")!.Name);
        Assert.Equal("Cac", dictionary.FindByHeaderStem("CAC")!.Name);
        Assert.Equal("Ncpv", dictionary.FindByHeaderStem("Non_Calcified_Plaque_Volume")!.Name);
        Assert.Equal("Tcpv", dictionary.FindByHeaderStem("Total_Calcified_Plaque_Volume")!.Name);
        Assert.Equal("Pav", dictionary.FindByHeaderStem("Percent_Atheroma_Volume")!.Name);
        Assert.Equal("integer", dictionary.FindByName("Tps")!.Type);
        Assert.Equal("integer", dictionary.FindByName("Cac")!.Type);
        Assert.Equal("number", dictionary.FindByName("Ncpv")!.Type);
        Assert.Equal("Years", dictionary.FindByHeaderStem("Years")!.Name);
        Assert.Equal("number", dictionary.FindByName("Years")!.Type);
        Assert.Equal("years", dictionary.FindByName("Years")!.Unit);
    }

    [Fact]
    public void HeaderStemLookupIsCaseInsensitive()
    {
        Assert.Equal("Cac", DataDictionary.Current.FindByHeaderStem("cac")!.Name);
        Assert.Equal("Tps", DataDictionary.Current.FindByHeaderStem("total_plaque_score")!.Name);
    }

    [Theory]
    [InlineData("CAC", "Cac")]
    [InlineData("Total_Plaque_Score", "TotalPlaqueScore")]
    [InlineData("Non_Calcified_Plaque_Volume", "NonCalcifiedPlaqueVolume")]
    [InlineData("Qangio", "Qangio")]
    public void DefaultNameComesFromTheHeaderStem(string stem, string expected)
    {
        Assert.Equal(expected, DataDictionary.DefaultNameFromStem(stem));
    }

    [Fact]
    public void AliasOverridesTheDefaultStemName()
    {
        var tps = DataDictionary.Current.FindByName("Tps");
        Assert.NotNull(tps);
        Assert.Equal("Total_Plaque_Score", tps!.HeaderStem);
        Assert.Equal("Tps", tps.Alias);
        Assert.NotEqual(DataDictionary.DefaultNameFromStem(tps.HeaderStem), tps.Name);
    }

    [Fact]
    public void MissingAliasUsesTheDefaultStemName()
    {
        const string json = """
            {
              "variables": [
                { "headerStem": "CAC", "type": "integer", "unit": "Agatston", "description": "calcium" }
              ]
            }
            """;

        var dictionary = DataDictionary.Parse(json);
        var cac = dictionary.FindByHeaderStem("CAC");
        Assert.NotNull(cac);
        Assert.Equal("Cac", cac!.Name);
        Assert.Null(cac.Alias);
    }
}
