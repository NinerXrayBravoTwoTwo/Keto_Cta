# Agent notes

Keto-CTA data mining. This project is not affiliated with the Citizen Science Foundation or the Lundquist Institute. The dataset is public research data.

## Layout

Every C# project targets `net10.0`. Do not retarget them.

- `Keto_Cta` is the core model. A loaded record is a `Subject`.
- `DataMiner`, `KetoCtaRegressions`, and `MineReports` run the bulk regressions.
- `Keto-CTA-GoldMine` is the web host for the miner.
- `KetoCtaTest` is the xUnit v3 test project, built as an executable.
- `PythonMathPlot` is a Python project, not C#. (deprecated)
- Current notes live in `docs/`. `Analysis/Keto-CTA-EnhancedDataset.txt` is a historical artifact. Do not store precomputed `DCac` or `LnDCac` columns.

## Regression library

Reference the NuGet package `LinearRegression.Pvalues` (currently 2.3.0). Do not add a project reference to the sibling `linear-regression-pvalues` repo. Bump the package version when that library changes.

The mining runs are CPU-bound. .NET 10 is faster there than .NET 8. That gain is in computing regressions, not in serving results already written to disk.

## Data language

- A chart title is Dependent vs. Regressor.
- Visit indexes in titles are `0` and `1`.
- `Ln(...)` means `ln(|x| + 1)`.
- Leaf sets are Ignore, Zeta, Gamma, Theta, and Eta. Omega is the active analysis set. Alpha is every Omega participant who is not Zeta.
- Delta, logarithmic, time-to-double, and prediction values are title expressions, not extra stored columns.

## Commands

`global.json` selects Microsoft.Testing.Platform.

- `dotnet build Keto_Cta.sln`
- `dotnet test Keto_Cta.sln`
- If `dotnet test` rejects VSTest, run `dotnet run --project KetoCtaTest`.
- The dataset `keto-cta-quant-and-semi-quant.csv` comes from the Citizen Science Foundation ([Keto-CTA Open Access Supplemental](https://citizensciencefoundation.org/keto-cta/)). It is committed in `KetoCtaRegressions/TestData/`. The test project reads a gitignored copy in `KetoCtaTest/TestData/`; copy it there before running tests (`.cursor/environment.json` does this for cloud agents).

## Agent workflow

- Cloud agents get the .NET 10 SDK and a restored solution from `.cursor/environment.json`.
- Work on a topic branch (`feature/`, `fix/`, `docs/`, `chore/`). Never push to `master`, merge, tag, or publish. Open a pull request only when asked; otherwise report the compare URL `master...branch`.
- One change per topic. Group only trivial related edits.
- Commit as `Jillian England, @Firefox_Xb9r - Citizen Jill <NinerXrayBravoTwoTwo@users.noreply.github.com>`.
- The repository stores LF line endings. Do not rewrite whole files.
- Design before code: math and grammar changes get a section in `docs/` first.
- Statistics come only from `LinearRegression.Pvalues`. Do not hand-compute them in C# or JavaScript.
- Delete obsolete code; git keeps the history.
- Before claiming code works, run `dotnet test Keto_Cta.sln` and check that the count from `dotnet test Keto_Cta.sln --list-tests` ("Discovered N tests") equals the number executed. Say plainly what is untested. Docs-only changes need no test run.
