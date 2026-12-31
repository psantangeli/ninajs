"""Writes reference.html, prints it with Chrome twice (the second time with page numbers) and saves the PDF."""
import sys, re, html, json, subprocess, os, collections
from entries import *
out, work = sys.argv[1], sys.argv[2]
labels = {e["name"]: e["label"] for e in json.load(open(sys.argv[3])) if e["label"]}
ids = {e["name"]: e["name"] for e in E} | {f[0]: f[0].replace(".", "-") for f in F} | {t[0]: "type-" + t[0] for t in T}
tnames = {"RaDec": "RA/Dec", "AltAz": "Alt/Az", "AltitudeData": "Altitude settings", "Comparison": "comparison", "Binning": "{ X, Y }", "TimeName": "time name", "Image": "Image values"}
esc = html.escape
def rich(s):
    s = re.sub(r"\[\[#([\w-]+)\|`(.+?)`\]\]", "\x01\\1|\\2\x02", s)
    parts = re.split(r"(`[^`]+`)", s); r = ""
    for p in parts:
        if p.startswith("`") and len(p) > 1: r += f"<code>{esc(p[1:-1], quote=False)}</code>"; continue
        p = esc(p, quote=False).replace(" x ", " × ")
        p = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", p)
        p = re.sub(r"\[\[#([\w-]+)\|(.+?)\]\]", r'<a href="#\1">\2</a>', p)
        def link(m):
            k = m[1]; return f'<a href="#{ids[k]}">{tnames[k]}</a>' if k in tnames else f'<a href="#{ids[k]}"><code>{k}</code></a>'
        r += re.sub(r"\[\[(.+?)\]\]", link, p)
    return re.sub("\x01(.+?)\\|(.+?)\x02", r'<a href="#\1"><code>\2</code></a>', r)
KW = r"\b(throw|await|async|const|let|for|of|if|else|return|true|false|new|while|try|catch)\b"
def code(s):
    r = ""
    for m in re.finditer(r"(//[^\n]*)|(\"(?:\\.|[^\"\\])*\"|'(?:\\.|[^'\\])*'|`[^`]*`)|([A-Za-z_][\w.]*)|(\d[\d.]*)|(.|\n)", s):
        t = esc(m[0], quote=False)
        r += f'<i class="c">{t}</i>' if m[1] else f'<i class="s">{t}</i>' if m[2] else f'<i class="k">{t}</i>' if m[3] and re.fullmatch(KW, m[3]) else f'<i class="n">{t}</i>' if m[4] else t
    return f"<pre>{r}</pre>"
def table(ps, defaults=True, head="Parameter"):
    if not ps: return ""
    d = defaults and any(p[2] for p in ps)
    r = '<table class="p"><thead><tr><th>' + head + '</th><th>Type</th>' + ("<th>Default</th>" if d else "") + "<th>Meaning</th></tr></thead><tbody>"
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
    return f'<section class="e"><div class="keep"><h3 class="plain" id="{ids[n]}">{title}</h3><p class="lead">{rich(tx)}</p></div>{table(ps, head="Value" if n == "Image" else "Parameter")}{extra}{notes(ns)}{code(ex) if ex else ""}</section>'
def groups(kind):
    g = collections.OrderedDict()
    for e in E:
        if e["kind"] == kind: g.setdefault(e["cat"], []).append(e)
    return g
slug = lambda s: "g-" + re.sub(r"\W+", "-", s.lower())

def rows2(h1, h2, rs): return f'<table class="p"><thead><tr><th>{h1}</th><th>{h2}</th></tr></thead><tbody>' + "".join(f"<tr><td>{a}</td><td>{b}</td></tr>" for a, b in rs) + "</tbody></table>"
def access():
    c = lambda t: f"<code>{esc(t, quote=False)}</code>"
    fsrows = "".join(f"<tr><td><code class=pn>{n}</code></td><td>{c(a)}</td><td>{g}</td><td>{rich(m)}</td></tr>" for n, a, g, m in FILES)
    return f'''<h1 id="access">Files and network</h1><h2 id="options">The plugin's options</h2>
<p>They are on NINA's Plugins page, under <b>JavaScript</b>. NINA keeps them with the active profile, so another profile can have other options.</p>
{rows2("Option", "Meaning", [("Script folders", rich("Where [[include]] looks after the script's own folder. One folder, or several with semicolons between them, as in PATH: `D:\\Scripts;D:\\Shared`. The first folder that has the file wins. The default is `Documents\\N.I.N.A\\JavaScript`.")), ("Network access (fetch)", rich("Off at first. Without it, `fetch` is an error.")), ("File access (fs)", rich("Off at first. Without it, `fs` is an error."))])}
<ul><li><b>File access reaches every file that you can open yourself.</b> Turn these on only for scripts that you trust.</li><li>A change counts at once, also for a script that is running.</li></ul>
<h2 id="network">Network: <code>fetch</code></h2><p>Asks a web address and gives its answer, as in a browser.</p><pre class="sig">await fetch("https://...", {{ ... }})</pre>
{table(FETCH)}<p>The answer has:</p>{table([(n, t, "", m) for n, t, m in ANSWER], head="Value")}
<ul><li>{rich("An error status such as 404 is not an error in the script. Test `ok`. No connection, or no answer in time, is an error.")}</li>
<li>{rich("Stop ends a `fetch`, and so does the end of its block.")}</li><li>Cookies and streaming do not exist here.</li></ul>
{code(ACCESS_EX["fetch"])}{code(ACCESS_EX["post"])}
<h2 id="files">Files: <code>fs</code></h2><p>{rich("Node's file functions. Load them at the top of the script, in one of two ways:")}</p>
{code('''const fs = require("fs");
import fs from "fs"; // Not at the prompt or in an included file''')}
<p>{rich("Each function has two forms. `fs.readFileSync(...)` answers at once. `await fs.promises.readFile(...)` lets the rest of the script go on, which only matters for large files or beside [[nina.parallel]].")}</p>
<table class="p"><thead><tr><th>Function</th><th>Parameters</th><th>Gives</th><th>Meaning</th></tr></thead><tbody>{fsrows}</tbody></table>
<ul><li>{rich("A path that is not complete, such as `hfr.csv`, starts at the main script's folder. In a script's text, write `D:/Astro/hfr.csv` or `D:\\\\Astro\\\\hfr.csv`.")}</li>
<li>{rich('`writeFile` and `appendFile` also take `{ flag: "wx" }`, which fails if the file exists.')}</li>
<li>{rich('Text can also be `"utf16le"`, `"latin1"`, `"base64"` or `"hex"` in place of `"utf8"`.')}</li>
<li>Node's forms with a callback do not exist here, and a folder with something in it cannot be deleted.</li></ul>
{code(ACCESS_EX["fs"])}{code(ACCESS_EX["json"])}
<p>{rich("An error has Node's code in `e.code`:")}</p>{rows2("Code", "Meaning", [(c(a), b) for a, b in CODES])}{code(ACCESS_EX["codes"])}
<div class="whole"><h2 id="paths">Paths: <code>path</code></h2><p>{rich('Takes paths apart and puts them together: `const path = require("path");`. It works without file access.')}</p>
<table class="p"><thead><tr><th>Function</th><th>Example</th><th>Gives</th></tr></thead><tbody>{"".join(f"<tr><td><code class=pn>{n}</code></td><td>{c(e)}</td><td>{g if ' ' in g else c(g)}</td></tr>" for n, e, g in PATHS)}</tbody></table></div>'''

def build(pages):
    pg = lambda i: f'<span class="pg">{pages.get(i, "")}</span>'
    def toc_part(i, title, subs):
        return f'<div class="tp"><a class="t1" href="#{i}">{title}{pg(i)}</a>' + "".join(f'<a class="t2" href="#{a}"><span class="tn">{b}</span>{pg(a)}</a>' for a, b in subs) + "</div>"
    toc = [toc_part("basics", "Basics", [("calls", "Calling an element"), ("errors", "Errors"), ("everywhere", "Settings that every instruction has"), ("js", "What JavaScript can use")]),
      toc_part("panel", "The panel", [("pause", "Pause and Stop"), ("prompt", "The prompt"), ("follow", "Following a script"), ("framing", "Copy from Framing")]),
      toc_part("functions", "Functions of the plugin", [(ids[f[0]], f"<code>{f[0]}</code>") for f in F])]
    body = []
    for kind, i, title, intro in [(INS, "instructions", "Instructions", "Each is called as `await nina.Name({ ... })`."), (TRI, "triggers", "Triggers", "Each is added as `nina.triggers.Name({ ... })`, without `await`, and lasts until its block ends. See [[nina.triggers]]."), (CON, "conditions", "Conditions", "Each works in two places: `nina.conditions.Name({ ... })` for a loop, see [[nina.loopWhile]], and `nina.when.Name({ ... })` for a single question, see [[nina.when]].")]:
        g = groups(kind); subs = []
        body.append(f'<h1 id="{i}">{title}</h1><p>{rich(intro)}</p>')
        for cat, es in g.items():
            subs.append((slug(cat), cat)); body.append(f'<h2 id="{slug(cat)}">{cat}</h2>' + "".join(entry(e) for e in es))
        if kind == INS:
            subs.append(("containers", "Instruction sets"))
            body.append('<div class="whole"><h2 id="containers">Instruction sets</h2><p>NINA\'s instruction sets can be called by name with a function that has their instructions, but the plugin\'s own functions do more. Use those instead.</p><table class="p"><thead><tr><th>NINA\'s set</th><th>In a script</th></tr></thead><tbody>'
              + "".join(f'<tr><td><code>{a}</code></td><td>{rich(f"[[{b}]]") if b else "Not useful in a script"}</td></tr>' for a, b in CONTAINERS) + "</tbody></table></div>")
        toc.append(toc_part(i, title, subs))
    subs = [("live-use", "Reading them")]
    body.append(f'''<h1 id="live">Live values</h1><h2 id="live-use">Reading them</h2><p>{rich("These objects tell what the equipment reports now, such as `nina.camera.Temperature`. They only read. To change something, use an instruction.")}</p>
{code("""// Wait until the sensor is cold enough
while (nina.camera.Temperature > -9.5) await nina.WaitForTimeSpan({ Time: 10 });""")}
<ul><li>No {rich("`await`")}. A value is read anew each time you use it. NINA asks the devices every few seconds, so it can be a little old.</li>
<li>{rich("If the device is not connected, reading is an error. Only `Connected` always works.")}</li>
<li>{rich("A number that the device does not report is `NaN`. Every comparison with it is false. Test for it with `Number.isNaN(...)`. [[nina.log]] writes it as `null`.")}</li>
<li>A name that does not exist is an error that lists the right ones.</li>
<li>{rich("In a loop that waits for a value, wait a little in each pass, as above.")}</li>
<li>{rich("For images, see [[nina.lastImage]] and [[nina.images]].")}</li></ul>
<p>Every device has these values:</p>{table([(n, t, "", m) for n, t, m in COMMON], head="Value")}''')
    for d, title, ns, values, can, ex in LIVE:
        ids["nina." + d] = "live-" + d; subs.append(("live-" + d, f"<code>nina.{d}</code>"))
        cans = f'<p>{"Also, as true or false, what it can do or has: "}{rich(", ".join(f"`{c}`" for c in can))}.</p>' if can else ""
        body.append(f'<div class="{"whole" if len(values) < 12 else ""}"><h2 id="live-{d}">{title}: <code>nina.{d}</code></h2>{table([(n, t, "", m) for n, t, m in values], head="Value")}{notes(ns)}{cans}{code(ex)}</div>')
    toc.append(toc_part("live", "Live values", subs))
    body.append(access()); toc.append(toc_part("access", "Files and network", [("options", "The plugin's options"), ("network", "Network: <code>fetch</code>"), ("files", "Files: <code>fs</code>"), ("paths", "Paths: <code>path</code>")]))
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
    for d, _, _, values, can, _ in LIVE:
        ix[("nina." + d, "c")].append(("live-" + d, None))
        for v in values: ix[(v[0], "p")].append(("live-" + d, "nina." + d))
    for a, b in [("fetch", "network"), ("AbortSignal.timeout", "network"), ("URLSearchParams", "network"), ("require", "files"), ("import", "files"), ("fs", "files"), ("path", "paths")]: ix[(a, "c")].append((b, None))
    for f, *_ in FILES: ix[(f, "p")].append(("files", "fs"))
    for f, *_ in PATHS: ix[(f, "p")].append(("paths", "path"))
    ix[("Connected", "p")].append(("live-use", "Live values"))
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
<p>Triggers are different. A trigger that fails is written to the log, and the script goes on.</p>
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
<p>The whole JavaScript language, and a few things from browsers and Node:</p>
<ul><li>{rich("`console.log` does the same as [[nina.log]].")}</li>
<li>{rich("[[#network|`fetch`]] reaches the network, and [[#files|`fs`]] reads and writes files. Both work only after you turn them on in [[#options|the plugin's options]].")}</li>
<li>{rich("`require` and `import` load `fs`, `fs/promises` and `path`, nothing else. For your own files, use [[include]].")}</li>
<li>{rich("There is no `setTimeout`. Use [[WaitForTimeSpan]].")}</li></ul>'''
    keys = [("Enter", "Runs the command. If it is not finished, for example after an open brace, Enter adds a line."), ("Shift+Enter", "Adds a line."), ("Tab", "Completes names, settings, file names in `include` and switch names."), ("Up, Down", "Bring back earlier commands. The last 200 are kept, also when NINA is closed."), ("Esc", "Clears the line."), ("Ctrl+L", "Clears the log.")]
    buttons = [("Pause", "Waits until the current instruction has finished, then holds the script."), ("Resume", "Carries on from the same place. While a script runs, the Start button is Resume."), ("Step", "Runs one instruction and pauses again."), ("Skip", "Ends the current instruction and goes on with the next."), ("Stop", "Ends the script. Functions given to [[nina.atEnd]] still run. Start then runs the script again from the top.")]
    panel = f'''<h1 id="panel">The panel</h1><p>The JavaScript tab on NINA's Imaging page. This chapter covers what matters for writing scripts and commands.</p>
<h2 id="pause">Pause and Stop</h2>
<table class="p whole"><thead><tr><th>Button</th><th>What it does</th></tr></thead><tbody>{"".join(f"<tr><td>{a}</td><td>{rich(b)}</td></tr>" for a, b in buttons)}</tbody></table>
<ul><li>Triggers do not run during a pause, not even a meridian flip. They are checked again after Resume. If the mount is tracking, do not stay paused close to the meridian.</li>
<li>{rich("An instruction that takes several frames, such as [[TakeManyExposures]], finishes all of them before the pause. A `for` loop with [[TakeExposure]] pauses after the current frame.")}</li>
<li>The camera is free during a pause, for snapshots, focusing or plate solving. If NINA is still using it when you press Resume, the script waits until it is done.</li>
<li>Resume puts back the filter that was in place before the pause. If that fails, the script pauses again and says so. Resume does not undo other changes, such as where the mount points, but the log says what changed.</li>
<li>{rich("NINA counts a snapshot that you save, so [[DitherAfterExposures]] may dither once a few frames earlier or later than usual.")}</li>
<li>The camera stays reserved if the script runs inside NINA's own sequence, or if the pause is inside a function given to a trigger or instruction.</li></ul>
<h2 id="prompt">The prompt</h2>
<p>The line under the log runs JavaScript as you type it. Everything in this document works there too.</p>
{code("""const seconds = 5
nina.TakeExposure({ ExposureTime: seconds })
include("camera-tools")
nina.when.AboveHorizonCondition({ Data: { Coordinates: { RAHours: 5, DecDegrees: -5 } } })""")}
<table class="p whole"><thead><tr><th>Key</th><th>What it does</th></tr></thead><tbody>{"".join(f"<tr><td>{a}</td><td>{rich(b)}</td></tr>" for a, b in keys)}</tbody></table>
<ul><li>All commands share one session: variables, functions, included files and triggers stay until <b>Reset</b>. A script that you start has a session of its own and sees none of them.</li>
<li>{rich("`$_` is the result of the last command.")}</li>
<li>{rich("`nina.camera` alone shows all [[#live|live values]] of the camera. The other devices work the same way.")}</li>
<li>{rich("`await` may be left out for the last instruction of a command. Between instructions in one command you still need it.")}</li>
<li>{rich("`const` and `let` may declare the same name again. Names that an included file declared are the exception.")}</li>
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
<header><div class="title">NINA JavaScript reference</div><p>Every built-in instruction, trigger and condition of NINA's advanced sequencer, the functions of the JavaScript plugin, the live values of the equipment, and access to files and the network.</p>
<p class="fine">For NINA 3.2.0.9001 and JavaScript plugin 0.11.6 &nbsp;·&nbsp; 30 December 2026 &nbsp;·&nbsp; Elements from other plugins are not included. {rich("[[nina.list]]")} shows theirs.</p></header>
<div class="tl">Contents</div><nav>{"".join(toc)}</nav>
{basics}{panel}<h1 id="functions">Functions of the plugin</h1>{"".join(func(f) for f in F)}
{"".join(body)}<h1 id="shared">Shared values</h1><p>Settings that several elements use.</p>{"".join(shared(t) for t in T)}
<h1 id="index">Index</h1><p>Bold entries are elements and functions. Plain names in code type are parameters and live values. The rest are the names that NINA's sequencer shows.</p><div class="index">{rows}</div></body></html>'''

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
