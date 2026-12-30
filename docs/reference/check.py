"""Checks every entry against the settings that the released NINA file and the plugin have, and writes the examples out for check.mjs."""
import sys, json
from entries import *
decl = {}
for l in open(sys.argv[1]):
    n, x, p = l.rstrip("\n").split("|")
    if n == "Datatemplates": continue
    decl[n] = ("trigger" if "ISequenceTrigger" in x else "condition" if "ISequenceCondition" in x else "instruction", {q.split(":")[0]: q.split(":")[1] for q in p.split(", ") if q})
# Settings that the plugin adds: those of the parts that an instruction is made of, and a switch's name. With the values they start with.
start = {}
for l in open(sys.argv[2]):
    n, p = l.rstrip("\n").split("|"); q = [x.split(":", 2) for x in p.split(", ")]
    decl[n] = (decl[n][0], {a: b for a, b, _ in q}); start[n] = {a: c for a, _, c in q}
AUTO = {"ErrorBehavior", "Attempts", "Inherited", "HasDsoParent", "ExposureCount", "CompletedIterations", "Name", "IsExpanded", "DeprecatedRotation"}
KIND = {"Double": "number", "Single": "number", "Int32": "int", "Int16": "int", "Boolean": "true / false", "String": "text", "Guid": "text", "FilterInfo": "text", "TrackingMode": "text", "BinningMode": "[[Binning]]", "WaitLoopData": "[[AltitudeData]]",
  "IDateTimeProvider": "[[TimeName]]", "InputCoordinates": "[[RaDec]]", "InputTopocentricCoordinates": "[[AltAz]]", "ComparisonOperatorEnum": "[[Comparison]]"}
bad = 0
def err(*a):
    global bad; bad += 1; print("BAD", *a)
# Live values against the declarations that the plugin makes for its editor
import re
shapes = {m[1]: dict(re.findall(r"readonly (\w+): (.+?);(?= readonly|\s*$)", m[2], re.M)) for m in re.finditer(r"^interface (\w+) \{\n(.*?)^\}", open(sys.argv[3]).read(), re.S | re.M)}
def kind(t): return {"number": "number", "boolean": "true / false", "string": "text", "Date": "date", "{ ra: string; dec: string }": "{ ra, dec }", "(string)[]": "list of text", "(number)[]": "list of numbers"}.get(t) or ("text" if t.startswith('"') else "list of text" if t.startswith('("') else "list" if t.endswith("[]") else "object")
def same(who, real, mine):
    for n in real.keys() | {m[0] for m in mine}:
        got = [(t, x) for a, t, x in mine if a == n]
        if n not in real or len(got) != 1 or kind(real[n]) != got[0][0]: err(who, n, real.get(n), got); continue
        # Every value a text can have, and every field of an object, is named
        for w in re.findall(r'"(\w+)"', real[n]) + re.findall(r"(\w+):", real[n]) if got[0][0] != "{ ra, dec }" else []:
            if w not in got[0][1] and w not in ("Arcseconds", "Pixel", "RA", "Dec", "PeakRA", "PeakDec", "Total") and n != "TrackingModes": err(who, n, "lacks", w)
if {d[0] for d in LIVE} != {s[9:] for s in shapes if s.startswith("NinaLive_")}: err("devices")
for d, _, _, values, can, _ in LIVE: same(d, shapes["NinaLive_" + d], COMMON + values + [(c, "true / false", "") for c in can])
same("image", shapes["NinaImage"], [(n, t, x) for n, t, _, x in next(t for t in T if t[0] == "Image")[3]])
# Files and paths against the names that the plugin exports
mods = {m[1]: set(re.findall(r'"(\w+)"', m[2])) for m in re.finditer(r'\("([\w/]+)", \[(.*?)\]\)', open(sys.argv[5]).read())}
names = {f[0] for f in FILES}
if mods["fs"] != {"promises"} | {n + "Sync" for n in names - {"access"}} or mods["fs/promises"] != names - {"exists"}: err("fs", mods["fs"], mods["fs/promises"])
if mods["path"] != {p[0] for p in PATHS}: err("path", mods["path"])
seen = {e["name"] for e in E} | {c for c, _ in CONTAINERS}
if seen != set(decl): err("elements", seen ^ set(decl))
if len(E) + len(CONTAINERS) != len(seen): err("twice")
for e in E:
    k, props = decl[e["name"]]
    if k != e["kind"]: err(e["name"], "kind")
    real = {n: KIND[t] for n, t in props.items() if n not in AUTO and "(private)" not in n}
    mine = {n: t for n, t, *_ in e["params"]}
    # Every setting must be documented, with its type
    for n in real.keys() | mine.keys():
        if real.get(n) != mine.get(n): err(e["name"], n, real.get(n), mine.get(n))
    # What the plugin's own list starts with
    for n, _, d, _ in e["params"]:
        s = start.get(e["name"], {}).get(n)
        if s is not None and d != "from profile" and d.strip('"') != {"": "none", "False": "false", "True": "true"}.get(s, s): err(e["name"], n, "starts as", s, "not", d)
json.dump({"live": {d[0]: shapes["NinaLive_" + d[0]] for d in LIVE}, "decl": {n: {"kind": k, "props": {a: b for a, b in p.items() if "(private)" not in a}} for n, (k, p) in decl.items()},
  "examples": [(e["name"], e["ex"]) for e in E if e["ex"]] + [(f[0], f[5]) for f in F] + [(t[0], t[5]) for t in T if t[5]] + [(d[0], d[5]) for d in LIVE] + [*ACCESS_EX.items()] + [("path " + n, f"const path = require('path'); const got = {e}; if (String(got) !== {json.dumps(g)}) throw Error(got)") for n, e, g in PATHS if n != "resolve"] + [("framed", FRAMED), ("mosaic", MOSAIC)]}, open(sys.argv[4], "w"))
print(len(E), "elements and", len(CONTAINERS), "containers,", sum(len(e["params"]) for e in E), "settings,", sum(len(d[3]) + len(d[4]) + len(COMMON) for d in LIVE), "live values;", bad, "bad"); sys.exit(bad > 0)
