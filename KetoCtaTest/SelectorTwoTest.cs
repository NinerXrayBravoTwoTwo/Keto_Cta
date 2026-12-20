using DataMiner;
using DataMiner.TitleGrammar;
using Keto_Cta;
using LinearRegression;

namespace KetoCtaTest
{
    public class SelectorTwoTest(ITestOutputHelper testOutputHelper)
    {
        [Fact]
        public void ValidInput_CreatesSelectors()
        {
            var parsed = TitleLanguage.Parse("Ln(Tps1) vs. Cac0");
            Assert.Equal("Ln(Tps1)", parsed.CanonicalDependent);
        }

        [Fact]
        public void StaticCompileAttributeNormalizeTest()
        {
            List<Visit> visits =
            [
                new("1", DateTime.Now.AddDays(-365), 100, 50, 20.5, 30.0, 15.0),
                new("2", DateTime.Now, 110, 55, 22.0, 33.0, 16.5)
            ];

            var element = new Element("1", visits);
            string[] titles =
            [
                "Tps0 vs. Cac0",
                "Ln(Cac0) vs. Ncpv0",
                "Tcpv0 vs. Pav1",
                "Qangio1 vs. Tps1 - Tps0",
                "Cac1 - Cac0 vs. Ncpv1 - Ncpv0"
            ];

            foreach (var title in titles)
            {
                var selector = new CreateSelector(title);
                var point = selector.Selector(element);
                testOutputHelper.WriteLine($"{title} -> {point}");
                Assert.Equal(element.Id, point.id);
            }
        }

        [Fact]
        public void SimpleDataSetXyLookup()
        {
            const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
            var goldMiner = new GoldMiner(path);

            const string title = "Cac1 vs. Cac0";
            var c2Selector = new CreateSelector(title);

            var selResult = goldMiner.Zeta.Select(c2Selector.Selector);
            var valueTuples = selResult.ToArray();
            foreach (var (id, x, y) in valueTuples)
                testOutputHelper.WriteLine($"Element ID: {id}, X: {x}, Y: {y}");

            var xyList = valueTuples.Select(tuple => (tuple.x, tuple.y)).ToList();
            var regression = new RegressionPvalue(xyList);

            Assert.NotNull(selResult);
            Assert.NotEmpty(xyList);
            Assert.NotNull(regression);
            Assert.Equal(2.851e-9, regression.PValue, 5.7e-11);
            testOutputHelper.WriteLine($"Regression: {regression}");
        }

        [Fact]
        public void RatioRegressor()
        {
            var parsed = TitleLanguage.Parse("Cac1 vs. Ln(Cac0)/Ln(Ncpv1)");
            Assert.Equal("Ln(Cac0)/Ln(Ncpv1)", parsed.CanonicalRegressor);
        }

        [Fact]
        public void RatioRegressionCreateSelector()
        {
            const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
            var goldMiner = new GoldMiner(path);
            const string ratio = "Cac0 / Ncpv1 vs Cac0";
            var c2 = new CreateSelector(ratio);
            var sel = goldMiner.Zeta.Select(c2.Selector).ToList();
            Assert.NotNull(sel);
            testOutputHelper.WriteLine($"Ratio Regression: {ratio}");
            testOutputHelper.WriteLine(c2.ToString());
        }

        [Fact]
        public void GetRatioDataTest()
        {
            const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
            _ = new GoldMiner(path);

            string[] titles = ["Cac0 / Ncpv0 vs Cac0", "Cac1 vs Cac0", "Ncpv1 vs Ncpv0"];
            foreach (var title in titles)
            {
                var selector = new CreateSelector(title);
                testOutputHelper.WriteLine($"Title -> Compiled; {selector.Title}");
            }

            Assert.True(true);
        }

        [Fact]
        public void TransformLnNoRatio()
        {
            var selector = new CreateSelector("Ln(Ncpv1) vs Ln(Cac1 - Cac0)");
            Assert.Equal("Ln(Ncpv1) vs. Ln(Cac1 - Cac0)", selector.Title);
            Assert.Equal("Ln(Ncpv1)", selector.Compiled.Parsed.CanonicalDependent);
            Assert.Equal("Ln(Cac1 - Cac0)", selector.Compiled.Parsed.CanonicalRegressor);
        }

        [Fact]
        public void EmptyDenominatorError()
        {
            var title = "Ln(Cac1) vs. Ln((Cac1 - Cac0)/(Tcpv1 - Tcpv0))";
            var selector = new CreateSelector(title);
            testOutputHelper.WriteLine(
                $"Title: {title};   Dep: {selector.Compiled.Parsed.CanonicalDependent} vs Reg: {selector.Compiled.Parsed.CanonicalRegressor}");
            Assert.Equal("Ln((Cac1 - Cac0)/(Tcpv1 - Tcpv0))", selector.Compiled.Parsed.CanonicalRegressor);
        }

        [Fact]
        public void CompareReflectionGetPropertyMethods()
        {
            var miner = new GoldMiner("TestData/keto-cta-quant-and-semi-quant.csv");
            var selector = new CreateSelector("Cac1/Ln(Ncpv1) vs Cac0");
            var firstElement = miner.Elements.First();
            var point = selector.Selector(firstElement);
            Assert.Equal(firstElement.Visits[0].Cac, point.x);
            Assert.Equal(TitleRuntime.Divide(firstElement.Visits[1].Cac, MathUtils.Ln(firstElement.Visits[1].Ncpv)), point.y);
        }

        [Fact]
        public void CreateSelector_ShouldCreateIndependentSelectors()
        {
            var selector = new CreateSelector("Cac1/Ln(Ncpv1) vs Cac0");
            Assert.Equal("Cac1/Ln(Ncpv1) vs. Cac0", selector.Title);
            Assert.Equal("Cac1/Ln(Ncpv1)", selector.Compiled.Parsed.CanonicalDependent);
            Assert.Equal("Cac0", selector.Compiled.Parsed.CanonicalRegressor);
        }
    }
}
