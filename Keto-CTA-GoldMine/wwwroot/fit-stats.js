// Display helpers for StackedRegression.ToJson numbers.
// A missing field is an em dash. A JSON null (library NaN) is the word NaN.
function readField(object, key) {
    if (!object || !Object.prototype.hasOwnProperty.call(object, key)) return { missing: true };
    return { missing: false, value: object[key] };
}

function numberStat(object, key) {
    const field = readField(object, key);
    if (field.missing) return "—";
    if (field.value === null || typeof field.value !== "number" || !Number.isFinite(field.value)) return "NaN";
    const abs = Math.abs(field.value);
    if (abs !== 0 && (abs < 1e-4 || abs >= 1e5)) return field.value.toExponential(4);
    return field.value.toFixed(4);
}

function pStat(object, key) {
    const field = readField(object, key);
    if (field.missing) return "—";
    if (field.value === null || typeof field.value !== "number" || !Number.isFinite(field.value)) return "NaN";
    if (field.value === 0) return "0";
    return field.value.toExponential(2);
}

function integerStat(object, key) {
    const field = readField(object, key);
    if (field.missing) return "—";
    if (field.value === null || typeof field.value !== "number" || !Number.isFinite(field.value)) return "NaN";
    return String(field.value);
}

function intervalStat(object, key) {
    const field = readField(object, key);
    if (field.missing || field.value == null) return field.missing ? "—" : "NaN";
    return numberStat(field.value, "lower") + " to " + numberStat(field.value, "upper");
}

function confidenceLabel(value) {
    if (value === undefined) return "—";
    if (value === null || typeof value !== "number" || !Number.isFinite(value)) return "NaN";
    return value.toFixed(2);
}

function shown(object, key) {
    if (!object || !Object.prototype.hasOwnProperty.call(object, key)) return "—";
    const value = object[key];
    if (value === null) return "NaN";
    return String(value);
}

function fitStat(object, key, digits) {
    const field = readField(object, key);
    if (field.missing) return "—";
    return fitStatValue(field.value, digits);
}

function fitStatValue(value, digits) {
    if (value === "NaN" || value === null) return "NaN";
    if (value === "Infinity" || value === "-Infinity") return value;
    if (typeof value !== "number" || !Number.isFinite(value)) return "NaN";
    const abs = Math.abs(value);
    if (abs !== 0 && (abs < 1e-4 || abs >= 1e5)) return value.toExponential(4);
    return value.toFixed(digits == null ? 2 : digits);
}

function fitNumber(value) {
    if (value === "NaN" || value === null || value === undefined) return NaN;
    if (value === "Infinity") return Infinity;
    if (value === "-Infinity") return -Infinity;
    return typeof value === "number" ? value : NaN;
}
