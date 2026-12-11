const sets = ["Omega", "Alpha", "Beta", "Zeta", "Gamma", "Theta", "Eta", "BetaUZeta"];
const colors = ["#38bdf8", "#f43f5e", "#fbbf24", "#34d399", "#a78bfa", "#fb923c", "#e879f9", "#22d3ee"];

const levelsEl = document.getElementById("levels");
const messageEl = document.getElementById("message");
const themeButton = document.getElementById("theme");
const pairEl = document.getElementById("pair");
const confEl = document.getElementById("conf");

let pairTouched = false;
let drawn = null;

const fromUrl = levelsFromUrl();
const start = fromUrl.length >= 2 ? fromUrl : [
    blankLevel("LnCac1 vs. LnCac0/LnNcpv1"),
    blankLevel("LnCac1 vs. LnCac0/LnNcpv0")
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
    title.placeholder = level.placeholder || "LnCac1 vs. LnCac0";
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
    try {
        const response = await fetch("/api/stacked?" + query.toString());
        const body = await response.json();
        if (!response.ok) throw new Error(body.error || response.statusText);
        drawn = body;
        draw(body);
        history.replaceState(null, "", "stacked.html?" + query.toString());
        messageEl.textContent = (body.levels || []).map(level => {
            const name = level.label || ("z " + level.z);
            const slope = level.slope == null ? "n/a" : formatNumber(level.slope);
            return `${name}: N=${level.n}, slope=${slope}`;
        }).join(" · ");
    } catch (error) {
        messageEl.textContent = error.message;
    }
}

function draw(result) {
    const theme = currentTheme();
    const traces = [];
    const showPoints = document.getElementById("showPoints").checked;
    const showFit = document.getElementById("showFit").checked;
    const showMean = document.getElementById("showMean").checked;
    const showPrediction = document.getElementById("showPrediction").checked;

    (result.levels || []).forEach((level, index) => {
        const color = colors[index % colors.length];
        const name = level.label || ("Level " + (index + 1));
        let legend = true;
        const claim = () => {
            const show = legend;
            legend = false;
            return show;
        };

        if (showPoints) {
            const points = level.points || [];
            traces.push({
                type: "scatter3d",
                mode: "markers",
                name,
                showlegend: claim(),
                x: points.map(point => point.x),
                y: points.map(point => point.y),
                z: points.map(() => level.z),
                text: points.map(point => point.id || ""),
                marker: { color, size: 4 },
                hovertemplate: "%{text}<br>x=%{x:.4f}<br>y=%{y:.4f}<br>z=%{z}<extra>" + name + "</extra>"
            });
        }
        if (showFit)
            pushLine(traces, level, color, name, point => point.yHat, 6, 1, 0.22, claim);
        if (showMean) {
            pushLine(traces, level, color, name + " mean", point => point.meanLower, 4, 0.55, 0.12, claim);
            pushLine(traces, level, color, name + " mean", point => point.meanUpper, 4, 0.55, 0.12, () => false);
        }
        if (showPrediction) {
            pushLine(traces, level, color, name + " prediction", point => point.predictionLower, 2, 0.85, 0.16, claim);
            pushLine(traces, level, color, name + " prediction", point => point.predictionUpper, 2, 0.85, 0.16, () => false);
        }
    });

    const axes = result.axes || {};
    const layout = {
        paper_bgcolor: theme.bg,
        margin: { l: 0, r: 0, t: 28, b: 0 },
        font: { color: theme.text, family: "Segoe UI, system-ui, sans-serif" },
        legend: { font: { color: theme.text }, bgcolor: "rgba(0,0,0,0)" },
        scene: {
            bgcolor: theme.panel,
            xaxis: axis(axes.xLabel || "x", theme),
            yaxis: axis(axes.yLabel || "y", theme),
            zaxis: axis(axes.zLabel || "level", theme),
            aspectmode: "cube",
            camera: { eye: { x: 1.55, y: 1.35, z: 0.85 } }
        }
    };
    Plotly.react("plot", traces, layout, { responsive: true, displayModeBar: true });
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
