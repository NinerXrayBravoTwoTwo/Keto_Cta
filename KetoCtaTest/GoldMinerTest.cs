using DataMiner;
using Keto_Cta;

namespace KetoCtaTest
{
    [Trait("Category", "Integration")]
    public class GoldMinerTest(ITestOutputHelper testOutputHelper)
    {
        //private readonly SelectorTest _selectorTest = new SelectorTest(testOutputHelper);

        [Fact]
        public void Dust_ValidSetNameAndChartTitle_ReturnsDust()
        {
            var miner = new GoldMiner("TestData/keto-cta-quant-and-semi-quant.csv"); // Assume test.csv populates datasets
            var dust = miner.AuDust(SetName.Omega, "Tps0 vs. Tps1 - Tps0");
            Assert.NotNull(dust);
            Assert.Equal(SetName.Omega, dust.SetName);
            Assert.Equal("Tps0 vs. Tps1 - Tps0", dust.RegressionName);
        }

        [Fact]
        public void Dust_UnsupportedSetName_ReturnsNull()
        {
            var miner = new GoldMiner("TestData/keto-cta-quant-and-semi-quant.csv");
            var dust = miner.AuDust((SetName)999, "Tps0 vs. Tps1 - Tps0");
            Assert.Null(dust);
        }

        [Fact]
        public void Dust_InvalidChartTitle_ThrowsArgumentException()
        {
            var miner = new GoldMiner("TestData/keto-cta-quant-and-semi-quant.csv");
            var result = miner.AuDust(SetName.Omega, "Tps0");
            Assert.Null(result);
        }

        [Fact]
        public void CreateSelector_ValidChartTitle_SetsNonNullSelector()
        {
            var selector = new CreateSelector("Tps0 vs. Tps1 - Tps0");
            Assert.NotNull(selector.Selector);

        }


        [Fact]
        public void Dust_NullChartTitle_ThrowsArgumentException()
        {
            var miner = new GoldMiner("TestData/keto-cta-quant-and-semi-quant.csv");
            Assert.Throws<NullReferenceException>(() => miner.AuDust(SetName.Omega, null));
        }

        [Fact]
        public void GoldMiner_RegressionTest()
        {
            const string filePath = "TestData/keto-cta-quant-and-semi-quant.csv";
            var goldMiner = new GoldMiner(filePath);
            Assert.NotNull(goldMiner);
            Assert.NotEmpty(goldMiner.Omega);
            Assert.NotEmpty(goldMiner.Alpha);
            Assert.NotEmpty(goldMiner.Beta);
            Assert.NotEmpty(goldMiner.Zeta);
            Assert.NotEmpty(goldMiner.Gamma);
            Assert.NotEmpty(goldMiner.Theta);
            Assert.NotEmpty(goldMiner.Eta);
            Assert.Equal(99, goldMiner.Omega.Length);
            Assert.Equal(99, goldMiner.Alpha.Length + goldMiner.Zeta.Length);
            testOutputHelper.WriteLine($"Omega Count: {goldMiner.Omega.Length}");
            testOutputHelper.WriteLine($"Alpha Count: {goldMiner.Alpha.Length}");
            testOutputHelper.WriteLine($"Zeta Count: {goldMiner.Zeta.Length}");
            testOutputHelper.WriteLine($"Beta Count: {goldMiner.Beta.Length}");
            testOutputHelper.WriteLine($"Gamma Count: {goldMiner.Gamma.Length}");
            testOutputHelper.WriteLine($"Theta Count: {goldMiner.Theta.Length}");
            testOutputHelper.WriteLine($"Eta Count: {goldMiner.Eta.Length}");
        }


        [Fact]
        public void GoldDustTest()
        {
            var mine = new GoldMiner("TestData/keto-cta-quant-and-semi-quant.csv");
            var result = new List<Dust>();
            result.AddRange(mine.GoldDust("Ncpv1 - Ncpv0 vs. Cac1 - Cac0"));
            result.AddRange(mine.GoldDust("Ln(Ncpv1 - Ncpv0) vs. Ln(Cac1 - Cac0)"));
            Assert.NotNull(result);
            Assert.Equal(16, result.Count());

            foreach (var dust in result)
            {
                testOutputHelper.WriteLine(dust.ToString());
            }

        }


    }
}
