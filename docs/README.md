# Documentation

New project documentation lives in this folder.

- [Development methodology](./methodology.md) — scientific-research rigor, design-before-code, and verification workflow.
- [Windows install](./windows-install.md) — self-contained GoldMine folder build.
- Title-language syntax tutorial — upcoming, tracked in [issue #57](https://github.com/NinerXrayBravoTwoTwo/Keto_Cta/issues/57). Until that guide is written, titles are Dependent vs. Regressor, visit indexes are `0` and `1`, and `Ln(...)` is `ln(|x| + 1)`.
- Fit grammar, including optional log offsets: [curve-fit offset extension](./design-curve-fit-extension.md). `fit=power` may take one shared `+a` or separate `+xa +ya` offsets; `+a:b` is input shorthand and is never stored.

The [root README](../README.md) is the analysis overview. The [GoldMine README](../Keto-CTA-GoldMine/README.md) is how to run the local web UI.
