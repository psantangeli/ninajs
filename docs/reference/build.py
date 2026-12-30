"""Writes reference.html, prints it with Chrome twice (the second time with page numbers) and saves the PDF."""
import sys, re, html, json, subprocess, os, collections
from entries import *
out, work = sys.argv[1], sys.argv[2]
labels = {e["name"]: e["label"] for e in json.load(open(sys.argv[3])) if e["label"]}
ids = {e["name"]: e["name"] for e in E} | {f[0]: f[0].replace(".", "-") for f in F} | {t[0]: "type-" + t[0] for t in T}
tnames = {"RaDec": "RA/Dec", "AltAz": "Alt/Az", "AltitudeData": "Altitude settings", "Comparison": "comparison", "Binning": "{ X, Y }", "TimeName": "time name"}
esc = html.escape
def rich(s):
    parts = re.split(r"(`[^`]+`)", s); r = ""
    for p in parts:
        if p.startswith("`") and len(p) > 1: r += f"<code>{esc(p[1:-1], quote=False)}</code>"; continue
        p = esc(p, quote=False).replace(" x ", " × ")
        p = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", p)
        p = re.sub(r"\[\[#([\w-]+)\|(.+?)\]\]", r'<a href="#\1">\2</a>', p)
        def link(m):
            k = m[1]; return f'<a href="#{ids[k]}">{tnames[k]}</a>' if k in tnames else f'<a href="#{ids[k]}"><code>{k}</code></a>'
        r += re.sub(r"\[\[(.+?)\]\]", link, p)
    return r
KW = r"\b(await|async|const|let|for|of|if|else|return|true|false|new|while|try|catch)\b"
def code(s):
    r = ""
    for m in re.finditer(r"(//[^\n]*)|(\"(?:\\.|[^\"\\])*\"|'(?:\\.|[^'\\])*'|`[^`]*`)|([A-Za-z_][\w.]*)|(\d[\d.]*)|(.|\n)", s):
        t = esc(m[0], quote=False)
        r += f'<i class="c">{t}</i>' if m[1] else f'<i class="s">{t}</i>' if m[2] else f'<i class="k">{t}</i>' if m[3] and re.fullmatch(KW, m[3]) else f'<i class="n">{t}</i>' if m[4] else t
    return f"<pre>{r}</pre>"
def table(ps, defaults=True):
    if not ps: return ""
    d = defaults and any(p[2] for p in ps)
    r = '<table class="p"><thead><tr><th>Parameter</th><th>Type</th>' + ("<th>Default</th>" if d else "") + "<th>Meaning</th></tr></thead><tbody>"
    for n, t, df, m in ps:
        dv = f"<code>{esc(df, quote=False)}</code>" if re.fullmatch(r'-?[\d.]+|true|false|"[^"]*"', df) else rich(df.replace(" x ", " × "))
        r += f"<tr><td><code class=pn>{esc(n)}</code></td><td>{rich('whole number' if t == 'int' else t)}</td>" + (f"<td>{dv}</td>" if d else "") + f"<td>{rich(m)}</td></tr>"
    return r + "</tbody></table>"
def notes(ns): return "<ul>" + "".join(f"<li>{rich(n)}</li>" for n in ns) + "</ul>" if ns else ""
def entry(e):
    pre = {INS: "nina.", TRI: "nina.triggers.", CON: "nina.conditions."}[e["kind"]]
    lab = labels.get(e["name"]); meta = [f"In the sequencer: <b>{esc(lab)}</b>"] if lab else []
    if e["needs"]: meta.append(f"Needs: {esc(e['needs'])}")
    return f'''<section class="e"><div class="keep"><h3 id="{ids[e['name']]}"><span>{pre}</span>{e["name"]}</h3><p class="lead">{rich(e["text"])}</p>{f'<p class="meta">{" &nbsp;·&nbsp; ".join(meta)}</p>' if meta else ""}</div>
{table(e["params"]) or '<p class="none">No parameters of its own.</p>'}{notes(e["notes"])}{code(e["ex"]) if e["ex"] else ""}</section>'''
def func(f):
    n, sig, t, ps, ns, ex = f
    return f'<section class="e"><div class="keep"><h3 id="{ids[n]}">{n}</h3><p class="lead">{rich(t)}</p><pre class="sig">{esc(sig, quote=False)}</pre></div>{table(ps)}{notes(ns)}{code(ex)}</section>'
def shared(t):
    n, title, tx, ps, ns, ex = t; extra = ""
    if n == "Comparison": extra = '<table class="p"><thead><tr><th>Value</th><th>Meaning</th></tr></thead><tbody>' + "".join(f'<tr><td><code>"{a}"</code></td><td>{b}</td></tr>' for a, b in [("GREATER_THAN", "above"), ("GREATER_THAN_OR_EQUAL", "at or above"), ("LESS_THAN", "below"), ("LESS_THAN_OR_EQUAL", "at or below")]) + "</tbody></table>"
    if n == "TimeName": extra = '<table class="p"><thead><tr><th>Name</th><th>Meaning</th></tr></thead><tbody>' + "".join(f'<tr><td><code>"{a}"</code></td><td>{rich(b)}</td></tr>' for a, b in TIMES) + "</tbody></table>"
    return f'<section class="e"><div class="keep"><h3 class="plain" id="{ids[n]}">{title}</h3><p class="lead">{rich(tx)}</p></div>{table(ps)}{extra}{notes(ns)}{code(ex) if ex else ""}</section>'
def groups(kind):
    g = collections.OrderedDict()
    for e in E:
        if e["kind"] == kind: g.setdefault(e["cat"], []).append(e)
    return g
slug = lambda s: "g-" + re.sub(r"\W+", "-", s.lower())

def build(pages):
    pg = lambda i: f'<span class="pg">{pages.get(i, "")}</span>'
    def toc_part(i, title, subs):
        return f'<div class="tp"><a class="t1" href="#{i}">{title}{pg(i)}</a>' + "".join(f'<a class="t2" href="#{a}"><span class="tn">{b}</span>{pg(a)}</a>' for a, b in subs) + "</div>"
    toc = [toc_part("basics", "Basics", [("calls", "Calling an element"), ("errors", "Errors"), ("everywhere", "Settings that every instruction has"), ("js", "What JavaScript can use")]),
      toc_part("panel", "The panel", [("prompt", "The prompt"), ("follow", "Following a script"), ("framing", "Copy from Framing")]),
      toc_part("functions", "Functions of the plugin", [(ids[f[0]], f"<code>{f[0]}</code>") for f in F])]
    body = []
    for kind, i, title, intro in [(INS, "instructions", "Instructions", "Each is called as `await nina.Name({ ... })`."), (TRI, "triggers", "Triggers", "Each is added as `nina.triggers.Name({ ... })`, without `await`, and lasts until its block ends. See [[nina.triggers]]."), (CON, "conditions", "Conditions", "Each works in two places: `nina.conditions.Name({ ... })` for a loop, see [[nina.loopWhile]], and `nina.when.Name({ ... })` for a single question, see [[nina.when]].")]:
        g = groups(kind); subs = []
        body.append(f'<h1 id="{i}">{title}</h1><p>{rich(intro)}</p>')
        for cat, es in g.items():
            subs.append((slug(cat), cat)); body.append(f'<h2 id="{slug(cat)}">{cat}</h2>' + "".join(entry(e) for e in es))
        if kind == INS:
            subs.append(("containers", "Instruction sets"))
            body.append('<div class="whole"><h2 id="containers">Instruction sets</h2><p>NINA\'s instruction sets can be called by name, but a script cannot put anything into them. Use a function instead.</p><table class="p"><thead><tr><th>NINA\'s set</th><th>In a script</th></tr></thead><tbody>'
              + "".join(f'<tr><td><code>{a}</code></td><td>{rich(f"[[{b}]]") if b else "Not useful in a script"}</td></tr>' for a, b in CONTAINERS) + "</tbody></table></div>")
        toc.append(toc_part(i, title, subs))
    toc.append(toc_part("shared", "Shared values", [(ids[t[0]], t[1]) for t in T])); toc.append(toc_part("index", "Index", []))
    # Index: names, parameters, and the names shown in NINA's sequencer
    ix = collections.defaultdict(list)
    for f in F: ix[(f[0], "c")].append((ids[f[0]], None))
    for e in E:
        ix[(e["name"], "c")].append((ids[e["name"]], None))
        for p in e["params"]: ix[(p[0], "p")].append((ids[e["name"]], e["name"]))
        if labels.get(e["name"], "").replace(" ", "").lower() not in ("", e["name"].lower()): ix[(labels[e["name"]], "l")].append((ids[e["name"]], e["name"]))
    for t in T:
        for p in t[3]: ix[(p[0], "p")].append((ids[t[0]], t[1]))
    for a in ("ErrorBehavior", "Attempts"): ix[(a, "p")].append(("everywhere", "every instruction"))
    for a, b in CONTAINERS: ix[(a, "c")].append(("containers", None))
    rows, letter = "", ""
    for (n, k), to in sorted(ix.items(), key=lambda x: (x[0][0].removeprefix("nina.").lower(), x[0][1])):
        L = n.removeprefix("nina.")[0].upper()
        if L != letter: letter = L; rows += f'<div class="il">{L}</div>'
        head = f"<code>{esc(n)}</code>" if k != "l" else esc(n)
        if to[0][1] is None: rows += f'<div class="ix"><a href="#{to[0][0]}">{f"<b>{head}</b>"}{pg(to[0][0])}</a></div>'
        elif len(to) == 1: rows += f'<div class="ix"><a href="#{to[0][0]}"><span>{head}<span class="in">{esc(to[0][1])}</span></span>{pg(to[0][0])}</a></div>'
        else: rows += f'<div class="ix"><div>{head}</div>' + "".join(f'<a class="sub" href="#{a}"><span>{esc(b)}</span>{pg(a)}</a>' for a, b in to) + "</div>"
    basics = f'''<h1 id="basics">Basics</h1>
<h2 id="calls">Calling an element</h2>
<p>Everything in NINA's advanced sequencer has the same name in a script. Its settings go into one object, in braces, by name. The order does not matter, and a setting you leave out keeps its default.</p>
{code('''// An instruction, always with await
await nina.TakeExposure({ ExposureTime: 60, Gain: 100 });
// An instruction with nothing to set
await nina.ParkScope();
// A trigger, without await
nina.triggers.AutofocusAfterExposures({ AfterExposures: 10 });''')}
<ul><li>Names are case sensitive: {rich("`AfterExposures`, not `afterExposures`")}. A wrong name is an error that lists the right ones.</li>
<li>Settings always need their names and braces: {rich("`nina.WaitForTimeSpan({ Time: 5 })`, not `nina.WaitForTimeSpan(5)`")}.</li>
<li>Where the type says "whole number", a value such as 2.5 is an error.</li>
<li>An instruction gives back {rich('`"FINISHED"` or `"SKIPPED"`')}.</li>
<li>Only one instruction runs at a time. To run several, use {rich("[[nina.parallel]]")}.</li></ul>
<h2 id="errors">Errors</h2>
<p>If an instruction fails, for example because its device is not connected, the script gets an error at that line. It stops the script, unless you catch it:</p>
{code("""try {
  await nina.RunAutofocus();
} catch (e) {
  nina.log("Going on without autofocus:", e.message);
}""")}
<p>Triggers are different. A trigger that fails is written to NINA's log, and the script goes on.</p>
<h2 id="everywhere">Settings that every instruction has</h2>
<p>Triggers and conditions do not have these.</p>
{table([("Attempts", "int", "1", "How often to try before giving up. A device that is not connected fails at once."), ("ErrorBehavior", "text", '"ContinueOnError"', "What else happens when the instruction fails. See below.")])}
<table class="p whole"><thead><tr><th>ErrorBehavior</th><th>In a script</th></tr></thead><tbody>
<tr><td><code>"ContinueOnError"</code></td><td>The script gets the error, as described above.</td></tr>
<tr><td><code>"SkipInstructionSetOnError"</code></td><td>Ends the block around the instruction without an error. The script goes on after that block.</td></tr>
<tr><td><code>"AbortOnError"</code></td><td>Stops the whole run. {rich("[[nina.atEnd]]")} functions still run.</td></tr>
<tr><td><code>"SkipToSequenceEndInstructions"</code></td><td>Stops the script. Inside a NINA sequence, NINA goes on with the sequence's End area.</td></tr></tbody></table>
{code('await nina.Center({ Attempts: 3 });')}
<p class="fine">Some elements accept a few more settings that NINA or the plugin manages: {rich("`Inherited`, `HasDsoParent`, `ExposureCount`, `CompletedIterations`, `Name`, `IsExpanded`")}. Leave them out.</p>
<h2 id="js">What JavaScript can use</h2>
<p>The whole JavaScript language, but not the extras of a browser or of Node: there is no {rich("`setTimeout`, `fetch` or `import`, and `console.log` in a script writes nowhere")}. Use {rich("[[WaitForTimeSpan]], [[nina.log]], [[ExternalScript]] and [[include]]")}.</p>'''
    keys = [("Enter", "Runs the command. If it is not finished, for example after an open brace, Enter adds a line."), ("Shift+Enter", "Adds a line."), ("Tab", "Completes names, settings, file names in `include` and switch names."), ("Up, Down", "Bring back earlier commands. The last 200 are kept, also when NINA is closed."), ("Esc", "Clears the line."), ("Ctrl+L", "Clears the log.")]
    panel = f'''<h1 id="panel">The panel</h1><p>The JavaScript tab on NINA's Imaging page. This chapter covers what matters for writing scripts and commands.</p>
<h2 id="prompt">The prompt</h2>
<p>The line under the log runs JavaScript as you type it. Everything in this document works there too.</p>
{code("""const seconds = 5
nina.TakeExposure({ ExposureTime: seconds })
include("camera-tools")
nina.when.AboveHorizonCondition({ Data: { Coordinates: { RAHours: 5, DecDegrees: -5 } } })""")}
<table class="p whole"><thead><tr><th>Key</th><th>What it does</th></tr></thead><tbody>{"".join(f"<tr><td>{a}</td><td>{rich(b)}</td></tr>" for a, b in keys)}</tbody></table>
<ul><li>All commands share one session: variables, functions, included files and triggers stay until <b>Reset</b>. A script that you start has a session of its own and sees none of them.</li>
<li>{rich("`$_` is the result of the last command.")}</li>
<li>{rich("`await` may be left out for the last instruction of a command. Between instructions in one command you still need it.")}</li>
<li>{rich("`const` and `let` may declare the same name again. Names that an included file declared are the exception.")}</li>
<li>{rich("`console.log` writes to the log here, like [[nina.log]].")}</li>
<li>Triggers that you add act only while a command runs.</li>
<li>{rich("[[nina.atEnd]] outside a block runs its function at Reset.")}</li>
<li>A file that you change after including it needs Reset before it can be included again.</li>
<li><b>Stop</b> ends the command and keeps the session.</li>
<li>The prompt waits while a script runs. While NINA runs a sequence or an exposure of its own, only commands without instructions work.</li></ul>
<h2 id="follow">Following a script</h2>
<ul><li>The panel shows the file and line that is running, also inside included files. <b>Back to</b> returns to the script you started, and <b>Go to</b> follows again.</li>
<li>After an error or Stop, that file and line stay in view, and <b>Edit</b> opens the file there. <b>Start</b> always runs the main script.</li>
<li>{rich("With [[nina.parallel]] the panel follows one of the functions.")}</li></ul>
<h2 id="framing">Copy from Framing</h2>
<p>This button in Edit mode writes what is framed on NINA's Framing page into the script, as a constant for {rich("[[nina.target]]")}:</p>
{code(FRAMED)}
<p>A mosaic becomes an array of such targets:</p>
{code(MOSAIC)}
<ul><li>With the cursor inside a target, the button updates that target and keeps its name. Anywhere else it adds a new one, {rich("`imagingTarget2` and so on")}.</li></ul>'''
    css = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "style.css")).read()
    return f'''<!doctype html><html lang="en"><head><meta charset="utf-8"><title>NINA JavaScript reference</title><style>{css}</style></head><body>
<header><div class="title">NINA JavaScript reference</div><p>Every built-in instruction, trigger and condition of NINA's advanced sequencer, and the functions of the JavaScript plugin, with their parameters.</p>
<p class="fine">For NINA 3.2.0.9001 and JavaScript plugin 0.8.2 &nbsp;·&nbsp; 29 December 2026 &nbsp;·&nbsp; Elements from other plugins are not included. {rich("[[nina.list]]")} shows theirs.</p></header>
<div class="tl">Contents</div><nav>{"".join(toc)}</nav>
{basics}{panel}<h1 id="functions">Functions of the plugin</h1>{"".join(func(f) for f in F)}
{"".join(body)}<h1 id="shared">Shared values</h1><p>Settings that several elements use.</p>{"".join(shared(t) for t in T)}
<h1 id="index">Index</h1><p>Bold entries are elements and functions. Plain names in code type are parameters. The rest are the names that NINA's sequencer shows.</p><div class="index">{rows}</div></body></html>'''

FOOT = '<div style="width:100%;font:7.5px Inter,sans-serif;color:#667;padding:0 0.75in;display:flex;justify-content:space-between"><span>NINA JavaScript reference</span><span class="pageNumber"></span></div>'
def chrome(src, pdf):
    js = os.path.join(work, "print.mjs"); open(js, "w").write(PRINT)
    subprocess.run(["node", js, src, pdf, FOOT], check=True, timeout=100)
PRINT = r'''
import { spawn } from "node:child_process"; import fs from "node:fs"; import os from "node:os"; import path from "node:path";
const [src, pdf, foot] = process.argv.slice(2), dir = fs.mkdtempSync(path.join(os.tmpdir(), "print-"));
const p = spawn("google-chrome", ["--headless=new", "--no-sandbox", "--disable-gpu", "--remote-debugging-pipe", "--user-data-dir=" + dir, "about:blank"], { stdio: ["ignore", "ignore", "ignore", "pipe", "pipe"] });
let n = 0, buf = ""; const wait = new Map(), on = new Map();
p.stdio[4].on("data", d => { buf += d; let i; while ((i = buf.indexOf("\0")) >= 0) { const m = JSON.parse(buf.slice(0, i)); buf = buf.slice(i + 1); if (m.id) { wait.get(m.id)(m); } else on.get(m.method)?.(m); } });
const send = (method, params = {}, sessionId) => new Promise((ok, no) => { const id = ++n; wait.set(id, m => m.error ? no(Error(method + ": " + m.error.message)) : ok(m.result)); p.stdio[3].write(JSON.stringify({ id, method, params, sessionId }) + "\0"); });
const { targetId } = await send("Target.createTarget", { url: "about:blank" }); const { sessionId: s } = await send("Target.attachToTarget", { targetId, flatten: true });
await send("Page.enable", {}, s); const loaded = new Promise(r => on.set("Page.loadEventFired", r)); await send("Page.navigate", { url: "file://" + src }, s); await loaded;
await send("Runtime.evaluate", { expression: "document.fonts.ready.then(()=>1)", awaitPromise: true }, s);
const r = await send("Page.printToPDF", { paperWidth: 8.5, paperHeight: 11, marginTop: .7, marginBottom: .75, marginLeft: .75, marginRight: .75, printBackground: true, displayHeaderFooter: true, headerTemplate: "<span></span>", footerTemplate: foot, generateDocumentOutline: true, generateTaggedPDF: true }, s);
fs.writeFileSync(pdf, Buffer.from(r.data, "base64")); await send("Browser.close").catch(() => {}); if (p.exitCode === null) await new Promise(r => { p.on("exit", r); setTimeout(() => p.kill("SIGKILL"), 3000).unref(); }); fs.rmSync(dir, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); process.exit(0);
'''
def where(pdf):
    import pypdf
    r = pypdf.PdfReader(pdf); return {k.lstrip("/"): r.get_destination_page_number(d) + 1 for k, d in r.named_destinations.items()}
src = os.path.join(work, "reference.html"); pages = {}
for turn in range(4):
    open(src, "w").write(build(pages)); chrome(src, out); now = where(out)
    if now == pages: break
    pages = now
else: sys.exit("page numbers do not settle")
print("printed", turn + 1, "times,", len(pages), "destinations")
