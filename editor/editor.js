// The page inside the panel's Edit mode. It holds no files: the panel sends the text in and asks for it back.
import * as monaco from "monaco-editor/editor/editor.api.js";
import "monaco-editor/features/register.all.js";
import "monaco-editor/languages/definitions/javascript/register.js";
import "monaco-editor/languages/definitions/typescript/register.js";
import * as ts from "monaco-editor/languages/features/typescript/register.js";

self.MonacoEnvironment = { getWorker: (_, label) => new Worker(label === "javascript" || label === "typescript" ? "ts.worker.js" : "editor.worker.js") };
const host = window.chrome?.webview ?? { postMessage: m => (window.sent ??= []).push(m), addEventListener: (_, f) => (window.receive = data => f({ data })) };

const js = ts.javascriptDefaults;
js.setCompilerOptions({
  allowJs: true, checkJs: true, allowNonTsExtensions: true, noEmit: true, strict: false,
  target: ts.ScriptTarget.ESNext, module: ts.ModuleKind.ESNext, moduleDetection: 2 /* by extension: .mjs is a module, so await works at the top; .js shares its names, as included files do */,
  lib: ["esnext"], // no browser functions: scripts have none
});
js.setDiagnosticsOptions({ noSemanticValidation: false, noSyntaxValidation: false, noSuggestionDiagnostics: false });
js.setEagerModelSync(true);

const libs = { nina: "", files: [], available: [] };
let notFound = {};
function setLibs() {
  const names = [...libs.available.map(n => JSON.stringify(n)), "(string & {})"].join(" | ");
  const include = `/** Runs another JavaScript file here, once. Its top-level functions, constants and classes can then be used in this script.\n *\n * Looks in this script's folder first, then in the script folders of the plugin's options. */\ndeclare function include(file: ${names}): void;`;
  js.setExtraLibs([{ content: libs.nina, filePath: "file:///nina.d.ts" }, { content: include, filePath: "file:///include.d.ts" }, ...libs.files]);
  checkAwait(); // what a call gives is known from the types
}

let editor, saved = 0, quiet = false;
const uri = monaco.Uri.parse("file:///script.mjs");
const model = monaco.editor.createModel("", "javascript", uri);
model.updateOptions({ tabSize: 2, insertSpaces: true });

const actions = {
  theme({ dark, back, fore, line }) {
    monaco.editor.defineTheme("nina", { base: dark ? "vs-dark" : "vs", inherit: true, rules: [], colors: { "editor.background": back, "editor.foreground": fore, "editor.lineHighlightBorder": line, "editorGutter.background": back } });
    monaco.editor.setTheme("nina"); document.body.style.background = document.getElementById("e").style.background = back;
  },
  types({ text }) { libs.nina = text; setLibs(); },
  includes({ files, missing, available }) {
    others = files.map(f => f.text);
    libs.files = files.map((f, i) => ({ content: f.text, filePath: `file:///include${i}/${f.path.split(/[\\/]/).pop()}` }));
    libs.available = available; notFound = missing; setLibs(); checkIncludes();
  },
  // A new file starts a new undo history. An edit made outside NINA can be undone.
  text({ text, fresh }) {
    quiet = true;
    if (fresh) model.setValue(text); else { model.pushStackElement(); model.pushEditOperations([], [{ range: model.getFullModelRange(), text }], () => null); model.pushStackElement(); }
    saved = model.getAlternativeVersionId(); quiet = false;
  },
  dirtyText({ text }) { quiet = true; model.setValue(text); saved = -1; quiet = false; },
  saved({ version }) { saved = version; changed(); },
  line({ line }) { editor.revealLineInCenter(line); editor.setPosition({ lineNumber: line, column: model.getLineFirstNonWhitespaceColumn(line) || 1 }); },
  focus() { editor.focus(); },
  insert,
};
host.addEventListener("message", e => actions[e.data.type]?.(e.data));

// Targets from NINA's Framing page.
const fields = ["name", "ra", "dec", "rotation"];
const literal = t => `{ ${fields.map(f => `${f}: ${JSON.stringify(t[f])}`).join(", ")} }`;
const comment = /\/\/[^\n]*|\/\*[^]*?\*\//y, string = /"(?:\\[^]|[^"\\])*"|'(?:\\[^]|[^'\\])*'|`(?:\\[^]|[^`\\])*`/y;
const at = (re, text, i) => { re.lastIndex = i; return re.exec(text)?.[0].length ?? 0; };
/** The end of whatever starts at `i`: a comment, a string, a pair of brackets with all inside it, or one character. -1 if it is never closed. */
function past(text, i) {
  const n = at(comment, text, i) || at(string, text, i); if (n) return i + n;
  if (!"{[(".includes(text[i])) return i + 1;
  for (i++; i < text.length && !"}])".includes(text[i]);) { i = past(text, i); if (i < 0) return -1; }
  return i < text.length ? i + 1 : -1;
}
/** The parts between the commas of an object or array, without the comments and spaces around them. */
function parts(text) {
  const all = []; let from = -1, to = 0;
  for (let i = 1; i < text.length; i = past(text, i)) {
    if (text[i] === "," || i === text.length - 1) { if (from >= 0) all.push({ from, to, text: text.slice(from, to) }); from = -1; }
    else if (!/\s/.test(text[i]) && !at(comment, text, i)) { if (from < 0) from = i; to = past(text, i); }
  }
  return all;
}
const splice = (text, edits) => edits.sort((a, b) => b.from - a.from).reduce((t, e) => t.slice(0, e.from) + e.text + t.slice(e.to), text);
/** One target with a new name, position and angle. Other settings beside them stay. */
function retarget(text, target) {
  const edits = [], missing = new Set(fields);
  for (const p of parts(text)) {
    const m = /^(?:(\w+)|"(\w+)"|'(\w+)')\s*:\s*/.exec(p.text), f = m?.[1] ?? m?.[2] ?? m?.[3];
    if (missing.delete(f)) edits.push({ from: p.from + m[0].length, to: p.to, text: JSON.stringify(target[f]) });
  }
  if (missing.size) edits.push({ from: 1, to: 1, text: [...missing].map(f => ` ${f}: ${JSON.stringify(target[f])},`).join("") });
  return splice(text, edits);
}
/** True for { ra: ..., dec: ... }, whatever else is in it. */
const isTarget = text => { if (text[0] !== "{" || past(text, 0) !== text.length) return false; const keys = parts(text).map(p => /^["']?(\w+)["']?\s*:/.exec(p.text)?.[1]); return keys.includes("ra") && keys.includes("dec"); };
/** Every const, let or var that holds a target or a list of them: where its lines begin and end, and where its value is. */
function declared(text) {
  const all = [];
  for (const m of text.matchAll(/^[ \t]*(?:export[ \t]+)?(?:const|let|var)[ \t]+([\w$]+)[ \t]*=[ \t]*(?=[{[])/gm)) {
    const start = m.index + m[0].length, end = past(text, start); if (end < 0) continue;
    const value = text.slice(start, end), rows = value[0] === "[" ? parts(value) : null;
    if (rows ? !rows.every(r => isTarget(r.text)) || rows.length === 0 && !m[1].startsWith("imagingTargets") : !isTarget(value)) continue;
    const stop = text.indexOf("\n", end); all.push({ name: m[1], from: m.index, to: stop < 0 ? text.length : stop, start, end, value, rows });
  }
  return all;
}
let others = []; // the texts of included files, whose names are shared with this one
/** imagingTarget, or with the next free number behind it. */
function free(name, text) {
  const taken = n => [text, ...others].some(t => new RegExp(`^[ \\t]*(?:export[ \\t]+)?(?:const|let|var|(?:async[ \\t]+)?function|class)[ \\t]+${n}(?![\\w$])`, "m").test(t));
  let n = name; for (let i = 2; taken(n); i++) n = name + i; return n;
}
/** Updates the target that the cursor is in. Anywhere else it adds a new one, and leaves the cursor below it, ready for the next. */
function insert({ name, mosaic, targets }) {
  const text = model.getValue(), eol = model.getEOL(), what = mosaic ? `${targets.length} panels of ${name}` : name;
  const tell = t => host.postMessage({ type: "inserted", text: t });
  const code = pad => mosaic ? `[${eol}${targets.map(t => `${pad}  ${literal(t)},${eol}`).join("")}${pad}]` : literal(targets[0]);
  const range = (a, b) => monaco.Range.fromPositions(model.getPositionAt(a), model.getPositionAt(b));
  const apply = (edits, place) => { editor.pushUndoStop(); editor.executeEdits("framing", edits); editor.pushUndoStop(); editor.setPosition(place()); editor.revealPositionInCenterIfOutsideViewport(editor.getPosition()); editor.focus(); };
  const indent = at => /^[ \t]*/.exec(text.slice(at))[0];
  const sel = editor.getSelection(), first = model.getOffsetAt(sel.getStartPosition()), last = model.getOffsetAt(sel.getEndPosition());

  const all = declared(text), here = all.find(d => first >= d.from && last <= d.to);
  if (here) {
    // One target goes into the row of a list that the cursor is on
    const rows = (here.rows ?? []).map(r => ({ ...r, from: r.from + here.start, to: r.to + here.start })), line = n => model.getPositionAt(n).lineNumber;
    const near = rows.filter(r => line(r.from) <= sel.startLineNumber && line(r.to) >= sel.endLineNumber), row = near.length === 1 ? near[0] : near.find(r => first >= r.from && last <= r.to);
    const next = mosaic !== !!here.rows ? (row && !mosaic ? { ...row, text: retarget(row.text, targets[0]), old: row.text } : null)
      : { from: here.start, to: here.end, old: here.value, text: !mosaic ? retarget(here.value, targets[0]) : rows.length === targets.length ? splice(here.value, here.rows.map((r, i) => ({ ...r, text: retarget(r.text, targets[i]) }))) : code(indent(here.from)) };
    if (next) {
      const whose = row && !mosaic ? `The target on this line of ${here.name}` : here.name, same = next.text === next.old, at = sel.getStartPosition();
      apply(same ? [] : [{ range: range(next.from, next.to), text: next.text }], () => model.validatePosition(at));
      return tell(same ? `${whose} already matches the framing` : `${whose} is now ${what}`);
    }
  }

  // A line of its own: in place of a selection, on an empty line, above a line that the cursor is in front of, or else below it
  const v = free(mosaic ? "imagingTargets" : "imagingTarget", text.slice(0, first) + text.slice(last));
  const lineStart = text.lastIndexOf("\n", first - 1) + 1, lineEnd = lineStart + model.getLineContent(sel.startLineNumber).length, line = text.slice(lineStart, lineEnd);
  const before = text.slice(lineStart, first).trim() === "";
  let from, to, pad = indent(lineStart);
  if (here) { from = to = here.to - (text[here.to - 1] === "\r" ? 1 : 0); pad = indent(here.from); }
  else if (!sel.isEmpty()) { from = before ? lineStart : first; to = last; }
  else if (line.trim() === "") { from = lineStart; to = lineEnd; }
  else if (before) { from = to = lineStart; if (/^\s*[}\])]/.test(line)) pad = indent(text.lastIndexOf("\n", text.slice(0, lineStart).trimEnd().length - 1) + 1); }
  else from = to = lineEnd;
  const lead = from > 0 && text[from - 1] !== "\n" ? eol : "", rest = text.slice(to), own = /^[ \t]*(\r?\n|$)/.exec(rest);
  // The cursor must not land on a target that is already there, because the next copy would then replace it
  const after = own ? to + own[0].length : to, crowded = all.some(d => d !== here && d.from <= after && after <= d.to && d.from >= last);
  const added = lead + `${pad}const ${v} = ${code(pad)};`, tail = own ? (own[1] ? "" : eol) + (crowded ? eol : "") : eol + (crowded ? eol : "");
  apply([{ range: range(from, to), text: added + tail }], () => ({ lineNumber: model.getPositionAt(from + added.length).lineNumber + 1, column: 1 }));
  tell(`Copied ${what} to ${v}`);
}

function changed() { host.postMessage({ type: "dirty", dirty: model.getAlternativeVersionId() !== saved }); }
/** Called by the panel when it needs the text, to save or to run. */
window.current = () => ({ text: model.getValue(), version: model.getAlternativeVersionId() });

editor = monaco.editor.create(document.getElementById("e"), {
  model, automaticLayout: true, minimap: { enabled: false }, fontSize: 13, scrollBeyondLastLine: false, wordBasedSuggestions: "off",
  fixedOverflowWidgets: true, tabSize: 2, renderLineHighlight: "line", suggest: { showWords: false }, quickSuggestions: { other: true, comments: false, strings: true },
  stickyScroll: { enabled: false }, padding: { top: 4 },
});
editor.addCommand(monaco.KeyMod.CtrlCmd | monaco.KeyCode.KeyS, () => host.postMessage({ type: "save" }));
editor.addCommand(monaco.KeyCode.F5, () => host.postMessage({ type: "run" }));

// Offers a call's settings, and a text setting's choices, without being asked
editor.onDidType(t => {
  const at = editor.getPosition(), before = model.getValueInRange({ startLineNumber: at.lineNumber, startColumn: 1, endLineNumber: at.lineNumber, endColumn: at.column });
  if (/["']$/.test(t) && /(:\s*|from\(|include\()["']$/.test(before) || t === " " && /\bnina\b[^;]*\(\{([^{}]*,)? $/.test(before)) editor.trigger("type", "editor.action.triggerSuggest", {});
});

let draft; // keeps unsaved work safe if NINA closes
model.onDidChangeContent(() => { if (quiet) return; changed(); clearTimeout(draft); draft = setTimeout(() => host.postMessage({ type: "draft", text: model.getValue() }), 1000); });

// Forgetting await is the easiest mistake to make here, so it is marked. ts.worker.js finds the places.
let check, checks = 0, unawaited = [];
function checkAwait() { clearTimeout(check); check = setTimeout(missingAwait, 300); }
async function missingAwait() {
  const run = ++checks, version = model.getVersionId(); let found;
  try { found = await (await (await ts.getJavaScriptWorker())(uri)).missingAwait(uri.toString()); }
  catch (e) { if (run === checks) console.warn("await check: " + e); return; }
  if (run !== checks || version !== model.getVersionId()) return; // the text has changed since, and is checked again
  unawaited = found.map(f => {
    const a = model.getPositionAt(f.from), b = model.getPositionAt(f.to);
    return { severity: monaco.MarkerSeverity.Warning, message: f.message, startLineNumber: a.lineNumber, startColumn: a.column, endLineNumber: b.lineNumber, endColumn: b.column, edits: f.edits, version };
  });
  monaco.editor.setModelMarkers(model, "await", unawaited.map(({ edits, version, ...m }) => m));
}
monaco.languages.registerCodeActionProvider("javascript", {
  provideCodeActions(m, _, context) {
    const same = (a, b) => ["message", "startLineNumber", "startColumn", "endLineNumber", "endColumn"].every(k => a[k] === b[k]);
    const able = m === model ? unawaited.filter(u => u.edits.length && u.version === model.getVersionId()) : [], here = able.filter(u => context.markers.some(x => same(x, u)));
    const action = (title, marks, preferred) => {
      const edits = new Map(marks.flatMap(u => u.edits).map(e => [e.at + e.text, e])); // one async is enough for a function with several calls
      return { title, kind: "quickfix", isPreferred: preferred, diagnostics: context.markers.filter(x => marks.some(u => same(x, u))), edit: { edits: [...edits.values()].map(e => ({ resource: uri, versionId: model.getVersionId(), textEdit: { range: monaco.Range.fromPositions(model.getPositionAt(e.at)), text: e.text } })) } };
    };
    const actions = here.map(u => action(u.edits.length > 1 ? "Add await and make the function async" : "Add await", [u], true));
    if (here.length && able.length > 1) actions.push(action(`Add all ${able.length} missing awaits`, able, false));
    return { actions, dispose() {} };
  },
}, { providedCodeActionKinds: ["quickfix"] });
model.onDidChangeContent(checkAwait);
// The panel finds the files. This page only knows the names.
let asked = "[]";
function includeCalls() {
  return [...model.getValue().matchAll(/^(?!\s*(\/\/|\*)).*?\binclude\(\s*(["'`])([^"'`$\n]+)\2/gm)].map(m => ({ name: m[3], end: m.index + m[0].length }));
}
function askIncludes() {
  const names = [...new Set(includeCalls().map(c => c.name))], key = JSON.stringify(names);
  if (key !== asked) { asked = key; host.postMessage({ type: "includes", names }); }
  checkIncludes();
}
function checkIncludes() {
  monaco.editor.setModelMarkers(model, "include", includeCalls().filter(c => Object.hasOwn(notFound, c.name)).map(c => {
    const b = model.getPositionAt(c.end), a = model.getPositionAt(c.end - c.name.length - 2);
    return { severity: monaco.MarkerSeverity.Error, message: notFound[c.name], startLineNumber: a.lineNumber, startColumn: a.column, endLineNumber: b.lineNumber, endColumn: b.column };
  }));
}
let asking;
model.onDidChangeContent(() => { clearTimeout(asking); asking = setTimeout(askIncludes, 400); });
setLibs();
window.monacoForTests = { monaco, editor, model };
host.postMessage({ type: "ready" });
