using DataMiner;
using DataMiner.TitleGrammar;
using LinearRegression;

namespace KetoCtaTest
{
    [Trait("Category", "Integration")]
    public class RankRegDepTest(ITestOutputHelper testOutputHelper)
    {
        [Fact]
        public void ConvertRankTest()
        {
            // Arrange
            const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
            var goldMiner = new GoldMiner(path);

            const string title = "Ncpv1 - Ncpv0 vs. RankD";
            var selector = new CreateSelector(title);
            var cor = new RankSelector(selector, goldMiner.Eta);

            // Act 1
            Assert.True(cor.IsRegRank);
            Assert.False(cor.IsDepRank);
            Assert.False(cor.IsAsc);


            foreach (var (id, x, y) in cor.RawDataPoints)
            {
                testOutputHelper.WriteLine($"sel- Element ID: {id}, X: {x}, Y: {y}");
            }

            testOutputHelper.WriteLine("");
            foreach (var (id, x, y) in cor.DataPoints)
            {
                testOutputHelper.WriteLine($"new- Element ID: {id}, X: {x}, Y: {y}");
            }

            Assert.NotEqual(0, cor.DataPoints[^1].y);
            Assert.Equal(6.3, cor.DataPoints[^1].y, 0.300);

            for (var x = 0; x < cor.DataPoints.Length - 1; x++) Assert.Equal(x + 1, cor.DataPoints[x].x);

            // Assert
            var regression = new RegressionPvalue(cor.DataPoints.ToList());

            // Act 2
            Assert.NotNull(selector);
            Assert.NotNull(regression);
            Assert.Equal(1.500e-12, regression.PValue, 3.0e-14);
            testOutputHelper.WriteLine($"Regression: {regression}");
        }

        [Fact]
        public void ConvertRankDepTest()
        {
            // Arrange
            const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
            var goldMiner = new GoldMiner(path);

            const string title = "RankD vs. Ncpv1 - Ncpv0";
            var selector = new CreateSelector(title);
            var cor = new RankSelector(selector, goldMiner.Eta);

            // Act 1
            Assert.True(cor.IsDepRank);
            Assert.False(cor.IsRegRank);
            Assert.False(cor.IsAsc);


            foreach (var (id, x, y) in cor.RawDataPoints)
            {
                testOutputHelper.WriteLine($"sel- Element ID: {id}, X: {x}, Y: {y}");
            }

            testOutputHelper.WriteLine("");
            foreach (var (id, x, y) in cor.DataPoints)
            {
                testOutputHelper.WriteLine($"new- Element ID: {id}, X: {x}, Y: {y}");
            }

            Assert.NotEqual(0, cor.DataPoints[^1].x);
            Assert.Equal(6.3, cor.DataPoints[^1].x, 0.300);

            for (var x = 0; x < cor.DataPoints.Length - 1; x++) Assert.Equal(x + 1, cor.DataPoints[x].y);

            // Assert
            var regression = new RegressionPvalue(cor.DataPoints.ToList());

            // Act 2
            Assert.NotNull(selector);
            Assert.NotNull(regression);
            Assert.Equal(1.500e-12, regression.PValue, 3.0e-14);
            testOutputHelper.WriteLine($"Regression: {regression}");
        }

        [Fact]
        public void SimpleDataSetRegRankALookup()
        {
            // Arrange
            const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
            var goldMiner = new GoldMiner(path);

            const string title = "Cac1 - Cac0 vs. RankA";
            var selector = new CreateSelector(title);
            var selResult = goldMiner.Zeta.Select(selector.Selector);

            // Act 1
            Assert.Equal(RankKind.RankA, selector.RegressorRank);
            Assert.NotEqual(RankKind.RankA, selector.DependentRank);
            Assert.NotEqual(RankKind.RankD, selector.DependentRank);
            Assert.Equal(RankKind.None, selector.DependentRank);

            var enumerable = selResult as (string id, double x, double y)[] ?? selResult.ToArray();
            var valueTuples = selResult as (string id, double x, double y)[] ?? enumerable.ToArray();

            Assert.Equal(-6, valueTuples[0].y);  // TODO: This is a bit brittle, but it verifies that the correct data is being selected and transformed before the regression.
            var newTuples = valueTuples.OrderBy(t => t.y).Select((t, index) => (t.id, x: (double)(index + 1), t.y))
                .ToArray();
            foreach (var (id, x, y) in valueTuples)
            {
                testOutputHelper.WriteLine($"sel- Element ID: {id}, X: {x}, Y: {y}");
            }

            testOutputHelper.WriteLine("");
            foreach (var (id, x, y) in newTuples)
            {
                testOutputHelper.WriteLine($"new- Element ID: {id}, X: {x}, Y: {y}");
            }

            Assert.NotEqual(0, newTuples[0].y);
            Assert.Equal(-19, newTuples[0].y);

            for (var x = 0; x < newTuples.Length - 1; x++)
                Assert.Equal(x + 1, newTuples[x].x);

            var xyList = newTuples
                .Select(tuple => (tuple.x, tuple.y))
                .ToList();

            // Assert
            // Assert
            var regression = new RegressionPvalue(xyList);

            // Act 2
            Assert.NotNull(selResult);
            Assert.NotEmpty(xyList);
            Assert.NotNull(regression);
            Assert.Equal(0.006867, regression.PValue, 0.00012);
            testOutputHelper.WriteLine($"Regression: {regression}");
        }

        [Fact]
        public void SimpleDataSetRegRandDLookup()
        {
            // Arrange
            const string path = "TestData/keto-cta-quant-and-semi-quant.csv";
            var goldMiner = new GoldMiner(path);

            const string title = "Ncpv1 - Ncpv0 vs. RankD";
            var selector = new CreateSelector(title);
            var selResult = goldMiner.Eta.Select(selector.Selector);

            // Act 1
            Assert.Equal(RankKind.RankD, selector.RegressorRank);
            Assert.NotEqual(RankKind.RankD, selector.DependentRank);
            Assert.NotEqual(RankKind.RankA, selector.DependentRank);
            Assert.Equal(RankKind.None, selector.DependentRank);

            var enumerable = selResult as (string id, double x, double y)[] ?? selResult.ToArray();
            var valueTuples = selResult as (string id, double x, double y)[] ?? enumerable.ToArray();

            Assert.NotEqual(0, valueTuples[0].y);

            var newTuples = valueTuples.OrderByDescending(t => t.y)
                .Select((t, index) => (t.id, x: (double)(index + 1), t.y))
                .ToArray();

            foreach (var (id, x, y) in valueTuples)
            {
                testOutputHelper.WriteLine($"sel- Element ID: {id}, X: {x}, Y: {y}");
            }

            testOutputHelper.WriteLine("");
            foreach (var (id, x, y) in newTuples)
            {
                testOutputHelper.WriteLine($"new- Element ID: {id}, X: {x}, Y: {y}");
            }

            Assert.NotEqual(0, newTuples[^1].y);
            Assert.Equal(6.3, newTuples[^1].y, 6.2);

            for (var x = 0; x < newTuples.Length - 1; x++) Assert.Equal(x + 1, newTuples[x].x);

            var xyList = newTuples.Select(tuple => (tuple.x, tuple.y)).ToList();

            // Assert
            var regression = new RegressionPvalue(xyList);

            // Act 2
            Assert.NotNull(selResult);
            Assert.NotEmpty(xyList);
            Assert.NotNull(regression);
            Assert.Equal(1.500e-12, regression.PValue, 3.0e-14);
            testOutputHelper.WriteLine($"Regression: {regression}");
        }

    }
}