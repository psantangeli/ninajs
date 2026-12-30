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
json.dump({"decl": {n: {"kind": k, "props": {a: b for a, b in p.items() if "(private)" not in a}} for n, (k, p) in decl.items()},
  "examples": [(e["name"], e["ex"]) for e in E if e["ex"]] + [(f[0], f[5]) for f in F] + [(t[0], t[5]) for t in T if t[5]] + [("framed", FRAMED), ("mosaic", MOSAIC)]}, open(sys.argv[3], "w"))
print(len(E), "elements and", len(CONTAINERS), "containers,", sum(len(e["params"]) for e in E), "settings;", bad, "bad"); sys.exit(bad > 0)
