namespace DataMiner.Store;

public sealed class RunRecord
{
    public string Type { get; set; } = "run";
    public int Schema { get; set; } = 1;
    public required string RunId { get; set; }
    public required string CreatedAt { get; set; }
    public string? FinishedAt { get; set; }
    public required string Status { get; set; }
    public string? Purpose { get; set; }
    public string[] Tags { get; set; } = [];
    public string? App { get; set; }
    public string? Preset { get; set; }
    public required string DatasetId { get; set; }
    public DatasetFileRecord[] DatasetFiles { get; set; } = [];
    public string? KetoCtaCommit { get; set; }
    public bool Dirty { get; set; }
    public string? LrVersion { get; set; }
    public int GrammarVersion { get; set; } = 1;
    public int SemanticsVersion { get; set; } = 1;
    public int TitlesRequested { get; set; }
    public int TitlesRejected { get; set; }
    public int TitlesDropped { get; set; }
}

public sealed class DatasetFileRecord
{
    public required string Name { get; set; }
    public required string Sha256 { get; set; }
    public int Rows { get; set; }
}

public sealed class GroupRecord
{
    public string Type { get; set; } = "group";
    public int Schema { get; set; } = 1;
    public required string GroupId { get; set; }
    public required string DatasetId { get; set; }
    public int N { get; set; }
    public string[] MemberIds { get; set; } = [];
    public GroupDeclaration? Declared { get; set; }
}

public sealed class GroupDeclaration
{
    public required string Name { get; set; }
    public required string Rule { get; set; }
    public string Source { get; set; } = "builtin";
    public string? RunId { get; set; }
    public string? At { get; set; }
    public int[] Visits { get; set; } = [0, 1];
}

public sealed class FitRecord
{
    public string Type { get; set; } = "fit";
    public int Schema { get; set; } = 2;
    public required string FitId { get; set; }
    public required string RunId { get; set; }
    public required string TitleId { get; set; }
    public required string Title { get; set; }
    public required string BaseTitle { get; set; }
    public required string BaseTitleId { get; set; }
    public required string Model { get; set; }
    public required string Transform { get; set; }
    public Dictionary<string, string> ModelOptions { get; set; } = [];
    public string? LrVersion { get; set; }
    public required string GroupId { get; set; }
    public required string Status { get; set; }
    public string? Message { get; set; }
    public int NGroup { get; set; }
    public int NRaw { get; set; }
    public int N { get; set; }
    public int NExcluded { get; set; }
    public FitParameter[] Parameters { get; set; } = [];
    public FitLinearized? Linearized { get; set; }
    public FitSums? Sums { get; set; }
    public string? ResultHash { get; set; }
}

public sealed class FitParameter
{
    public required string Name { get; set; }
    public double? Value { get; set; }
    public required string Space { get; set; }
}

public sealed class FitLinearized
{
    public double? Slope { get; set; }
    public double? Intercept { get; set; }
    public double? SlopeSE { get; set; }
    public double? InterceptSE { get; set; }
    public double? SlopeP { get; set; }
    public double? InterceptP { get; set; }
    public double? R { get; set; }
    public double? RSquared { get; set; }
    public double? AdjRSquared { get; set; }
    public double? ResidualSE { get; set; }
    public double? Rmse { get; set; }
}

public sealed class FitSums
{
    public double? Sx { get; set; }
    public double? Sy { get; set; }
    public double? Sxx { get; set; }
    public double? Syy { get; set; }
    public double? Sxy { get; set; }
    public double? MinX { get; set; }
    public double? MaxX { get; set; }
    public double? MinY { get; set; }
    public double? MaxY { get; set; }
}
