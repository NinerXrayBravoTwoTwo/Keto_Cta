# Fit Comparison — Keto_Cta Side

Status: phase 1 and phase 2 implemented (`feature/fit-comparison-columns`, `feature/fit-offset-report`).

The math is specified once, in the library: [linear-regression-pvalues `docs/MATH.md`](https://github.com/NinerXrayBravoTwoTwo/linear-regression-pvalues/blob/v2.4.0/docs/MATH.md#curve-fits-exponential-power-logarithmic), [`docs/spec-fit-likelihood-comparison.md`](https://github.com/NinerXrayBravoTwoTwo/linear-regression-pvalues/blob/v2.4.0/docs/spec-fit-likelihood-comparison.md) and [`docs/spec-fit-likelihood-followon.md`](https://github.com/NinerXrayBravoTwoTwo/linear-regression-pvalues/blob/v2.4.0/docs/spec-fit-likelihood-followon.md). `LinearRegression.Pvalues` 2.4.1 is published and Keto_Cta master references it (2.4.1 fixed a profile point-set bug; see section 4). This note covers only how Keto_Cta displays and uses that API. Every statistic below comes from the library; neither Keto C# nor JavaScript computes one.

Ranking uses AICc, because the library recommends AICc when \(n/k < 40\) (for 99 participants and \(k=3\), about 33). BIC is shown as a second opinion. Lower is better for both. Within one y transform, R² remains a fair comparison for changing x offsets.

## 1. What Keto shows

| Place | New values |
|---|---|
| Mining table | Append **AICc**, **ΔAICc**, **BIC** and **q (BH)** after the existing columns |
| Scatter stat cards | **Log likelihood**, **AICc**, **BIC** |
| Stereo | The same three values on each side, plus ΔAICc of the second fit against the first when they are comparable; otherwise **not comparable** |
| Stacked | Each level shows its own AICc and BIC. One joint line shows Log likelihood, AICc and BIC for the stack |

- Single fits read `LogLikelihood`, `Aicc()` and `Bic()` from `Dust.Regression`.
- Stacked levels read `StackedLevelFit.LogLikelihood`, `Aicc` and `Bic`; the joint line reads `StackedRegressionResult.LogLikelihood`, `Aicc()` and `Bic()`. The library does not write these into stacked JSON, so `StackedSeries` adds them to the GoldMine response the way it already adds decorations.
- Stacked ℓ is the sum over levels and \(k = 3L\). Keto allows stacking different expressions as long as the fit matches. Show the joint line only when every level has the same dependent expression. If levels overlap in subjects, the joint line says that the library treats the levels as independent.
- AIC itself is not displayed; AICc and BIC are enough.

## 2. Comparison groups

Two fits are comparable only when all of these hold:

1. The same dependent and regressor expressions, compared through `ParsedTitle.BaseTitleId`. A title with no fit modifier is the linear fit of the same expressions. `Ln(...)` on a side is part of that side, so that title is a different group.
2. The same set. Different sets are never compared, even when they overlap.
3. Identical retained points. Keto checks that both fits kept the same subjects (`RegressionPvalue.IdPoints`), and the library check inside `FitLikelihood.DeltaAicc` compares `N`, `ExcludedPointCount` and the original \((x, y)\) points. The library compares coordinates only, which is why Keto also checks subjects.

The server forms these groups from **all** dusts in the current GoldMine session, before search, set filters, p filters and the row limit. Filtering therefore does not change a row's ΔAICc.

Within a group, the fit with the lowest defined AICc is the reference (`0`; ties keep the first mined fit). Every other row shows `FitLikelihood.DeltaAicc(row, reference)`. A group of one shows `0`, with a tooltip saying there is no other comparable fit.

When the same expressions and set contain more than one point set, each ΔAICc cell also gets a group letter, for example `0.00 · A` and `1.42 · B`. Group A is the group with the most points. The tooltip names the group's reference fit and its N. Values with different letters are not comparable with each other. This keeps an unsigned group comparable within itself without suggesting that its best row ties with the best signed row. In stereo, a failed comparison reads **not comparable**.

An undefined single-fit value (NaN AICc when \(n \le k+1\), or an undefined fit) is shown as **NaN**, separate from **not comparable**. Perfect fits keep the library's infinities.

Example: `Ncpv1-Ncpv0 vs. Cac1-Cac0` on BetaUZeta. The signed sweep keeps all 50 points. The best of Jill's 16 signed rows by AICc is `fit=power +x30 +y10`, even though the y +100 block had the higher R²:

| Fit | N | R² | AICc | ΔAICc | BIC |
|---|---:|---:|---:|---:|---:|
| `fit=power +x30 +y10` | 50 | 0.1631 | 478.72 | 0.00 | 483.94 |
| `fit=power +100` | 50 | 0.2081 | 484.52 | 5.79 | 489.73 |
| `fit=linear` | 50 | 0.2213 | 493.37 | 14.65 | 498.59 |
| `fit=power +x10 +y100 unsigned` | 44 | 0.1753 | 433.07 | separate group | 437.82 |

The unsigned fit drops 6 points because their Cac delta is negative. Its AICc is numerically lower, but it describes different points, so `DeltaAicc` against any signed row returns NaN.

### Sorting

- The default sort stays −log10(p). The first click on AICc, ΔAICc, BIC or q (BH) sorts ascending.
- Sorting by AICc, ΔAICc or BIC keeps each comparison group together, in the order of the dependent expression, regressor and set, and sorts the chosen value inside the group. This prevents absolute values from different expressions or sets from being read as one ranking.
- NaN and other undefined values go last in both directions.
- Sorting still reorders only the rows the server returned. The existing row limit (500 by default) still chooses rows by p.

## 3. Who sets the parameter count

Decided (Jill, Dec 30, 2026): follow the library spec (`spec-fit-likelihood-comparison.md` section 4, and the follow-on for BIC).

- **Default** \(k = 3\) (\(k = 3L\) for a stack). An offset that was fixed in advance is not an estimated parameter and adds nothing.
- **Tuned offsets** add 1 per tuned axis through `extraParameters`: an \(x\) offset counts even though it changes only RSS. A tuned offset shared by a stack adds 1 once, not once per level.
- **The session decides what is tuned.** A GoldMine session is everything mined since the application started or Clear was last pressed; Start/Stop only drains the title queue and has no statistical meaning. An axis is tuned for a pair of title expressions and a model when the session holds two or more distinct offsets on that axis for that pair and model (for example, a decade sweep of `fit=power +ax:100` on one pair tunes \(x\); a full `+ax:ay` grid tunes both). Adding titles to the session can therefore raise a row's \(k\), the same way it changes q (section 6); Clear starts a new study.
- **Typed one-off titles**, and fits with no offset (`linear`, plain `log`, `exp`, `power`), use \(k = 3\). A scatter page opened from a mining row carries that row's \(k\).
- **The offset report** (section 4) always counts the profiled axis, or the one shared offset, as tuned.
- Rows that carry a tuning penalty are marked in the mining table and on the cards ("k = 4: x offset tuned").

Within a comparison group where every fit came from the same sweep, the penalty shifts every \(k\) equally and does not change the order. It matters when a tuned winner is compared with a fit that tuned nothing, such as `fit=linear` or plain `fit=exp`, which is where it belongs. BIC penalizes each extra parameter by \(\ln n\) (about 3.9 at \(N = 50\)) instead of 2, so it can rank those cases differently from AICc.

## 4. Offset report

A **Profile offset** link on the scatter page opens one GoldMine report page for that title and set, served by a read-only endpoint. It runs only on request. Jill already moves from the mining table to the scatter page, and the suggested title can be opened as another scatter page.

The same report also prints as plain text on the console (MineReports, beside `KetoCtaConsoleReports`), for a title and set given on the command line. Both front ends call one shared C# report builder, so the page and the console always show the same numbers; the console version is a simple table with the best offset, interval, flags, linear-limit comparison and suggested title, and the web page adds the interactive grid, chart and links (decided by Jill, Dec 30, 2026).

### Input

- The starting title gives both expressions, the model and signed or unsigned mode. The set is the scatter page's set.
- The user chooses what to vary. The other axis, when it has an offset, is held at the starting title's offset and passed as `fixedOtherOffset`.

| Starting model | `FitLikelihood.ProfileLogOffset` call |
|---|---|
| `log` | `LogOffsetProfileAxis.X`, other axis identity |
| `exp` | `LogOffsetProfileAxis.Y`, other axis identity |
| `power` with offsets | `X` with `fixedOtherOffset` = OffsetY, or `Y` with `fixedOtherOffset` = OffsetX; or a shared `+a` (`otherAxisIdentity = false`, no fixed offset), which the library supports although its spec does not list it |
| `power` without offsets | shared `+a`; to vary only one axis, start from a `power` title with offsets |
| `linear` | no report |

- The library does the search: a log-spaced grid followed by refinement. Keto uses `FitLikelihood.DefaultOffsetGridCount` (41) and a 95% interval.
- The library requires a range. The page prefills 1 to 1000, the range of the motivating sweep, and the user can change it. The report states the range used.
- Points come from the same `CreateSelector` and finite-value filter as `RegressionEvaluator`.

### Output

- The best offset (`BestOffset`), its `BestLogLikelihood`, and the 95% interval `IntervalLower` to `IntervalUpper`.
- The grid table `Points` (offset and ℓ), and the linear-limit value `LinearLimitLogLikelihood`.
- A **suggested title** in the existing canonical grammar, written with `FitModifiers.FormatOffset` at full precision so the title reproduces the reported fit. Keto parses it again before showing it. For example, profiling x from `Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +100` returns a title of the form `Ncpv1-Ncpv0 vs. Cac1-Cac0 | fit=power +x<a> +y100`, with the returned number written in place of `<a>`.
- The suggested fit's tuned AICc and BIC (with `extraParameters = 0` if the suggested title is a limiting fit), beside the fixed AICc and BIC of the fit that leaves the profiled axis untransformed (the linear limit). The comparison uses `FitLikelihood.DeltaAicc`.

Linear is the boundary \(a \to \infty\), where the chi-square cutoff is not exact. The report states that the interval is approximate near a boundary. In 2.4.0, `IntervalUpper` is \(+\infty\) when the linear limit is within the interior cutoff (3.84 at 95%), while `IntervalReachesLinearLimit` is true only within the boundary cutoff (2.71 at 95%). Display:

- `IntervalReachesLinearLimit`: "indistinguishable from leaving this axis untransformed";
- not that flag, but `IntervalUpper` infinite: "boundary case; the two cutoffs disagree";
- otherwise the finite interval.

The library report does not include the value \(2(\ell_{\max}-\ell_{\mathrm{linear}})\) that its spec says it returns, so Keto shows only the flags and the two likelihoods.

Boundary suggestions:

- If the plain Log limit wins, `BestOffset` is 0. For `exp` or `log`, suggest that model without an offset, or with `+0 unsigned` in unsigned mode. For a power profile, suggest the unsigned title with 0 on the profiled axis, but only after checking that this title reproduces the reported fit on the same points; otherwise show no suggested title.
- If `LinearLimitLogLikelihood` is higher than the likelihood of the finite candidate, suggest the title that leaves that axis untransformed (`exp` or `log` becomes `linear`; profiling x of `power` becomes `exp` with the same y offset; profiling y becomes `log` with the same x offset). In 2.4.0 a one-axis report can return a finite `BestOffset` even when the linear limit has the higher likelihood.
- If the best offset or an interval end sits on the requested range boundary, mark it as limited by the search range.
- If the library returns NaN, show no suggested title and say the profile has no valid result on one common point set.

Nothing is mined, stored or rewritten automatically. There is no `auto` token in titles.

### Profile point sets (fixed in 2.4.1)

In 2.4.0, a **signed** y-offset profile with `OutOfDomainPoints.Drop`, a held x offset and negative x could select an unsigned plain-Log limit that dropped those rows (on the example above: `BestOffset = 0`, ℓ = −212.02 on 44 points, against 9.48 and ℓ = −236.14 on all 50 with `Include`). LinearRegression.Pvalues 2.4.1 fixes this: the signed a → 0 limit keeps the signed map on the other axis, and any limit whose retained points differ is NaN and never selected. Keto requires 2.4.1 or later and passes its usual `OutOfDomainPoints.Drop` for every profile; a regression test covers this case.

Before showing a suggested title, Keto evaluates it. A signed suggestion must be comparable, through `FitLikelihood.DeltaAicc`, with the linear fit of the same expressions and set. Otherwise Keto shows no suggested title. For unsigned profiles, the library returns NaN when the retained point set changes across the sweep.

## 5. Dust and store

- **Dust**: add no properties. `Dust` already keeps its `RegressionPvalue`, so consumers read the library values from `Dust.Regression`. This keeps the Dust footprint stable.
- **Store**: leave `FitRecord` unchanged. A saved record holds linearized values and sums, not the points needed to check comparability. For a saved record, re-evaluate its `Title` on its set with `RegressionEvaluator`. If the dataset or the recomputed `ResultHash` differs from the saved one, mark the values as recomputed on the current dataset.
- ΔAICc and q (BH) depend on the surrounding rows and are also recomputed on request.
- `Dust.Key`, store ids, `ResultHash` and the store schema stay unchanged.

Recomputing at display time costs one refit per displayed saved record. If that proves too slow, storing optional values can be reconsidered separately.

## 6. Multiple testing

- The mining table's **q (BH)** column comes from one call to `RegressionQValue.BenjaminiHochberg(pValues)`.
- The family is every distinct fit (`Dust.Key`) mined in the current GoldMine session (from application start or the last Clear), across all sets `MultiSetEmitter` evaluates (currently 8), until Clear is pressed. It is computed before filtering and limiting, so filtering by p or choosing a set does not make q smaller. The count of valid p-values used appears in the column heading's tooltip.
- NaN p-values get NaN q from the library and stay in the table.
- Keep the raw p column. The other pages do not show q.
- Earlier sessions (before the last Clear) are not part of the family; Start/Stop of the queue is not a boundary. The sets overlap and many fits share subjects, so BH is approximate here; the library also provides Benjamini–Yekutieli, which this note does not add.
- AICc is not a p-value and is not adjusted. The slope p-value of a fit whose offset was chosen on the same data remains exploratory even after BH.

## Non-goals

- No change to title grammar, decorations or Jill's mining presets.
- No automatic replacement of a title or automatic mining of suggested titles.
- No automatic restriction of all fits to a common subset of points. Dropped points create separate comparison groups.
- No new stored fields or migration of saved runs.
- No ranking across different title expressions or different sets.
- No joint (`LogOffsetProfileAxis.Joint`) offset report in the first version. The user can profile one axis while holding the other fixed, and then reverse them. The library's joint profile also uses one range for both axes and does not return a joint region.
- No continuous Box–Cox search or other error models.

## Verification

- Reproduce the library's eight-point worked dataset through Keto titles: parse each title and fit its points with `FitLibrary.Fit`, as `FitOffsetCurveTests` does. Expected values, recomputed independently for this note:

| Fit written as a Keto title | Log likelihood | AICc | BIC |
|---|---:|---:|---:|
| `fit=linear` | −12.9340090169 | 37.8680180339 | 32.1063426589 |
| `fit=log` | −18.0031013839 | 48.0062027678 | 42.2445273928 |
| `fit=exp` | −2.4243260310 | 16.8486520621 | 11.0869766871 |
| `fit=power` | −12.6867976050 | 37.3735952100 | 31.6119198350 |
| `fit=exp +2` and `fit=exp +2 unsigned` | −5.3691185591 | 22.7382371183 | 16.9765617433 |
| `fit=power +1:2` | −12.7332795987 | 37.4665591974 | 31.7048838224 |

- Group tests: shorthand and explicit spellings land in one group; different expressions, different sets, signed versus unsigned, and two groups with equal N but different subjects are kept apart. Use the example in section 2 on BetaUZeta for the signed and unsigned case.
- Filtering and limiting the mining table do not change ΔAICc or q (BH). Sorting keeps groups together and puts undefined values last.
- Scatter, stereo and stacked tests: values equal the library's; a stack with different dependent expressions has no joint line.
- Offset report tests: reproduce the library profile of `SignedLogY` on the worked dataset (plain Log limit, upper interval end 1.22799291575, linear limit outside); cover the signed `Drop` case fixed in 2.4.1 (section 4), an unsigned NaN profile, and the canonical round trip of every suggested title.
- BH test: the displayed q equals one library call over the whole session, including duplicates counted once.
- Existing tests, golden files and `Dust.Key` goldens unchanged. Build and run `dotnet test Keto_Cta.sln`, checking that the executed count equals the discovered count.
- Check the mining table, scatter, stereo, stacked and offset report pages in a browser.

## Open questions for Jill

1. ~~Parameter count~~ Decided: follow the library; tuned offsets in mining presets add 1 per tuned axis (section 3).
2. ~~Separate point sets~~ Decided: each distinct retained point set is its own labelled comparison group; nothing is hidden, because understanding the data is the researcher's job (Jill, Dec 30, 2026).
3. ~~BH family~~ Decided: the whole GoldMine session, from application start or Clear to the next Clear (section 6). Start/Stop of the queue is not a boundary.
4. ~~Offset report location~~ Decided: both, a simple console report and the full GoldMine page, sharing one report builder (section 4).

## References

Primary sources for the methods this note uses. The formulas themselves are specified in the library documents linked at the top.

- Texas Instruments Incorporated (1977). *Applied Statistics: Using the power of your Solid State Software module*. TI Programmable 58/59. The calculator statistics library this project descends from, including its linear regression and "Bivariate Data Transforms" (section III, p. 3-14).
  Its "References for Further Study" (p. 1-7), as TI listed them:
  - Data evaluation and mathematical statistics: Brunk, H. D. (1965), *An Introduction to Mathematical Statistics*, Blaisdell, Waltham, Mass.; Chou, Ya-lun (1975), *Statistical Analysis*, Holt, Rinehart and Winston, New York; DeGroot, Morris H. (1975), *Probability and Statistics*, Addison-Wesley, Reading, Mass.; Hoel, Paul G. (1962), *Introduction to Mathematical Statistics*, John Wiley and Sons, New York; Hoel, Paul G., Port, Sidney C., and Stone, Charles J. (1971), *Introduction to Probability Theory* and *Introduction to Statistical Theory*, Houghton Mifflin, Boston.
  - Sample sizing, random sampling, stratified sampling: Cochran, William G. (1963), *Sampling Techniques*, John Wiley and Sons, New York.
  - Synthetic sampling and Monte Carlo simulation: Naylor, Thomas J., et al. (1966), *Computer Simulation Techniques*, John Wiley and Sons, New York.
- Akaike, H. (1974). "A new look at the statistical model identification." *IEEE Transactions on Automatic Control* 19(6), 716–723. AIC.
- Hurvich, C. M., and Tsai, C.-L. (1989). "Regression and time series model selection in small samples." *Biometrika* 76(2), 297–307. AICc.
- Schwarz, G. (1978). "Estimating the dimension of a model." *Annals of Statistics* 6(2), 461–464. BIC.
- Box, G. E. P., and Cox, D. R. (1964). "An analysis of transformations." *Journal of the Royal Statistical Society, Series B* 26(2), 211–252. Likelihood of a transformed response, including the Jacobian term.
- Benjamini, Y., and Hochberg, Y. (1995). "Controlling the false discovery rate: a practical and powerful approach to multiple testing." *Journal of the Royal Statistical Society, Series B* 57(1), 289–300.
- Burnham, K. P., and Anderson, D. R. (2002). *Model Selection and Multimodel Inference*, 2nd ed. Springer. The AICc guideline for \(n/k < 40\).
- Library reading list: [linear-regression-pvalues `docs/academic-references.md`](https://github.com/NinerXrayBravoTwoTwo/linear-regression-pvalues/blob/main/docs/academic-references.md).
