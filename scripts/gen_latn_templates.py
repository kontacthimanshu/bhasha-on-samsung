"""Generates src/AirLearning.Languages.English/Templates/latn-templates.json (T109).

Hand-authored printed letter and digit shapes, in the stroke order a child typically writes them.
Coordinates are 0..1 canvas space with y down (the writer's perspective).
Angles: degrees, 0 = +x; increasing angles run clockwise on screen.
The templates are a starting set. They must be extended with variants seen in RECORDED fixtures
(Gate E) before release.
"""
import json, math, os, sys

def arc(cx, cy, rx, ry, a0, a1, n=None):
    n = n or max(8, int(abs(a1 - a0) / 15))
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]

def L(*pts): return list(pts)
def cat(*parts):
    out = []
    for p in parts:
        if out and p and abs(out[-1][0] - p[0][0]) < 1e-9 and abs(out[-1][1] - p[0][1]) < 1e-9: out.extend(p[1:])
        else: out.extend(p)
    return out

T = {}
def add(sid, variant, *strokes): T.setdefault(sid, []).append((variant, [list(s) for s in strokes]))

# ---------------- uppercase (cap height 0.1 .. 0.9)
add("latn.A", "3-stroke", L((.5,.1),(.2,.9)), L((.5,.1),(.8,.9)), L((.32,.62),(.68,.62)))
add("latn.A", "2-stroke", L((.2,.9),(.5,.1),(.8,.9)), L((.32,.62),(.68,.62)))
upper_b = cat(L((.25,.1),(.5,.1)), arc(.5,.3,.22,.2,-90,90), L((.5,.5),(.25,.5)))
lower_b = cat(L((.25,.5),(.55,.5)), arc(.55,.7,.24,.2,-90,90), L((.55,.9),(.25,.9)))
add("latn.B", "stem+2", L((.25,.1),(.25,.9)), upper_b, lower_b)
add("latn.B", "stem+1", L((.25,.1),(.25,.9)), cat(upper_b, lower_b))
add("latn.C", "1", arc(.55,.5,.35,.4,-45,-315))
add("latn.D", "2", L((.25,.1),(.25,.9)), cat(L((.25,.1),(.42,.1)), arc(.42,.5,.35,.4,-90,90), L((.42,.9),(.25,.9))))
add("latn.E", "4", L((.25,.1),(.25,.9)), L((.25,.1),(.75,.1)), L((.25,.5),(.65,.5)), L((.25,.9),(.75,.9)))
add("latn.E", "2", L((.75,.1),(.25,.1),(.25,.9),(.75,.9)), L((.25,.5),(.65,.5)))
add("latn.F", "3", L((.25,.1),(.25,.9)), L((.25,.1),(.75,.1)), L((.25,.5),(.65,.5)))
add("latn.F", "2", L((.75,.1),(.25,.1),(.25,.9)), L((.25,.5),(.65,.5)))
add("latn.G", "1", cat(arc(.5,.5,.35,.4,-45,-360), L((.85,.5),(.55,.5))))
add("latn.G", "2", arc(.5,.5,.35,.4,-45,-360), L((.85,.5),(.55,.5)))
add("latn.H", "3", L((.2,.1),(.2,.9)), L((.8,.1),(.8,.9)), L((.2,.5),(.8,.5)))
add("latn.I", "1", L((.5,.1),(.5,.9)))
add("latn.I", "3", L((.5,.1),(.5,.9)), L((.3,.1),(.7,.1)), L((.3,.9),(.7,.9)))
add("latn.J", "1", cat(L((.65,.1),(.65,.68)), arc(.45,.68,.2,.22,0,180)))
add("latn.J", "2", cat(L((.65,.1),(.65,.68)), arc(.45,.68,.2,.22,0,180)), L((.4,.1),(.85,.1)))
add("latn.K", "2", L((.25,.1),(.25,.9)), L((.75,.1),(.25,.55),(.75,.9)))
add("latn.K", "3", L((.25,.1),(.25,.9)), L((.75,.1),(.25,.55)), L((.4,.45),(.75,.9)))
add("latn.L", "1", L((.25,.1),(.25,.9),(.75,.9)))
add("latn.L", "2", L((.25,.1),(.25,.9)), L((.25,.9),(.75,.9)))
add("latn.M", "1", L((.15,.9),(.15,.1),(.5,.6),(.85,.1),(.85,.9)))
add("latn.M", "4", L((.15,.1),(.15,.9)), L((.15,.1),(.5,.6)), L((.5,.6),(.85,.1)), L((.85,.1),(.85,.9)))
add("latn.N", "1", L((.2,.9),(.2,.1),(.8,.9),(.8,.1)))
add("latn.N", "3", L((.2,.1),(.2,.9)), L((.2,.1),(.8,.9)), L((.8,.9),(.8,.1)))
add("latn.O", "1", arc(.5,.5,.32,.4,-90,-450))
add("latn.P", "2", L((.25,.1),(.25,.9)), cat(L((.25,.1),(.5,.1)), arc(.5,.3,.22,.2,-90,90), L((.5,.5),(.25,.5))))
add("latn.Q", "2", arc(.5,.48,.32,.38,-90,-450), L((.58,.7),(.85,.95)))
add("latn.R", "2", L((.25,.1),(.25,.9)), cat(L((.25,.1),(.5,.1)), arc(.5,.3,.22,.2,-90,90), L((.5,.5),(.25,.5),(.75,.9))))
add("latn.R", "3", L((.25,.1),(.25,.9)), cat(L((.25,.1),(.5,.1)), arc(.5,.3,.22,.2,-90,90), L((.5,.5),(.25,.5))), L((.45,.5),(.75,.9)))
add("latn.S", "1", cat(arc(.5,.3,.25,.2,-30,-270), arc(.5,.7,.25,.2,-90,150)))
add("latn.T", "2", L((.1,.1),(.9,.1)), L((.5,.1),(.5,.9)))
add("latn.U", "1", cat(L((.25,.1),(.25,.6)), arc(.5,.6,.25,.3,180,0), L((.75,.6),(.75,.1))))
add("latn.V", "1", L((.15,.1),(.5,.9),(.85,.1)))
add("latn.V", "2", L((.15,.1),(.5,.9)), L((.5,.9),(.85,.1)))
add("latn.W", "1", L((.1,.1),(.3,.9),(.5,.35),(.7,.9),(.9,.1)))
add("latn.X", "2", L((.2,.1),(.8,.9)), L((.8,.1),(.2,.9)))
add("latn.Y", "2", L((.2,.1),(.5,.5),(.8,.1)), L((.5,.5),(.5,.9)))
add("latn.Y", "3", L((.2,.1),(.5,.5)), L((.8,.1),(.5,.5)), L((.5,.5),(.5,.9)))
add("latn.Z", "1", L((.2,.1),(.8,.1),(.2,.9),(.8,.9)))

# ---------------- lowercase (ascender 0.1, x-height 0.45, baseline 0.85, descender 0.98)
bowl = lambda cx: arc(cx,.65,.2,.2,-30,-390)
add("latn.a", "2", bowl(.45), L((.65,.45),(.65,.85)))
add("latn.a", "1", cat(bowl(.45), L((.65,.45),(.65,.85))))
add("latn.b", "2", L((.3,.1),(.3,.85)), arc(.5,.65,.2,.2,180,540))
add("latn.b", "1", cat(L((.3,.1),(.3,.85),(.3,.65)), arc(.5,.65,.2,.2,180,540)))
add("latn.c", "1", arc(.5,.65,.2,.2,-45,-315))
add("latn.d", "2", bowl(.45), L((.65,.1),(.65,.85)))
add("latn.d", "1", cat(bowl(.45), L((.65,.45),(.65,.1),(.65,.85))))
add("latn.e", "1", cat(L((.3,.65),(.7,.65)), arc(.5,.65,.2,.2,0,-315)))
add("latn.f", "2", cat(arc(.55,.25,.15,.13,-30,-180), L((.4,.25),(.4,.85))), L((.25,.45),(.6,.45)))
add("latn.g", "2", arc(.45,.58,.18,.15,-30,-390), cat(L((.63,.43),(.63,.85)), arc(.45,.85,.18,.12,0,160)))
add("latn.h", "2", L((.3,.1),(.3,.85)), cat(arc(.5,.62,.2,.17,180,360), L((.7,.62),(.7,.85))))
add("latn.h", "1", cat(L((.3,.1),(.3,.85),(.3,.62)), arc(.5,.62,.2,.17,180,360), L((.7,.62),(.7,.85))))
add("latn.i", "2", L((.5,.45),(.5,.85)), L((.5,.27),(.5,.3)))
add("latn.j", "2", cat(L((.55,.45),(.55,.88)), arc(.4,.88,.15,.1,0,160)), L((.55,.27),(.55,.3)))
add("latn.k", "2", L((.3,.1),(.3,.85)), L((.65,.45),(.3,.68),(.68,.85)))
add("latn.l", "1", L((.5,.1),(.5,.85)))
add("latn.m", "1", cat(L((.15,.45),(.15,.85),(.15,.6)), arc(.3,.6,.15,.13,180,360), L((.45,.6),(.45,.85),(.45,.6)), arc(.6,.6,.15,.13,180,360), L((.75,.6),(.75,.85))))
add("latn.m", "3", L((.15,.45),(.15,.85)), cat(arc(.3,.6,.15,.13,180,360), L((.45,.6),(.45,.85))), cat(arc(.6,.6,.15,.13,180,360), L((.75,.6),(.75,.85))))
add("latn.n", "1", cat(L((.3,.45),(.3,.85),(.3,.62)), arc(.5,.62,.2,.17,180,360), L((.7,.62),(.7,.85))))
add("latn.n", "2", L((.3,.45),(.3,.85)), cat(arc(.5,.62,.2,.17,180,360), L((.7,.62),(.7,.85))))
add("latn.o", "1", arc(.5,.65,.2,.2,-90,-450))
add("latn.p", "2", L((.3,.45),(.3,.98)), arc(.5,.62,.2,.17,180,540))
add("latn.p", "1", cat(L((.3,.45),(.3,.98),(.3,.62)), arc(.5,.62,.2,.17,180,540)))
add("latn.q", "2", arc(.45,.62,.2,.17,-30,-390), L((.65,.45),(.65,.98)))
add("latn.r", "2", L((.35,.45),(.35,.85)), arc(.5,.6,.15,.13,180,300))
add("latn.r", "1", cat(L((.35,.45),(.35,.85),(.35,.6)), arc(.5,.6,.15,.13,180,300)))
add("latn.s", "1", cat(arc(.5,.55,.17,.1,-30,-270), arc(.5,.75,.17,.1,-90,150)))
add("latn.t", "2", cat(L((.45,.15),(.45,.75)), arc(.6,.75,.15,.1,180,90)), L((.3,.4),(.65,.4)))
add("latn.u", "1", cat(L((.3,.45),(.3,.68)), arc(.5,.68,.2,.17,180,0), L((.7,.68),(.7,.45),(.7,.85))))
add("latn.u", "2", cat(L((.3,.45),(.3,.68)), arc(.5,.68,.2,.17,180,0)), L((.7,.45),(.7,.85)))
add("latn.v", "1", L((.3,.45),(.5,.85),(.7,.45)))
add("latn.w", "1", L((.15,.45),(.32,.85),(.5,.55),(.68,.85),(.85,.45)))
add("latn.x", "2", L((.3,.45),(.7,.85)), L((.7,.45),(.3,.85)))
add("latn.y", "2", L((.3,.45),(.5,.75)), L((.7,.45),(.4,.98)))
add("latn.z", "1", L((.3,.45),(.7,.45),(.3,.85),(.7,.85)))

# ---------------- Western Arabic digits (shared with number mode, US6)
add("latn.digit.0", "1", arc(.5,.5,.25,.4,-90,-450))
add("latn.digit.1", "1", L((.5,.1),(.5,.9)))
add("latn.digit.1", "flag", L((.35,.25),(.5,.1),(.5,.9)))
add("latn.digit.2", "1", cat(arc(.5,.3,.25,.2,200,360), L((.75,.3),(.25,.9),(.78,.9))))
add("latn.digit.3", "1", cat(arc(.5,.3,.25,.2,-150,90), arc(.5,.7,.27,.2,-90,150)))
add("latn.digit.4", "2", L((.6,.1),(.2,.65),(.8,.65)), L((.62,.35),(.62,.9)))
add("latn.digit.4", "open", L((.3,.1),(.25,.6),(.75,.6)), L((.65,.3),(.65,.9)))
add("latn.digit.5", "2", cat(L((.3,.1),(.28,.45)), arc(.5,.65,.25,.23,-140,150)), L((.3,.1),(.75,.1)))
add("latn.digit.6", "1", cat(arc(.55,.5,.3,.4,-60,-180), arc(.5,.7,.22,.2,180,540)))
add("latn.digit.7", "1", L((.2,.1),(.8,.1),(.4,.9)))
add("latn.digit.8", "1", cat(arc(.5,.3,.2,.2,-10,-270), arc(.5,.7,.24,.2,-90,270), arc(.5,.3,.2,.2,90,-10)))
add("latn.digit.9", "1", cat(arc(.5,.3,.22,.2,0,-360), L((.72,.3),(.7,.9))))

def clamp(v): return round(min(1.0, max(0.0, v)), 4)
out = {
    "scriptId": "Latn",
    "version": "1.0.0",
    "source": "hand-authored printed forms (scripts/gen_latn_templates.py); extend from recorded fixtures before release",
    "templates": [
        {"symbolId": sid, "variant": v, "strokes": [[[clamp(x), clamp(y)] for (x, y) in s] for s in strokes]}
        for sid, variants in T.items() for (v, strokes) in variants
    ],
}
# Digits go to the shared number templates in AirLearning.Recognition (US6, T129); letters stay in the pack.
_all = out["templates"]
out["templates"] = [t for t in _all if not t["symbolId"].startswith("latn.digit.")]
digits = dict(out, templates=[t for t in _all if t["symbolId"].startswith("latn.digit.")], source=out["source"] + " (digits)")
with open(os.path.join(os.path.dirname(__file__), "..", "src", "AirLearning.Recognition", "Numbers", "Templates", "digits-latn.json"), "w", encoding="utf-8") as f:
    json.dump(digits, f, ensure_ascii=False, separators=(",", ":"))
path = os.path.join(os.path.dirname(__file__), "..", "src", "AirLearning.Languages.English", "Templates", "latn-templates.json")
with open(path, "w", encoding="utf-8") as f: json.dump(out, f, ensure_ascii=False, separators=(",", ":"))
print(f"{len(T)} symbols, {sum(len(v) for v in T.values())} templates -> {os.path.normpath(path)}")
