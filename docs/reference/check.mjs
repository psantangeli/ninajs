// Runs every example through the plugin's real prelude.js with a stand-in host that knows NINA's settings and their types.
import fs from "node:fs"; import vm from "node:vm";
const { decl, live, examples } = JSON.parse(fs.readFileSync(process.argv[2])); const prelude = fs.readFileSync(process.argv[3], "utf8");
const int = v => Number.isInteger(v), num = v => typeof v === "number", text = v => typeof v === "string", yes = v => typeof v === "boolean", one = (...a) => v => a.includes(v);
const shape = s => v => typeof v === "object" && Object.entries(v).every(([k, x]) => { if (!s[k]) throw Error("no field " + k); return s[k](x) || (() => { throw Error("bad value for " + k + ": " + x); })(); });
const cmp = one("GREATER_THAN", "LESS_THAN", "GREATER_THAN_OR_EQUAL", "LESS_THAN_OR_EQUAL");
const radec = shape({ RAHours: int, RAMinutes: int, RASeconds: num, DecDegrees: int, DecMinutes: int, DecSeconds: num, NegativeDec: yes });
const types = { Double: num, Single: num, Int32: int, Int16: int, Boolean: yes, String: text, Guid: text, FilterInfo: text,
  TrackingMode: one("Sidereal", "Lunar", "Solar", "King", "Custom", "Stopped"), BinningMode: shape({ X: int, Y: int }), ComparisonOperatorEnum: cmp, InputCoordinates: radec,
  WaitLoopData: shape({ Offset: num, Comparator: cmp, Coordinates: radec }), InputTopocentricCoordinates: shape({ AzDegrees: int, AzMinutes: int, AzSeconds: num, AltDegrees: int, AltMinutes: int, AltSeconds: num }),
  IDateTimeProvider: one("Time", "Sunset", "CivilDusk", "NauticalDusk", "Dusk", "Dawn", "NauticalDawn", "CivilDawn", "Sunrise", "Meridian") };
const target = '{"name":"M 42","ra":"05:35:17.00","dec":"-05:23:28.0","rotation":0}';
const image = '{"HFR":3.5,"Stars":120,"Filter":"Ha"}'; let reads = 0;
const special = { Coordinates: { ra: "05:35:17.00", dec: "-05:23:28.0" }, SelectedFilter: { Name: "Ha" }, RMSError: { Total: { Arcseconds: 2 } }, ReadonlySwitches: [{ Name: "Volt", Value: 12 }] };
let bad = 0, calls = 0; const used = new Set();
for (const [name, code] of examples) {
  let id = 0; const left = new Map();
  const see = (kind, n, json) => { n = n.split(":").pop(); const d = decl[n]; if (!d || d.kind !== kind) throw Error(`no ${kind} ${n}`); calls++; used.add(n);
    for (const [k, v] of Object.entries(JSON.parse(json))) { if (!d.props[k]) throw Error(`${n} has no setting ${k}`); if (!types[d.props[k]](v)) throw Error(`${n}.${k} cannot be ${JSON.stringify(v)}`); } };
  const host = { Run: async (c, n, j) => { see("instruction", n, j); return "FINISHED"; }, AddTrigger: (c, n, j) => { see("trigger", n, j); return {}; }, RemoveTrigger() {}, When: (c, n, j) => { see("condition", n, j); return true; },
    Open: async (c, kind, j) => { if (kind === "loopWhile") JSON.parse(j).forEach(x => see("condition", x.condition, JSON.stringify(x.settings))); left.set(++id, 2); return id; }, Close: async () => {}, Swallow: () => false,
    Again: c => { const n = left.get(c); left.set(c, n - 1); return n > 0; }, AtEnd: () => 0, Log() {}, Progress() {}, List: () => "[]", Include: () => [null],
    LiveNames: () => JSON.stringify(Object.fromEntries(Object.entries(live).map(([d, v]) => [d, Object.keys(v)]))), SwitchValue: () => "0", Images: () => `[${image}]`, LastImage: async () => image,
    Read: (d, n) => { const t = live[d][n]; reads++; return JSON.stringify(special[n] ?? (t === "number" ? 95 : t === "boolean" ? true : t.endsWith("[]") ? [] : t.startsWith('"') ? JSON.parse(t.split(" | ")[0]) : "x")); },
    Template: async () => "FINISHED", Templates: () => '["LRGB"]', SavedTarget: () => target, Targets: () => `[${target}]`, Planetarium: async () => target };
  // Files in memory and one web answer
  const disk = new Map([["old.csv", ""]]), body = t => { const b = Buffer.from(t); return { Length: b.length, Fill: a => a.set(b), Text: e => b.toString(e) }; }, gone = p => { if (!disk.has(p)) throw Error("ENOENT: no such file or directory, '" + p + "'"); return p; };
  Object.assign(host, { Allow() {}, Full: p => p, FileRead: p => body(disk.get(gone(p))), FileWrite: (p, d, e, f) => { disk.set(p, (f === "a" ? disk.get(p) ?? "" : "") + d); return "null"; },
    FileDo: (w, p) => { if (w === "exists") return String(disk.has(p)); if (w !== "unlink") throw Error(w); disk.delete(gone(p)); return "null"; },
    Fetch: async (c, u, m, h, b) => { if ((b != null) !== (m === "POST")) throw Error("body"); return { Status: 200, StatusText: "OK", Url: u, Headers: "[]", Body: body('{"clouds":5}') }; } });
  const ctx = vm.createContext({});
  try { const hooks = vm.runInContext(prelude, ctx)(host); await vm.runInContext(`(async () => {${code}\n})()`, ctx); if (code.includes("nina.atEnd(")) await hooks.runAtEnd(0, 0, 0); }
  catch (e) { bad++; console.log("BAD", name, e.message); }
}
console.log(examples.length, "examples,", calls, "calls,", reads, "live values read,", used.size, "of", Object.keys(decl).length, "elements used,", bad, "bad"); process.exit(bad ? 1 : 0);
