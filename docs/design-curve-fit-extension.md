# Curve-Fit Offset Extension — Keto_Cta Side

Status: draft for review. Design only; implementation is Keto_Cta#62. Separate x and y offsets are Keto_Cta#80 and are specified in the last section of this note.

The transform math (signed and unsigned log offsets, domains, NaN rules, `LogP1`/`ExpM1`, canonical `Name`) is specified once, in the library: [linear-regression-pvalues `docs/MATH.md`, "Curve fits"](https://github.com/NinerXrayBravoTwoTwo/linear-regression-pvalues/blob/main/docs/MATH.md#curve-fits-exponential-power-logarithmic), implemented in `LinearRegression.Pvalues` 2.2.0. Per-axis two-axis offsets are in `LinearRegression.Pvalues` 2.3.0. This document covers only how Keto_Cta exposes it. Keto_Cta never computes the transforms itself.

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

| Fit | Decoration |
|---|---|
| linear | `(x, y)` |
| exp | `(x, ln(y)) - Exp` |
| log | `(ln(x), y) - Log` |
| power | `(ln(x), ln(y)) - Pwr` |
| exp, log, power with `+a` | base decoration + ` +a`, e.g. `(x, ln(y)) - Exp +0.5` |
| exp, log, power with `+a unsigned` | base decoration + ` +a unsigned`, e.g. `(ln(x), y) - Log +0 unsigned` |

- That covers all 10 combinations (linear, plus 3 models × standard, signed, unsigned).
- The offset part mirrors the title grammar, so the input and the chart read the same way.
- Decided Dec 28, 2026: `Exp` labels the exp fit, and offset decorations mirror the grammar rather than spelling out the transform.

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

## Separate x and y offsets (#80)

Status: design for Keto_Cta#80. Implementation follows this section.

`fit=power` logs both axes. One shared `a` puts the bend at a different place on each axis when the two variables have different magnitudes. The library math, domains, inverses, and canonical `Name` for unequal offsets are specified once in [linear-regression-pvalues `docs/spec-per-axis-log-offset.md`](https://github.com/NinerXrayBravoTwoTwo/linear-regression-pvalues/blob/main/docs/spec-per-axis-log-offset.md) (if that file is not on `main`, use branch `spec-per-axis-log-offset-20261230`). `LinearRegression.Pvalues` 2.3.0 adds `CurveTransform.SignedLogXY(ax, ay)` and `UnsignedLogXY(ax, ay)`. Equal offsets keep the 2.2.0 name (`signed-log-xy(a=10)`); unequal ones are named like `signed-log-xy(ax=10,ay=100)`. Keto_Cta never computes those transforms itself.

Jill's decisions below are final.

### Grammar

```
fit=<model> [+a | +xa +ya | +a:b] [unsigned]
```

- `+a` is unchanged: one offset on every logged axis.
- `+xa +ya` name the axis, in strict x-then-y order. `+x` and `+y` are written directly before the number, as `+x10`.
- `+a:b` is input shorthand for `+xa +yb`, meant for coding mining runs. Titles are always canonicalized, stored and displayed in the explicit form, never as `a:b`.
- `unsigned` stays last and applies to both axes. There is no mixed signed/unsigned mode.
- `fit=linear` still takes neither an offset nor `unsigned`.
- Axis letters `x` and `y` are case-insensitive on input and written lowercase in canonical form. `unsigned` stays case-insensitive on input and lowercase in canonical form.
- `+` is written directly before the axis letter or the number. `+ 10`, `+ x10` and `+x 10` are rejected.
- `:` in `+a:b` is written directly between the two numbers.

`power` takes either a single `+a` or both `+xa` and `+ya`. Giving only one axis is an error: `power needs both +xa and +ya, or a single +a`.

`exp` accepts only `+ya`, and `log` accepts only `+xa`. Both canonicalize to plain `+a`, so `fit=log +x20` is stored as `fit=log +20` and `fit=exp +y20` as `fit=exp +20`. `fit=log +y20`, `fit=log +x20 +y20`, `fit=exp +x20` and `+a:b` on `exp` or `log` are errors that point at the offending token.

### Canonical form

Offsets are formatted with the existing `FitModifiers.FormatOffset` (invariant culture): `(a == 0 ? 0.0 : a).ToString(CultureInfo.InvariantCulture)`.

- Equal offsets fold to `+a`: `+x10 +y10` and `+10:10` canonicalize to `+10`.
- Unequal `power` offsets stay in the explicit form: `fit=power +x10 +y100`.
- `+a:b` never appears in a canonical title, a stored title, a decoration, or `FitModifiers.Describe`.
- Existing titles without a dual-offset spelling keep their current canonical suffix, so existing `Dust.Key` hashes do not change.

### Validity

Offsets must be finite and not negative. A 0 offset on any axis requires `unsigned`: `fit=power +x0 +y1 unsigned` is valid, and without `unsigned` it is an error pointing at the 0.

| Input | Result |
|---|---|
| `fit=power +10` | signed, `ax = ay = 10`; canonical `fit=power +10` |
| `fit=power +x10 +y10` | folds to `fit=power +10` |
| `fit=power +10:10` | folds to `fit=power +10` |
| `fit=power +x10 +y100` | signed, `ax = 10`, `ay = 100`; canonical `fit=power +x10 +y100` |
| `fit=power +10:100` | same as `+x10 +y100` |
| `fit=power +x10 +y100 unsigned` | unsigned on both axes |
| `fit=power +x0 +y1 unsigned` | unsigned, `ax = 0`, `ay = 1` |
| `fit=log +x20` | canonical `fit=log +20` |
| `fit=exp +y20` | canonical `fit=exp +20` |
| `fit=power +x10` | error: `power needs both +xa and +ya, or a single +a` |
| `fit=power +y10` | same error |
| `fit=power +y10 +x20` | error: axis order is x then y |
| `fit=log +y20` | error pointing at `+y20` |
| `fit=log +x20 +y20` | error pointing at `+y20` |
| `fit=exp +x20` | error pointing at `+x20` |
| `fit=exp +10:20` | error pointing at `+10:20` |
| `fit=log +10:20` | error pointing at `+10:20` |
| `fit=power +x0 +y1` | error pointing at the 0 |
| `fit=power +x10 +y-1` | error: offset must not be negative |
| `fit=power +xNaN +y1` | error: offset must be finite |
| `fit=linear +x10 +y10` | error: linear takes no offset |
| `fit=power unsigned` | error: `unsigned` needs an offset |
| `fit=power +x10 +y100 unsigned unsigned` | error: `unsigned` is given twice |

Existing refusals still apply: `fit=exp` and `fit=power` reject `Ln(...)` on either side, `fit=log` rejects `Ln(...)` on the regressor, and any non-linear fit rejects `RankA` / `RankD`.

### `FitSpec`

`FitSpec` becomes `(Model, OffsetX, OffsetY, Unsigned)`. The single `Offset` property is dropped.

| Fit | `OffsetX` | `OffsetY` |
|---|---|---|
| linear, or a standard curve with no offset | null | null |
| `exp` with `+a` | null | `a` |
| `log` with `+a` | `a` | null |
| `power` with `+a` | `a` | `a` |
| `power` with `+xa +yb` | `a` | `b` |

Every reader uses these two fields: `RegressionEvaluator` (whether the dust key hashes the canonical title), `Store` / `FitRecordFactory`, `FitLibrary`, `StackedSeries`, `ScatterSeries`, `LogView`, `CanonicalPrinter` / `FitModifiers.Describe`, and the parser tests.

Library mapping, always with `OutOfDomainPoints.Drop`:

| `FitSpec` | Library call |
|---|---|
| `(Power, a, a, false)` | `CurveTransform.SignedLogXY(a)` (same name as `SignedLogXY(a, a)`) |
| `(Power, ax, ay, false)` with `ax != ay` | `CurveTransform.SignedLogXY(ax, ay)` |
| `(Power, a, a, true)` | `CurveTransform.UnsignedLogXY(a)` |
| `(Power, ax, ay, true)` with `ax != ay` | `CurveTransform.UnsignedLogXY(ax, ay)` |
| `exp` / `log` with one offset | the existing one-axis factories |

### Keys

`Dust.Key`, `TitleId` and `BaseTitleId` still derive from the canonical title. Because equal offsets fold to `+a`, `fit=power +10`, `fit=power +x10 +y10` and `fit=power +10:10` are one dust. Unequal offsets hash differently from that shared-`a` title and from each other (`+x10 +y100` is not `+x100 +y10`). Existing titles keep their keys. `DustKeyGoldenTests` and `DustKeyOffsetTests` stay unchanged.

### Store

- `Model` stays the model name.
- `Transform` is the library `CurveTransform.Name`. For an unequal pair that is `signed-log-xy(ax=…,ay=…)` or `unsigned-log-xy(ax=…,ay=…)`. Equal offsets keep the 2.2.0 name.
- Offset fits still record only linearized parameters.

### Stacked and overlay

Stacked levels and overlay scatter series must match on both offsets, the model, and `unsigned`. `+x10 +y100` cannot stack with `+x10 +y10` or with `+10`. The error message names both fits through `FitModifiers.Describe`. The library also refuses a mismatched `CurveTransform.Name`.

### Decorations

Decorations stay display-only and mirror the canonical grammar.

| Fit | Decoration |
|---|---|
| `power` with equal offsets, or `+a` | `(ln(x), ln(y)) - Pwr +10` |
| `power` with unequal offsets | `(ln(x), ln(y)) - Pwr +x10 +y100` |
| either, with `unsigned` | the same text plus ` unsigned` |

`exp` and `log` keep the existing single-`+a` decorations, because their canonical titles fold to `+a`.

### Log view

Each logged axis uses that axis's own offset for the axis title, the per-axis transform name, tick placement, and the `offset` field in `logView`. Today both axes reuse the single `a`; that is the bug this change fixes. For `fit=power +x10 +y100`:

- x title: `… (Log scale, signed +10)`, transform `signed-log-x(a=10)`
- y title: `… (Log scale, signed +100)`, transform `signed-log-y(a=100)`

Stacked log-view agreement already compares each axis's offset. Overlay merge in the browser already compares each axis's `transform` and `offset`.

### Non-goals

- No mixed signed/unsigned axes.
- No GoldMine UI controls for the two offsets.
- No automatic choice of `ax` or `ay`.
- No change to Jill's mining presets in this round.
