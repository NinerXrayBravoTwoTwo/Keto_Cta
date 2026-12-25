# Keto-CTA Dataset Analysis and Software Specification

![Logo](./logo.jpg)

## Conflict of Interest Disclosure

This project, **Keto_CTA**, is an independent software development initiative. It is **not affiliated with** the Citizen Science Foundation, Lundquist Institute, or any other organization.
* The author, Jillian England, has no financial or personal relationships with any organizations that could influence the research or findings presented here. 

## Data Source and Usage
The dataset used is publicly available for research from the Citizen Science Foundation. All analyses and software specifications herein are provided solely for educational and research purposes.

---

## Documentation

New documentation for this project lives in [`docs/`](./docs/). That includes the Windows install notes today, and the title-language syntax tutorial when it is written. The tutorial is tracked in [issue #57](https://github.com/NinerXrayBravoTwoTwo/Keto_Cta/issues/57). Until that guide lands, a chart title is Dependent vs. Regressor, visit indexes in titles are `0` and `1`, and `Ln(...)` is `ln(|x| + 1)`.

## Overview
### This is primarily a Data Analysis and Data Mining project
1. Well over a million linear regressions are currently run with this software package pitting every variable against each other and other math metrics such as half-life or time-to-double calculations.
2. A separate project measuring Ketone and Glucose data analysis will be customized for the Keto-CTA dataset when it is made available.
3. As Qangio and Heartflow data become available, these data will be added to the analysis. Currently there are 10 preliminary Qangio data points released. Heartflow is still a placeholder.

### Top Level Data transformation 
 **High level objective**
- **Purpose:** To understand what this all means, at the deepest level of the data
	- Subjects keep the raw visit values. Delta, logarithmic, time-to-double, and prediction values are title expressions, not extra stored columns.
	- Division of the Keto-CTA dataset into sets based on a drop in TPS or CAC, and on the CAC score, done in core classes.
	- Preliminary analysis of the Keto-CTA dataset revealed the exponential character of the data and the logarithmic relationship between the variables in the dataset.
	- Preliminary analysis also revealed the presence of clear divisions in the data based on NCPV and CAC and their change (Deltas) between visits.

The older enhanced export, with precomputed `DCac` / `LnDCac` columns, is still in [*Keto-CTA Enhanced Data set*](./Analysis/Keto-CTA-EnhancedDataset.txt). That file is a historical analysis artifact. Current code does not store those columns.

### **Subject** and visit data definitions
The loaded record is a `Subject`. Earlier notes called this an Element.

- **Subject**
	1. **MemberSet** - The leaf set this subject belongs to. The five leaves are Ignore, Zeta, Gamma, Theta, and Eta. Omega is the active analysis set. Alpha is every Omega participant who is not Zeta.
	2. **Id** - The original keto-cta-quant dataset does not have a unique key, so we create one based on the 1-based data-row number of the source dataset.
	3. Raw visit values, indexed from 0. There are currently two visits for each subject. Titles write visit 0 and visit 1 as suffixes, for example `Cac0` and `Cac1`. The CSV headers still say `V1_` and `V2_`.
	4. **Years** - Years from the first visit to this visit. The current quant CSV has no Years columns, so visit 0 is 0 and visit 1 is 1. Visit dates are never stored. We still need real interval or date data to see if there are group changes related to environmental data like seasons or the Covid Pandemic.
	5. Change over the year is a title expression, not a stored field: `Cac1 - Cac0`, `Ncpv1 - Ncpv0`, `Tps1 - Tps0`, `Tcpv1 - Tcpv0`, `Pav1 - Pav0`.
	6. **Ln(...)** of a visit value or a delta is `ln(|value| + 1)`, the natural log (base e). Titles write `Ln(Cac1)` or `Ln(Cac1 - Cac0)`. There are no stored `LnCac` or `LnDCac` columns.

- **Visit values**
	1. Visit labels in the CSV are `V1` for the baseline visit (index 0) and `V2` for the follow-up (index 1).
	2. **Tps** - Total Plaque Score
	3. **Cac** - Coronary Artery Calcium score
	4. **Ncpv** - Non-Calcified Plaque Volume
	5. **Tcpv** - Total Calcified Plaque Volume
	6. **Pav** - Percent Atheroma Volume
	7. **Qangio** - QAngio measurement, joined from the QAngio file when that subject has a row. Missing values stay missing.
	8. **Heartflow** - Named in the data dictionary. The current loader does not fill this value.
	Delta values are not applicable to an individual visit. They are computed from the pair of visits in a title.

---


### Set Hierarchy
- The quant CSV has 100 data rows. Omega (Ω) is the 99 active participants. Alpha, Beta, Zeta, Gamma, Eta, and Theta are subsets of Omega. Ignore is the fifth leaf: 1-based data row 89, kept in the file so later Ids stay intact, and left out of every analysis set.
- Participants are placed by whether TPS or CAC fell from the first visit to the second, and by the CAC score.
- This is the most important part of the analysis, as it allows us to see how the participants are divided based on their CAC and TPS scores.
- ==This IS the root of this project.==

![Set division tree](./Analysis/Keto-CTA-SubsetDivisionTree.png)
![Set division pie chart](./Analysis/setdivisioncharts.png)


- The hierarchy is based on a drop in TPS or CAC, and on the CAC score, with the following categories:
**Definitions based on the provided sets and conditions:**
- **isZeta** = visit 2 TPS is lower than visit 1, or visit 2 CAC is lower than visit 1
	- v2.Tps < v1.Tps
	- or v2.Cac < v1.Cac

NCPV, TCPV, and PAV decreases are not used for Zeta. The Cleerly AI analysis did not blind the two scans from each other and forced the second scan to be at or above the first, so no plaque reversals can appear in that data.

The five leaves partition the 100 loaded rows: Ignore, Zeta, Gamma, Theta, and Eta.

- **Ignore** : 1-based data row 89, kept in the CSV so later row-based Ids stay intact  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 1 record, excluded from Omega and every derived set
- **Ω (Omega)** : All active participants (loaded rows except Ignore)  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 99 participants
- **α (Alpha)** : { x ∈ Ω | ¬isZeta(x) }  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 89 participants (CAC and TPS stable or increasing)
- **ζ (Zeta)** : { x ∈ Ω | isZeta(x) }  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 10 participants (CAC or TPS decrease, “Unicorns”)
- **β (Beta)** : { x ∈ α | cac1(x) ≠ 0 ∨ cac2(x) ≠ 0 }  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 40 participants (non-zero CAC in α)
- **γ (Gamma)** : { x ∈ α | cac1(x) = 0 ∧ cac2(x) = 0 }  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 49 participants (zero CAC in α)
- **η (Eta)** : { x ∈ β | Δcac(x) > 10 }  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 17 participants (larger CAC increase)
- **θ (Theta)** : { x ∈ β | Δcac(x) ≤ 10 }  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 23 participants (smaller CAC increase)
- **BetaUZeta** : Beta union Zeta  
  &nbsp;&nbsp;&nbsp;&nbsp;◦ 50 participants

---

## Data Mining and Analysis Summary

### 1. Logarithmic Relationship Verification
- Computed Pearson correlations and \( R^2 \) and p-values between V1 and V2 metrics (both raw and log-transformed).
- Found consistent improvement in linearity after log transformation.

### 2. Summary Table (Key attribute results)


### Just the Omega superset
These Omega means exclude Ignore row 89. The ± values are the 95% margin of error of the mean.
- Average CAC for the first visit was 49.42 ± 20.15
- Average CAC for the second visit was 58.02 ± 24.08
- Average NCPV for the first visit was 76.18 ± 17.69
- Average NCPV for the second visit was 108.04 ± 22.55
- You get the idea ... the p-values are pretty good for these regressions and say that if this demographic has CAC of X
from their first scan they should have a CAC * the slope one year later.
My CAC baseline scan was 21. The Omega slope of second-visit CAC against first-visit CAC is about 1.18, so that regression says I should have had a CAC of about 24.4 a year later. I had an actual CAC of 21 again a year later
but note that the second-visit mean margin is about ±24, and 21 is inside that band of the predicted value. It is even closer if you look at the Theta subset regressions which have a lower slope.
- Of course my NCPV tells a very different story ...

---

## Software Design and Engineering Specification

The following modules define the platform for dataset ingestion, analysis, and visualization:

### 1. Data Miner
- Focus is to create an exhaustive list of chart titles and fit each one on the analysis sets.

### 2. Statistical Analysis
- Correlation and \( R^2 \) computation for raw and log-transformed data.
- Ensure invariance to input row order.
- Logarithmic fields use `MathUtils.Ln`: the natural log of the absolute value plus 1.0, `ln(|value| + 1)`.

### 3. Visualization with CSV exports for Excel, and the GoldMine pages
- Scatter plots (raw/log) with labeled axes and trendlines.
- Color-coded metrics for comparative insight.
- Early experimental Python plots live in `PythonMathPlot` and are obsolete. Current graphics are built in `Keto-CTA-GoldMine`.

### 4. Error Handling and UX
- Feedback on missing/invalid inputs.
- Adaptive metrics and analysis expansion.
- Resilience to user/environment constraints.

### 5. Extensibility
- Modular design for new datasets, transformations, and chart types.
- Example: Addition of TCPV and PAV without structural changes. A new CSV column needs a data-dictionary line.

### Current layout

- **Keto_Cta**: subject load, data dictionary, set rules, and math.
- **DataMiner**: title compile, GoldMiner sets, and the named mining matrices.
- **MineReports**: console reports and the background mining session used by the web UI.
- **KetoCtaRegressions**: the console miner.
- **Keto-CTA-GoldMine**: the local web UI.
- **KetoCtaTest**: the test project.
- **PythonMathPlot**: obsolete experimental plots.

The solution targets .NET 10.

---

## Web UI

A local web app for mining, scatter plots, stacked regressions, and stereo pairs lives in `Keto-CTA-GoldMine`. How to run it is in [Keto-CTA-GoldMine/README.md](./Keto-CTA-GoldMine/README.md).

## Console

From `KetoCtaRegressions`:

```bash
dotnet run
```

The console reads `TestData/keto-cta-quant-and-semi-quant.csv` and `TestData/keto-cta-qangio.csv` from that project folder. Type `help` for the command list. Useful commands:

- a chart title, for example `Cac1 vs. Cac0`, optionally with a set suffix such as ` - Omega`
- `matrix` with a preset name: `fitstudy`, `visit`, `delta`, `cool`, `lnstudy`, `mono`, `whycac`, `ncpvvscac`
- `mine` for the full dredge, including the large ratio matrices
- `dust`, `title`, `hist`, `element`, `keto growth`, `keto halflife`
- `start`, `stop`, `clear`
- `q`, `exit`, `quit`, or `end`

`whycac` and `ncpvvscac` are the same title list.

## Usage

To use this project:
- Explore the summary statistics and correlation results.
- Read [`docs/`](./docs/README.md) for the install notes and the documentation index.
- Run the console miner or the GoldMine pages.
- Use `Keto_Cta/DataDictionary.json` for the CSV header stems and short names.

To contribute:
1. Fork the repo.
2. Add new features, analyses, or visualizations.
3. Submit a pull request with a clear explanation.

---

## License

Licensed under the [Affero General Public License (AGPL-3.0)](./LICENSE).

---

## Contact

**Jillian England**  
📧 jill.england@comcast.net  

For dataset inquiries, contact the Citizen Science Foundation or join discussion on social media (e.g., #KetoCTA, #CitizenScience, FB: LMHR).

> This is a living document. Please report errors or suggest improvements for the benefit of the research community.

---
