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

Reference the NuGet package `LinearRegression.Pvalues` (currently 2.1.0). Do not add a project reference to the sibling `linear-regression-pvalues` repo. Bump the package version when that library changes.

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
- 'keto-cta-quant-and-semi-quant.csv' data file is sourced from the Citizen Science Foundation. It is not included in this repository. It can be downloaded from the Citizen Science Foundation's website. Place it in the `Data` directory before running the mining commands. [Keto-CTA Open Access Supplemental – Citizen Science Foundation](https://citizensciencefoundation.org/keto-cta/)
- The code expects it in `KetoCtaRegressions/TestData/` (and `KetoCtaTest/TestData/` for the test project)
 