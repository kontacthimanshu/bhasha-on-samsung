"""Generates stroke-order DEMONSTRATION data (T160) from the draft templates.
Each demo is a timed point path, labelled "demonstration" so it is never confused with the
child's own writing (Principle V). It is written to content/{en,hi,numbers}/demos/<symbolId>.json
and referenced as "strokeDemo" from each symbol in the packages.
The demos follow the DRAFT templates. Educators review stroke order in T161."""
import json, math, os
root = os.path.join(os.path.dirname(__file__), "..")
def load(p): return json.load(open(os.path.join(root, p), encoding="utf-8"))
sets = {
    "en": [load("src/AirLearning.Languages.English/Templates/latn-templates.json")],
    "hi": [load("src/AirLearning.Languages.Hindi/Templates/deva-templates.json")],
    "numbers": [load("src/AirLearning.Recognition/Numbers/Templates/digits-latn.json"), load("src/AirLearning.Recognition/Numbers/Templates/digits-deva.json")],
}
SPEED = 0.6   # template units per second
GAP_MS = 350  # pen-up pause between strokes
for pkg, tsets in sets.items():
    out_dir = os.path.join(root, "content", pkg, "demos"); os.makedirs(out_dir, exist_ok=True)
    demos = {}
    for ts in tsets:
        for t in ts["templates"]:
            if t["symbolId"] in demos: continue  # first variant = the taught stroke order
            strokes, ms = [], 0
            for s in t["strokes"]:
                pts = []
                for i, (x, y) in enumerate(s):
                    if i: ms += int(1000 * math.dist(s[i - 1], (x, y)) / SPEED)
                    pts.append({"x": round(x, 4), "y": round(y, 4), "t": ms})
                strokes.append(pts); ms += GAP_MS
            demos[t["symbolId"]] = {"kind": "demonstration", "symbolId": t["symbolId"], "durationMs": ms, "source": ts["source"], "strokes": strokes}
    for sid, d in demos.items():
        with open(os.path.join(out_dir, sid + ".json"), "w", encoding="utf-8") as f: json.dump(d, f, separators=(",", ":"))
    p = os.path.join(root, "content", pkg, "package.json")
    pkgj = json.load(open(p, encoding="utf-8"))
    for s in pkgj["symbols"]:
        if s["symbolId"] in demos: s["strokeDemo"] = "demo." + s["symbolId"]
    with open(p, "w", encoding="utf-8") as f: json.dump(pkgj, f, ensure_ascii=False, indent=2)
    print(pkg, len(demos), "demos")
