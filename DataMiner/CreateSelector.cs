using DataMiner.TitleGrammar;
using Keto_Cta;

namespace DataMiner
{
    public class CreateSelector
    {
        public CreateSelector(string dependentVsRegressor)
        {
            Compiled = TitleCompiler.Compile(dependentVsRegressor);
            Title = Compiled.Parsed.CanonicalTitle;
            DependentRank = Compiled.Parsed.DependentRank;
            RegressorRank = Compiled.Parsed.RegressorRank;
            YSelector = SideSelector(Compiled.Dependent);
            XSelector = SideSelector(Compiled.Regressor);
        }

        public Func<Subject, (string id, double x, double y)> Selector
        {
            get
            {
                return e =>
                {
                    var (idx, x) = XSelector(e);
                    var (idy, y) = YSelector(e);
                    return (idx, x, y);
                };
            }
        }

        private Func<Subject, (string id, double x)> XSelector { get; }

        private Func<Subject, (string id, double y)> YSelector { get; }

        private static Func<Subject, (string id, double z)> SideSelector(CompiledSide side)
        {
            if (side.IsRank)
                return e => (e.Id, 0);

            var evaluate = side.Evaluate ?? throw new InvalidOperationException("Compiled side has no evaluator.");
            return e => (e.Id, evaluate(e));
        }

        public string Title { get; init; }

        public override string ToString() => Title;

        public CompiledTitle Compiled { get; }

        public RankKind DependentRank { get; }

        public RankKind RegressorRank { get; }

        public bool IsDepRegByRank
            => DependentRank is RankKind.RankA or RankKind.RankD
               || RegressorRank is RankKind.RankA or RankKind.RankD;
    }
}
