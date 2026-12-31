const sets = ["Omega", "Alpha", "Beta", "Zeta", "Gamma", "Theta", "Eta", "BetaUZeta"];

// Leaf colors. The server sends Element.MemberSet; these four leaves do not overlap.
const leafColors = {
    Eta: "#86efac",
    Theta: "#d8b4fe",
    Zeta: "#fde047",
    Gamma: "#7dd3fc"
};
const defaultDot = "#38bdf8";
const leafLegendEl = document.getElementById("leafLegend");

const title1El = document.getElementById("title1");
const title2El = document.getElementById("title2");
const set1El = document.getElementById("set1");
const set2El = document.getElementById("set2");
const confEl = document.getElementById("conf");
const messageEl = document.getElementById("message");
const warningsEl = document.getElementById("warnings");
const viewEl = document.getElementById("view");
const swapEl = document.getElementById("swap");
const bandEl = document.getElementById("band");
const logAxesEl = document.getElementById("logAxes");
const widthEl = document.getElementById("width");
const gapEl = document.getElementById("gap");
const widthOut = document.getElementById("widthOut");
const gapOut = document.getElementById("gapOut");
const centersEl = document.getElementById("centers");
const viewNote = document.getElementById("viewNote");
const pairEl = document.getElementById("pair");
const plotL = document.getElementById("plotL");
const plotR = document.getElementById("plotR");
const capL = document.getElementById("capL");
const capR = document.getElementById("capR");
const themeButton = document.getElementById("theme");

let drawn = null;
let charts = [];

fillSelect(set1El, "Beta");
fillSelect(set2El, "Beta");
title1El.value = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv1)";
title2El.value = "Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv0)";
applyUrl();
syncLayoutReadout();
syncThemeButton();
if (new URLSearchParams(location.search).get("title1")) plot();

document.getElementById("form").addEventListener("submit", event => {
    event.preventDefault();
    plot();
});

for (const el of [viewEl, swapEl, bandEl])
    el.addEventListener("change", () => { remember(); if (drawn) render(drawn); });
logAxesEl.addEventListener("change", () => {
    remember();
    if (logAxesEl.checked && drawn && !drawn.logView) plot();
    else if (drawn) render(drawn);
});
for (const el of [widthEl, gapEl])
    el.addEventListener("input", () => { syncLayoutReadout(); remember(); if (drawn) render(drawn); });

themeButton.addEventListener("click", () => {
    const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
    if (next === "light") document.documentElement.dataset.theme = "light";
    else delete document.documentElement.dataset.theme;
    try { localStorage.setItem("keto-theme", next); } catch (error) { /* private mode */ }
    syncThemeButton();
    if (drawn) render(drawn);
});

function fillSelect(select, selected) {
    select.replaceChildren(...sets.map(name => {
        const option = document.createElement("option");
        option.value = name;
        option.textContent = name;
        option.selected = name === selected;
        return option;
    }));
}

function applyUrl() {
    const params = new URLSearchParams(location.search);
    if (params.get("title1")) title1El.value = params.get("title1");
    if (params.get("title2")) title2El.value = params.get("title2");
    if (params.get("set1") && sets.includes(params.get("set1"))) set1El.value = params.get("set1");
    if (params.get("set2") && sets.includes(params.get("set2"))) set2El.value = params.get("set2");
    if (params.get("conf")) confEl.value = params.get("conf");
    if (params.get("view") === "cross" || params.get("view") === "parallel") viewEl.value = params.get("view");
    if (params.has("swap")) swapEl.checked = /^(true|1|yes|on)$/i.test(params.get("swap") || "");
    if (params.has("band")) bandEl.checked = /^(true|1|yes|on)$/i.test(params.get("band") || "");
    logAxesEl.checked = params.get("axes") === "log";
    const width = Number(params.get("width"));
    const gap = Number(params.get("gap"));
    if (Number.isFinite(width)) widthEl.value = String(clamp(width, 140, 520));
    if (Number.isFinite(gap)) gapEl.value = String(clamp(gap, 0, 120));
}

function clamp(value, lo, hi) {
    return Math.min(hi, Math.max(lo, value));
}

function panelWidth() { return clamp(Number(widthEl.value) || 220, 140, 520); }
function panelGap() { return clamp(Number(gapEl.value) || 0, 0, 120); }

function syncLayoutReadout() {
    const width = panelWidth();
    const gap = panelGap();
    widthOut.textContent = width + " px";
    gapOut.textContent = gap + " px";
    pairEl.style.gap = gap + "px";
    const cm = (width + gap) / 96 * 2.54;
    centersEl.textContent = "Centers " + cm.toFixed(1) + " cm apart at 96 px/inch";
    viewNote.textContent = viewEl.value === "cross"
        ? "Cross-eyed: the right-eye plot is on the left."
        : "Parallel: the left-eye plot is on the left. About 6 cm between centers is a usual spacing.";
}

function remember() {
    const params = new URLSearchParams();
    params.set("title1", title1El.value.trim());
    params.set("set1", set1El.value);
    params.set("title2", title2El.value.trim());
    params.set("set2", set2El.value);
    params.set("conf", confEl.value.trim() || "0.95");
    params.set("view", viewEl.value === "cross" ? "cross" : "parallel");
    params.set("swap", swapEl.checked ? "true" : "false");
    params.set("width", String(panelWidth()));
    params.set("gap", String(panelGap()));
    params.set("band", bandEl.checked ? "1" : "0");
    setLogAxesParam(params, logAxesEl.checked);
    history.replaceState(null, "", "stereo.html?" + params.toString());
}

async function plot() {
    const title1 = title1El.value.trim();
    const title2 = title2El.value.trim();
    if (!title1 || !title2) {
        messageEl.textContent = "Enter both regressions. Each title is Dependent vs. Regressor.";
        return;
    }
    messageEl.textContent = "Loading…";
    warningsEl.replaceChildren();
    const query = new URLSearchParams({
        title1, set1: set1El.value, title2, set2: set2El.value,
        pair: "true", conf: confEl.value.trim() || "0.95"
    });
    if (logAxesEl.checked) {
        query.set("axes", "log");
        query.set("compactTicks", "1");
    }
    try {
        const response = await fetch("/api/stacked?" + query.toString());
        const body = await response.json();
        if (!response.ok) throw new Error(body.error || response.statusText);
        drawn = body;
        remember();
        render(body);
    } catch (error) {
        messageEl.textContent = error.message;
    }
}

function render(result) {
    syncLayoutReadout();
    const levels = result.levels || [];
    if (levels.length < 2) {
        messageEl.textContent = "The stacked fit returned fewer than two levels.";
        document.getElementById("stats").hidden = true;
        document.getElementById("statNote").hidden = true;
        return;
    }
    const levelA = levels[0];
    const levelB = levels[1];
    const titleA = levelA.label || title1El.value.trim();
    const titleB = levelB.label || title2El.value.trim();
    const paired = (result.displacements || []).filter(row =>
        row.id && row.x0 != null && row.y0 != null && row.x1 != null && row.y1 != null
        && Number.isFinite(row.x0) && Number.isFinite(row.y0) && Number.isFinite(row.x1) && Number.isFinite(row.y1));
    const unpaired = (result.unpairedCounts || [])[0] || { unpairedFrom: 0, unpairedTo: 0 };
    const yA = dependent(titleA);
    const yB = dependent(titleB);
    const yTitleMismatch = yA.toLowerCase() !== yB.toLowerCase();
    const vertical = paired.filter(row => Math.abs(row.y0 - row.y1) > 1e-6).length;

    const notes = [];
    if (yTitleMismatch) {
        notes.push(`The dependents differ (${yA || "?"} vs ${yB || "?"}). Vertical disparity will prevent fusion.`);
    } else if (vertical > 0) {
        notes.push(`${vertical} paired subjects have different y values, so those points will not fuse on a horizontal line.`);
    }
    const dropped = (unpaired.unpairedFrom || 0) + (unpaired.unpairedTo || 0);
    notes.push(dropped
        ? `${unpaired.unpairedFrom || 0} subjects only in A and ${unpaired.unpairedTo || 0} only in B are omitted, so a dot without a partner cannot sit at a false depth.`
        : "No unpaired subjects. Points that were NaN on either side are already absent from the fit.");
    warningsEl.replaceChildren(...notes.map((text, index) => {
        const p = document.createElement("p");
        p.className = index === 0 && (yTitleMismatch || vertical > 0) ? "bad" : "";
        p.textContent = text;
        return p;
    }));
    messageEl.textContent = `${paired.length} subjects paired. A is ${yA || "y"} vs ${regressor(titleA) || "x"}; B is ${yB || "y"} vs ${regressor(titleB) || "x"}.`;

    const showBand = bandEl.checked;
    const logState = currentStereoLog(result);
    const viewA = logState.on ? logLevel(result, levelA) : levelA;
    const viewB = logState.on ? logLevel(result, levelB) : levelB;
    const pairedView = logState.on ? (result.logView.displacements || []).filter(row =>
        row.id && row.x0 != null && row.y0 != null && row.x1 != null && row.y1 != null
        && Number.isFinite(row.x0) && Number.isFinite(row.y0) && Number.isFinite(row.x1) && Number.isFinite(row.y1)) : paired;
    const xs = [];
    const ys = [];
    for (const row of pairedView) {
        xs.push(row.x0, row.x1);
        ys.push(row.y0, row.y1);
    }
    for (const level of [viewA, viewB]) {
        for (const point of level.line || []) {
            if (Number.isFinite(point.x)) xs.push(point.x);
            if (Number.isFinite(point.yHat)) ys.push(point.yHat);
            if (showBand && Number.isFinite(point.meanLower)) ys.push(point.meanLower);
            if (showBand && Number.isFinite(point.meanUpper)) ys.push(point.meanUpper);
        }
    }
    const xScale = logState.on && logState.xAxis
        ? { min: logState.xAxis.min, max: logState.xAxis.max, log: logState.xAxis }
        : sharedScale(xs);
    const yScale = logState.on && logState.yAxis
        ? { min: logState.yAxis.min, max: logState.yAxis.max, log: logState.yAxis }
        : sharedScale(ys);
    const yTitle = logState.on && logState.yAxis ? logState.yAxis.title : (yTitleMismatch ? "y" : (yA || "y"));
    if (logState.message)
        messageEl.textContent = (messageEl.textContent ? messageEl.textContent + " · " : "") + logState.message;

    let leftEye = { name: "Left eye", level: levelA, title: titleA, side: 0, xOf: row => row.x0, yOf: row => row.y0 };
    let rightEye = { name: "Right eye", level: levelB, title: titleB, side: 1, xOf: row => row.x1, yOf: row => row.y1 };
    if (swapEl.checked) {
        leftEye = { name: "Left eye", level: levelB, title: titleB, side: 1, xOf: row => row.x1, yOf: row => row.y1 };
        rightEye = { name: "Right eye", level: levelA, title: titleA, side: 0, xOf: row => row.x0, yOf: row => row.y0 };
    }
    const leaves = leafById(result);
    paintLegend(paired, leaves);
    const theme = currentTheme();
    const width = panelWidth();
    const height = Math.round(width * 0.92);
    destroyCharts();
    const screenEyes = viewEl.value === "cross" ? [rightEye, leftEye] : [leftEye, rightEye];
    screenEyes[0].level = screenEyes[0].level === levelA ? viewA : viewB;
    screenEyes[1].level = screenEyes[1].level === levelA ? viewA : viewB;
    mount(plotL, capL, screenEyes[0], pairedView, leaves, xScale, yScale, yTitle, theme, width, height, logState);
    mount(plotR, capR, screenEyes[1], pairedView, leaves, xScale, yScale, yTitle, theme, width, height, logState);
    fillStats(result, levelA, levelB, titleA, titleB);
}

function fillStats(result, levelA, levelB, titleA, titleB) {
    const card = document.getElementById("stats");
    const note = document.getElementById("statNote");
    card.hidden = false;
    note.hidden = false;
    const level = result.confidenceLevel;
    card.replaceChildren(
        statArticle("Regression A", set1El.value, titleA, levelA, level),
        statArticle("Regression B", set2El.value, titleB, levelB, level),
        comparisonArticle(result)
    );
}

function statArticle(heading, setName, title, level, confidence) {
    const article = document.createElement("article");
    const h2 = document.createElement("h2");
    h2.textContent = heading;
    const set = document.createElement("p");
    set.className = "set-name";
    set.textContent = `${title} — ${setName}`;
    const rows = [
        ["N", integerStat(level, "n")],
        ["Slope", numberStat(level, "slope")],
        ["Slope SE", numberStat(level, "slopeStandardError")],
        ["Slope CI (" + confidenceLabel(confidence) + ")", intervalStat(level, "slopeCI")],
        ["Intercept", numberStat(level, "intercept")],
        ["Intercept SE", numberStat(level, "interceptStandardError")],
        ["Intercept CI (" + confidenceLabel(confidence) + ")", intervalStat(level, "interceptCI")],
        ["R²", numberStat(level, "rSquared")],
        ["Adjusted R²", numberStat(level, "adjustedRSquared")],
        ["Residual SE (n−2 df)", numberStat(level, "residualStandardError")],
        ["RMSE (÷n)", numberStat(level, "rootMeanSquareError")],
        ["Slope p", pStat(level, "slopePValue")],
        ["Intercept p", pStat(level, "interceptPValue")]
    ];
    const comparison = drawn && drawn.stereoComparison ? drawn.stereoComparison : {};
    const source = heading === "Regression A"
        ? { logLikelihood: comparison.logLikelihoodA ?? level.logLikelihood, aicc: comparison.aiccA ?? level.aicc, bic: comparison.bicA ?? level.bic, kMark: comparison.kMarkA }
        : { logLikelihood: comparison.logLikelihoodB ?? level.logLikelihood, aicc: comparison.aiccB ?? level.aicc, bic: comparison.bicB ?? level.bic, kMark: comparison.kMarkB };
    rows.push(
        ["Log likelihood", fitStat(source, "logLikelihood")],
        ["AICc", fitStat(source, "aicc")],
        ["BIC", fitStat(source, "bic")]
    );
    if (source.kMark) {
        const mark = document.createElement("p");
        mark.className = "set-name";
        mark.textContent = source.kMark;
        article.append(h2, set, mark, definitionList(rows));
        return article;
    }
    article.append(h2, set, definitionList(rows));
    return article;
}

function comparisonArticle(result) {
    const article = document.createElement("article");
    article.className = "stats-compare";
    const h2 = document.createElement("h2");
    h2.textContent = "Comparison";
    article.append(h2);
    const comparisons = Object.prototype.hasOwnProperty.call(result, "slopeComparisons")
        ? result.slopeComparisons
        : undefined;
    if (comparisons === undefined) {
        article.append(paragraph("Slope comparison —"));
    } else if (!Array.isArray(comparisons) || comparisons.length === 0) {
        article.append(paragraph("Slope comparison: the library returned an empty list."));
    } else {
        comparisons.forEach((row, index) => {
            const h3 = document.createElement("h3");
            h3.textContent = `Slope difference ${index + 1} (z ${shown(row, "fromZ")} → z ${shown(row, "toZ")})`;
            article.append(h3, definitionList([
                ["Difference", numberStat(row, "slopeDifference")],
                ["SE", numberStat(row, "standardError")],
                ["t", numberStat(row, "t")],
                ["df", integerStat(row, "degreesOfFreedom")],
                ["p", pStat(row, "pValue")]
            ]));
        });
    }
    const stereo = result.stereoComparison;
    if (stereo) {
        const h3 = document.createElement("h3");
        h3.textContent = "ΔAICc of B against A";
        const text = stereo.comparable ? fitStat(stereo, "deltaAicc") : (stereo.text || "not comparable");
        article.append(h3, definitionList([["ΔAICc", text]]));
    }
    const h3 = document.createElement("h3");
    h3.textContent = "Slope homogeneity";
    const homogeneity = Object.prototype.hasOwnProperty.call(result, "slopeHomogeneity")
        ? result.slopeHomogeneity
        : undefined;
    article.append(h3);
    if (homogeneity == null) {
        article.append(paragraph(homogeneity === undefined ? "—" : "NaN"));
    } else {
        article.append(definitionList([
            ["F", numberStat(homogeneity, "f")],
            ["df1", integerStat(homogeneity, "df1")],
            ["df2", integerStat(homogeneity, "df2")],
            ["p", pStat(homogeneity, "pValue")]
        ]));
    }
    return article;
}

function definitionList(rows) {
    const list = document.createElement("dl");
    for (const [name, value] of rows) {
        const dt = document.createElement("dt");
        dt.textContent = name;
        const dd = document.createElement("dd");
        dd.textContent = value;
        list.append(dt, dd);
    }
    return list;
}

function paragraph(text) {
    const p = document.createElement("p");
    p.textContent = text;
    return p;
}

function leafById(result) {
    const map = new Map();
    for (const level of result.levels || []) {
        for (const point of level.points || []) {
            if (point.id && point.set)
                map.set(point.id, point.set);
        }
    }
    return map;
}

function paintLegend(paired, leaves) {
    const counts = { Eta: 0, Theta: 0, Zeta: 0, Gamma: 0 };
    let other = 0;
    for (const row of paired) {
        const name = leaves.get(row.id);
        if (Object.prototype.hasOwnProperty.call(counts, name)) counts[name] += 1;
        else other += 1;
    }
    const items = Object.entries(counts).map(([name, count]) => legendItem(name, count, leafColors[name]));
    if (other) items.push(legendItem("Other", other, defaultDot));
    leafLegendEl.replaceChildren(...items);
}

function legendItem(name, count, color) {
    const item = document.createElement("li");
    const swatch = document.createElement("i");
    swatch.style.background = color;
    item.append(swatch, document.createTextNode(`${name} ${count}`));
    return item;
}

function mount(canvas, caption, eye, paired, leaves, xScale, yScale, yTitle, theme, width, height, logState) {
    canvas.style.width = width + "px";
    canvas.style.height = height + "px";
    const xTitle = logState && logState.on && logState.xAxis ? logState.xAxis.title : (regressor(eye.title) || "x");
    caption.textContent = eye.name + " — " + xTitle;
    const dots = paired.map(row => {
        const set = leaves.get(row.id) || null;
        const originalX = eye.side === 1 ? row.originalX1 : row.originalX0;
        const originalY = eye.side === 1 ? row.originalY1 : row.originalY0;
        return {
            x: eye.xOf(row),
            y: eye.yOf(row),
            id: row.id,
            set,
            originalX: originalX != null ? originalX : eye.xOf(row),
            originalY: originalY != null ? originalY : eye.yOf(row)
        };
    });
    const datasets = [];
    if (bandEl.checked) {
        for (const stretch of bandRuns(eye.level.line || [])) {
            datasets.push(lineDataset(stretch.map(point => ({ x: point.x, y: point.meanUpper })), "rgba(56, 189, 248, 0.22)", 0, 3, "+1"));
            datasets.push(lineDataset(stretch.map(point => ({ x: point.x, y: point.meanLower })), "rgba(56, 189, 248, 0.22)", 0, 3, false));
        }
    }
    for (const run of lineRuns(eye.level.line || [], false))
        datasets.push(lineDataset(run, withAlpha(theme.text, 0.35), 1.5, 2, false, [5, 4]));
    for (const run of lineRuns(eye.level.line || [], true))
        datasets.push(lineDataset(run, theme.text, 2, 1, false));
    datasets.push({
        type: "scatter",
        data: dots,
        pointRadius: 4,
        pointHoverRadius: 5,
        pointBackgroundColor: dots.map(dot => leafColors[dot.set] || defaultDot),
        pointBorderColor: theme.text,
        pointBorderWidth: 1,
        order: 0
    });
    charts.push(new Chart(canvas, {
        type: "scatter",
        data: { datasets },
        options: {
            animation: false,
            responsive: false,
            maintainAspectRatio: false,
            devicePixelRatio: window.devicePixelRatio || 1,
            plugins: {
                legend: { display: false },
                tooltip: {
                    callbacks: {
                        label(item) {
                            const id = item.raw && item.raw.id;
                            const set = item.raw && item.raw.set;
                            const raw = item.raw || {};
                            const where = tooltipPair({
                                x: item.parsed.x,
                                y: item.parsed.y,
                                originalX: raw.originalX,
                                originalY: raw.originalY
                            }, formatNumber);
                            const who = [id, set].filter(Boolean).join(" ");
                            return who ? `${who}: ${where}` : where;
                        }
                    }
                }
            },
            scales: {
                x: axisOptions(xScale, xTitle, theme),
                y: axisOptions(yScale, yTitle, theme)
            }
        },
        plugins: [backgroundPlugin]
    }));
}

function lineDataset(data, color, width, order, fill, dash) {
    return {
        type: "line",
        data,
        borderColor: color,
        borderWidth: width,
        borderDash: dash || [],
        backgroundColor: fill ? color : "transparent",
        pointRadius: 0,
        pointHitRadius: 0,
        tension: 0,
        fill: fill || false,
        order
    };
}

function lineRuns(line, inRange) {
    const runs = [];
    let current = null;
    for (const point of line) {
        const y = point.yHat;
        const keep = !!point.inRange === inRange && y != null && Number.isFinite(point.x) && Number.isFinite(y);
        if (!keep) {
            current = null;
            continue;
        }
        if (!current) {
            current = [];
            runs.push(current);
        }
        current.push({ x: point.x, y });
    }
    return runs.filter(run => run.length >= 2);
}

function bandRuns(line) {
    const runs = [];
    let current = null;
    for (const point of line) {
        const keep = point.inRange
            && Number.isFinite(point.x)
            && Number.isFinite(point.meanLower)
            && Number.isFinite(point.meanUpper);
        if (!keep) {
            current = null;
            continue;
        }
        if (!current) {
            current = [];
            runs.push(current);
        }
        current.push(point);
    }
    return runs.filter(run => run.length >= 2);
}

function axisOptions(scale, title, theme) {
    if (scale.log)
        return applyChartJsLogAxis({
            type: "linear",
            min: scale.min,
            max: scale.max,
            title: { display: true, text: title, color: theme.text, font: { size: 12 } },
            ticks: { color: theme.muted, maxRotation: 60, autoSkip: false },
            grid: { color: theme.grid },
            border: { color: theme.grid }
        }, scale.log, theme, title);
    const decimals = tickDecimals(scale.step);
    return {
        type: "linear",
        min: scale.min,
        max: scale.max,
        title: { display: true, text: title, color: theme.text, font: { size: 12 } },
        ticks: {
            stepSize: scale.step,
            color: theme.muted,
            maxRotation: 0,
            autoSkip: false,
            callback(value) {
                const snapped = Math.abs(value) < scale.step / 100 ? 0 : value;
                return snapped.toFixed(decimals);
            }
        },
        grid: { color: theme.grid },
        border: { color: theme.grid }
    };
}

function currentStereoLog(result) {
    if (!logAxesEl.checked) return { on: false };
    if (!logViewUsable(result.logView)) {
        return {
            on: false,
            message: (result.logView && result.logView.message)
                || "Nothing on this chart uses a log transform, so the default axes are shown."
        };
    }
    return { on: true, xAxis: result.logView.xAxis, yAxis: result.logView.yAxis };
}

function logLevel(result, level) {
    const found = ((result.logView && result.logView.levels) || []).find(item => item.z === level.z);
    return found || level;
}

function sharedScale(values) {
    const finite = values.filter(value => Number.isFinite(value));
    if (!finite.length) return { min: 0, max: 1, step: 0.2 };
    let min = Math.min(...finite);
    let max = Math.max(...finite);
    if (min === max) {
        min -= 1;
        max += 1;
    }
    const pad = (max - min) * 0.08;
    min -= pad;
    max += pad;
    const step = niceStep(min, max, 5);
    min = Math.floor(min / step) * step;
    max = Math.ceil(max / step) * step;
    const decimals = tickDecimals(step) + 1;
    const round = value => Number(value.toFixed(decimals));
    return { min: round(min), max: round(max), step: round(step) };
}

function niceStep(min, max, count) {
    const raw = Math.abs(max - min) / count || 1;
    const pow = 10 ** Math.floor(Math.log10(raw));
    const frac = raw / pow;
    const nice = frac >= 7.5 ? 10 : frac >= 3 ? 5 : frac >= 1.5 ? 2 : 1;
    return nice * pow;
}

function tickDecimals(step) {
    if (!Number.isFinite(step) || step >= 1) return 0;
    return Math.min(6, Math.ceil(-Math.log10(step)));
}

function dependent(title) {
    const parts = String(title || "").trim().split(/\s+vs\.?\s+/i);
    return parts[0] ? parts[0].trim() : "";
}

function regressor(title) {
    const parts = String(title || "").trim().split(/\s+vs\.?\s+/i);
    return parts.length >= 2 ? parts.slice(1).join(" vs ").trim() : "";
}

function destroyCharts() {
    for (const chart of charts) chart.destroy();
    charts = [];
}

const backgroundPlugin = {
    id: "themeBackground",
    beforeDraw(chart) {
        const { ctx, width, height } = chart;
        ctx.save();
        ctx.fillStyle = currentTheme().bg;
        ctx.fillRect(0, 0, width, height);
        ctx.restore();
    }
};

function withAlpha(color, alpha) {
    if (color.startsWith("#") && color.length === 7) {
        const value = parseInt(color.slice(1), 16);
        return `rgba(${(value >> 16) & 255}, ${(value >> 8) & 255}, ${value & 255}, ${alpha})`;
    }
    return color;
}

function currentTheme() {
    const styles = getComputedStyle(document.documentElement);
    return {
        bg: styles.getPropertyValue("--bg").trim(),
        text: styles.getPropertyValue("--text").trim(),
        muted: styles.getPropertyValue("--muted").trim(),
        grid: styles.getPropertyValue("--grid").trim()
    };
}

function syncThemeButton() {
    themeButton.textContent = document.documentElement.dataset.theme === "light" ? "Dark theme" : "Light theme";
}

function formatNumber(value) {
    if (value == null || Number.isNaN(value)) return "n/a";
    const abs = Math.abs(value);
    if (abs !== 0 && (abs < 0.0001 || abs >= 10000)) return Number(value).toExponential(3);
    return Number(value).toFixed(4);
}
