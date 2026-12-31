const sets = ["Omega", "Alpha", "Beta", "Zeta", "Gamma", "Theta", "Eta", "BetaUZeta"];
// Level color is the level's selected set, not its place in the stack.
// Theta, Eta, Zeta, and Gamma are the 19 Dec 2026 set colors. Omega, Alpha,
// Beta, and BetaUZeta keep the scatter-page setPalette fills.
const setColors = {
    Theta: "#d8b4fe",
    Eta: "#86efac",
    Zeta: "#f5d76e",
    Gamma: "#93c5fd",
    Omega: "#7dd3fc",
    Alpha: "#fda4af",
    Beta: "#fb923c",
    BetaUZeta: "#5eead4"
};
// Point colors follow the stereogram leaves. Level lines keep setColors above,
// including Zeta #f5d76e and Gamma #93c5fd.
const leafColors = {
    Eta: "#86efac",
    Theta: "#d8b4fe",
    Zeta: "#fde047",
    Gamma: "#7dd3fc"
};
const defaultDot = "#38bdf8";
const leafLegendEl = document.getElementById("leafLegend");

const levelsEl = document.getElementById("levels");
const messageEl = document.getElementById("message");
const themeButton = document.getElementById("theme");
const pairEl = document.getElementById("pair");
const confEl = document.getElementById("conf");
const stereoEl = document.getElementById("stereo");
const sepEl = document.getElementById("sep");
const sepOut = document.getElementById("sepOut");
const swapEl = document.getElementById("swap");
const stageEl = document.getElementById("stage");
const noteEl = document.getElementById("stereoNote");
const plotA = document.getElementById("plotA");
const plotB = document.getElementById("plotB");
const tagA = document.getElementById("tagA");
const tagB = document.getElementById("tagB");
const anaglyphEl = document.getElementById("anaglyph");
const eyeA = document.getElementById("eyeA");
const eyeB = document.getElementById("eyeB");
const logAxesEl = document.getElementById("logAxes");

const PRESETS = {
    reset: camera(1.55, 1.35, 0.85, 0, 0, 1),
    front: camera(0.15, -2.2, 0.4, 0, 0, 1),
    side: camera(2.25, 0.12, 0.4, 0, 0, 1),
    top: camera(0.55, -0.42, 2.25, 0, 1, 0)
};

let pairTouched = false;
let drawn = null;
let plottedRows = [];
let baseCamera = cloneCamera(PRESETS.reset);
let gesturePlot = null;
let gestureTimer = 0;
let compositeToken = 0;
let compositeTimer = 0;

const fromUrl = levelsFromUrl();
const start = fromUrl.length >= 2 ? fromUrl : [
    blankLevel("Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv1)"),
    blankLevel("Ln(Cac1) vs. Ln(Cac0)/Ln(Ncpv0)")
];
start.forEach(level => addLevel(level));
applyUrlFlags();
syncThemeButton();
syncRemoveButtons();
if (!pairTouched) syncPairDefault();
if (fromUrl.length >= 2 && fromUrl.some(level => level.title.trim())) plot();

document.getElementById("form").addEventListener("submit", event => {
    event.preventDefault();
    plot();
});

document.getElementById("add").addEventListener("click", () => {
    addLevel(blankLevel(""));
    syncRemoveButtons();
    syncPairDefault();
});

pairEl.addEventListener("change", () => { pairTouched = true; });

for (const id of ["showPoints", "showFit", "showMean", "showPrediction"])
    document.getElementById(id).addEventListener("change", () => { if (drawn) draw(drawn); });
logAxesEl.addEventListener("change", () => {
    rememberView();
    if (logAxesEl.checked && drawn && !drawn.logView) plot();
    else if (drawn) draw(drawn);
});

stereoEl.addEventListener("change", () => {
    syncStage();
    if (drawn) draw(drawn);
    else rememberView();
});
sepEl.addEventListener("input", () => {
    syncSepLabel();
    pushEyes(null);
    rememberView();
});
swapEl.addEventListener("change", () => {
    syncStage();
    pushEyes(null);
    rememberView();
});
document.getElementById("camFront").addEventListener("click", () => applyPreset("front"));
document.getElementById("camSide").addEventListener("click", () => applyPreset("side"));
document.getElementById("camTop").addEventListener("click", () => applyPreset("top"));
document.getElementById("camReset").addEventListener("click", () => applyPreset("reset"));

for (const [box, plot] of [[eyeA, plotA], [eyeB, plotB]]) {
    box.addEventListener("pointerdown", () => { gesturePlot = plot; clearTimeout(gestureTimer); });
    box.addEventListener("wheel", () => { noteGesture(plot); armGestureEnd(); }, { passive: true });
}
window.addEventListener("pointerup", () => {
    if (gesturePlot) armGestureEnd();
});
window.addEventListener("resize", () => {
    if (!drawn) return;
    Promise.all([Plotly.Plots.resize(plotA), Plotly.Plots.resize(plotB)]).then(() => {
        if (stereoMode() === "anaglyph") scheduleComposite();
    });
});

themeButton.addEventListener("click", () => {
    const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
    if (next === "light") document.documentElement.dataset.theme = "light";
    else delete document.documentElement.dataset.theme;
    try { localStorage.setItem("keto-theme", next); } catch (error) { /* private mode */ }
    syncThemeButton();
    if (drawn) draw(drawn);
});

function blankLevel(placeholder) {
    return { title: "", set: "Beta", label: "", auto: true, placeholder };
}

function levelsFromUrl() {
    const params = new URLSearchParams(location.search);
    const levels = [];
    for (let i = 1; i < 24; i++) {
        const title = params.get("title" + i);
        const set = params.get("set" + i);
        const label = params.get("label" + i);
        if (title == null && set == null && label == null)
            break;
        const text = title || "";
        levels.push({
            title: text,
            set: set && sets.includes(set) ? set : "Beta",
            label: label == null ? text : label,
            auto: label == null || label === text,
            placeholder: ""
        });
    }
    return levels;
}

function applyUrlFlags() {
    const params = new URLSearchParams(location.search);
    if (params.has("pair")) {
        pairTouched = true;
        pairEl.checked = /^(true|1|yes|on)$/i.test(params.get("pair") || "");
    }
    if (params.get("conf")) confEl.value = params.get("conf");
    const stereo = params.get("stereo");
    if (stereo === "cross" || stereo === "parallel" || stereo === "anaglyph" || stereo === "off")
        stereoEl.value = stereo;
    const sep = Number(params.get("sep"));
    if (Number.isFinite(sep)) sepEl.value = String(clampSep(sep));
    if (params.has("swap")) swapEl.checked = /^(true|1|yes|on)$/i.test(params.get("swap") || "");
    logAxesEl.checked = params.get("axes") === "log";
    syncSepLabel();
    syncStage();
}

function addLevel(level) {
    const row = document.createElement("div");
    row.className = "level-row";
    row.innerHTML = `
        <span class="index"></span>
        <label>Title <input type="text" class="title" autocomplete="off"></label>
        <label>Set <select class="set"></select></label>
        <label>Z label <input type="text" class="label" autocomplete="off"></label>
        <button type="button" class="secondary remove">Remove</button>`;
    const title = row.querySelector(".title");
    const label = row.querySelector(".label");
    const select = row.querySelector(".set");
    title.value = level.title;
    title.placeholder = level.placeholder || "Ln(Cac1) vs. Ln(Cac0)";
    label.value = level.label || level.title;
    label.dataset.auto = level.auto ? "1" : "0";
    fillSelect(select, level.set);
    title.addEventListener("input", () => {
        if (label.dataset.auto === "1") label.value = title.value;
    });
    label.addEventListener("input", () => {
        label.dataset.auto = label.value === title.value ? "1" : "0";
    });
    select.addEventListener("change", syncPairDefault);
    row.querySelector(".remove").addEventListener("click", () => {
        if (levelsEl.children.length <= 2) return;
        row.remove();
        renumber();
        syncRemoveButtons();
        syncPairDefault();
    });
    levelsEl.append(row);
    renumber();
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

function renumber() {
    [...levelsEl.children].forEach((row, index) => {
        row.querySelector(".index").textContent = String(index + 1);
    });
}

function syncRemoveButtons() {
    const locked = levelsEl.children.length <= 2;
    for (const button of levelsEl.querySelectorAll(".remove"))
        button.disabled = locked;
}

function readRows() {
    return [...levelsEl.children].map(row => ({
        title: row.querySelector(".title").value.trim(),
        set: row.querySelector(".set").value,
        label: row.querySelector(".label").value.trim()
    }));
}

function syncPairDefault() {
    if (pairTouched) return;
    const rows = readRows();
    pairEl.checked = rows.length > 0 && rows.every(row => row.set === rows[0].set);
}

async function plot() {
    const rows = readRows();
    if (rows.length < 2 || rows.some(row => !row.title)) {
        messageEl.textContent = "Enter a title for every level. Two levels is the minimum.";
        return;
    }
    const conf = confEl.value.trim() || "0.95";
    messageEl.textContent = "Loading…";
    const query = new URLSearchParams();
    rows.forEach((row, index) => {
        const n = index + 1;
        query.set("title" + n, row.title);
        query.set("set" + n, row.set);
        if (row.label) query.set("label" + n, row.label);
    });
    query.set("pair", pairEl.checked ? "true" : "false");
    query.set("conf", conf);
    appendViewParams(query);
    if (logAxesEl.checked) query.set("axes", "log");
    try {
        const response = await fetch("/api/stacked?" + query.toString());
        const body = await response.json();
        if (!response.ok) throw new Error(body.error || response.statusText);
        drawn = body;
        plottedRows = rows.map(row => ({ title: row.title, set: row.set }));
        draw(body);
        history.replaceState(null, "", "stacked.html?" + query.toString());
        const summary = (body.levels || []).map(level => {
            const name = level.label || ("z " + level.z);
            const slope = level.slope == null ? "n/a" : formatNumber(level.slope);
            return `${name}: N=${level.n}, slope=${slope}`;
        }).join(" · ");
        const logState = currentStackedLog(body);
        messageEl.textContent = logState.message ? summary + " · " + logState.message : summary;
    } catch (error) {
        messageEl.textContent = error.message;
    }
}

function fillLevelStats(result) {
    const panel = document.getElementById("fitStats");
    panel.hidden = false;
    const confidence = confidenceLabel(result.confidenceLevel);
    const slopeCi = "Slope CI (" + confidence + ")";
    const interceptCi = "Intercept CI (" + confidence + ")";
    const headers = ["Level", "Set", "N", "Slope", "Slope SE", slopeCi, "Intercept", "Intercept SE", interceptCi, "R²", "Adjusted R²", "Residual SE (n−2 df)", "RMSE (÷n)", "Slope p", "Intercept p", "AICc", "BIC"];
    const body = (result.levels || []).map((level, index) => {
        const row = plottedRows[index] || {};
        const title = (row.title || level.label || ("Level " + (index + 1))) + (level.decoration ? " " + level.decoration : "");
        return [
            titleCell(colorForLevel(index), title),
            textCell(row.set || "—"),
            textCell(integerStat(level, "n")),
            textCell(numberStat(level, "slope")),
            textCell(numberStat(level, "slopeStandardError")),
            textCell(intervalStat(level, "slopeCI")),
            textCell(numberStat(level, "intercept")),
            textCell(numberStat(level, "interceptStandardError")),
            textCell(intervalStat(level, "interceptCI")),
            textCell(numberStat(level, "rSquared")),
            textCell(numberStat(level, "adjustedRSquared")),
            textCell(numberStat(level, "residualStandardError")),
            textCell(numberStat(level, "rootMeanSquareError")),
            textCell(pStat(level, "slopePValue")),
            textCell(pStat(level, "interceptPValue")),
            textCell(fitStat(level, "aicc")),
            textCell(fitStat(level, "bic"))
        ];
    });
    document.getElementById("levelStats").replaceChildren(headerRow(headers), bodyRows(body));
    paintJointFit(result);

    const comparisons = Object.prototype.hasOwnProperty.call(result, "slopeComparisons") ? result.slopeComparisons : undefined;
    const compareTable = document.getElementById("compareStats");
    if (comparisons === undefined) {
        compareTable.replaceChildren(noteRow("—", 7));
    } else if (!Array.isArray(comparisons) || comparisons.length === 0) {
        compareTable.replaceChildren(noteRow("The library returned an empty slope-comparison list.", 7));
    } else {
        compareTable.replaceChildren(
            headerRow(["From z", "To z", "Difference", "SE", "t", "df", "p"]),
            bodyRows(comparisons.map(row => [
                textCell(shown(row, "fromZ")),
                textCell(shown(row, "toZ")),
                textCell(numberStat(row, "slopeDifference")),
                textCell(numberStat(row, "standardError")),
                textCell(numberStat(row, "t")),
                textCell(integerStat(row, "degreesOfFreedom")),
                textCell(pStat(row, "pValue"))
            ]))
        );
    }

    const homogeneity = Object.prototype.hasOwnProperty.call(result, "slopeHomogeneity") ? result.slopeHomogeneity : undefined;
    const homogeneityTable = document.getElementById("homogeneityStats");
    if (homogeneity === undefined) {
        homogeneityTable.replaceChildren(noteRow("—", 4));
    } else if (homogeneity == null) {
        homogeneityTable.replaceChildren(noteRow("NaN", 4));
    } else {
        homogeneityTable.replaceChildren(
            headerRow(["F", "df1", "df2", "p"]),
            bodyRows([[
                textCell(numberStat(homogeneity, "f")),
                textCell(integerStat(homogeneity, "df1")),
                textCell(integerStat(homogeneity, "df2")),
                textCell(pStat(homogeneity, "pValue"))
            ]])
        );
    }
}

function paintJointFit(result) {
    let joint = document.getElementById("jointFit");
    if (!joint) {
        joint = document.createElement("p");
        joint.id = "jointFit";
        joint.className = "hint";
        document.getElementById("fitStats").append(joint);
    }
    if (!result.jointFit) {
        joint.hidden = true;
        joint.textContent = "";
        return;
    }
    joint.hidden = false;
    const fit = result.jointFit;
    let text = `Joint stack: Log likelihood ${fitStat(fit, "logLikelihood")}, AICc ${fitStat(fit, "aicc")}, BIC ${fitStat(fit, "bic")}`;
    if (fit.kMark) text += ` (${fit.kMark})`;
    if (fit.independenceNote) text += `. ${fit.independenceNote}`;
    joint.textContent = text;
}

function headerRow(labels) {
    const head = document.createElement("thead");
    const row = document.createElement("tr");
    for (const label of labels) {
        const cell = document.createElement("th");
        cell.textContent = label;
        row.append(cell);
    }
    head.append(row);
    return head;
}

function bodyRows(rows) {
    const body = document.createElement("tbody");
    for (const cells of rows) {
        const row = document.createElement("tr");
        for (const cell of cells) row.append(cell);
        body.append(row);
    }
    return body;
}

function noteRow(text, span) {
    const body = document.createElement("tbody");
    const row = document.createElement("tr");
    const cell = document.createElement("td");
    cell.colSpan = span;
    cell.textContent = text;
    row.append(cell);
    body.append(row);
    return body;
}

function textCell(text) {
    const cell = document.createElement("td");
    cell.textContent = text;
    return cell;
}

function colorForLevel(index) {
    const row = plottedRows[index] || {};
    return setColors[row.set] || setColors.Omega;
}

function titleCell(color, title) {
    const cell = document.createElement("td");
    const dot = document.createElement("span");
    dot.className = "plane-dot";
    dot.style.background = color;
    cell.append(dot, document.createTextNode(title));
    return cell;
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

function leafOf(point, leaves) {
    if (point.set) return point.set;
    if (point.id && leaves.has(point.id)) return leaves.get(point.id);
    return null;
}

function colorForLeaf(set) {
    return leafColors[set] || defaultDot;
}

function paintLeafLegend(result) {
    const leaves = leafById(result);
    const seen = new Set();
    const counts = { Eta: 0, Theta: 0, Zeta: 0, Gamma: 0 };
    let other = 0;
    for (const level of result.levels || []) {
        for (const point of level.points || []) {
            const key = point.id || null;
            if (key) {
                if (seen.has(key)) continue;
                seen.add(key);
            }
            const name = leafOf(point, leaves);
            if (Object.prototype.hasOwnProperty.call(counts, name)) counts[name] += 1;
            else other += 1;
        }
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

function draw(result) {
    fillLevelStats(result);
    paintLeafLegend(result);
    syncStage();
    const theme = currentTheme();
    const anaglyph = stereoMode() === "anaglyph";
    const config = { responsive: true, displayModeBar: "hover", displaylogo: false };
    const jobs = [plotA, plotB].map(plot => {
        const which = plot.dataset.camera || "base";
        return Plotly.react(plot, buildTraces(result), layoutFor(theme, cameraFor(which), anaglyph), config);
    });
    Promise.all(jobs).then(() => {
        bindCamera(plotA);
        bindCamera(plotB);
        return Promise.all([Plotly.Plots.resize(plotA), Plotly.Plots.resize(plotB)]);
    }).then(() => {
        if (anaglyph) scheduleComposite();
    });
}

function buildTraces(result) {
    const traces = [];
    const showPoints = document.getElementById("showPoints").checked;
    const showFit = document.getElementById("showFit").checked;
    const showMean = document.getElementById("showMean").checked;
    const showPrediction = document.getElementById("showPrediction").checked;
    const logState = currentStackedLog(result);

    const leaves = leafById(result);
    (result.levels || []).forEach((level, index) => {
        const color = colorForLevel(index);
        const name = (level.label || ("Level " + (index + 1))) + (level.decoration ? " " + level.decoration : "");
        const view = logState.on ? stackedLogLevel(result, level) : level;
        let legend = true;
        const claim = () => {
            const show = legend;
            legend = false;
            return show;
        };

        if (showPoints) {
            const points = view.points || [];
            traces.push({
                type: "scatter3d",
                mode: "markers",
                name,
                showlegend: false,
                x: points.map(point => point.x),
                y: points.map(point => point.y),
                z: points.map(() => level.z),
                text: points.map(point => [point.id, leafOf(point, leaves)].filter(Boolean).join(" ")),
                customdata: points.map(point => [
                    point.originalX != null ? point.originalX : point.x,
                    point.originalY != null ? point.originalY : point.y
                ]),
                marker: { color: points.map(point => colorForLeaf(leafOf(point, leaves))), size: 4 },
                hovertemplate: "%{text}<br>x=%{customdata[0]:.4f}<br>y=%{customdata[1]:.4f}<br>z=%{z}<extra>" + name + "</extra>"
            });
        }
        if (showFit)
            pushLine(traces, view, color, name, point => point.yHat, 6, 1, 0.22, claim);
        if (showMean) {
            pushLine(traces, view, color, name + " mean", point => point.meanLower, 4, 0.55, 0.12, claim);
            pushLine(traces, view, color, name + " mean", point => point.meanUpper, 4, 0.55, 0.12, () => false);
        }
        if (showPrediction) {
            pushLine(traces, view, color, name + " prediction", point => point.predictionLower, 2, 0.85, 0.16, claim);
            pushLine(traces, view, color, name + " prediction", point => point.predictionUpper, 2, 0.85, 0.16, () => false);
        }
        if (legend) {
            traces.push({
                type: "scatter3d",
                mode: "markers",
                name,
                showlegend: true,
                x: [null],
                y: [null],
                z: [null],
                marker: { color, size: 4 },
                hoverinfo: "skip"
            });
        }
    });
    return traces;
}

function layoutFor(theme, cam, anaglyph) {
    const axes = (drawn && drawn.axes) || {};
    const paper = anaglyph ? "#000000" : theme.bg;
    const panel = anaglyph ? "#000000" : theme.panel;
    const ink = anaglyph ? "#e5e7eb" : theme.text;
    const grid = anaglyph ? "#3f3f46" : theme.grid;
    const sceneTheme = { text: ink, grid, panel };
    return {
        paper_bgcolor: paper,
        margin: { l: 0, r: 0, t: 28, b: 0 },
        font: { color: ink, family: "Segoe UI, system-ui, sans-serif" },
        legend: { font: { color: ink }, bgcolor: "rgba(0,0,0,0)" },
        scene: {
            bgcolor: panel,
            xaxis: stackedAxis(axes.xLabel || "x", sceneTheme, "x"),
            yaxis: stackedAxis(axes.yLabel || "y", sceneTheme, "y"),
            zaxis: { ...axis(axes.zLabel || "level", sceneTheme), autorange: "reversed" },
            aspectmode: "cube",
            camera: cloneCamera(cam)
        }
    };
}

function stereoMode() {
    const mode = stereoEl.value;
    return mode === "cross" || mode === "parallel" || mode === "anaglyph" ? mode : "off";
}

function clampSep(value) {
    if (!Number.isFinite(value)) return 4;
    return Math.min(12, Math.max(0, value));
}

function separation() {
    return clampSep(Number(sepEl.value));
}

function syncSepLabel() {
    sepOut.textContent = separation().toFixed(1) + "°";
}

function syncStage() {
    const mode = stereoMode();
    stageEl.classList.remove("mode-off", "mode-cross", "mode-parallel", "mode-anaglyph");
    stageEl.classList.add("mode-" + mode);
    const slots = eyeSlots(mode, swapEl.checked);
    plotA.dataset.camera = slots[0];
    plotB.dataset.camera = slots[1];
    tagA.textContent = eyeCaption(slots[0]);
    tagB.textContent = eyeCaption(slots[1]);
    if (mode === "off") {
        noteEl.textContent = "One view. Cross-eyed, parallel, and red-cyan use the separation slider.";
    } else if (mode === "cross") {
        noteEl.textContent = "Cross-eyed: the right-eye view is on the left. Each eye is the shared camera rotated ±half the separation about the vertical axis.";
    } else if (mode === "parallel") {
        noteEl.textContent = "Parallel: the left-eye view is on the left. Each eye is the shared camera rotated ±half the separation about the vertical axis.";
    } else {
        const red = slots[0] === "left" ? "left" : "right";
        const cyan = slots[1] === "left" ? "left" : "right";
        noteEl.textContent = `Anaglyph: red is the ${red} eye, cyan is the ${cyan} eye. Each eye is grayscale, then the channels are combined. The picture refreshes when the camera settles.`;
    }
}

function eyeSlots(mode, swap) {
    if (mode === "off") return ["base", "base"];
    if (mode === "cross") return swap ? ["left", "right"] : ["right", "left"];
    return swap ? ["right", "left"] : ["left", "right"];
}

function eyeCaption(which) {
    if (which === "left") return "Left eye";
    if (which === "right") return "Right eye";
    return "";
}

function camera(ex, ey, ez, ux, uy, uz) {
    return {
        eye: { x: ex, y: ey, z: ez },
        center: { x: 0, y: 0, z: 0 },
        up: { x: ux, y: uy, z: uz }
    };
}

function cloneCamera(cam) {
    return {
        eye: { x: cam.eye.x, y: cam.eye.y, z: cam.eye.z },
        center: { x: cam.center.x, y: cam.center.y, z: cam.center.z },
        up: { x: cam.up.x, y: cam.up.y, z: cam.up.z }
    };
}

function rotateCamera(cam, degrees) {
    const rad = degrees * Math.PI / 180;
    const cos = Math.cos(rad);
    const sin = Math.sin(rad);
    const dx = cam.eye.x - cam.center.x;
    const dy = cam.eye.y - cam.center.y;
    const dz = cam.eye.z - cam.center.z;
    return {
        eye: {
            x: cam.center.x + dx * cos - dy * sin,
            y: cam.center.y + dx * sin + dy * cos,
            z: cam.center.z + dz
        },
        center: { x: cam.center.x, y: cam.center.y, z: cam.center.z },
        up: { x: cam.up.x, y: cam.up.y, z: cam.up.z }
    };
}

function signOf(which) {
    return which === "left" ? -1 : 1;
}

function cameraFor(which) {
    if (which === "base" || stereoMode() === "off") return cloneCamera(baseCamera);
    return rotateCamera(baseCamera, signOf(which) * separation() / 2);
}

function readCamera(gd) {
    const cam = gd.layout && gd.layout.scene && gd.layout.scene.camera;
    if (!cam || !cam.eye || !cam.center || !cam.up) return null;
    return cloneCamera(cam);
}

function camerasClose(a, b) {
    if (!a || !b) return false;
    for (const key of ["eye", "center", "up"]) {
        for (const axis of ["x", "y", "z"]) {
            if (Math.abs(a[key][axis] - b[key][axis]) > 1e-4) return false;
        }
    }
    return true;
}

function noteGesture(plot) {
    gesturePlot = plot;
}

function armGestureEnd() {
    clearTimeout(gestureTimer);
    gestureTimer = setTimeout(() => { gesturePlot = null; }, 700);
}

function bindCamera(gd) {
    if (gd.dataset.bound) return;
    gd.dataset.bound = "1";
    const onMove = eventData => {
        if (gd.dataset.echo === "1") return;
        if (!isCameraEvent(eventData)) return;
        if (!gesturePlot || gd !== gesturePlot) return;
        adoptCamera(gd);
    };
    gd.on("plotly_relayout", onMove);
    gd.on("plotly_relayouting", onMove);
}

function isCameraEvent(eventData) {
    if (!eventData) return false;
    return Object.keys(eventData).some(key => key === "scene.camera" || key.startsWith("scene.camera."));
}

function adoptCamera(gd) {
    const current = readCamera(gd);
    if (!current) return;
    const which = gd.dataset.camera || "base";
    const expected = cameraFor(which);
    if (camerasClose(current, expected)) return;
    baseCamera = which === "base" || stereoMode() === "off"
        ? current
        : rotateCamera(current, -signOf(which) * separation() / 2);
    pushEyes(gd);
}

function pushEyes(except) {
    const jobs = [];
    for (const plot of [plotA, plotB]) {
        if (plot === except || !plot.layout) continue;
        const which = plot.dataset.camera || "base";
        const target = cameraFor(which);
        const existing = readCamera(plot);
        if (existing && camerasClose(existing, target)) continue;
        plot.dataset.echo = "1";
        jobs.push(Plotly.relayout(plot, { "scene.camera": target }).finally(() => {
            plot.dataset.echo = "";
        }));
    }
    return Promise.all(jobs).then(() => {
        if (stereoMode() === "anaglyph") scheduleComposite();
    });
}

function applyPreset(name) {
    baseCamera = cloneCamera(PRESETS[name]);
    syncStage();
    if (!drawn) return;
    pushEyes(null);
}

function appendViewParams(query) {
    query.set("stereo", stereoMode());
    query.set("sep", separation().toFixed(1));
    query.set("swap", swapEl.checked ? "true" : "false");
    setLogAxesParam(query, logAxesEl.checked);
}

function currentStackedLog(result) {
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

function stackedLogLevel(result, level) {
    const found = ((result.logView && result.logView.levels) || []).find(item => item.z === level.z);
    if (!found) return level;
    return { ...level, points: found.points, line: found.line };
}

function stackedAxis(title, theme, which) {
    const base = axis(title, theme);
    const logState = drawn ? currentStackedLog(drawn) : { on: false };
    if (!logState.on) return base;
    const logAxis = which === "x" ? logState.xAxis : logState.yAxis;
    return applyPlotlyLogAxis(base, logAxis, title);
}

function rememberView() {
    const params = new URLSearchParams(location.search);
    appendViewParams(params);
    const search = params.toString();
    history.replaceState(null, "", search ? "stacked.html?" + search : "stacked.html");
}

function scheduleComposite() {
    clearTimeout(compositeTimer);
    compositeTimer = setTimeout(() => {
        renderAnaglyph().catch(error => {
            noteEl.textContent = "Anaglyph image failed: " + error.message;
        });
    }, 60);
}

// Each eye is drawn by Plotly, then reduced to luminance. Red gets one eye and
// cyan (green and blue) gets the other, so a colored series still shows up in
// both lenses. The canvas is a snapshot: it updates after the camera settles,
// not on every drag frame. Background is black so the field does not turn gray.
async function renderAnaglyph() {
    if (stereoMode() !== "anaglyph" || !drawn) return;
    const token = ++compositeToken;
    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
    if (token !== compositeToken || stereoMode() !== "anaglyph") return;
    const width = Math.max(320, Math.round(stageEl.clientWidth));
    const height = Math.max(240, Math.round(stageEl.clientHeight));
    const pixelRatio = Math.min(window.devicePixelRatio || 1, 2);
    const opts = { format: "png", width: Math.round(width * pixelRatio), height: Math.round(height * pixelRatio) };
    const [urlA, urlB] = await Promise.all([
        Plotly.toImage(plotA, opts),
        Plotly.toImage(plotB, opts)
    ]);
    if (token !== compositeToken || stereoMode() !== "anaglyph") return;
    const [imageA, imageB] = await Promise.all([loadImage(urlA), loadImage(urlB)]);
    if (token !== compositeToken || stereoMode() !== "anaglyph") return;
    anaglyphEl.width = opts.width;
    anaglyphEl.height = opts.height;
    const ctx = anaglyphEl.getContext("2d", { willReadFrequently: true });
    ctx.drawImage(imageA, 0, 0, opts.width, opts.height);
    const redEye = ctx.getImageData(0, 0, opts.width, opts.height);
    ctx.drawImage(imageB, 0, 0, opts.width, opts.height);
    const cyanEye = ctx.getImageData(0, 0, opts.width, opts.height);
    const out = ctx.createImageData(opts.width, opts.height);
    const red = redEye.data;
    const cyan = cyanEye.data;
    const dest = out.data;
    for (let i = 0; i < dest.length; i += 4) {
        const redLuma = 0.2126 * red[i] + 0.7152 * red[i + 1] + 0.0722 * red[i + 2];
        const cyanLuma = 0.2126 * cyan[i] + 0.7152 * cyan[i + 1] + 0.0722 * cyan[i + 2];
        dest[i] = redLuma;
        dest[i + 1] = cyanLuma;
        dest[i + 2] = cyanLuma;
        dest[i + 3] = 255;
    }
    ctx.putImageData(out, 0, 0);
}

function loadImage(url) {
    return new Promise((resolve, reject) => {
        const image = new Image();
        image.onload = () => resolve(image);
        image.onerror = () => reject(new Error("Could not read an eye image."));
        image.src = url;
    });
}

function pushLine(traces, level, color, name, yOf, width, opacity, fade, claimLegend) {
    for (const run of splitRuns(level.line || [], level.z, yOf)) {
        if (run.x.length < 2) continue;
        traces.push({
            type: "scatter3d",
            mode: "lines",
            name,
            showlegend: claimLegend(),
            x: run.x,
            y: run.y,
            z: run.z,
            line: { color, width },
            opacity: run.inRange ? opacity : fade,
            hoverinfo: "skip"
        });
    }
}

function splitRuns(line, z, yOf) {
    const runs = [];
    let current = null;
    for (const point of line) {
        const y = yOf(point);
        if (y == null || !Number.isFinite(point.x) || !Number.isFinite(y)) {
            current = null;
            continue;
        }
        if (!current || current.inRange !== !!point.inRange) {
            if (current && current.x.length) {
                current = {
                    inRange: !!point.inRange,
                    x: [current.x[current.x.length - 1]],
                    y: [current.y[current.y.length - 1]],
                    z: [z]
                };
            } else {
                current = { inRange: !!point.inRange, x: [], y: [], z: [] };
            }
            runs.push(current);
        }
        current.x.push(point.x);
        current.y.push(y);
        current.z.push(z);
    }
    return runs;
}

function axis(title, theme) {
    return {
        title: { text: title },
        color: theme.text,
        gridcolor: theme.grid,
        zerolinecolor: theme.grid,
        backgroundcolor: theme.panel
    };
}

function currentTheme() {
    const styles = getComputedStyle(document.documentElement);
    return {
        bg: styles.getPropertyValue("--bg").trim(),
        panel: styles.getPropertyValue("--panel").trim(),
        text: styles.getPropertyValue("--text").trim(),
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
