# GoldMiner and Dust Refactor — Objectives

Status: draft for review. Design only; no code changes until approved.

## Background

`DataMiner.GoldMiner` was originally the engine that, once a regression title was generated, drove that title across every set. That multi-set emission is still a useful trick, but `GoldMiner.cs` (398 lines) now carries four unrelated jobs:

1. **Dataset and sets:** reading the quant CSV, QAngio, and HeartFlow files; `Omega`, `Alpha`, `Beta`, ... and `SetMembers`.
2. **Single-regression evaluation:** `AuDust(set, title)`, the selector cache, and the choice of `RegressionPvalue` constructor from `ParsedTitle.Fit`.
3. **Multi-set emission:** `GoldDust(title)`, which calls `AuDust` for a hand-written list of 8 sets.
4. **Console reports:** `PrintKetoCtaTd` and `HalfLife`.

Today 8 production files and 21 test files use `GoldMiner`, and 15 files use `Dust`, so a change in any one job ripples widely.

## Objectives

1. **Stable footprints.** Refactor `GoldMiner` and `Dust` so a change in one area does not have to touch many files.
2. **One job per class.** Split the four jobs above:
   - Dataset and sets: loaded once, read-only.
   - Single-regression evaluator: one set and one title in, one `Dust` out. It alone owns the selector cache and the mapping from fit metadata to a library transform.
   - Multi-set emitter: one title evaluated across every active set, by calling the single-regression evaluator once per set.
   - Console reports: moved to `MineReports`, or deleted on their own branch.
3. **No hand-maintained set list.** The multi-set emitter takes the active sets from `SetRules` / `LeafSetName`, so changes like the `Ignore` leaf need no edit there.
4. **Stable, immutable `Dust`.**
   - `Dust` is immutable once built; `Regression` and `Key` stop being public mutable fields.
   - `Dust` exposes its own `PValue`, `Slope`, `N` and `RSquared`, the statistics consumers read most, so a library change touches `Dust` instead of every consumer. Less common reads (confidence intervals, data points, curve parameters) stay available through a read-only `Regression`.
   - Drop the obsolete `[Serializable]` attribute. Nothing serializes `Dust`; that attribute is only used by `BinaryFormatter`, removed in .NET 9, and `System.Text.Json` ignores it.
5. **Fit metadata in one place.** `ParsedTitle` carries a small `FitSpec` record (model, offset, unsigned) in place of the bare `FitModel`, and only the single-regression evaluator turns it into a library transform. This prepares for Keto_Cta#62 without implementing it.
6. **No behavior change.** All existing tests and golden files pass without edits, and `Dust.Key` values stay identical so stored runs still match.

## Shape (about five classes)

| Class | Kind | Replaces |
|---|---|---|
| Dataset / sets | service | `GoldMiner` loading and set properties |
| Single-regression evaluator | service | `GoldMiner.AuDust` and selector cache |
| Multi-set emitter | service | `GoldMiner.GoldDust` |
| `Dust` | immutable data | `Dust` (tightened) |
| `FitSpec` | immutable data | `FitModel` on `ParsedTitle` |

- **Composition, not inheritance.** A `Dust` is one regression: one set, one title, one fit. The multi-set emitter produces a collection of `Dust` (an array, or a small record holding the title and its dusts), not a kind of `Dust`. Inheriting one from the other forces "one set" and "many sets" into the same shape, which is why an earlier attempt failed.
- **Data versus services.** `Dust`, `FitSpec`, and any multi-set group are plain immutable data. The dataset, evaluator and emitter are services and are never serialized. `FitRecord` (built by `FitRecordFactory`, written by `JsonLinesResultStore`) remains the one stored format.
- `GoldMiner` may stay at first as a thin front door over the three services, so its 29 callers can move over gradually.
- Class names are left for review.

## Non-goals

- No Keto_Cta#62 features (`+a`, `unsigned`, title decorations).
- No changes to statistics or to `LinearRegression.Pvalues`.
- Deleting the HeartFlow reader and console printers is a separate branch.

## Verification

- `dotnet test Keto_Cta.sln` passes with the full 100-row dataset and no test or golden-file edits, apart from tests that reference moved members.
- A check that `Dust.Key` is unchanged for a sample of titles and sets.
