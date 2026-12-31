const sets = ["Omega", "Alpha", "Beta", "Zeta", "Gamma", "Theta", "Eta", "BetaUZeta"];
const maxSeries = 3;
const setPalette = {
    Eta: { fill: "#86efac", ink: "#166534" },
    Theta: { fill: "#d8b4fe", ink: "#6b21a8" },
    Zeta: { fill: "#f5d76e", ink: "#8a6408" },
    Omega: { fill: "#7dd3fc", ink: "#075985" },
    Alpha: { fill: "#fda4af", ink: "#9f1239" },
    Beta: { fill: "#fb923c", ink: "#9a3412" },
    Gamma: { fill: "#93c5fd", ink: "#1e40af" },
    BetaUZeta: { fill: "#5eead4", ink: "#0f766e" }
};
const markerShapes = ["circle", "triangle", "rectRot"];
const lineDashes = [undefined, [8, 4], [2, 2]];
const legendPlaces = {
    tl: { corner: "tl", position: "top", align: "start" },
    tr: { corner: "tr", position: "top", align: "end" },
    bl: { corner: "bl", position: "bottom", align: "start" },
    br: { corner: "br", position: "bottom", align: "end" }
};

const seriesEl = document.getElementById("series");
const addButton = document.getElementById("add");
const statsEl = document.getElementById("statsCards");
const slopeEl = document.getElementById("slopeCards");
const messageEl = document.getElementById("message");
const themeButton = document.getElementById("theme");
const pngButton = document.getElementById("png");
const csvButton = document.getElementById("csv");
const canvas = document.getElementById("scatter");
const legendEl = document.getElementById("legend");

let chart;
let residualChart;
let drawn = [];
let slopeReport = null;
let logMessage = "";
let levelParam = new URLSearchParams(location.search).get("level");
const logAxesEl = document.getElementById("logAxes");
logAxesEl.checked = logAxesWanted();

syncThemeButton();
buildRowsFromUrl();

document.getElementById("form").addEventListener("submit", event => {
    event.preventDefault();
    plot();
});

addButton.addEventListener("click", () => {
    const rows = readSeries();
    const previous = rows.length ? rows[rows.length - 1].title : "";
    addSeriesRow(previous, unusedSet());
    if (previous) plot();
});

document.getElementById("showResiduals").addEventListener("change", () => {
    syncPngResiduals();
    if (drawn.length) draw(drawn, slopeReport);
});
syncPngResiduals();
document.getElementById("meanBand").addEventListener("change", () => { if (drawn.length) draw(drawn, slopeReport); });
document.getElementById("predictionBand").addEventListener("change", () => { if (drawn.length) draw(drawn, slopeReport); });
logAxesEl.addEventListener("change", () => {
    rememberLogAxes();
    if (logAxesEl.checked && drawn.length && drawn.some(item => !item.logView)) plot();
    else if (drawn.length) draw(drawn, slopeReport);
});
legendEl.addEventListener("change", () => {
    rememberLegend(legendEl.value);
    if (drawn.length) draw(drawn, slopeReport);
});

themeButton.addEventListener("click", () => {
    const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
    if (next === "light") document.documentElement.dataset.theme = "light";
    else delete document.documentElement.dataset.theme;
    try { localStorage.setItem("keto-theme", next); } catch (error) { /* private mode */ }
    syncThemeButton();
    if (drawn.length) draw(drawn, slopeReport);
});

pngButton.addEventListener("click", () => {
    if (!chart) return;
    const link = document.createElement("a");
    link.href = scatterPng();
    link.download = fileStem() + ".png";
    link.click();
});

csvButton.addEventListener("click", () => {
    const lines = ["id,x,y,set"];
    for (const series of drawn) {
        for (const point of series.points) {
            lines.push([csvField(point.id), point.x, point.y, csvField(series.set)].join(","));
        }
    }
    const blob = new Blob([lines.join("\n") + "\n"], { type: "text/csv" });
    const link = document.createElement("a");
    link.href = URL.createObjectURL(blob);
    link.download = fileStem() + ".csv";
    link.click();
    URL.revokeObjectURL(link.href);
});

legendEl.value = initialLegend();

if (readSeries().some(row => row.title)) plot();

function buildRowsFromUrl() {
    const params = new URLSearchParams(location.search);
    const firstSet = params.get("set");
    addSeriesRow(params.get("title") || "", sets.includes(firstSet) ? firstSet : "Beta");
    if (params.get("title2") || params.get("set2") || params.get("title3") || params.get("set3")) {
        const set2 = params.get("set2");
        addSeriesRow(params.get("title2") || "", sets.includes(set2) ? set2 : unusedSet());
    }
    if (params.get("title3") || params.get("set3")) {
        const set3 = params.get("set3");
        addSeriesRow(params.get("title3") || "", sets.includes(set3) ? set3 : unusedSet());
    }
}

function addSeriesRow(title, setName) {
    if (seriesEl.children.length >= maxSeries) return;
    const row = document.createElement("div");
    row.className = "filters series-row";
    row.innerHTML = `
        <label>Title <input type="text" class="title" autocomplete="off" placeholder="Ln(Ncpv1 - Ncpv0) vs. Ln(Cac1 - Cac0)"></label>
        <label>Set <select class="set"></select></label>
        <button type="button" class="secondary remove">Remove series</button>`;
    const titleInput = row.querySelector(".title");
    titleInput.value = title || "";
    if (seriesEl.children.length === 0) titleInput.required = true;
    fillSelect(row.querySelector(".set"), setName);
    row.querySelector(".remove").addEventListener("click", () => {
        if (seriesEl.children.length <= 1) return;
        row.remove();
        syncSeriesControls();
        if (readSeries().some(item => item.title)) plot();
    });
    seriesEl.append(row);
    syncSeriesControls();
}

function unusedSet() {
    const used = new Set(readSeries().map(item => item.set));
    return sets.find(name => !used.has(name)) || sets[0];
}

function syncSeriesControls() {
    const count = seriesEl.children.length;
    addButton.disabled = count >= maxSeries;
    for (const button of seriesEl.querySelectorAll(".remove"))
        button.disabled = count <= 1;
}

function readSeries() {
    return [...seriesEl.children].map(row => ({
        title: row.querySelector(".title").value.trim(),
        set: row.querySelector(".set").value
    }));
}

function fillSelect(select, selected) {
    select.replaceChildren(...sets.map(name => {
        const option = document.createElement("option");
        option.value = name;
        option.textContent = name;
        option.selected = name === selected;
        return option;
    }));
}

async function plot() {
    messageEl.textContent = "Loading…";
    const wanted = readSeries().filter(item => item.title);
    const series = [];
    const errors = [];
    // One at a time. AuDust caches the selector, and two calls for the same title overlap on that cache.
    for (const item of wanted) {
        try {
            series.push(await loadSeries(item.title, item.set));
        } catch (error) {
            errors.push(error.message);
        }
    }
    if (!series.length) {
        messageEl.textContent = errors[0] || "No series.";
        pngButton.disabled = true;
        csvButton.disabled = true;
        slopeReport = null;
        paintSlopes([], null, "");
        return;
    }
    let slopes = null;
    if (series.length >= 2) {
        try {
            slopes = await loadSlopes(series);
        } catch (error) {
            errors.push(error.message);
            if (/same fit model/i.test(error.message)) {
                if (chart) {
                    chart.destroy();
                    chart = null;
                }
                if (residualChart) {
                    residualChart.destroy();
                    residualChart = null;
                }
                drawn = [];
                slopeReport = null;
                paintSlopes([], null, "");
                statsEl.replaceChildren();
                messageEl.textContent = error.message;
                pngButton.disabled = true;
                csvButton.disabled = true;
                return;
            }
        }
    }
    draw(series, slopes);
    const query = new URLSearchParams({ title: series[0].title, set: series[0].set });
    if (series[1]) {
        query.set("title2", series[1].title);
        query.set("set2", series[1].set);
    }
    if (series[2]) {
        query.set("title3", series[2].title);
        query.set("set3", series[2].set);
    }
    if (levelParam) query.set("level", levelParam);
    query.set("legend", legendPlace().corner);
    setLogAxesParam(query, logAxesEl.checked);
    history.replaceState(null, "", "scatter.html?" + query.toString());
    const summary = errors.length ? errors.join(" ") : series.map(item => `${item.set}: N=${item.fit.n}`).join(" · ");
    messageEl.textContent = logMessage ? summary + " · " + logMessage : summary;
    paintProfileLinks(series);
}

function paintProfileLinks(series) {
    let box = document.getElementById("profileLinks");
    if (!box) {
        box = document.createElement("p");
        box.id = "profileLinks";
        box.className = "hint";
        messageEl.after(box);
    }
    const links = series.filter(item => item.model && item.model !== "linear").map(item => {
        const href = `offset-report.html?title=${encodeURIComponent(item.title)}&set=${encodeURIComponent(item.set)}`;
        return `<a href="${href}">Profile offset, ${item.set}</a>`;
    });
    box.innerHTML = links.length ? links.join(" · ") : "";
}

async function loadSlopes(series) {
    const query = new URLSearchParams({ title: series[0].title, set: series[0].set });
    if (series[1]) {
        query.set("title2", series[1].title);
        query.set("set2", series[1].set);
    }
    if (series[2]) {
        query.set("title3", series[2].title);
        query.set("set3", series[2].set);
    }
    if (levelParam) query.set("level", levelParam);
    const response = await fetch("/api/scatter/slopes?" + query.toString());
    const body = await response.json();
    if (!response.ok) throw new Error(body.error || body.title || response.statusText);
    return body;
}

async function loadSeries(title, set) {
    const query = new URLSearchParams({ title, set });
    if (levelParam) query.set("level", levelParam);
    if (logAxesEl.checked) query.set("axes", "log");
    const response = await fetch("/api/scatter?" + query.toString());
    const body = await response.json();
    if (!response.ok) throw new Error(body.error || body.title || response.statusText);
    return body;
}

function draw(series, slopes) {
    drawn = series;
    slopeReport = slopes || null;
    const theme = currentTheme();
    const logState = currentScatterLog(series);
    logMessage = logState.message || "";
    const datasets = [];
    series.forEach((item, index) => {
        const style = seriesStyle(series, index);
        const label = seriesLabel(series, item);
        const view = logState.on ? item.logView : null;
        datasets.push(...bandDatasets(item, style, label, view));
        const line = fitLine(item, view);
        if (line) {
            datasets.push({
                type: "line",
                label: label + " fit",
                data: line,
                borderColor: style.ink,
                borderDash: style.dash,
                borderWidth: 2,
                pointRadius: 0,
                pointHitRadius: 0,
                fill: false,
                order: 1
            });
        }
        const points = view ? view.points : item.points;
        datasets.push({
            type: "scatter",
            label,
            data: points.map(point => ({
                x: point.x,
                y: point.y,
                id: point.id,
                originalX: point.originalX,
                originalY: point.originalY
            })),
            backgroundColor: style.fill,
            borderColor: style.ink,
            pointStyle: style.pointStyle,
            pointRadius: 5,
            pointHoverRadius: 7,
            borderWidth: 1.5,
            order: 0
        });
    });

    if (chart) chart.destroy();
    chart = new Chart(canvas, {
        type: "scatter",
        data: { datasets },
        options: {
            animation: false,
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    position: legendPlace().position,
                    align: legendPlace().align,
                    labels: {
                        color: theme.text,
                        usePointStyle: true,
                        filter: item => !/ (fit|band|prediction)$/.test(item.text)
                    }
                },
                title: {
                    display: true,
                    color: theme.text,
                    font: { size: 16 },
                    text: chartTitle(series)
                },
                tooltip: {
                    filter: item => item.raw && item.raw.id != null,
                    callbacks: {
                        label(context) {
                            const point = context.raw;
                            if (!point || point.id == null) return context.dataset.label;
                            return `${point.id}: ${tooltipPair(point, formatNumber)}${absoluteNote(logState.on ? series[0].logView : null)}`;
                        }
                    }
                }
            },
            scales: {
                x: logState.on ? applyChartJsLogAxis(axis(series[0].xLabel, theme), logState.xAxis, theme, series[0].xLabel) : axis(series[0].xLabel, theme),
                y: logState.on ? applyChartJsLogAxis(axis(series[0].yLabel, theme), logState.yAxis, theme, series[0].yLabel) : axis(series[0].yLabel, theme)
            }
        },
        plugins: [backgroundPlugin]
    });
    paintStats(series);
    paintSlopes(series, slopeReport);
    pngButton.disabled = false;
    csvButton.disabled = false;
    drawResiduals(series);
}

function drawResiduals(series) {
    const box = document.getElementById("residualBox");
    const show = document.getElementById("showResiduals").checked;
    box.hidden = !show;
    if (!show) {
        if (residualChart) residualChart.destroy();
        residualChart = null;
        return;
    }

    const theme = currentTheme();
    const place = legendPlace();
    const logState = currentScatterLog(series);
    const datasets = [];
    let minX = Infinity;
    let maxX = -Infinity;
    series.forEach((item, index) => {
        const style = seriesStyle(series, index);
        const label = seriesLabel(series, item);
        const rows = logState.on && item.logView ? item.logView.residuals : item.residuals;
        const data = (rows || [])
            .filter(point => point.standardized != null && Number.isFinite(point.standardized))
            .map(point => ({
                x: point.x,
                y: point.standardized,
                id: point.id,
                originalX: point.originalX != null ? point.originalX : point.x,
                originalY: point.standardized
            }));
        data.forEach(point => {
            minX = Math.min(minX, point.x);
            maxX = Math.max(maxX, point.x);
        });
        datasets.push({
            type: "scatter",
            label,
            data,
            backgroundColor: style.fill,
            borderColor: style.ink,
            pointStyle: style.pointStyle,
            pointRadius: 5,
            pointHoverRadius: 7,
            borderWidth: 1.5
        });
    });
    if (minX < maxX) {
        datasets.unshift({
            type: "line",
            label: "zero",
            data: [{ x: minX, y: 0 }, { x: maxX, y: 0 }],
            borderColor: theme.muted,
            borderDash: [5, 4],
            borderWidth: 1,
            pointRadius: 0,
            pointHitRadius: 0
        });
    }

    if (residualChart) residualChart.destroy();
    residualChart = new Chart(document.getElementById("residualChart"), {
        type: "scatter",
        data: { datasets },
        options: {
            animation: false,
            responsive: true,
            maintainAspectRatio: false,
            plugins: {
                legend: {
                    position: place.position,
                    align: place.align,
                    labels: {
                        color: theme.text,
                        usePointStyle: true,
                        filter: item => item.text !== "zero"
                    }
                },
                title: {
                    display: true,
                    color: theme.text,
                    font: { size: 16 },
                    text: "Standardized residual"
                },
                tooltip: {
                    filter: item => item.raw && item.raw.id != null,
                    callbacks: {
                        label(context) {
                            const point = context.raw;
                            const x = point.originalX != null ? point.originalX : point.x;
                            return `${point.id}: (${formatNumber(x)}, ${formatNumber(point.y)})`;
                        }
                    }
                }
            },
            scales: {
                x: logState.on ? applyChartJsLogAxis(axis(series[0].xLabel, theme), logState.xAxis, theme, series[0].xLabel) : axis(series[0].xLabel, theme),
                y: axis("Standardized residual", theme)
            }
        },
        plugins: [backgroundPlugin]
    });
}

function bandDatasets(item, style, label, view) {
    const datasets = [];
    const predictionBand = view ? view.predictionBand : item.predictionBand;
    const meanBand = view ? view.meanBand : item.meanBand;
    if (document.getElementById("predictionBand").checked && predictionBand) {
        datasets.push(dashed(label + " prediction", predictionBand, "upper", style.ink));
        datasets.push(dashed(label + " prediction", predictionBand, "lower", style.ink));
    }
    if (document.getElementById("meanBand").checked && meanBand) {
        datasets.push({
            type: "line",
            label: label + " band",
            data: meanBand.filter(row => Number.isFinite(row.upper)).map(row => ({ x: row.x, y: row.upper })),
            borderWidth: 0,
            pointRadius: 0,
            pointHitRadius: 0,
            fill: "+1",
            backgroundColor: withAlpha(style.ink, 0.18),
            tension: 0,
            order: 3
        });
        datasets.push({
            type: "line",
            label: label + " band",
            data: meanBand.filter(row => Number.isFinite(row.lower)).map(row => ({ x: row.x, y: row.lower })),
            borderWidth: 0,
            pointRadius: 0,
            pointHitRadius: 0,
            tension: 0,
            order: 3
        });
    }
    return datasets;
}

function dashed(label, band, edge, color) {
    return {
        type: "line",
        label,
        data: band.filter(row => Number.isFinite(row[edge])).map(row => ({ x: row.x, y: row[edge] })),
        borderColor: color,
        borderDash: [6, 4],
        borderWidth: 1.5,
        pointRadius: 0,
        pointHitRadius: 0,
        fill: false,
        tension: 0,
        order: 2
    };
}

function seriesStyle(series, index) {
    const item = series[index];
    const palette = setPalette[item.set] || setPalette.Omega;
    const prior = series.slice(0, index).filter(other => other.set === item.set).length;
    return {
        fill: palette.fill,
        ink: palette.ink,
        pointStyle: markerShapes[prior % markerShapes.length],
        dash: lineDashes[prior % lineDashes.length]
    };
}

function seriesLabel(series, item) {
    return item.title === series[0].title ? item.set : `${item.title} — ${item.set}`;
}

function statsRows(item) {
    const fit = item.fit;
    const level = confidenceLabel(item.level);
    return [
        ["N", integerStat(fit, "n")],
        ["Slope", numberStat(fit, "slope")],
        ["Slope SE", numberStat(fit, "slopeStandardError")],
        [`Slope CI (${level})`, ciText(fit, "slopeCiLower", "slopeCiUpper")],
        ["Intercept", numberStat(fit, "intercept")],
        ["Intercept SE", numberStat(fit, "interceptStandardError")],
        [`Intercept CI (${level})`, ciText(fit, "interceptCiLower", "interceptCiUpper")],
        ["R²", numberStat(fit, "rSquared")],
        ["Adjusted R²", numberStat(fit, "adjustedRSquared")],
        ["Residual SE (n−2 df)", numberStat(fit, "residualStandardError")],
        ["RMSE (÷n)", numberStat(fit, "rootMeanSquareError")],
        ["Slope p", pStat(fit, "p")],
        ["Intercept p", pStat(fit, "interceptP")],
        ["Log likelihood", fitStat(fit, "logLikelihood")],
        ["AICc", fitStat(fit, "aicc")],
        ["BIC", fitStat(fit, "bic")]
    ];
}

function paintStats(series) {
    statsEl.replaceChildren(...series.map((item, index) => {
        const style = seriesStyle(series, index);
        const card = document.createElement("article");
        card.className = "scatter-stat";
        card.style.borderTopColor = style.ink;
        const heading = document.createElement("h2");
        const swatch = document.createElement("span");
        swatch.className = "swatch";
        swatch.style.background = style.fill;
        swatch.style.borderColor = style.ink;
        heading.append(swatch, document.createTextNode(item.set));
        const title = document.createElement("p");
        title.className = "stat-title";
        title.textContent = item.title;
        const list = document.createElement("dl");
        fillStatList(list, item);
        if (item.fit && item.fit.kMark) {
            const mark = document.createElement("p");
            mark.className = "stat-title";
            mark.textContent = item.fit.kMark;
            card.append(heading, title, mark, list);
            return card;
        }
        card.append(heading, title, list);
        return card;
    }));
}

function fillStatList(list, item) {
    for (const [name, value] of statsRows(item)) {
        const dt = document.createElement("dt");
        const dd = document.createElement("dd");
        dt.textContent = name;
        dd.textContent = value;
        list.append(dt, dd);
    }
}

function paintSlopes(series, report) {
    if (!report || series.length < 2) {
        slopeEl.hidden = true;
        slopeEl.replaceChildren();
        return;
    }
    slopeEl.hidden = false;
    const heading = document.createElement("h2");
    heading.textContent = "Slope comparisons";
    const grid = document.createElement("div");
    grid.className = "scatter-slope-grid";
    for (const pair of report.pairs || [])
        grid.append(slopeCard(series, pair, report.level));
    if (report.seriesCount >= 3 && report.homogeneity)
        grid.append(homogeneityCard(series, report.homogeneity));
    const note = document.createElement("p");
    note.className = "slope-note";
    note.textContent = slopeNote(report);
    slopeEl.replaceChildren(heading, grid, note);
}

function slopeCard(series, pair, level) {
    const card = document.createElement("article");
    card.className = "scatter-stat scatter-slope";
    const heading = document.createElement("h2");
    heading.append(swatchFor(series, pair.indexB), document.createTextNode(" − "), swatchFor(series, pair.indexA), document.createTextNode(" " + pairLabel(pair)));
    const title = document.createElement("p");
    title.className = "stat-title";
    title.textContent = pair.titleA === pair.titleB ? pair.titleA : `${pair.titleB} − ${pair.titleA}`;
    const list = document.createElement("dl");
    for (const [name, value] of slopeRows(pair, level)) {
        const dt = document.createElement("dt");
        const dd = document.createElement("dd");
        dt.textContent = name;
        dd.textContent = value;
        list.append(dt, dd);
    }
    card.append(heading, title, list);
    return card;
}

function homogeneityCard(series, homogeneity) {
    const card = document.createElement("article");
    card.className = "scatter-stat scatter-homogeneity";
    const heading = document.createElement("h2");
    heading.textContent = "Slope homogeneity";
    const title = document.createElement("p");
    title.className = "stat-title";
    const used = homogeneity.groupIndices || [];
    title.textContent = used.length === series.length
        ? "All plotted series"
        : "Groups used: " + used.map(index => series[index] ? series[index].set : index).join(", ");
    const list = document.createElement("dl");
    const rows = [
        ["F", numberStat(homogeneity, "f")],
        ["df1", integerStat(homogeneity, "df1")],
        ["df2", integerStat(homogeneity, "df2")],
        ["p", pStat(homogeneity, "p")],
        ["Common slope", numberStat(homogeneity, "commonSlope")]
    ];
    for (const [name, value] of rows) {
        const dt = document.createElement("dt");
        const dd = document.createElement("dd");
        dt.textContent = name;
        dd.textContent = value;
        list.append(dt, dd);
    }
    card.append(heading, title, list);
    return card;
}

function slopeRows(pair, level) {
    return [
        ["Difference", numberStat(pair, "difference")],
        ["SE", numberStat(pair, "standardError")],
        ["t", numberStat(pair, "t")],
        ["df", integerStat(pair, "df")],
        ["p", pStat(pair, "p")],
        [`CI (${confidenceLabel(level)})`, ciText(pair, "ciLower", "ciUpper")]
    ];
}

function pairLabel(pair) {
    const differ = pair.titleA !== pair.titleB;
    const left = differ ? `${pair.setA}: ${pair.titleA}` : pair.setA;
    const right = differ ? `${pair.setB}: ${pair.titleB}` : pair.setB;
    return `${right} − ${left}`;
}

function slopeNote(report) {
    const pooling = report.pooling === "Pairwise" ? "pairwise residual variance" : (report.pooling || "—");
    const adjustment = report.adjustment === "None" ? "no multiple-testing adjustment" : (report.adjustment || "—");
    return `Difference is the later slope minus the earlier slope. ${pooling}, ${adjustment}.`;
}

function swatchFor(series, index) {
    const swatch = document.createElement("span");
    swatch.className = "swatch";
    const style = series[index] ? seriesStyle(series, index) : null;
    swatch.style.background = style ? style.fill : "transparent";
    swatch.style.borderColor = style ? style.ink : "transparent";
    return swatch;
}

function withAlpha(hex, alpha) {
    const value = parseInt(hex.slice(1), 16);
    return `rgba(${(value >> 16) & 255}, ${(value >> 8) & 255}, ${value & 255}, ${alpha})`;
}

function ciText(fit, lowerKey, upperKey) {
    if (!fit || !Object.prototype.hasOwnProperty.call(fit, lowerKey) || !Object.prototype.hasOwnProperty.call(fit, upperKey))
        return "—";
    return numberStat({ lower: fit[lowerKey] }, "lower") + " to " + numberStat({ upper: fit[upperKey] }, "upper");
}

function fitLine(series, view) {
    if (view && view.fitLine && view.fitLine.length >= 2)
        return view.fitLine.filter(point => Number.isFinite(point.x) && Number.isFinite(point.y)).map(point => ({ x: point.x, y: point.y }));
    if (series.fitCurve && series.fitCurve.length >= 2)
        return series.fitCurve.filter(point => Number.isFinite(point.fit)).map(point => ({ x: point.x, y: point.fit }));
    const fit = series.fit;
    if (fit.slope == null || fit.intercept == null || series.points.length < 2) return null;
    const xs = series.points.map(point => point.x);
    const min = Math.min(...xs);
    const max = Math.max(...xs);
    if (min === max) return null;
    return [
        { x: min, y: fit.slope * min + fit.intercept },
        { x: max, y: fit.slope * max + fit.intercept }
    ];
}

function chartTitle(series) {
    const setsLabel = series.map(item => item.set).join(" / ");
    const sameTitle = series.every(item => item.title === series[0].title);
    const heading = sameTitle ? `${series[0].yLabel} vs. ${series[0].xLabel}` : series.map(item => item.title).join("  ·  ");
    const decoration = sameTitle && series[0].decoration ? ` ${series[0].decoration}` : "";
    return `${heading}${decoration} — ${setsLabel}`;
}

function axis(title, theme) {
    return {
        title: { display: true, text: title, color: theme.text },
        ticks: { color: theme.muted },
        grid: { color: theme.grid }
    };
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

function legendPlace() {
    return legendPlaces[legendEl.value] || legendPlaces.tl;
}

function initialLegend() {
    const fromUrl = new URLSearchParams(location.search).get("legend");
    if (legendPlaces[fromUrl]) return fromUrl;
    try {
        const stored = localStorage.getItem("keto-legend");
        if (legendPlaces[stored]) return stored;
    } catch (error) { /* private mode */ }
    return "tl";
}

function rememberLegend(value) {
    if (!legendPlaces[value]) return;
    try { localStorage.setItem("keto-legend", value); } catch (error) { /* private mode */ }
    const query = new URLSearchParams(location.search);
    query.set("legend", value);
    setLogAxesParam(query, logAxesEl.checked);
    const search = query.toString();
    history.replaceState(null, "", search ? "scatter.html?" + search : "scatter.html");
}

function rememberLogAxes() {
    const query = new URLSearchParams(location.search);
    setLogAxesParam(query, logAxesEl.checked);
    const search = query.toString();
    history.replaceState(null, "", search ? "scatter.html?" + search : "scatter.html");
}

function currentScatterLog(series) {
    if (!logAxesEl.checked) return { on: false };
    const merged = mergeLogViews(series.map(item => item.logView), 0.08);
    if (!merged.usable) return { on: false, message: merged.message };
    return { on: true, xAxis: merged.xAxis, yAxis: merged.yAxis };
}

function currentTheme() {
    const styles = getComputedStyle(document.documentElement);
    const light = document.documentElement.dataset.theme === "light";
    return {
        bg: styles.getPropertyValue("--bg").trim(),
        text: styles.getPropertyValue("--text").trim(),
        muted: styles.getPropertyValue("--muted").trim(),
        grid: styles.getPropertyValue("--grid").trim(),
        panel: styles.getPropertyValue("--panel").trim(),
        box: light ? "rgba(255,255,255,0.9)" : "rgba(15,23,42,0.88)"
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

function syncPngResiduals() {
    document.getElementById("pngResiduals").disabled = !document.getElementById("showResiduals").checked;
}

function scatterPng() {
    const top = chart.canvas;
    const width = top.width;
    const stats = statsImage(width);
    const slopes = slopeReport ? slopeImage(width) : null;
    const includeResiduals = document.getElementById("pngResiduals").checked
        && document.getElementById("showResiduals").checked
        && residualChart
        && !document.getElementById("residualBox").hidden;
    let bottom = null;
    let bottomHeight = 0;
    if (includeResiduals) {
        bottom = residualChart.canvas;
        bottomHeight = Math.round(bottom.height * (width / bottom.width));
    }
    const slopeHeight = slopes ? slopes.height : 0;
    const out = document.createElement("canvas");
    out.width = width;
    out.height = top.height + stats.height + slopeHeight + bottomHeight;
    const ctx = out.getContext("2d");
    ctx.fillStyle = currentTheme().bg;
    ctx.fillRect(0, 0, out.width, out.height);
    ctx.drawImage(top, 0, 0, width, top.height);
    ctx.drawImage(stats, 0, top.height);
    if (slopes) ctx.drawImage(slopes, 0, top.height + stats.height);
    if (bottom) ctx.drawImage(bottom, 0, top.height + stats.height + slopeHeight, width, bottomHeight);
    return out.toDataURL("image/png");
}

function slopeImage(width) {
    const theme = currentTheme();
    const dpr = chart.canvas.width / Math.max(chart.canvas.clientWidth, 1);
    const cssWidth = chart.canvas.clientWidth;
    const pairs = slopeReport.pairs || [];
    const count = Math.max(pairs.length, 1);
    const gap = 12;
    const cardWidth = (cssWidth - gap * (count + 1)) / count;
    const lineHeight = 16;
    const cardHeight = 52 + slopeRows({}, slopeReport.level).length * lineHeight + 12;
    const showHomogeneity = slopeReport.seriesCount >= 3 && slopeReport.homogeneity;
    const homogeneityHeight = showHomogeneity ? 52 + 5 * lineHeight + 12 : 0;
    const cssHeight = 28 + cardHeight + (showHomogeneity ? gap + homogeneityHeight : 0) + 28;
    const image = document.createElement("canvas");
    image.width = width;
    image.height = Math.max(1, Math.round(cssHeight * dpr));
    const ctx = image.getContext("2d");
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = theme.bg;
    ctx.fillRect(0, 0, cssWidth, cssHeight);
    ctx.fillStyle = theme.text;
    ctx.font = "600 16px Segoe UI, sans-serif";
    ctx.fillText("Slope comparisons", gap, 20);
    pairs.forEach((pair, index) => {
        const x = gap + index * (cardWidth + gap);
        paintSlopeCard(ctx, theme, x, 32, cardWidth, cardHeight, pairLabel(pair), pair.titleA === pair.titleB ? pair.titleA : `${pair.titleB} − ${pair.titleA}`, slopeRows(pair, slopeReport.level), seriesStyle(drawn, pair.indexB).ink);
    });
    if (showHomogeneity) {
        const used = slopeReport.homogeneity.groupIndices || [];
        const caption = used.length === drawn.length
            ? "All plotted series"
            : "Groups used: " + used.map(index => drawn[index] ? drawn[index].set : index).join(", ");
        const rows = [
            ["F", numberStat(slopeReport.homogeneity, "f")],
            ["df1", integerStat(slopeReport.homogeneity, "df1")],
            ["df2", integerStat(slopeReport.homogeneity, "df2")],
            ["p", pStat(slopeReport.homogeneity, "p")],
            ["Common slope", numberStat(slopeReport.homogeneity, "commonSlope")]
        ];
        paintSlopeCard(ctx, theme, gap, 32 + cardHeight + gap, cssWidth - gap * 2, homogeneityHeight, "Slope homogeneity", caption, rows, theme.muted);
    }
    ctx.font = "12px Segoe UI, sans-serif";
    ctx.fillStyle = theme.muted;
    ctx.fillText(slopeNote(slopeReport), gap, cssHeight - 10);
    return image;
}

function paintSlopeCard(ctx, theme, x, y, cardWidth, cardHeight, heading, title, rows, accent) {
    ctx.fillStyle = theme.panel || theme.bg;
    ctx.fillRect(x, y, cardWidth, cardHeight);
    ctx.fillStyle = accent;
    ctx.fillRect(x, y, cardWidth, 4);
    ctx.font = "600 14px Segoe UI, sans-serif";
    ctx.fillStyle = theme.text;
    ctx.fillText(heading, x + 10, y + 22);
    ctx.font = "12px Segoe UI, sans-serif";
    ctx.fillStyle = theme.muted;
    ctx.fillText(title, x + 10, y + 38);
    rows.forEach(([name, value], row) => {
        const line = y + 58 + row * 16;
        ctx.fillStyle = theme.muted;
        ctx.fillText(name, x + 10, line);
        ctx.fillStyle = theme.text;
        const valueWidth = ctx.measureText(value).width;
        ctx.fillText(value, x + cardWidth - 10 - valueWidth, line);
    });
}

function statsImage(width) {
    const theme = currentTheme();
    const dpr = chart.canvas.width / Math.max(chart.canvas.clientWidth, 1);
    const cssWidth = chart.canvas.clientWidth;
    const count = Math.max(drawn.length, 1);
    const gap = 12;
    const cardWidth = (cssWidth - gap * (count + 1)) / count;
    const lineHeight = 16;
    const rows = statsRows(drawn[0] || { fit: {}, level: null, title: "", set: "" }).length;
    const cssHeight = 52 + rows * lineHeight + 12;
    const image = document.createElement("canvas");
    image.width = width;
    image.height = Math.max(1, Math.round(cssHeight * dpr));
    const ctx = image.getContext("2d");
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = theme.bg;
    ctx.fillRect(0, 0, cssWidth, cssHeight);
    drawn.forEach((item, index) => {
        const style = seriesStyle(drawn, index);
        const x = gap + index * (cardWidth + gap);
        ctx.fillStyle = theme.panel || theme.bg;
        ctx.fillRect(x, 8, cardWidth, cssHeight - 16);
        ctx.fillStyle = style.ink;
        ctx.fillRect(x, 8, cardWidth, 4);
        ctx.font = "600 14px Segoe UI, sans-serif";
        ctx.fillText(item.set, x + 10, 30);
        ctx.font = "12px Segoe UI, sans-serif";
        ctx.fillStyle = theme.muted;
        ctx.fillText(item.title, x + 10, 46);
        ctx.fillStyle = theme.text;
        statsRows(item).forEach(([name, value], row) => {
            const y = 66 + row * lineHeight;
            ctx.fillStyle = theme.muted;
            ctx.fillText(name, x + 10, y);
            ctx.fillStyle = theme.text;
            ctx.fillText(value, x + 132, y);
        });
    });
    return image;
}

function fileStem() {
    return drawn.map(item => `${item.title} -- ${item.set}`).join(" + ").replace(/[\\/:*?"<>|]/g, "");
}

function csvField(value) {
    const text = String(value ?? "");
    return /[",\n]/.test(text) ? `"${text.replaceAll('"', '""')}"` : text;
}
