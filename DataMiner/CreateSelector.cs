using DataMiner.TitleGrammar;
using Keto_Cta;

public enum Token
{
    None = 0,
    Visit = 1,
    Element = 2,
    Ratio = 3,
    LnRatio = 4,
    GeoMean = 5,
    RankA = 6,
    RankD = 7
}

namespace DataMiner
{
    public class CreateSelector
    {
        public CreateSelector(string dependentVsRegressor)
        {
            Compiled = TitleCompiler.Compile(dependentVsRegressor);
            Title = Compiled.Parsed.CanonicalTitle;
            DependentCompile = TokenFor(Compiled.Parsed.Dependent);
            RegressorCompile = TokenFor(Compiled.Parsed.Regressor);
            YSelector = SideSelector(Compiled.Dependent);
            XSelector = SideSelector(Compiled.Regressor);
        }

        public Func<Element, (string id, double x, double y)> Selector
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

        private Func<Element, (string id, double x)> XSelector { get; }

        private Func<Element, (string id, double y)> YSelector { get; }

        private static Func<Element, (string id, double z)> SideSelector(CompiledSide side)
        {
            if (side.IsRank)
                return e => (e.Id, 0);

            var evaluate = side.Evaluate ?? throw new InvalidOperationException("Compiled side has no evaluator.");
            return e => (e.Id, evaluate(e));
        }

        public string Title { get; init; }

        public override string ToString() => Title;

        public CompiledTitle Compiled { get; }

        public (Token token, string numerator, string denominator) DependentCompile { get; }

        public (Token token, string numerator, string denominator) RegressorCompile { get; }

        public bool IsDepRegByRank
            => DependentCompile.token is Token.RankA or Token.RankD
               || RegressorCompile.token is Token.RankA or Token.RankD;

        private static (Token token, string numerator, string denominator) TokenFor(TitleSide side)
        {
            if (side is RankSide { Rank: RankKind.RankA } rankA)
                return (Token.RankA, rankA.RawName, string.Empty);
            if (side is RankSide { Rank: RankKind.RankD } rankD)
                return (Token.RankD, rankD.RawName, string.Empty);

            var expr = ((ExprSide)side).Expression;
            var token = Classify(expr);
            return (token, CanonicalPrinter.PrintSide(side), string.Empty);
        }

        private static Token Classify(TitleExpr expr)
        {
            expr = Unwrap(expr);
            return expr switch
            {
                VariableExpr => Token.Visit,
                CallExpr { CanonicalName: "Ln" } call when Unwrap(call.Arguments[0]) is BinaryExpr { Operator: BinaryOperator.Divide }
                    => Token.LnRatio,
                BinaryExpr { Operator: BinaryOperator.Divide } => Token.Ratio,
                _ => Token.Element
            };
        }

        private static TitleExpr Unwrap(TitleExpr expr)
        {
            while (expr is GroupExpr group)
                expr = group.Inner;
            return expr;
        }
    }
}
