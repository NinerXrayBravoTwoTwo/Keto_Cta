const sets = ["Omega", "Alpha", "Beta", "Zeta", "Gamma", "Theta", "Eta", "BetaUZeta"];
const titleEl = document.getElementById("title");
const setEl = document.getElementById("set");
const axisEl = document.getElementById("axis");
const minEl = document.getElementById("min");
const maxEl = document.getElementById("max");
const messageEl = document.getElementById("message");
const reportEl = document.getElementById("report");
const themeButton = document.getElementById("theme");
let chart;

fillSelect(setEl, "Beta");
syncThemeButton();
applyUrl();
if (titleEl.value.trim()) run();

document.getElementById("form").addEventListener("submit", event => {
    event.preventDefault();
    run();
});

themeButton.addEventListener("click", () => {
    const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
    if (next === "light") document.documentElement.dataset.theme = "light";
    else delete document.documentElement.dataset.theme;
    try { localStorage.setItem("keto-theme", next); } catch (error) { /* private mode */ }
    syncThemeButton();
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
    if (params.get("title")) titleEl.value = params.get("title");
    if (params.get("set") && sets.includes(params.get("set"))) setEl.value = params.get("set");
    if (params.get("min")) minEl.value = params.get("min");
    if (params.get("max")) maxEl.value = params.get("max");
    if (params.get("axis")) axisEl.dataset.wanted = params.get("axis");
}

function syncThemeButton() {
    themeButton.textContent = document.documentElement.dataset.theme === "light" ? "Dark theme" : "Light theme";
}

async function run() {
    const title = titleEl.value.trim();
    if (!title) {
        messageEl.textContent = "Enter a chart title.";
        return;
    }
    messageEl.textContent = "Profiling…";
    const query = new URLSearchParams({
        title,
        set: setEl.value,
        min: minEl.value || "1",
        max: maxEl.value || "1000"
    });
    const axis = axisEl.value || axisEl.dataset.wanted;
    if (axis) query.set("axis", axis);
    try {
        const response = await fetch("/api/offset-report?" + query.toString());
        const body = await response.json();
        if (!response.ok) throw new Error(body.error || body.title || response.statusText);
        paint(body);
        history.replaceState(null, "", "offset-report.html?" + query.toString());
        messageEl.textContent = "";
    } catch (error) {
        reportEl.hidden = true;
        messageEl.textContent = error.message;
    }
}

function paint(report) {
    reportEl.hidden = false;
    document.getElementById("heading").textContent = `${report.title} — ${report.set}`;
    fillAxes(report);
    const rows = [
        ["Axis", report.axis + (report.heldOffset == null ? "" : `, held ${fitStatValue(report.heldOffset, 6)}`)],
        ["Range", `${fitStatValue(report.minOffset, 6)} to ${fitStatValue(report.maxOffset, 6)}`],
        ["Grid", String(report.gridCount)],
        ["N", String(report.n)],
        ["Best offset", fitStatValue(report.bestOffset, 6)],
        ["Best log likelihood", fitStatValue(report.bestLogLikelihood, 4)],
        ["Interval", report.intervalText],
        ["Linear-limit log likelihood", fitStatValue(report.linearLimitLogLikelihood, 4)],
        ["Plain-log log likelihood", fitStatValue(report.plainLogLogLikelihood, 4)],
        ["Boundary", report.boundaryNote]
    ];
    if (report.bestOffsetRangeLimited) rows.push(["Range limit", "Best offset sits on the requested range."]);
    if (report.intervalRangeLimited) rows.push(["Range limit", "An interval end sits on the requested range."]);
    if (report.noCommonPointSet) rows.push(["Profile", report.noCommonPointSetMessage]);
    if (report.comparison) {
        rows.push(["Suggested AICc", fitStatValue(report.comparison.suggestedAicc, 2)]);
        rows.push(["Suggested BIC", fitStatValue(report.comparison.suggestedBic, 2)]);
        rows.push(["Linear-limit title", report.comparison.limitTitle]);
        rows.push(["Linear-limit AICc", fitStatValue(report.comparison.limitAicc, 2)]);
        rows.push(["Linear-limit BIC", fitStatValue(report.comparison.limitBic, 2)]);
        rows.push(["ΔAICc", fitStatValue(report.comparison.deltaAicc, 2)]);
    }
    const summary = document.getElementById("summary");
    summary.replaceChildren();
    for (const [name, value] of rows) {
        const dt = document.createElement("dt");
        const dd = document.createElement("dd");
        dt.textContent = name;
        dd.textContent = value;
        summary.append(dt, dd);
    }
    const suggestion = document.getElementById("suggestion");
    const scatterLink = document.getElementById("scatterLink");
    if (report.suggestion) {
        suggestion.textContent = "Suggested title: " + report.suggestion.title;
        scatterLink.replaceChildren();
        const link = document.createElement("a");
        link.href = `scatter.html?title=${encodeURIComponent(report.suggestion.title)}&set=${encodeURIComponent(report.set)}`;
        link.textContent = "Open the suggested title as a scatter page";
        scatterLink.append(link);
    } else {
        suggestion.textContent = report.noCommonPointSet ? "" : "No suggested title.";
        scatterLink.replaceChildren();
    }
    const body = document.querySelector("#grid tbody");
    body.replaceChildren(...(report.grid || []).map(row => {
        const tr = document.createElement("tr");
        tr.append(cell(fitStatValue(row.offset, 6)), cell(fitStatValue(row.logLikelihood, 4)));
        return tr;
    }));
    draw(report);
}

function fillAxes(report) {
    const wanted = axisEl.value || axisEl.dataset.wanted || report.axis;
    const unique = [...new Set((report.availableAxes || [report.axis]).filter(Boolean))];
    axisEl.replaceChildren(...unique.map(name => {
        const option = document.createElement("option");
        option.value = name;
        option.textContent = name;
        option.selected = name === wanted || name === report.axis;
        return option;
    }));
}

function cell(text) {
    const td = document.createElement("td");
    td.textContent = text;
    return td;
}

function draw(report) {
    const points = (report.grid || [])
        .map(row => ({ x: fitNumber(row.offset), y: fitNumber(row.logLikelihood) }))
        .filter(point => Number.isFinite(point.x) && Number.isFinite(point.y));
    if (chart) chart.destroy();
    chart = new Chart(document.getElementById("chart"), {
        type: "scatter",
        data: {
            datasets: [{
                label: "log likelihood",
                data: points,
                borderColor: "#38bdf8",
                backgroundColor: "#38bdf8",
                showLine: true,
                pointRadius: 3
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            plugins: { legend: { labels: { color: "#e5e7eb" } } },
            scales: {
                x: { type: "logarithmic", title: { display: true, text: "offset", color: "#cbd5e1" }, ticks: { color: "#94a3b8" } },
                y: { title: { display: true, text: "log likelihood", color: "#cbd5e1" }, ticks: { color: "#94a3b8" } }
            }
        }
    });
}
