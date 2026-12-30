// Checks the editor page in Chrome with the declarations NINA's own elements produce.
import puppeteer from "puppeteer-core"; import http from "node:http"; import { readFileSync, existsSync } from "node:fs";
const root = new URL("../plugin/editor/", import.meta.url), types = readFileSync(process.argv[2], "utf8");
const kinds = { html: "text/html", js: "text/javascript", css: "text/css", ttf: "font/ttf" };
const server = http.createServer((q, r) => { const f = new URL("." + q.url, root); if (!existsSync(f)) return r.writeHead(404).end(); r.writeHead(200, { "content-type": kinds[q.url.split(".").pop()] }).end(readFileSync(f)); }).listen(0);
const browser = await puppeteer.launch({ executablePath: "/usr/bin/google-chrome", args: ["--no-sandbox"], env: { ...process.env, HTTPS_PROXY: "", HTTP_PROXY: "" } });
const page = await browser.newPage(); await page.setViewport({ width: 760, height: 420 });
let bad = 0; const errors = []; page.on("pageerror", e => errors.push(e.message)); page.on("console", m => m.type() === "error" && errors.push(m.text()));
const is = (what, ok, more = "") => { console.log(ok ? "PASS" : "FAIL", what, ok ? "" : more); if (!ok) bad++; };
const wait = ms => new Promise(r => setTimeout(r, ms));
const send = m => page.evaluate(m => window.receive(m), m);
const until = async f => { for (let i = 0; i < 100; i++) { const v = await page.evaluate(f); if (v) return v; await wait(100); } };
const t0 = Date.now(); await page.goto(`http://localhost:${server.address().port}/index.html`);
is("page is ready", await until(() => window.sent?.some(m => m.type === "ready")), errors.join());
await send({ type: "theme", dark: true, back: "#1d2c33", fore: "#dde6e6", line: "#40565e" }); await send({ type: "types", text: types });
await send({ type: "text", fresh: true, text: 'const n = 3;\nnina.triggers.DitherAfterExposures({ AfterExposures: 1 });\nfor (let i = 0; i < n; i++) {\n  await nina.TakeExposure({ ExposureTime: 2, ImageType: "LIGHT", Binning: { X: 1, Y: 1 } });\n}\n' });
const marks = () => page.evaluate(() => monacoForTests.monaco.editor.getModelMarkers({}).filter(m => m.severity >= 4).map(m => m.startLineNumber + ": " + m.message));
await wait(3000); is("good script has no errors", (await marks()).length === 0, (await marks()).join("\n")); console.log("language service ready within", Date.now() - t0, "ms");
const top = () => page.$$eval(".suggest-widget.visible .monaco-list-row .label-name", r => r.map(x => x.textContent));
const end = () => page.evaluate(() => { const { editor, model } = monacoForTests; editor.focus(); const l = model.getLineCount(); editor.setPosition({ lineNumber: l, column: model.getLineMaxColumn(l) }); });
const list = async want => { for (let i = 0; i < 50; i++) { const l = await top(); if (l.some(x => x === want)) return l; await wait(100); } return top(); };
await end(); await page.keyboard.type("await nina."); let l = await list("Annotation"); is("completion after nina.", l.includes("Annotation"), l.join());
await page.keyboard.type("TakeExp"); l = await list("TakeExposure"); is("completion narrows", l[0] === "TakeExposure", l.join());
await wait(1200); await page.screenshot({ path: process.argv[3] + "/editor-elements.png" });
await page.keyboard.press("Enter"); await page.keyboard.type("({ "); l = await list("ExposureTime"); await wait(800); await page.screenshot({ path: process.argv[3] + "/editor-settings.png" }); is("completion of settings", l.includes("ExposureTime") && l.includes("Binning"), l.join());
await page.keyboard.press("Escape"); await page.keyboard.type("ImageType: \""); l = await list("FLAT"); is("completion of a setting's choices", l.includes("FLAT"), l.join());
await wait(500); await page.screenshot({ path: process.argv[3] + "/editor-choices.png" });
await send({ type: "text", fresh: true, text: 'await nina.from(' }); await end(); await page.keyboard.type('"'); l = await list("NinaJsNeighbor"); is("completion of plugin names", l.includes("NinaJsNeighbor"), l.join()); await page.keyboard.press("Escape");
await send({ type: "text", fresh: true, text: 'nina.UnparkScope();\nawait nina.TakeExposure({ ExposureTimee: 2 });\nawait nina.TakeExposures();\nawait nina.from("NinaJsNeighbor").NeighborNote({ Seconds: "x" });\nwindow.alert(1);\n' }); await wait(2500);
const m = await marks(); is("mistakes are marked", ["1: Put await", "2: ", "3: ", "4: ", "5: "].every(x => m.some(y => y.startsWith(x))), m.join("\n")); console.log("   " + m.join("\n   "));
await page.screenshot({ path: process.argv[3] + "/editor-errors.png" });
await page.evaluate(() => (window.sent.length = 0)); await end(); await page.keyboard.type("// x"); await wait(1300);
let s = await page.evaluate(() => window.sent); is("reports edits and a draft", s.some(x => x.type === "dirty" && x.dirty) && s.some(x => x.type === "draft" && x.text.endsWith("// x")), JSON.stringify(s));
const cur = await page.evaluate(() => window.current()); await send({ type: "saved", version: cur.version }); s = await page.evaluate(() => window.sent.at(-1)); is("clean after saving", s.type === "dirty" && !s.dirty);
await page.keyboard.down("Control"); await page.keyboard.press("s"); await page.keyboard.up("Control"); await page.keyboard.press("F5"); s = await page.evaluate(() => window.sent.map(x => x.type)); is("Ctrl+S and F5 reach the panel", s.includes("save") && s.includes("run"), s.join());
await send({ type: "text", fresh: false, text: "const other = 1;\n" }); await page.keyboard.down("Control"); await page.keyboard.press("z"); await page.keyboard.up("Control"); is("an outside change can be undone", (await page.evaluate(() => window.current().text)).endsWith("// x"), JSON.stringify(await page.evaluate(() => window.current().text)));
await page.evaluate(() => (window.sent.length = 0)); await send({ type: "text", fresh: true, text: 'include("focus");\n// include("old");\ninclude("gone");\nawait refocus(3);\nconst LIMIT = 2;\nawait refocus("x");\n' }); await wait(700);
s = await page.evaluate(() => window.sent.filter(x => x.type === "includes")); is("asks for included files", s.length === 1 && s[0].names.join() === "focus,gone", JSON.stringify(s));
await send({ type: "includes", files: [{ path: "C:\\lib\\focus.js", text: "const LIMIT = 5;\n/** Focuses again.\n * @param {number} tries */\nasync function refocus(tries) { await nina.RunAutofocus(); }\n" }], missing: { gone: "include could not find gone" }, available: ["focus.js", "plan.js"] }); await wait(2500);
let inc = await marks(); is("knows included functions, marks missing files", inc.length === 2 && inc.some(x => x.startsWith("3: include could not")) && inc.some(x => x.startsWith("6: ")), inc.join("\n"));
await end(); await page.keyboard.type("await refo"); l = await list("refocus"); is("completion of included functions", l[0] === "refocus", l.join()); await wait(1200); await page.screenshot({ path: process.argv[3] + "/editor-include.png" }); await page.keyboard.press("Escape");
await send({ type: "text", fresh: true, text: "include(" }); await end(); await page.keyboard.type('"'); l = await list("plan.js"); is("completion of file names", l.includes("plan.js") && l.includes("focus.js"), l.join()); await page.keyboard.press("Escape");
await send({ type: "text", fresh: true, text: `await nina.target("M31", { ra: "00:42:44", dec: 41.27, rotation: 30 }, async () => {
  const flip = nina.triggers.MeridianFlipTrigger(); nina.atEnd(async () => { await nina.WarmCamera(); }, { minutes: 5 });
  const n = await nina.loopWhile([nina.conditions.AltitudeCondition({ Data: { Offset: 30 } }), nina.conditions.LoopCondition({ Iterations: 5 })], async i => { await nina.TakeExposure({ ExposureTime: i }); });
  if (nina.when.AboveHorizonCondition()) flip.remove();
  await nina.parallel(async () => { await nina.UnparkScope(); }, async () => { await nina.CoolCamera({ Temperature: -10 }); });
});
nina.target("x", { ra: 1 }, async () => {});
await nina.loopWhile(true, async () => {});
if (nina.when.LoopCondition()) {}
` }); await wait(2500);
inc = await marks(); is("blocks are known and checked", inc.length === 4 && inc.filter(x => x.startsWith("7: ")).length === 2 && inc.some(x => x.startsWith("8: ")) && inc.some(x => x.startsWith("9: ")), inc.join("\n"));
await page.screenshot({ path: process.argv[3] + "/editor-blocks.png" });
await send({ type: "text", fresh: true, text: "await nina." }); await end(); await page.keyboard.type("tar"); l = await list("target"); is("completion of blocks", l.includes("target"), l.join()); await page.keyboard.press("Escape");
for (const f of ["night-demo.js", "blocks-test.js"]) { const p = new URL("../stage/" + f, import.meta.url); if (!existsSync(p)) continue; await send({ type: "text", fresh: true, text: readFileSync(p, "utf8") }); await wait(2000); inc = await marks(); is(f + " has no mistakes", inc.length === 0, inc.join("\n")); }
// Calls that the script does not wait for
const warns = () => page.evaluate(() => monacoForTests.monaco.editor.getModelMarkers({ owner: "await" }).map(m => `${m.startLineNumber}:${m.startColumn}-${m.endColumn} ${m.message}`));
const check = async (what, text, want) => { await send({ type: "text", fresh: true, text }); await wait(1800); const w = await warns(), got = w.map(x => x.split(" ")[0].split(":")[0]).join(); is(what, got === want, got + "\n" + w.join("\n")); return w; };
await send({ type: "includes", files: [{ path: "C:\\lib\\mine.js", text: "async function flats(p) { await nina.UnparkScope(); }\nfunction plain() {}\nconst later = () => nina.UnparkScope();\n" }], missing: {}, available: [] });
let w = await check("calls without await are marked", `nina.UnparkScope();
flats({});
later();
const go = 1; nina.from("NinaJsNeighbor").NeighborNote({ Seconds: 1 });
for (let i = 0; i < 3; i++) nina.TakeExposure({ ExposureTime: i });
go && nina.UnparkScope();
nina.block(async () => { nina.UnparkScope(); });
function f() { nina.UnparkScope(); }
if (nina.lastImage()) nina.log("x");
while (!flats(1)) {}
fetch("x").then(r => r.ok);
[1, 2].forEach(async t => { await flats(t); });
[1, 2].forEach(t => { flats(t); });
[1, 2].forEach(t => flats(t));
`, "1,2,3,4,5,6,7,7,8,9,10,11,12,13,14"); console.log("   " + w.join("\n   "));
await check("calls that are fine are not", `await nina.UnparkScope();
// nina.UnparkScope();
const s = \`
nina.UnparkScope();\`;
await nina.parallel(
  () => nina.UnparkScope(),
  () => flats(1),
  async () => { await later(); },
);
const p = nina.UnparkScope(); let q; q = flats(2);
await p; await q;
const jobs = [flats(1), flats(2)]; jobs.push(flats(3));
await Promise.all(jobs); await Promise.all([1, 2].map(t => flats(t)));
await Promise.all([
  nina.UnparkScope(),
]);
const shoot = () => nina.TakeExposure({ ExposureTime: 1 });
function g() { return flats(1); }
flats(1).catch(e => nina.log(e)); void flats(2);
plain(); nina.log("x"); nina.triggers.DitherAfterExposures({ AfterExposures: 3 }); nina.atEnd(async () => { await nina.WarmCamera(); });
[1, 2].forEach(t => nina.log(t)); await shoot(); await g(); nina.images();
if (await nina.lastImage()) nina.log(nina.switchValue("a"));
`, "");
for (const f of ["camera-tools.js", "night-demo.js", "panel-demo.js"]) { const p = [new URL("../examples/" + f, import.meta.url), new URL("../stage/" + f, import.meta.url)].find(existsSync); await check(f + " waits for everything", readFileSync(p, "utf8"), ""); }
const actions = async line => { await page.evaluate(l => { const { editor, model } = monacoForTests; editor.setPosition({ lineNumber: l, column: model.getLineFirstNonWhitespaceColumn(l) + 1 }); editor.focus(); }, line); await page.keyboard.down("Control"); await page.keyboard.press("."); await page.keyboard.up("Control"); await wait(900); return page.$$eval(".action-widget .monaco-list-row", r => r.map(x => x.textContent.trim()).filter(x => /await/.test(x))); };
const choose = async t => { await page.evaluate(t => { const r = [...document.querySelectorAll(".action-widget .monaco-list-row")].find(x => x.textContent.trim() === t).getBoundingClientRect(); window.spot = [r.x + 40, r.y + r.height / 2]; }, t); await page.mouse.click(...await page.evaluate(() => window.spot)); await wait(1800); };
await check("a function that is not async is marked", "export function f() {\n  nina.UnparkScope();\n  flats(1);\n}\nf();\nflats(2);\n", "2,3,6"); let a = await actions(2); is("offers to add await", a.join() === "Add await and make the function async,Add all 3 missing awaits", a.join()); await page.screenshot({ path: process.argv[3] + "/editor-await.png" });
await choose("Add await and make the function async"); let now = await page.evaluate(() => window.current().text); is("adds await and async", now === "export async function f() {\n  await nina.UnparkScope();\n  flats(1);\n}\nf();\nflats(2);\n", now); w = await warns(); is("then its callers are marked", w.map(x => x.split(":")[0]).join() === "3,5,6", w.join("\n"));
a = await actions(6); await choose("Add all 3 missing awaits"); now = await page.evaluate(() => window.current().text); is("adds all of them", now === "export async function f() {\n  await nina.UnparkScope();\n  await flats(1);\n}\nawait f();\nawait flats(2);\n" && (await warns()).length === 0, now);
await page.keyboard.down("Control"); await page.keyboard.press("z"); await page.keyboard.up("Control"); is("in one step that can be undone", (await page.evaluate(() => window.current().text)).endsWith("\nf();\nflats(2);\n"));
await check("two calls in one function get one async", "function f() {\n  nina.UnparkScope();\n  flats(1);\n}\n", "2,3"); await actions(2); await choose("Add all 2 missing awaits"); now = await page.evaluate(() => window.current().text); is("only one", now === "async function f() {\n  await nina.UnparkScope();\n  await flats(1);\n}\n", now);
await send({ type: "text", fresh: true, text: "own();\n" }); await send({ type: "includes", files: [{ path: "C:\\lib\\o.js", text: "function own() {}" }], missing: {}, available: [] }); await wait(1500); const none = (await warns()).length; await send({ type: "includes", files: [{ path: "C:\\lib\\o.js", text: "async function own() {}" }], missing: {}, available: [] }); await wait(1500); is("a change in an included file counts at once", none === 0 && (await warns()).length === 1, none + " " + (await warns()).join());
await send({ type: "includes", files: [], missing: {}, available: [] });
// Files and the network
await send({ type: "text", fresh: true, text: 'import { readFile } from "node:fs/promises";\nconst fs = require("fs"), path = require("path");\nfs.writeFileSync(path.join("a", "b.txt"), "x", { flag: "a" });\nnina.log(fs.readFileSync("a", "utf8").length, (await readFile("a")).toString("base64"));\nconst r = await fetch("https://example.com", { method: "POST", headers: { a: "b" }, body: new URLSearchParams({ a: 1 }), signal: AbortSignal.timeout(500) });\nif (r.ok) nina.log((await r.json()).x);\n' }); await wait(2500);
inc = await marks(); is("fetch and fs are known", inc.length === 0, inc.join("\n"));
await end(); await page.keyboard.type("fs.readF"); l = await list("readFileSync"); is("completion of fs", l.includes("readFileSync"), l.join()); await page.keyboard.press("Escape");
await send({ type: "text", fresh: true, text: 'require("fs").readFileSync(5);\nawait fetch("x", { method: 5 });\n' }); await wait(2500); inc = await marks(); is("and checked", inc.length === 2, inc.join("\n"));
// Targets copied from Framing
const text = () => page.evaluate(() => window.current().text), said = () => page.evaluate(() => window.sent.filter(x => x.type === "inserted").at(-1)?.text);
const start = async t => { await send({ type: "text", fresh: true, text: t }); }, clean = async what => { await wait(2500); inc = await marks(); is(what, inc.length === 0, inc.join("\n")); };
const m31 = { type: "insert", name: "M31", mosaic: false, targets: [{ name: "M31", ra: "00:42:44.33", dec: "+41:16:07.5", rotation: 12.5 }] }, m42 = { type: "insert", name: "M 42", mosaic: false, targets: [{ name: "M 42", ra: "05:35:17.30", dec: "-05:23:28.0", rotation: 0 }] };
const l31 = `const imagingTarget = { name: "M31", ra: "00:42:44.33", dec: "+41:16:07.5", rotation: 12.5 };`, l42 = `const imagingTarget = { name: "M 42", ra: "05:35:17.30", dec: "-05:23:28.0", rotation: 0 };`;
const use = "\nawait nina.target(imagingTarget.name, imagingTarget, async () => {\n  await nina.Center();\n});\n";
const at = (line, column = 1, line2, column2) => page.evaluate(p => { p[2] ? monacoForTests.editor.setSelection({ startLineNumber: p[0], startColumn: p[1], endLineNumber: p[2], endColumn: p[3] }) : monacoForTests.editor.setPosition({ lineNumber: p[0], column: p[1] }); }, [line, column, line2, column2]);
const same = async (what, want) => { const t = await text(); is(what, t === want, t); }, says = async (what, want) => { const t = await said(); is(what, t === want, t); };
const m33 = { type: "insert", name: "M33", mosaic: false, targets: [{ name: "M33", ra: "01:33:50.90", dec: "+30:39:36.0", rotation: 5 }] }, l33 = `const imagingTarget = { name: "M33", ra: "01:33:50.90", dec: "+30:39:36.0", rotation: 5 };`;
const n = (l, i) => l.replace("imagingTarget ", `imagingTarget${i} `);
await start("// Tonight\n\n"); await end(); await send(m31); await same("copies only the data line", `// Tonight\n\n${l31}\n`); await says("and says so", "Copied M31 to imagingTarget");
await send(m42); await send(m33); await same("copying again adds more, one below the other", `// Tonight\n\n${l31}\n${n(l42, 2)}\n${n(l33, 3)}\n`); await says("under free names", "Copied M33 to imagingTarget3"); await clean("without mistakes");
await start(`a();\n${l31}\n\nb();\nc();\n`); await at(5, 2); await send(m42); await same("a cursor three lines below adds one there", `a();\n${l31}\n\nb();\nc();\n${n(l42, 2)}\n`);
await start(`${l31}\n${n(l33, 2)}\n${use}`); await at(2, 30); await send(m42); await same("a cursor in a target updates that one and keeps its name", `${l31}\n${n(l42, 2)}\n${use}`); await says("and says which", "imagingTarget2 is now M 42"); is("the cursor stays in it", await page.evaluate(() => monacoForTests.editor.getPosition().lineNumber) === 2); await page.screenshot({ path: process.argv[3] + "/editor-framing-one.png" });
await page.keyboard.down("Control"); await page.keyboard.press("z"); await page.keyboard.up("Control"); await same("and can be undone", `${l31}\n${n(l33, 2)}\n${use}`);
await at(1, 1); await send(m42); await same("the start of its line counts too", `${l42}\n${n(l33, 2)}\n${use}`); await at(1, l42.length + 1); await send(m31); await same("and the end", `${l31}\n${n(l33, 2)}\n${use}`); await send(m31); await says("the same framing changes nothing", "imagingTarget already matches the framing");
await start(`const m42 = { name: "M 42", ra: "05:35:17", dec: "-05:23:28" };\n`); await send(m31); await same("a target of any name can be updated", `const m42 = { rotation: 12.5, name: "M31", ra: "00:42:44.33", dec: "+41:16:07.5" };\n`);
await start(`let imagingTarget = {\n  name: "It's, {M31}", // tonight, maybe\n  'ra': 5 + 35 / 60, dec: -5.4,\n  filters: [{ name: "Ha", ra: 1 }], frames: 40\n};\n`); await at(4, 3); await send(m42); await same("other settings, comments and layout stay", `let imagingTarget = { rotation: 0,\n  name: "M 42", // tonight, maybe\n  'ra': "05:35:17.30", dec: "-05:23:28.0",\n  filters: [{ name: "Ha", ra: 1 }], frames: 40\n};\n`);
await start("const imagingTarget = pick();\nlet x;"); await end(); await send(m31); await same("a name used for something else is not free", `const imagingTarget = pick();\nlet x;\n${n(l31, 2)}\n`);
await start("const imagingTargetName = 1;\n// const imagingTarget = {};\n"); await end(); await send(m31); await same("similar names and comments do not count", `const imagingTargetName = 1;\n// const imagingTarget = {};\n${l31}\n`);
await start(`${l31}\n${n(l33, 2)}\n`); await at(1, 5); await send({ type: "text", fresh: true, text: `a();\n${l33}\n` }); await at(1, 1); await send(m31); await send(m42); await same("copies in front of a line go above it, and never into the target below", `${n(l31, 2)}\n${n(l42, 3)}\n\na();\n${l33}\n`.replace("\n\na", "\na"));
await start(`a();\n${l33}\n`); await at(1, 5); await send(m31); await send(m42); await same("also between a line and a target, with an empty line for the cursor", `a();\n${n(l31, 2)}\n${n(l42, 3)}\n\n${l33}\n`);
const mosaic = { type: "insert", name: "M31", mosaic: true, targets: [1, 2, 3, 4].map(i => ({ name: "M31 Panel " + i, ra: "00:4" + i + ":00.00", dec: "+41:00:00.0", rotation: i })) }, rows = (m, pad = "") => m.targets.map(t => `${pad}  { name: "${t.name}", ra: "${t.ra}", dec: "${t.dec}", rotation: ${t.rotation} },\n`).join("");
await start("async function night() {\n  nina.log('x');\n}\n"); await at(2, 5); await send(mosaic); const night = `async function night() {\n  nina.log('x');\n  const imagingTargets = [\n${rows(mosaic, "  ")}  ];\n`; await same("copies a mosaic as an array, indented, after the cursor's line", night + "}\n"); await says("and says so too", "Copied 4 panels of M31 to imagingTargets");
await send(m42); await same("the next one keeps the indentation", night + `  ${l42}\n}\n`);
const loop = "for (const t of imagingTargets) {\n  await nina.target(t.name, t, async () => { await nina.Center(); });\n}\n", full = m => `const imagingTargets = [\n${rows(m)}];\n${loop}`;
await start(full(mosaic).replace("rotation: 2 }", "rotation: 2, frames: 40 }")); await at(4, 8); const turned = { ...mosaic, targets: mosaic.targets.map(t => ({ ...t, name: t.name.replace("M31", "M33"), rotation: 7 })) }; await send(turned); await same("a mosaic of the same size keeps other settings", full(turned).replace(/(Panel 2.*?rotation: 7)/, "$1, frames: 40"));
const two = { ...mosaic, targets: mosaic.targets.slice(0, 2) }; await at(1, 10); await send(two); await same("a mosaic can change size", full(two)); await clean("still without mistakes"); await page.screenshot({ path: process.argv[3] + "/editor-framing-mosaic.png" });
await at(3, 10); await send(m42); await same("one target replaces the row the cursor is on", full(two).replace(/  \{ name: "M31 Panel 2".*\n/, `  ${l42.slice(22, -1)},\n`)); await says("and says that", "The target on this line of imagingTargets is now M 42");
await start(full(two)); await at(4, 2); await send(m42); await same("on the list's last line it is added below the list", full(two).replace("];\n", `];\n${l42}\n`));
await start(full(two)); await at(6, 4); await send(mosaic); await same("a second mosaic gets the next name", full(two).replace(/(  await nina.*\n)/, `$1  const imagingTargets2 = [\n${rows(mosaic, "  ")}  ];\n`));
await start(l31 + "\nb();\n"); await at(1, 20); await send(two); await same("a mosaic does not go into a single target", `${l31}\nconst imagingTargets = [\n${rows(two)}];\nb();\n`);
await start("a();\nOLD();\nb();\n"); await at(2, 1, 2, 7); await send(m31); await same("replaces a selection", `a();\n${l31}\nb();\n`);
await start(`a();\n${l31}\nb();\n`); await at(1, 1, 3, 5); await send(m42); await same("also one that holds a target, whose name is free again", `${l42}\n`);
await start(""); await send(m31); await same("works in an empty script", l31 + "\n");
await start("a();\r\n" + l31 + "\r\nb();\r\n"); await at(2, 9); await send(two); await same("keeps Windows line ends", `a();\n${l31}\nconst imagingTargets = [\n${rows(two)}];\nb();\n`.replaceAll("\n", "\r\n"));
await send({ type: "includes", files: [{ path: "C:\\lib\\t.js", text: l31 }], missing: {}, available: [] }); await start(""); await send(m42); await same("a name from an included file is not free", n(l42, 2) + "\n");
// An included file in the editor, beside the others that the main script includes
await send({ type: "includes", files: [{ path: "C:\\lib\\tools.js", text: "const gain = 100;\nasync function focus() {}\n" }], missing: {}, available: [] });
await start("const seconds = 60;\n/** Takes frames */\nasync function shoot(times) {\n  await focus();\n  for (let i = 0; i < times; i++) await nina.TakeExposure({ ExposureTime: seconds, Gain: gain });\n}\n"); await clean("an included file on its own has no mistakes");
is("no page errors", errors.length === 0, errors.join("\n")); await browser.close(); server.close(); process.exit(bad);
