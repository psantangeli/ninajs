"""Every element, function and parameter is in the PDF's text, every internal link has a target, and page numbers are right."""
import sys, re, pypdf
from entries import *
r = pypdf.PdfReader(sys.argv[1]); tx = [re.sub(r"\s+", "", p.extract_text()) for p in r.pages]; dest = {k.lstrip("/"): r.get_destination_page_number(d) for k, d in r.named_destinations.items()}
links = bad = 0
for i, p in enumerate(r.pages):
    for a in p.get("/Annots") or []:
        a = a.get_object(); d = a.get("/Dest") or (a.get("/A") or {}).get("/D"); links += 1
        if not isinstance(d, str) or d.lstrip("/") not in dest: bad += 1; print("BAD link on page", i + 1, d)
for e in E:
    n = dest[e["name"]]; both = tx[n] + (tx[n + 1] if n + 1 < len(tx) else "")
    for w in [e["name"]] + [q[0] for q in e["params"]]:
        if w not in both: bad += 1; print("BAD text", e["name"], w)
for f in F:
    if f[0] not in tx[dest[f[0].replace(".", "-")]]: bad += 1; print("BAD", f[0])
for d, _, _, values, can, _ in LIVE:
    n = dest["live-" + d]; near = "".join(tx[n:n + 4])
    for w in [v[0] for v in values] + can:
        if w not in near: bad += 1; print("BAD live", d, w)
for d, ws in [("network", [f[0] for f in FETCH]), ("files", [f[0] for f in FILES] + [c[0] for c in CODES]), ("paths", [p[0] for p in PATHS])]:
    for w in ws:
        if w not in "".join(tx[dest[d]:dest[d] + 4]): bad += 1; print("BAD access", d, w)
def count(o): return sum(count(x) if isinstance(x, list) else 1 for x in o)
print(len(tx), "pages,", links, "links,", len(dest), "targets,", count(r.outline), "bookmarks,", bad, "bad"); sys.exit(bad > 0)
