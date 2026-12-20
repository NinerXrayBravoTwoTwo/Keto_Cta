# Title characterization golden data

These files record what the **legacy title pipeline on master** computes today.
They are a safety net for the later parser replacement (design note section 2.11).
Nothing here fixes known bugs.

## Pipeline recorded

For each title and each of the 8 sets (Omega, Alpha, Beta, Zeta, Gamma, Eta, Theta, BetaUZeta):

1. `GoldMiner` loads `keto-cta-quant-and-semi-quant.csv` and `keto-cta-qangio.csv`.
2. `CreateSelector` compiles the title.
3. If either side is `RankA` or `RankD`, values come from `RankSelector.DataPoints` (the points `AuDust` fits).
4. Otherwise values come from `set.Select(selector.Selector)` in set order.
5. NaN and Infinity are **kept**. `AuDust` drops those points before the fit; this record is the per-subject x and y the selector produced.
6. Parse or evaluation failures are stored as `status=error` with the exception type. No x/y rows are written for that title and set.

The golden header records SHA-256 of each CSV after CRLF is normalized to LF. A Windows checkout with `core.autocrlf=true` therefore still matches the recorded hashes `quant_sha256` and `qangio_sha256`. Any other content change still changes the digest.

Comparison treats NaN as equal only to NaN. Infinity equals only the same-signed Infinity. Signed zero still requires identical IEEE-754 bits, so `+0` and `-0` stay distinct. Finite values may differ by up to 4 units in the last place. That covers a 1-ulp `Math.Log` difference between Linux and Windows; a real change in results still fails.

## Translation table titles

Every old form in design note section 2.9 is recorded as a complete title. See `TitleCharacterizationCatalog.TranslationTableTitles`.

## Preset sampling

Generators are the current master methods. A fresh `MineRegressionsWithGold` instance is used for each named preset because several generators are one-shot.

| Source | Generator | Rule |
| --- | --- | --- |
| `whycac` | `TitlesFor("whycac")` | all titles |
| `visit` | `TitlesFor("visit")` | all titles |
| `cool` | `TitlesFor("cool")` | all titles |
| `lnstudy` | `TitlesFor("lnstudy")` | all titles |
| `mono` | `TitlesFor("mono")` | all titles |
| `ncpvvscac` | `TitlesFor("ncpvvscac")` | all titles (same list as whycac on this master) |
| `delta` | `TitlesFor("delta")` | large-preset sample, cap 24 |
| `rank` | `PermutationsRank(VisitAttributes, ElementAttributes)` | large-preset sample, cap 24 |
| `ratio` | `PermutationsA(...)` | large-preset sample, cap 24 |
| `permutationsB` | `PermutationsB(...)` | large-preset sample, cap 24 |

Large-preset sample: if `n <= 24`, take every title. Otherwise stride = `ceil(n / 24)`, take indexes `0, stride, 2*stride, ...`, then append the last title when the stride skipped it.

Measured on master `102303c20ad9dcfaf715bc85449cecfb6fc34d2e`:

| Source | Preset size | Stride | Sample size |
| --- | ---: | ---: | ---: |
| translation-table | 42 titles | 1 | 42 |
| whycac | 24 | 1 | 24 |
| visit | 12 | 1 | 12 |
| delta | 276 | 12 | 24 |
| cool | 8 | 1 | 8 |
| lnstudy | 26 | 1 | 26 |
| mono | 64 | 1 | 64 |
| ncpvvscac | 24 | 1 | 24 |
| rank | 128 | 6 | 23 |
| ratio | 105808 | 4409 | 25 |
| permutationsB | 1137296 | 47388 | 25 |

Catalog rows: 297. Unique titles recorded in the golden file: 236 (overlap across sources is stored once). Each unique title is evaluated on all 8 sets.

Exact sizes, strides, and sampled indexes are in `title-characterization-catalog.tsv`.

Full matrix and dust sweeps were not run. Unsampled preset titles are untested.

## Files

- `title-characterization-catalog.tsv` — every catalogued title, source, generator index, preset size, stride.
- `title-characterization-golden.tsv` — x and y per subject for each unique title on all 8 sets.

## Regenerating (only when deliberately re-recording master)

```
KETO_CTA_WRITE_TITLE_GOLDEN=1 dotnet run --project KetoCtaTest
```

Normal test runs compare against the committed files and do not rewrite them.
