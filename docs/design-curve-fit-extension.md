# Curve-Fit Offset Extension — Keto_Cta Side

Status: draft for review. Design only; implementation is Keto_Cta#62.

The transform math (signed and unsigned log offsets, domains, NaN rules, `LogP1`/`ExpM1`, canonical `Name`) is specified once, in the library: [linear-regression-pvalues `docs/design-curve-fit-extension.md`](https://github.com/NinerXrayBravoTwoTwo/linear-regression-pvalues/blob/main/docs/design-curve-fit-extension.md), implemented in `LinearRegression.Pvalues` 2.2.0. This document covers only how Keto_Cta exposes it. Keto_Cta never computes the transforms itself.

## 1. Grammar

```
A vs. B | fit=<model> [+a [unsigned]]
```

- `<model>` is `linear`, `exp` (y axis), `log` (x axis) or `power` (both axes, same `a`).
- `+a` is optional. With `+a` alone, the offset is **signed** (`a > 0`).
- `unsigned` is allowed only after `+a`, and selects the **unsigned** offset (`a >= 0`).
- `fit=linear` takes neither `+a` nor `unsigned`.

## 2. Parser rules

| Input | Result |
|---|---|
| `fit=exp` | standard fit, as today |
| `fit=exp +0.5` | signed, `a = 0.5` |
| `fit=exp +0.5 unsigned` | unsigned, `a = 0.5` |
| `fit=exp +0 unsigned` | unsigned, `a = 0` (same as standard `ln(w)` on `w > 0`) |
| `fit=exp +0` | error: signed offset needs `a > 0`; suggests `+0 unsigned` |
| `fit=exp unsigned` | error: `unsigned` needs `+a` |
| `fit=exp -0.5` | error: `a` must not be negative |
| `fit=linear +0.5` | error: linear takes no offset |
| `fit=exp +NaN`, `+Infinity` | error: `a` must be finite |

- `a` is parsed with `CultureInfo.InvariantCulture`; decimal and scientific forms (`+1e-3`) are accepted.
- `+` is written directly before the number (`+0.5`); `+ 0.5` is rejected with a hint.
- `unsigned` is case-insensitive on input and written lowercase in canonical form.
- Token order is strict: `fit=<model>`, then `+a`, then `unsigned`. `fit=exp unsigned +0.5`, a repeated `+a` or `unsigned`, and any unknown trailing token are errors.
- Existing refusals still apply to offset fits: `fit=exp` and `fit=power` reject `Ln(...)` on either side, `fit=log` rejects `Ln(...)` on the regressor, and any non-linear fit rejects `RankA` / `RankD`.

## 3. Canonical title and keys

- Canonical suffix: ` | fit=<model> +<a> [unsigned]`, with `a` written as `(a == 0 ? 0.0 : a).ToString(CultureInfo.InvariantCulture)`, so `+0.50` and `+0.5` canonicalize to `+0.5`, and `-0.0` never appears.
- Because `Dust.Key`, `TitleId` and `BaseTitleId` derive from the canonical title, each distinct `(model, a, unsigned)` is a distinct dust and store record. Existing titles without `+a` keep their keys.

## 4. `FitSpec` to library mapping

`ParsedTitle.Fit` is `FitSpec(Model, Offset, Unsigned)`. One shared mapper turns a `FitSpec` into a library call, always with `OutOfDomainPoints.Drop`. `RegressionEvaluator`, `ScatterSeries` and `StackedSeries` all use it.

Today `ScatterSeries.FitFromPoints` and `StackedSeries` each rebuild the regression from the bare `FitModel` through `FitCurveMap`, bypassing `RegressionEvaluator`. If only the evaluator learned offsets, charts would silently draw offset titles as standard `ln` fits. Replacing those two call sites with the shared mapper is part of #62, and it completes the GoldMiner refactor's "fit metadata in one place" objective. `StackedRegression.Fit` already has a `CurveTransform` overload for the stacked case.

| `FitSpec` | Library call |
|---|---|
| `(Linear, null, false)` | `new RegressionPvalue(points)` |
| `(Exp / Log / Power, null, false)` | `CurveFit.Exponential` / `Logarithmic` / `Power`, as today |
| `(Exp, a, false)` | `CurveTransform.SignedLogY(a)` |
| `(Log, a, false)` | `CurveTransform.SignedLogX(a)` |
| `(Power, a, false)` | `CurveTransform.SignedLogXY(a)` |
| `(Exp, a, true)` | `CurveTransform.UnsignedLogY(a)` |
| `(Log, a, true)` | `CurveTransform.UnsignedLogX(a)` |
| `(Power, a, true)` | `CurveTransform.UnsignedLogXY(a)` |

## 5. Decorations

Decorations are display-only title additions. The base form is the one agreed on Dec 23, 2026: axis pair, then a model label that says `Log`, never `Ln`.

| Fit | Decoration (proposal) |
|---|---|
| linear | `(x, y)` |
| exp | `(x, ln(y)) - Exp` |
| log | `(ln(x), y) - Log` |
| power | `(ln(x), ln(y)) - Pwr` |
| exp, log, power with `+a` | base decoration + ` +a`, e.g. `(x, ln(y)) - Exp +0.5` |
| exp, log, power with `+a unsigned` | base decoration + ` +a unsigned`, e.g. `(ln(x), y) - Log +0 unsigned` |

- That covers all 10 combinations (linear, plus 3 models × standard, signed, unsigned).
- The offset part mirrors the title grammar, so the input and the chart read the same way.
- Open for review: the `Exp` label, and whether offset decorations should spell the transform out (for example `ln(y + 0.5)` for unsigned) instead of mirroring the grammar.

## 6. Store (`FitRecord`)

- `Model` stays the model name (`exp`, `log`, `power`, `linear`).
- `Transform`: for offset fits, the library's canonical `CurveTransform.Name` (for example `signed-log-y(a=0.5)`, `unsigned-log-x(a=0)`); for standard fits, unchanged.
- `Parameters` (`FitRecordFactory.ParametersOf`): offset transforms report `CurveFit.Custom`, so `CurveB` is the linearized intercept, not `exp(YIntercept)`. Offset fits record only linearized parameters and are never labeled as original-space `b`.
- Dropped points (unsigned `w < 0`, and `w == 0` when `a == 0`) show up as the existing `NExcluded`.

## 7. Charts

- Scatter and stacked titles use the decorations in section 5.
- Stacked agreement: `StackedSeries.SharedFit` compares the whole `FitSpec` (model, offset and unsigned), not just the model. `+0.5` cannot stack with `+1` or with `+0.5 unsigned`, and the error message names the mismatch. The library also refuses a mismatched `CurveTransform.Name`; Keto_Cta checks first so the user gets a readable message.
- Offset fits draw through `CurveResiduals`, `CurveMeanResponseInterval` and `CurvePredictionInterval`, which the 2.2.0 docs say back-transform through the inverse. This is untested in Keto_Cta until #62 adds the tests below.
- Back-transformed lines and bands can be `NaN` where unsigned `z < ln(a)`; charts skip those points rather than drawing to zero.

## Non-goals

- No GoldMine UI controls for `a` in this round; offsets are reachable through the title language only.
- No preset (for example `fitstudy`) gains offset variants; offset titles are typed only for now.
- No new statistics in Keto_Cta.

## Verification for #62

- Parser tests for every row in section 2.
- A few hand-checked points per mode compared against the library's forward and inverse functions.
- One scatter-series test per mode (signed and unsigned on x, y and both) checking the fitted curve and bands come back in original units, and that unsigned bands are `NaN` where `z < ln(a)`.
- A stacked-series test that mismatched offsets are refused with the readable message.
- A test that `ScatterSeries`, `StackedSeries` and `RegressionEvaluator` produce the same regression for the same title and set.
- Existing tests, golden files and `Dust.Key` goldens unchanged.
