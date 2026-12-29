# Keto-CTA GoldMine web UI

Local pages for the [Keto-CTA](https://github.com/NinerXrayBravoTwoTwo/Keto_Cta) regressions. The study data is the public Citizen Science Foundation keto-CTA table: 100 CSV data rows, two visits. One of those rows, 1-based data row 89, is Ignore, so Omega has 99 active subjects. This app is not a hosted site. It runs on your machine and reads the CSVs that ship in the clone.

What you can do:

- Mine chart titles in the background and filter the dusts while they are still running.
- Load a console matrix from a preset button.
- See a −log10(p) histogram split by data set, and a sorted significance curve.
- Open up to three regressions as a scatter plot, colored by set, with the fit line, a 95% mean band, an optional prediction band, the fit statistics under the drawing, and slope comparisons when two or three series are plotted.
- Stack regressions on a Z axis, or view two regressions as a stereo pair.

![Mining page after matrix cool](../docs/images/mining-page.png)

## Prerequisites

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The same SDK is used on Windows, macOS, Linux, and WSL. Check it with:

```bash
dotnet --version
```

You need a 10.x SDK. No separate database, Node install, or Python install is required to run the pages. Chart.js and Plotly.js load from a CDN, so the browser needs network access the first time a chart draws.

A self-contained Windows folder build is documented in [docs/windows-install.md](../docs/windows-install.md). The documentation index is [docs/README.md](../docs/README.md).

## Clone and data files

```bash
git clone https://github.com/NinerXrayBravoTwoTwo/Keto_Cta.git
cd Keto_Cta
```

The two CSVs are already in the repo:

- `KetoCtaRegressions/TestData/keto-cta-quant-and-semi-quant.csv` — the quant and semi-quant table, 100 data rows. Row 89 is kept so later Ids stay intact, and is classified as Ignore.
- `KetoCtaRegressions/TestData/keto-cta-qangio.csv` — 10 preliminary QAngio rows.

On startup the app looks for each file in this order (`FindData` in `Program.cs`):

1. `Data/` next to the running assembly (the build output copies the CSVs there).
2. `KetoCtaRegressions/TestData/` next to the `Keto-CTA-GoldMine` project, which is what `dotnet run` uses from a source checkout.

You do not download or place the files yourself for a normal clone.

## Run

From the repository root, in bash or WSL:

```bash
cd Keto-CTA-GoldMine
dotnet run --no-launch-profile --urls http://127.0.0.1:5176
```

The same `dotnet` invocation works in PowerShell. Only the directory change differs:

```powershell
Set-Location Keto-CTA-GoldMine
dotnet run --no-launch-profile --urls http://127.0.0.1:5176
```

`--no-launch-profile` ignores `Properties/launchSettings.json`, so the process uses the URL you passed and does not also open a browser or an HTTPS port. Leave the terminal running. Open the page yourself.

Stop it with Ctrl+C in that terminal.

## URLs

- http://127.0.0.1:5176/ — mining page.
- http://127.0.0.1:5176/scatter.html — scatter page.
- http://127.0.0.1:5176/stacked.html — two or more regressions stacked on a Z axis. Points are colored by leaf set (Eta, Theta, Zeta, Gamma), matching the stereo pair page. Fitted lines, bands, and the fit-statistics dots stay colored by the set each level is attached to.
- A scatter link can carry the chart:

  `http://127.0.0.1:5176/scatter.html?title=Ln(Ncpv1%20-%20Ncpv0)%20vs.%20Ln(Cac1%20-%20Cac0)&set=Eta&title2=Ln(Ncpv1%20-%20Ncpv0)%20vs.%20Ln(Cac1%20-%20Cac0)&set2=Theta&title3=Ln(Ncpv1%20-%20Ncpv0)%20vs.%20Ln(Cac1%20-%20Cac0)&set3=Zeta&level=0.95&legend=tl`

  `title` is the chart title. `set` is one set name. `title2`/`set2` and `title3`/`set3` add the second and third series. `level` is the band confidence level between 0 and 1 (default 0.95). `legend` is `tl`, `tr`, `bl`, or `br` and places the chart legend, not the statistics.

- A stacked link repeats one block per level. `pair` is `true` or `false`. `conf` is the confidence level (default 0.95). `label1` is the Z label; `z1` is optional and defaults to the level number:

  `http://127.0.0.1:5176/stacked.html?title1=Ln(Cac1)%20vs.%20Ln(Cac0)/Ln(Ncpv1)&set1=Beta&title2=Ln(Cac1)%20vs.%20Ln(Cac0)/Ln(Ncpv0)&set2=Beta&pair=true&conf=0.95`

  The same query works on `GET /api/stacked` and returns `StackedRegressionResult.ToJson()`. Stereo is page-only: `stereo` is `off`, `cross` (right eye on the left), `parallel` (left eye on the left), or `anaglyph`. `sep` is the eye separation in degrees (default 4). `swap` is `true` or `false`.

- http://127.0.0.1:5176/stereo.html — the same two regressions as a free-fusion pair. Each subject keeps its y and moves in x, so the x shift reads as depth. `view` is `parallel` (left eye on the left) or `cross` (right eye on the left). `swap` exchanges which regression is the left eye. `width` and `gap` are CSS pixels; at 96 px per inch, centers about 6 cm apart are a usual parallel-view spacing. `band` is `1` to draw the mean band.

  `http://127.0.0.1:5176/stereo.html?title1=Ln(Cac1)%20vs.%20Ln(Cac0)/Ln(Ncpv1)&set1=Beta&title2=Ln(Cac1)%20vs.%20Ln(Cac0)/Ln(Ncpv0)&set2=Beta&view=parallel&swap=false&width=220&gap=8`

![Scatter page for Ln(Ncpv1) vs. Ln(Cac0), Beta](../docs/images/scatter-page.png)

## Mining page

The header links open the scatter page, the stacked-regression page, and the stereo pair page.

**Titles.** One chart title per line. The text left of `vs` or `vs.` is Y (vertical). The text on the right is X. Example: `Ln(Ncpv1) vs. Ln(Cac0)`. `Ln(...)` is `ln(|x| + 1)`. Visit indexes in titles are `0` and `1`. The full title-language syntax tutorial is upcoming; see [`docs/`](../docs/) and [issue #57](https://github.com/NinerXrayBravoTwoTwo/Keto_Cta/issues/57).

**Presets.** Each button fills the box with one console matrix and shows how many titles that matrix has. Counts on the current CSVs:

| Button     | Titles | In the UI |
| ---------- | -----: | --------- |
| cool       |      8 | enabled   |
| visit      |     12 | enabled   |
| whycac     |     24 | enabled   |
| ncpvvscac  |     24 | enabled   |
| lnstudy    |     36 | enabled   |
| mono       |     60 | enabled   |
| delta      |    288 | enabled   |
| fitstudy   |     52 | enabled   |

`whycac` and `ncpvvscac` are the same title list.

**Add titles** appends the box to the background queue. **Start** and **Stop** match the console: stop really stops, and start runs again. **Save this run** writes the run to the mining store; **Purpose** is required when that box is checked. **Clear** stops the workers first, then drops the dusts, so a batch that is still finishing cannot refill the list. The status line shows queued titles, titles done, dust count, and the cap.

**Search titles** matches the chart title only, as separate words, any of them. It does not match the set name, so searching for `Zeta` does not also select Eta. **Limit** keeps the most significant rows (smallest p). **Max p** drops rows with a larger p. A p of 0 is kept. Empty or non-numeric p values are dropped by Max p.

The histogram bins −log10(p) and stacks the sets. The curve sorts the same rows, most significant first. Dashed lines mark p = 0.05 and p = 0.2. p = 0, invalid p, and −log10(p) ≥ 10 are counted and not drawn as bars. The table under the chart is one row per set; uncheck a set to drop it from both charts and from the dust table. Click a dust title to open that title and set on the scatter page. Click a column heading to sort.

## Sets

Membership is computed in `SetRules.ComputeSetState` and `GoldMiner`. Counts below are for the quant CSV in this repo.

| Set       | Who is in it                                                            | Count |
| --------- | ----------------------------------------------------------------------- | ----: |
| Omega     | Everyone except Ignore                                                  |    99 |
| Ignore    | 1-based data row 89, kept so later Ids stay intact                      |     1 |
| Zeta      | Visit 2 TPS is lower than visit 1, or visit 2 CAC is lower than visit 1 |    10 |
| Alpha     | Omega, and not Zeta                                                     |    89 |
| Gamma     | Alpha, and CAC is 0 at both visits                                      |    49 |
| Beta      | Alpha, and CAC is not 0 at one of the visits                            |    40 |
| Eta       | Beta, and CAC rose by more than 10                                      |    17 |
| Theta     | Beta, and CAC rose by 10 or less                                        |    23 |
| BetaUZeta | Theta, Eta, and Zeta together (Beta plus Zeta)                          |    50 |

The five leaves are Ignore, Zeta, Gamma, Theta, and Eta. Gamma has no CAC, so a regression whose X or Y is a CAC term is flat there and the p-value is invalid. Zeta has 10 people, so many titles have a small N, and a title with fewer than 3 finite points does not plot for that set. Ignore is not a regression set. NCPV, TCPV, and PAV decreases are not used for Zeta: the Cleerly reads were not blinded between the two scans, and the second scan was forced to be at least the first.

## Scatter page

Type a title, pick a set, and press **Plot**. **Add series** adds a second or third title and set on the same axes (three is the maximum). Each new series copies the previous title and starts on a set that is not already chosen. **Remove series** drops that row. One series always remains.

Color follows the set, not the order of the rows. Eta is light green, Theta is light purple, and Zeta is corn yellow. Omega, Alpha, Beta, Gamma, and BetaUZeta each have their own color. Points use the light fill with a darker edge so they stay visible on both themes; the fit line and the prediction dashes use that darker color. Two series on the same set keep the color and use a different marker and line dash.

The line is the ordinary least-squares fit from `LinearRegression.Pvalues`. The shaded band is the 95% mean-response interval (`Mean band`, on by default). **Prediction band** draws the wider interval for a new observation as dashed lines. The statistics for each series sit under the scatter, not on top of the points: N, slope and its SE and CI, intercept and its SE and CI, R², adjusted R², residual SE, RMSE, slope p, and intercept p. A null from the library is shown as `NaN`. A field that is not in the response is an em dash. Hover a point for the participant id and the x, y values.

With two or three series, the same strip shows slope comparisons from `SlopeComparisons`. Each pair lists the difference (later slope minus earlier slope), its SE, t, df, two-tailed p, and confidence interval. Three series also show the slope-homogeneity F test, including the common slope. The library defaults are pairwise residual variance and no multiple-testing adjustment, so adjusted p-values are not shown. The set names are on every pair. When the titles differ, both titles are on the pair as well. A comparison the library leaves undefined is shown as `NaN`. Sets that share people, such as Beta and Eta, are compared as plotted; the test does not adjust for that overlap.

Under that is a standardized-residuals chart, x against the standardized residual, with a zero line and the same colors as the scatter. **Residuals** shows or hides it. It is on by default.

**Log scale axes** redraws the scatter and the residual chart in the linearized space of the fit, with tick labels in original units. The box is off by default. The page URL records the choice as `axes=log`.

**Legend** moves the chart legend, including the residuals chart. It does not move the statistics. Top left is the default. The other choices are top right, bottom left, and bottom right. The choice is saved in the browser and written into the page URL.

**Light theme** switches the page. **Include residuals in PNG** is on while the residuals chart is shown. **Download PNG** saves the scatter, then the statistics strip, then the slope comparisons when two or three series are plotted, then the residuals chart when that box is included. **Download CSV** saves `id,x,y,set` for every series on the chart.

Title syntax is the same as on the mining page. See [`docs/`](../docs/) and [issue #57](https://github.com/NinerXrayBravoTwoTwo/Keto_Cta/issues/57) for the upcoming title-language tutorial.

## Config

`Keto-CTA-GoldMine/appsettings.json`:

```json
"Mining": { "MaxTitles": 20000 }
```

That is the most titles the page will enqueue at once, and a preset larger than it stays disabled. Raise the number and restart the app if you need a bigger batch. It does not make a long job faster.

If the in-memory dust queue is already over 40,000, further titles are skipped. The status line then warns: “titles were skipped because the dust queue was already over 40,000. Those results were not stored.” A normal small run does not hit that.

## Caution

The web UI presets are the buttons above. The console `mine` command also runs the large ratio matrix (`PermutationsA`), which is 127,296 titles, larger than the default `Mining:MaxTitles` cap. That matrix is not a GoldMine preset button. A full mine takes hours. Start with **cool** (8 titles) or **visit** (12). Titles use the explicit grammar, for example `Ln(Ncpv1) vs. Ln(Cac0)` and `Cac1 - Cac0 vs. RankA`. The syntax tutorial is tracked in [issue #57](https://github.com/NinerXrayBravoTwoTwo/Keto_Cta/issues/57).

## Troubleshooting

- After `git pull`, stop the running `dotnet run` and start it again. Then reload the browser with Ctrl+F5 so it does not keep the old `app.js` or `scatter.js`.
- If the port is already taken, pick another: `dotnet run --no-launch-profile --urls http://127.0.0.1:5177` and open that URL.
- “Dataset file … was not next to the app” means neither `Data/` beside the build nor `KetoCtaRegressions/TestData/` was found. Run from a full clone, from the `Keto-CTA-GoldMine` directory.
- A scatter title that the parser does not accept, or a set with fewer than 3 finite points, returns “No regression” and is not drawn.

## Tests

From the repository root:

```bash
dotnet test Keto_Cta.sln
```

That builds the solution and runs `KetoCtaTest`. On this tree that is 247 tests. The test project also expects `KetoCtaTest/TestData/keto-cta-quant-and-semi-quant.csv`. That copy is gitignored. If it is missing, copy it from `KetoCtaRegressions/TestData/` (the files are the same bytes). Do not commit the copy.
