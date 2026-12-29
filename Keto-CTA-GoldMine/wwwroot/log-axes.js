// Log-scale axis helpers. Tick positions and labels come from C#.
// This file only copies them into Chart.js or Plotly and merges overlay lists.

function logAxesWanted() {
    return new URLSearchParams(location.search).get("axes") === "log";
}

function setLogAxesParam(params, on) {
    if (on) params.set("axes", "log");
    else params.delete("axes");
}

function logViewUsable(logView) {
    return !!(logView && logView.usable && (logView.xAxis || logView.yAxis));
}

function sameLogAxis(left, right) {
    if (!left && !right) return true;
    if (!left || !right) return false;
    return left.transform === right.transform && left.offset === right.offset;
}

function mergeLogViews(views, spacingFraction) {
    const usable = views.filter(logViewUsable);
    if (!usable.length) {
        const message = (views.find(view => view && view.message) || {}).message
            || "Nothing on this chart uses a log transform, so the default axes are shown.";
        return { usable: false, message };
    }
    if (usable.length !== views.length) {
        return { usable: false, message: "Log scale axes need every series to use the same transform. The default view is shown." };
    }
    const first = usable[0];
    for (const view of usable.slice(1)) {
        if (!sameLogAxis(first.xAxis, view.xAxis) || !sameLogAxis(first.yAxis, view.yAxis)) {
            return {
                usable: false,
                message: "Log scale axes need the same transform on each axis. These series do not agree, so the default view is shown."
            };
        }
    }
    return {
        usable: true,
        xAxis: mergeLogAxis(usable.map(view => view.xAxis), spacingFraction),
        yAxis: mergeLogAxis(usable.map(view => view.yAxis), spacingFraction)
    };
}

function mergeLogAxis(axes, spacingFraction) {
    const present = axes.filter(Boolean);
    if (!present.length) return null;
    if (present.length === 1) return present[0];
    const min = Math.min(...present.map(axis => axis.min));
    const max = Math.max(...present.map(axis => axis.max));
    const span = max - min;
    const spacing = (spacingFraction || 0.08) * span;
    const ticks = [];
    for (const axis of present) {
        for (const tick of axis.ticks || [])
            ticks.push(tick);
    }
    ticks.sort((a, b) => (a.priority - b.priority) || (Math.abs(b.position) - Math.abs(a.position)));
    const kept = [];
    for (const tick of ticks) {
        if (tick.position < min || tick.position > max) continue;
        if (kept.some(other => Math.abs(other.position - tick.position) < spacing)) continue;
        kept.push(tick);
    }
    kept.sort((a, b) => a.position - b.position);
    return {
        transform: present[0].transform,
        offset: present[0].offset,
        title: present[0].title,
        min,
        max,
        ticks: kept
    };
}

function applyChartJsLogAxis(scale, axis, theme, fallbackTitle) {
    if (!axis) {
        scale.title = { display: true, text: fallbackTitle, color: theme.text };
        return scale;
    }
    const labels = new Map((axis.ticks || []).map(tick => [tick.position, tick.label]));
    scale.type = "linear";
    scale.min = axis.min;
    scale.max = axis.max;
    scale.title = { display: true, text: axis.title, color: theme.text, font: scale.title && scale.title.font };
    scale.afterBuildTicks = chartAxis => {
        chartAxis.ticks = (axis.ticks || []).map(tick => ({ value: tick.position }));
    };
    scale.ticks = {
        ...(scale.ticks || {}),
        color: theme.muted,
        autoSkip: false,
        callback(value) {
            if (labels.has(value)) return labels.get(value);
            for (const [position, label] of labels) {
                if (Math.abs(position - value) <= 1e-9) return label;
            }
            return "";
        }
    };
    delete scale.ticks.stepSize;
    return scale;
}

function applyPlotlyLogAxis(axis, logAxis, fallbackTitle) {
    const next = { ...axis, title: { text: fallbackTitle } };
    if (!logAxis) return next;
    next.title = { text: logAxis.title };
    next.range = [logAxis.min, logAxis.max];
    next.tickmode = "array";
    next.tickvals = (logAxis.ticks || []).map(tick => tick.position);
    next.ticktext = (logAxis.ticks || []).map(tick => tick.label);
    next.type = "linear";
    return next;
}

function tooltipPair(point, formatNumber) {
    const x = point.originalX != null ? point.originalX : point.x;
    const y = point.originalY != null ? point.originalY : point.y;
    return `(${formatNumber(x)}, ${formatNumber(y)})`;
}

function absoluteNote(logView) {
    const notes = [];
    if (logView && logView.xAxis && logView.xAxis.transform === "absolute-log-x")
        notes.push("x absolute value");
    if (logView && logView.yAxis && logView.yAxis.transform === "absolute-log-y")
        notes.push("y absolute value");
    return notes.length ? " · " + notes.join(", ") : "";
}
