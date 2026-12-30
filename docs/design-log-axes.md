# Log-Scaled Chart Axes — GoldMine

Status: approved. Jill accepted the three decisions below on Dec 29, 2026.

Goal: an optional GoldMine view that draws every curve fit in the space where its regression is linear, while labeling the axes in original units (for example CAC 0, 1, 10, 100, 1000). This is display only. Statistics, titles and stored data do not change.

## 1. Mathematical approach

For each axis, `w` is the input to that axis and `z = T(w)` is the plotted coordinate. `T` comes from `LinearRegression.Pvalues` 2.2.0, through `FitLibrary`.

| Transform | Forward `T(w)` | Inverse |
|---|---|---|
| Identity | `w` | `z` |
| Standard `fit=...`, or `+0 unsigned` | `ln(w)`, `w > 0` | `e^z` |
| Signed `+a` (`a > 0`) | `sign(w) · ln(1 + |w|/a)` | `sign(z) · a · (e^|z| − 1)` |
| Unsigned `+a unsigned` (`a > 0`) | `ln(w + a)`, `w ≥ 0` | `e^z − a`, defined for `z ≥ ln(a)` |
| Title `Ln(A)` | `ln(|A| + 1)` | `|A| = e^z − 1`, `z ≥ 0` |

The log view plots `(T_x(x), T_y(y))`. The fitted line is `T_y(y) = b + m · T_x(x)`, and the mean and prediction bands are the library's linear-space intervals. A tick for an original value `w` is placed at `T(w)` and labeled `w`.

Every transform above is strictly increasing on its domain (the title `Ln(A)` is increasing in `|A|`), so ordering is preserved. The signed transform is odd: `T(−w) = −T(w)`. For non-negative `A`, title `Ln(A)` equals the unsigned `+1` transform.

For example, signed `a = 1` places `−100, −10, 0, 10, 100` at approximately `−4.615, −2.398, 0, 2.398, 4.615`. Unsigned `a = 1` places `0, 1, 10, 100, 1000` at `0, 0.693, 2.398, 4.615, 6.909`.

### Options considered

1. **Native logarithmic chart axes** (Chart.js `logarithmic`, Plotly `type: "log"`). These plot `ln(w)` only. They cannot show zero or negative values, and they would need a separate shift for each offset. Rejected.
2. **Keep the default data and transform it in JavaScript.** This duplicates the library transforms in the browser. Rejected.
3. **Forward-transform the existing back-transformed lines and bands in C#.** Simple, but it cannot recover an unsigned line or band where `z < ln(a)`, because the library already returned `NaN`. With x sampled evenly in original units, it also gives few samples at small x. Rejected.
4. **Plot the library's linearized data on Chart.js or Plotly linear axes, with custom ticks.** Chosen: it gives exactly the picture of the corresponding `Ln(...) vs. Ln(...)` chart for equivalent non-negative data, supports all offset modes, and works the same in both chart libraries.

## 2. Charts and axes

| Fit | x | y |
|---|---|---|
| `fit=power` | Log | Log (each axis uses its own offset; equal offsets may be written as one `+a`) |
| `fit=exp` | unchanged | Log |
| `fit=log` | Log | unchanged |
| linear | unchanged | unchanged |

- **Scatter, stereo and stacked:** all three get the view. Stereo continues to use the same shared scales on both eyes, including when the eyes are swapped or crossed; the stacked anaglyph and stereo modes use the same axes on both images. The stacked z axis (levels) never changes.
- **Residual chart:** described in section 5.
- If several series share one chart, their transforms must agree on each axis. If they do not (for example, overlaying `Ln(Cac1) vs. Ln(Cac0)` and a linear title), the page keeps the default view and says why in its message area.

### Title-language `Ln(...)`

This also applies when an entire side of a linear title is `Ln(A)`, ignoring surrounding parentheses. The log view leaves that side's plotted coordinates unchanged and only replaces the tick labels. The same applies to a dependent `Ln(A)` under `fit=log`.

- Use `CurveTransform.UnsignedLogX(1)` or `UnsignedLogY(1)` to place ticks. For `z ≥ 0`, its inverse gives `|A| = e^z − 1`.
- `A` and `−A` map to the same coordinate, so the sign cannot be recovered from the plotted value. Label these axes with absolute values and write the axis title as `|Cac1| (Log scale, absolute value)`. Point tooltips likewise show the absolute value, marked as such.
- Do not relabel a compound expression such as `Ln(Cac0)/Ln(Ncpv1)`, `Ln(Cac1) + 2` or `Ln(Cac1)^2`, because that axis is not a single log of one quantity.

Other options were to leave all `Ln(...)` titles unchanged, or to recover and display each subject's signed original value. The first would make two equivalent charts behave differently; the second needs the inner expression to be evaluated again. Absolute-value labels are consistent and need no new data evaluation.

## 3. Tick placement

### Axis bounds

For each logged axis, C# takes the minimum and maximum finite coordinates of the observed points, fitted lines and both bands, across all levels in the response, and adds 5% of that span at each end. A zero span is expanded by 0.5 on each side. Both stereo eyes use the same bounds; an unlogged stereo axis keeps its existing shared linear scale. Do not force the axis to include zero.

### Candidate values

- Zero, where the transform defines it: signed, unsigned with `a > 0`, and title `Ln(...)`. Standard log has no zero tick.
- Positive values `m × 10^k`, with `m` = 1, 2 or 5 and integer `k`, including fractional decades such as 0.1 and 0.01.
- For a **signed** axis, the negative mirror of each positive value. Select `m` and `−m` as a pair: consider the pair if either member is within the bounds, compare distances on the positive side, and keep both members that are visible. Thus a symmetric axis gets symmetric ticks.
- For an **unsigned** axis, no negative ticks. For unsigned `a > 0`, the domain begins at `z = ln(a)`, where `w = 0`.

C# finds the relevant decades from the library inverses of the axis bounds. If the lower bound of an unsigned axis is below `ln(a)`, or below zero for a title `Ln(...)`, start the tick search at `w = 0`. Near zero, the search stops at magnitudes much smaller than the axis span; limit the search to 20 decades below the largest magnitude.

**Chosen: ordinary decimal values, independent of `a`.** Scaling decades by `a` (for example 0.3, 3, 30, 300 for `a = 0.3`) makes labels harder to read and makes charts with different offsets harder to compare. The offset changes the positions of the ticks, not the numbers printed on them.

### Thinning

Select in priority order:

1. Zero.
2. Powers of ten, from the largest magnitude to the smallest.
3. The 2 and 5 multiples, from the largest magnitude to the smallest.

Keep a candidate only if its transformed distance from every already kept tick is at least **8% of the axis span**. For **stereo**, use **15%**, because its panels are 140–520 px wide. Near zero, this naturally drops very small fractional ticks that crowd together. Then sort the kept ticks by position.

If fewer than three ticks result, as can happen in a narrow range such as 310 to 390, add finer decimal multiples `n × 10^k` within the visible original-unit range, starting at the largest power of ten no greater than that range's original-unit span and refining by factors of ten, for at most four refinements or until there are three ticks. Apply the same spacing rule.

Only these ticks are drawn; never add padding to force a tick into view. If the whole axis lies below the inverse domain, draw no ticks on that axis.

Example results (8%):

| Axis data | Resulting tick labels |
|---|---|
| Unsigned `+1`, 0 to 1000 | 0, 1, 10, 20, 50, 100, 200, 500, 1000 |
| Signed `+1`, −1000 to 1000 | −1000, −100, −10, 0, 10, 100, 1000 |
| Standard log, 0.01 to 10 | 0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10 |
| Unsigned `+1`, 310 to 390 | 310, 320, 330, 340, 350, 360, 370, 380, 390 |

### Regions below the unsigned inverse domain

**Chosen:** in the log view, draw the full linearized line and bands, including where `T_y(y) < ln(a)` (or `< 0` for title `Ln(...)`). Those values are part of the linear fit and are shown in the equivalent `Ln(...)` chart. The area simply has no original-unit tick labels. The default view keeps its existing gaps. The alternative is to cut the log view at the same gaps, which would hide part of the straight line this view is meant to show.

## 4. Offset, axis titles and tooltips

Put the offset in the **axis title** of each logged axis. C# supplies the text:

- `Cac0 (Log scale)` for a standard fit.
- `Cac0 (Log scale, signed +0.5)`.
- `Cac0 (Log scale, unsigned +1)`.
- For `fit=power +x10 +y100`, each axis title uses that axis's offset (`signed +10` on x, `signed +100` on y).
- `|Cac1| (Log scale, absolute value)` for title `Ln(Cac1)`.

New display labels use **Log**. Keep the existing approved chart-title decorations unchanged; they already show the fit offset, and repeating a new decoration there would lengthen titles further. The axis title identifies which axis is scaled and is included in downloaded PNGs.

Point tooltips show the subject id and the **original values** on both axes, using the existing number formatting. For a title `Ln(A)`, show the absolute value as described above.

## 5. Residual chart

The current residual chart already plots the **standardized** residual. `CurveResiduals()` copies `Standardized` and `Studentized` unchanged from `Residuals()`; only its x coordinate and its raw `Residual` field are in original units.

In the log view, the residual chart takes every field from `Residuals()`:

- x: the transformed x, with the same logged axis and original-unit ticks as the scatter chart when x is logged.
- y: the library's `Standardized` residual, on an ordinary linear axis with its zero line. This y axis is never logged, because residuals can be zero or negative.
- Tooltips show the original x, as on the scatter chart, and the standardized residual. `Studentized` remains the library value.

## 6. Toggle

- One checkbox labeled **Log scale axes**, unchecked by default, beside the existing band checkboxes: with Mean band and Prediction band on scatter, with Mean band on stereo, and with the other display checkboxes on stacked.
- Page URL parameter: `axes=log`. Turning the checkbox off removes it. Absent or any other value means off. Every place that rewrites the page URL preserves the current choice, and Plot preserves it too.
- One checkbox controls the whole page: both stereo eyes, all stacked levels and stacked views, and the residual chart.
- Toggling changes only the current page. It is not stored in `Dust.Key` or in saved results, and it does not change CSV exports.
- If nothing on the chart can use the view, switching it on leaves the default chart and shows a short message.

The default is off so existing charts and links look the same. A URL parameter, rather than a title modifier, keeps the view separate from the regression definition.

## 7. Data contract

When the log view is requested, the page calls `/api/scatter` or `/api/stacked` with the same `axes=log` parameter. The stereo page also sends `compactTicks=1` to the API so C# uses the wider stereo tick spacing. The response is the normal response plus one `logView` object. Without `axes=log`, the response is exactly as today. This avoids building two views for every chart. Switching off restores the already loaded default data.

`logView` contains:

- `xAxis` and `yAxis`. For a logged axis: `transform` (the per-axis library name, such as `signed-log-x(a=0.5)`), `offset` (`a`, or null for a standard log), `title`, `min`, `max`, and `ticks`, a list of `{ position, label }`. For title `Ln(...)`, `transform` is `absolute-log-x` or `absolute-log-y` and `offset` is 1. An unlogged axis is null, meaning use the existing axis behavior.
- For scatter: transformed points with subject ids and original coordinates for tooltips, the fit line, both bands, and residual rows.
- For stereo and stacked: one entry per level, matched by `z`, with transformed points and the line including `inRange`, plus transformed `displacements` for stereo. Each point and displacement also carries its original coordinates for tooltips.
- Non-finite numbers are sent as null, as today.

Sources of these values:

| Chart | Source |
|---|---|
| Scatter points and residuals | `Residuals()` of the existing curve regression |
| Scatter line and bands | `MeanResponseInterval(z, level)` and `PredictionInterval(z, level)`, evaluated at 50 evenly spaced transformed x values between the minimum and maximum transformed x. These two methods take transformed x. |
| Stereo and stacked | Transform the retained points of each level with the library's `CurveTransform.X` and `Y`, keeping ids, z and labels, and call the existing linear `StackedRegression.Fit`. Use only its drawing data; statistics always come from the original result. Preserve the original pairing: map the existing displacement endpoints through the same forward transforms, omitting a pair only if an endpoint has no transformed value. |
| `Ln(...)` titles | Existing plotted data, unchanged; only axis metadata and ticks are new. |

Extend `FitLibrary` to return the `CurveTransform` for standard fits as well, through `CurveTransform.For(...)`, so there is still one mapping.

**Tick positions and labels are computed in C#** with the same library transform used for the fit. JavaScript only copies them into the chart:

- Chart.js: set the logged axis to `type: "linear"` with the supplied `min` and `max`; replace the generated ticks in `afterBuildTicks`, and return the supplied label from the ticks callback. Disable automatic tick skipping on that axis, since C# already thinned the ticks. Clear stereo's existing linear `stepSize` for that axis.
- Plotly: keep the axis linear and set `range`, `tickmode: "array"`, `tickvals` and `ticktext`.

For **overlaid scatter series**, each series is a separate response. Merge the C#-supplied tick lists by position, use the union of the supplied axis bounds, and, if needed, remove overlapping ticks in the browser using only differences between supplied positions. To make that merge preserve priority, each tick also carries its integer priority. For a single series, stereo and stacked, use the C# ticks as sent.

Computing ticks in C# keeps one implementation of every transform and lets xUnit tests check the tick values. The alternative, sending the transform parameters and computing ticks in JavaScript, would duplicate the transforms.

### Required library API

**None.** `LinearRegression.Pvalues` 2.2.0 already exposes public `CurveTransform.X`, `Y`, `InverseX` and `InverseY`, per-axis forward and inverse `Func<double, double>`, as well as `CurveTransform.For`, `Name` and `Apply`. The linearized residuals and intervals are also already public.

## Non-goals

- No change to regressions, statistics, title grammar, `Dust.Key`, stored records, histograms or console output.
- No separate control per axis, and no new choice of offset in the UI.
- No logging of the stacked z axis or of the residual chart's y axis.
- No change to the default view or to CSV exports.

## Verification plan

- xUnit tests for power, exp and log fits in standard, signed and unsigned modes: plotted points, line and bands equal the library's linearized values; an unlogged axis is unchanged.
- Compare `Cac1 vs. Cac0 | fit=power +1 unsigned` with `Ln(Cac1) vs. Ln(Cac0)` on non-negative data: same coordinates and tick positions.
- Tick tests for signed symmetric and asymmetric data, negative-only data, zero, standard log, unsigned regions below `ln(a)`, narrow ranges and a constant axis. Check minimum spacing and that unsigned axes have no negative ticks.
- Title `Ln(...)` tests, including compound expressions that remain unchanged.
- Residual test: log-view residual rows equal `Residuals()`.
- Stacked and stereo tests: shared axes, bands below `ln(a)`, preserved subject ids and pairs, unchanged z.
- Default requests and statistics remain unchanged. Build and run `dotnet test Keto_Cta.sln`.
- Browser check in headless Chrome of scatter, stereo (including the smallest panel width) and stacked: toggle, reload with `axes=log`, tooltips and PNG. Refresh the script URLs so browsers do not reuse cached scripts.

## Verification done for this note

The formulas above were cross-checked with a small Python script and a small .NET program against `LinearRegression.Pvalues` 2.2.0. The library returned the expected forward and inverse values, including `NaN` for unsigned values outside the domain. Its linearized scatter intervals matched a linear fit to the transformed points. A linear stacked fit to transformed points matched the original stacked slopes and, for the tested levels, the single-regression linearized intervals, and preserved subject ids. A prototype of the tick rule produced the examples in section 3 and satisfied the spacing rule on those examples.

Not verified: the browser rendering of this feature, which has not been implemented; tick readability at every screen size; and stacked or scatter behavior on the full patient dataset. No repository build or test suite was run for this documentation-only change.

## Decisions

Jill, Dec 29, 2026:

1. In the log view, draw unsigned lines and bands in the region below `ln(a)`, where no non-negative original value exists. Yes.
2. The first version also relabels whole-side `Ln(...)` title axes as absolute values. Yes.
3. Use ordinary decimal ticks (0, 1, 10, 100, …), not ticks scaled by `a`. Yes.
