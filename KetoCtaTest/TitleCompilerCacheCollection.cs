namespace KetoCtaTest;

/// <summary>
/// TitleCompiler.ClearCache is shared static state. Tests that clear the cache
/// must not run in parallel with each other.
/// </summary>
[CollectionDefinition("TitleCompilerCache", DisableParallelization = true)]
public sealed class TitleCompilerCacheCollection;
