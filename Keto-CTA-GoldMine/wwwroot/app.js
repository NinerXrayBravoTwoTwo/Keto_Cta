const titlesEl = document.getElementById("titles");
const statusEl = document.getElementById("status");
const excludedEl = document.getElementById("excluded");
const tableBody = document.querySelector("#dusts tbody");
const addButton = document.getElementById("add");
const startButton = document.getElementById("start");
const stopButton = document.getElementById("stop");
const clearButton = document.getElementById("clear");
const presetsEl = document.getElementById("presets");
const warningEl = document.getElementById("warning");
const p05 = -Math.log10(0.05);
const p20 = -Math.log10(0.2);

const setColors = {
    Omega: "#e5e7eb",
    Alpha: "#38bdf8",
    Beta: "#a78bfa",
    Zeta: "#f472b6",
    Gamma: "#facc15",
    Theta: "#34d399",
    Eta: "#fb923c",
    BetaUZeta: "#94a3b8"
};

let histChart;
let curveChart;
let rows = [];
let sets = [];
const setNames = ["Omega", "Alpha", "Beta", "Zeta", "Gamma", "Theta", "Eta", "BetaUZeta"];
let selected = new Set(setNames);
let running = false;
let sortKey = "negLog10";
let sortDir = -1;
let qValidCount = 0;

loadPresets();

async function loadPresets() {
    const response = await fetch("/api/presets");
    const body = await response.json();
    presetsEl.replaceChildren(...(body.presets || []).map(preset => {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "secondary";
        button.textContent = `${preset.name} (${preset.count.toLocaleString()})`;
        button.disabled = !preset.allowed;
        button.title = preset.allowed ? `Load ${preset.count.toLocaleString()} titles` : preset.reason;
        button.addEventListener("click", () => loadPreset(preset.name));
        return button;
    }));
}

async function loadPreset(name) {
    setBusy(true, `Loading ${name}…`);
    try {
        const response = await fetch(`/api/presets/${name}`);
        const body = await response.json();
        if (!response.ok) throw new Error(body.error || body.title || response.statusText);
        titlesEl.value = (body.titles || []).join("\n");
        setBusy(false, `${body.count.toLocaleString()} ${name} titles loaded. Press Add titles.`);
    } catch (error) {
        setBusy(false, error.message);
    }
}

addButton.addEventListener("click", async () => {
    const titles = titlesEl.value.split(/\r?\n/).map(line => line.trim()).filter(Boolean);
    if (titles.length === 0) {
        statusEl.textContent = "Paste at least one title.";
        return;
    }
    try {
        const body = await postJson("/api/titles", { titles });
        showStatus(body.status);
        await refreshDusts();
    } catch (error) {
        statusEl.textContent = error.message;
    }
});

startButton.addEventListener("click", async () => {
    try {
        const body = await postJson("/api/miner/start", {
            purpose: document.getElementById("purpose").value.trim(),
            save: document.getElementById("saveRun").checked
        });
        warningEl.hidden = true;
        warningEl.textContent = "";
        showStatus(body.status);
        await refreshDusts();
    } catch (error) {
        warningEl.hidden = false;
        warningEl.textContent = error.message;
    }
});

stopButton.addEventListener("click", async () => {
    try {
        showStatus(await postJson("/api/miner/stop"));
        await refreshDusts();
    } catch (error) {
        statusEl.textContent = error.message;
    }
});

clearButton.addEventListener("click", async () => {
    try {
        showStatus(await postJson("/api/miner/clear"));
        await refreshDusts();
    } catch (error) {
        statusEl.textContent = error.message;
    }
});

// Header checkbox: checked selects every set, unchecked selects none.
// It shows a dash (indeterminate) when only some sets are selected.
const allSetsEl = document.getElementById("allSets");
allSetsEl.addEventListener("change", () => {
    selected = allSetsEl.checked ? new Set(allSetNames()) : new Set();
    refreshDusts();
});

function allSetNames() {
    return [...new Set([...setNames, ...sets.map(set => set.name)])];
}

function syncAllSets() {
    const names = allSetNames();
    const count = names.filter(name => selected.has(name)).length;
    allSetsEl.checked = count === names.length;
    allSetsEl.indeterminate = count > 0 && count < names.length;
}

for (const id of ["search", "limit", "maxP"]) {
    document.getElementById(id).addEventListener("change", () => refreshDusts());
}

setInterval(async () => {
    try {
        const status = await (await fetch("/api/miner/status")).json();
        showStatus(status);
        if (status.running) await refreshDusts();
    } catch {
        // The next poll retries.
    }
}, 1000);

document.querySelectorAll("#dusts th").forEach(header => {
    header.addEventListener("click", () => {
        const key = header.dataset.key;
        const firstAscending = key === "title" || key === "set" || key === "aicc" || key === "deltaAicc" || key === "bic" || key === "q";
        sortDir = sortKey === key ? -sortDir : (firstAscending ? 1 : -1);
        sortKey = key;
        paintTable();
    });
});

function render(body) {
    rows = body.dusts || [];
    sets = body.sets || [];
    qValidCount = body.qValidCount || 0;
    const qHead = document.getElementById("qHead");
    if (qHead) qHead.title = `${qValidCount} valid p-values in this session`;
    excludedEl.textContent = `Showing ${body.shown} of ${body.matched} matching dusts (${body.stored} stored). Not plotted: p = 0 (${body.perfect}), invalid p (${body.invalid}), −log10(p) ≥ 10 (${body.overflow}).`;
    paintSets();
    drawHistogram(checkedSets());
    drawCurve(checkedSets());
    paintTable();
}

async function refreshDusts() {
    const body = await postJson("/api/dusts", {
        search: document.getElementById("search").value,
        limit: Number(document.getElementById("limit").value) || 500,
        maxP: document.getElementById("maxP").value === "" ? null : Number(document.getElementById("maxP").value),
        sets: [...selected]
    });
    render(body);
}

function showStatus(status) {
    running = status.running;
    statusEl.textContent = `${status.running ? "Running" : "Stopped"}. Queued ${status.titlesQueued}, done ${status.titlesDone}, dusts ${status.dusts}. Cap ${status.maxTitles} (Mining:MaxTitles).`;
    if (status.warning) {
        warningEl.hidden = false;
        warningEl.textContent = status.warning;
    } else if (!warningEl.textContent.includes("purpose")) {
        warningEl.hidden = true;
        warningEl.textContent = "";
    }
}

async function postJson(url, payload) {
    const response = await fetch(url, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(payload ?? {})
    });
    const body = await response.json();
    if (!response.ok) throw new Error(body.error || body.title || response.statusText);
    return body;
}

function checkedSets() {
    return sets.filter(set => selected.has(set.name));
}

function paintSets() {
    const body = document.querySelector("#sets tbody");
    body.replaceChildren(...sets.map(set => {
        const tr = document.createElement("tr");
        const checkCell = document.createElement("td");
        const box = document.createElement("input");
        box.type = "checkbox";
        box.checked = selected.has(set.name);
        box.addEventListener("change", () => {
            if (box.checked) selected.add(set.name);
            else selected.delete(set.name);
            refreshDusts();
        });
        checkCell.append(box);

        const name = document.createElement("td");
        const label = document.createElement("span");
        label.className = "set-name";
        const swatch = document.createElement("span");
        swatch.className = "swatch";
        swatch.style.background = colorFor(set.name);
        label.append(swatch, document.createTextNode(set.name));
        name.append(label);

        tr.append(checkCell, name, cell(String(set.dusts)));
        for (const count of set.decades || []) tr.append(cell(String(count)));
        tr.append(cell(String(set.overflow)), cell(String(set.perfect)), cell(String(set.invalid)));
        return tr;
    }));
    syncAllSets();
}

function drawHistogram(active) {
    const width = active[0]?.bins?.length || 50;
    const labels = Array.from({ length: width }, (_, i) => (i % 5 === 0 ? (i * 0.2).toFixed(0) : ""));
    histChart = replaceChart(histChart, document.getElementById("hist"), {
        type: "bar",
        data: {
            labels,
            datasets: active.map(set => ({
                label: set.name,
                data: set.bins,
                backgroundColor: colorFor(set.name),
                borderWidth: 0,
                categoryPercentage: 1,
                barPercentage: 0.95
            }))
        },
        options: {
            ...chartOptions("−log10(p)", "Dusts"),
            plugins: { legend: { labels: { color: "#e5e7eb" } } },
            scales: {
                x: { ...axis("−log10(p)"), stacked: true },
                y: { ...axis("Dusts"), stacked: true, beginAtZero: true, ticks: { color: "#94a3b8", precision: 0 } }
            }
        },
        plugins: [verticalRefs]
    });
}

function drawCurve(active) {
    const ranked = active
        .flatMap(set => set.curve.map(y => ({ name: set.name, y })))
        .sort((a, b) => b.y - a.y)
        .map((point, index) => ({ ...point, x: index + 1 }));
    const n = Math.max(ranked.length, 1);
    curveChart = replaceChart(curveChart, document.getElementById("curve"), {
        type: "scatter",
        data: {
            datasets: [
                ...active.map(set => ({
                    label: set.name,
                    data: ranked.filter(point => point.name === set.name).map(point => ({ x: point.x, y: point.y })),
                    backgroundColor: colorFor(set.name),
                    pointRadius: ranked.length > 120 ? 2 : 4
                })),
                referenceLine("p = 0.05", p05, n, "#f43f5e"),
                referenceLine("p = 0.2", p20, n, "#fb923c")
            ]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { labels: { color: "#e5e7eb" } } },
            scales: linearScales("Rank, most significant first", "−log10(p)")
        }
    });
}

function colorFor(name) {
    return setColors[name] || "#cbd5e1";
}

function referenceLine(label, y, n, color) {
    return {
        label,
        data: [{ x: 1, y }, { x: n, y }],
        borderColor: color,
        borderDash: [6, 4],
        pointRadius: 0,
        borderWidth: 2
    };
}

const verticalRefs = {
    id: "verticalRefs",
    afterDraw(chart) {
        const scale = chart.scales.x;
        if (!scale || chart.data.labels.length < 2) return;
        const step = scale.getPixelForValue(1) - scale.getPixelForValue(0);
        const left = scale.getPixelForValue(0) - step / 2;
        const right = scale.getPixelForValue(chart.data.labels.length - 1) + step / 2;
        for (const line of [{ value: p05, color: "#f43f5e" }, { value: p20, color: "#fb923c" }]) {
            const px = left + (line.value / 10) * (right - left);
            const ctx = chart.ctx;
            ctx.save();
            ctx.strokeStyle = line.color;
            ctx.setLineDash([6, 4]);
            ctx.lineWidth = 2;
            ctx.beginPath();
            ctx.moveTo(px, chart.scales.y.top);
            ctx.lineTo(px, chart.scales.y.bottom);
            ctx.stroke();
            ctx.restore();
        }
    }
};

function chartOptions(xTitle, yTitle) {
    return {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: categoryScales(xTitle, yTitle)
    };
}

function categoryScales(xTitle, yTitle) {
    return {
        x: axis(xTitle),
        y: { ...axis(yTitle), beginAtZero: true, ticks: { color: "#94a3b8", precision: 0 } }
    };
}

function linearScales(xTitle, yTitle) {
    return {
        x: { ...axis(xTitle), type: "linear" },
        y: { ...axis(yTitle), beginAtZero: true }
    };
}

function axis(title) {
    return {
        title: { display: true, text: title, color: "#cbd5e1" },
        ticks: { color: "#94a3b8" },
        grid: { color: "#243044" }
    };
}

function replaceChart(existing, canvas, config) {
    if (existing) existing.destroy();
    return new Chart(canvas, config);
}

function paintTable() {
    const visible = rows.filter(row => selected.has(row.set));
    const sorted = sortRows(visible, sortKey, sortDir);
    tableBody.replaceChildren(...sorted.map(row => {
        const tr = document.createElement("tr");
        const title = titleCell(row);
        if (row.kMark) title.title = row.kMark;
        tr.append(
            title,
            cell(row.set),
            cell(fmt(row.n, 0)),
            cell(fmt(row.slope, 4)),
            cell(fmt(row.rSquared, 4)),
            cell(row.p == null ? "" : Number(row.p).toExponential(3)),
            cell(row.negLog10 == null ? "" : Number(row.negLog10).toFixed(2)),
            markedStat(row, "aicc"),
            deltaCell(row),
            markedStat(row, "bic"),
            statCell(row.q)
        );
        return tr;
    }));
}

function markedStat(row, key) {
    const td = statCell(row[key]);
    if (row.kMark) td.title = row.kMark;
    return td;
}

function deltaCell(row) {
    const td = document.createElement("td");
    const value = fitStatValue(row.deltaAicc, 2);
    td.textContent = row.groupLetter ? `${value} · ${row.groupLetter}` : value;
    td.title = row.deltaTooltip || "";
    return td;
}

function statCell(value) {
    return cell(fitStatValue(value, 2));
}

function sortRows(list, key, dir) {
    const copy = list.slice();
    if (key === "aicc" || key === "deltaAicc" || key === "bic") {
        copy.sort((a, b) => groupCompare(a, b, key, dir));
        return copy;
    }
    copy.sort((a, b) => compare(a, b, key) * dir);
    return copy;
}

function groupCompare(a, b, key, dir) {
    const dep = String(a.dependent || "").localeCompare(String(b.dependent || ""));
    if (dep) return dep;
    const reg = String(a.regressor || "").localeCompare(String(b.regressor || ""));
    if (reg) return reg;
    const set = String(a.set || "").localeCompare(String(b.set || ""));
    if (set) return set;
    const group = String(a.groupId || "").localeCompare(String(b.groupId || ""));
    if (group) return group;
    return compareFit(a[key], b[key], dir);
}

function compareFit(av, bv, dir) {
    const a = fitNumber(av);
    const b = fitNumber(bv);
    const aBad = !Number.isFinite(a);
    const bBad = !Number.isFinite(b);
    if (aBad && bBad) return 0;
    if (aBad) return 1;
    if (bBad) return -1;
    return (a - b) * dir;
}

function titleCell(row) {
    const td = document.createElement("td");
    const link = document.createElement("a");
    link.href = `scatter.html?title=${encodeURIComponent(row.title)}&set=${encodeURIComponent(row.set)}`;
    link.textContent = row.title;
    link.title = row.kMark ? `${row.kMark}. Scatter plot, ${row.set}` : `Scatter plot, ${row.set}`;
    td.append(link);
    if (row.kMark) {
        const mark = document.createElement("div");
        mark.className = "hint";
        mark.textContent = row.kMark;
        td.append(mark);
    }
    return td;
}

function cell(text) {
    const td = document.createElement("td");
    td.textContent = text ?? "";
    return td;
}

function compare(a, b, key) {
    if (key === "q" || key === "aicc" || key === "deltaAicc" || key === "bic")
        return compareFit(a[key], b[key], 1);
    const av = a[key];
    const bv = b[key];
    if (av == null && bv == null) return 0;
    if (av == null) return 1;
    if (bv == null) return -1;
    return typeof av === "string" ? av.localeCompare(bv) : av - bv;
}

function fmt(value, digits) {
    return value == null ? "" : Number(value).toFixed(digits);
}

function setBusy(busy, message) {
    addButton.disabled = busy;
    if (message != null) statusEl.textContent = message;
}
