namespace DataMiner.TitleGrammar;

public enum RankKind
{
    None = 0,
    RankA = 1,
    RankD = 2
}

public enum UnaryOperator
{
    Plus,
    Minus
}

public enum BinaryOperator
{
    Add,
    Subtract,
    Multiply,
    Divide,
    Power
}

public abstract record TitleExpr
{
    public required int Column { get; init; }
}

public sealed record NumberExpr : TitleExpr
{
    public required double Value { get; init; }
    public required string Lexeme { get; init; }
}

public sealed record VariableExpr : TitleExpr
{
    public required string RawName { get; init; }
    public string? CanonicalName { get; init; }
    public int? VisitIndex { get; init; }
    public SetRef? Set { get; init; }
}

public sealed record SetRef
{
    public required string RawName { get; init; }
    public string? CanonicalName { get; init; }
    public required int TransitionIndex { get; init; }
    public required int Column { get; init; }
}

public sealed record CallExpr : TitleExpr
{
    public required string RawName { get; init; }
    public string? CanonicalName { get; init; }
    public required IReadOnlyList<TitleExpr> Arguments { get; init; }
}

public sealed record UnaryExpr : TitleExpr
{
    public required UnaryOperator Operator { get; init; }
    public required TitleExpr Operand { get; init; }
}

public sealed record BinaryExpr : TitleExpr
{
    public required BinaryOperator Operator { get; init; }
    public required TitleExpr Left { get; init; }
    public required TitleExpr Right { get; init; }
}

public sealed record GroupExpr : TitleExpr
{
    public required TitleExpr Inner { get; init; }
}

public abstract record TitleSide
{
    public required int Column { get; init; }
}

public sealed record RankSide : TitleSide
{
    public required RankKind Rank { get; init; }
    public required string RawName { get; init; }
}

public sealed record ExprSide : TitleSide
{
    public required TitleExpr Expression { get; init; }
}

public enum FitModel
{
    Linear = 0,
    Exp = 1,
    Power = 2,
    Log = 3
}

public enum OffsetForm
{
    None = 0,
    Shared = 1,
    Pair = 2,
    AxisX = 3,
    AxisY = 4,
    AxisXY = 5
}

public sealed record TitleModifier
{
    public required string RawName { get; init; }
    public required string RawValue { get; init; }
    public required int Column { get; init; }
    public OffsetForm OffsetForm { get; init; }
    public double? OffsetX { get; init; }
    public double? OffsetY { get; init; }
    public bool Unsigned { get; init; }
    public int OffsetColumn { get; init; }
    public int OffsetYColumn { get; init; }
    public string? OffsetToken { get; init; }
    public string? OffsetYToken { get; init; }
}

public sealed record ParsedTitle
{
    public required string Source { get; init; }
    public required TitleSide Dependent { get; init; }
    public required TitleSide Regressor { get; init; }
    public required string CanonicalDependent { get; init; }
    public required string CanonicalRegressor { get; init; }
    public required string CanonicalTitle { get; init; }
    public required string CanonicalBaseTitle { get; init; }
    public required string TitleId { get; init; }
    public required string BaseTitleId { get; init; }
    public FitSpec Fit { get; init; } = FitSpec.Linear;

    public bool IsRank => Dependent is RankSide || Regressor is RankSide;

    public RankKind DependentRank => Dependent is RankSide rank ? rank.Rank : RankKind.None;

    public RankKind RegressorRank => Regressor is RankSide rank ? rank.Rank : RankKind.None;
}
