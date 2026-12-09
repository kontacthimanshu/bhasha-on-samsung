"""Generates src/AirLearning.Languages.Hindi/Templates/deva-templates.json (T120).

ROUGH DRAFT shapes, hand-authored from printed Devanagari. Frame: shirorekha (headline) at y=0.15,
baseline at y=0.85, y down. The headline is its own stroke, so it can be written first or last ($P is
stroke-order invariant; both orders are listed for the raster path too). Matras are NOT templated
inside consonants: they are recognized compositionally by DevanagariStructuralRules (position grammar).
Replace and extend these from RECORDED fixtures (Gate F) before any release.
"""
import json, math, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from hindi_inventory import VOWELS, CONSONANTS, CONJUNCTS, DIGITS

def arc(cx, cy, rx, ry, a0, a1, n=None):
    n = n or max(8, int(abs(a1 - a0) / 15))
    return [(cx + rx*math.cos(math.radians(a0 + (a1-a0)*i/n)), cy + ry*math.sin(math.radians(a0 + (a1-a0)*i/n))) for i in range(n+1)]
def L(*p): return list(p)
def cat(*parts):
    out = []
    for p in parts: out.extend(p if not out else (p[1:] if abs(out[-1][0]-p[0][0]) < 1e-9 and abs(out[-1][1]-p[0][1]) < 1e-9 else p))
    return out
H = lambda x0=0.1, x1=0.9: L((x0,.15),(x1,.15))
STEM = lambda x=0.7, y0=0.15, y1=0.85: L((x,y0),(x,y1))

B = {}  # body strokes WITHOUT the headline
B["a"]  = [cat(arc(.32,.33,.14,.14,-160,90), arc(.32,.62,.16,.15,-90,160)), L((.46,.52),(.7,.52)), STEM()]
B["aa"] = B["a"] + [STEM(.88)]
B["i"]  = [cat(arc(.45,.36,.16,.13,190,450), arc(.5,.62,.14,.13,-90,120), L((.43,.73),(.6,.85)))]
B["ii"] = B["i"] + [arc(.55,.05,.12,.08,180,360)]
B["u"]  = [cat(arc(.42,.33,.15,.13,190,450), arc(.42,.62,.2,.18,-90,160))]
B["uu"] = [cat(arc(.42,.33,.15,.13,190,450), arc(.42,.62,.2,.18,-90,160)), L((.55,.78),(.85,.72))]
B["ri"] = [cat(arc(.4,.38,.14,.15,190,450), L((.4,.53),(.4,.85))), arc(.6,.6,.12,.12,-90,180), STEM(.82)]
B["e"]  = [cat(L((.68,.15),(.35,.42)), arc(.5,.57,.18,.15,-150,90), L((.5,.72),(.62,.85)))]
B["ai"] = B["e"] + [L((.55,.15),(.38,.02))]
B["o"]  = B["aa"] + [L((.88,.15),(.72,.02))]
B["au"] = B["aa"] + [L((.88,.15),(.72,.02)), L((.82,.15),(.62,.0))]

B["ka"]  = [STEM(.6), arc(.42,.52,.17,.12,-10,350), cat(L((.6,.5),(.8,.5)), arc(.75,.6,.1,.1,-60,140))]
B["kha"] = [cat(L((.22,.3),(.35,.5)), arc(.32,.62,.1,.12,-60,200)), arc(.58,.55,.13,.14,180,540), STEM(.78)]
B["ga"]  = [cat(L((.35,.15),(.35,.68)), arc(.42,.68,.07,.08,180,60)), STEM(.72)]
B["gha"] = [cat(arc(.35,.38,.13,.13,180,420), L((.35,.51),(.7,.51))), STEM(.72)]
B["nga"] = [cat(arc(.45,.35,.17,.13,190,450), arc(.45,.62,.17,.15,-90,170)), L((.68,.55),(.72,.55))]
B["ca"]  = [cat(L((.25,.5),(.62,.5)), arc(.45,.58,.17,.1,0,200)), STEM(.65,.15,.62)]
B["cha"] = [cat(arc(.4,.4,.15,.15,180,450), arc(.45,.65,.18,.15,-90,180)), L((.6,.45),(.8,.55))]
B["ja"]  = [cat(L((.3,.3),(.55,.4)), arc(.42,.55,.15,.14,-40,200)), STEM(.72)]
B["jha"] = [cat(arc(.38,.35,.14,.14,180,450), L((.38,.49),(.38,.85))), L((.38,.6),(.7,.5)), STEM(.72)]
B["nya"] = [cat(arc(.35,.4,.13,.13,180,450), L((.35,.53),(.62,.53))), arc(.62,.68,.1,.12,-90,120), STEM(.78)]
B["tta"] = [cat(L((.5,.15),(.5,.32)), arc(.5,.55,.2,.23,-90,180))]
B["ttha"]= [cat(L((.5,.15),(.5,.32)), arc(.5,.58,.2,.25,-90,270))]
B["dda"] = [cat(L((.45,.15),(.45,.4)), arc(.55,.55,.16,.15,-120,160)), L((.62,.82),(.66,.82))]
B["ddha"]= [cat(L((.45,.15),(.45,.4)), arc(.55,.6,.18,.2,-120,180))]
B["nna"] = [cat(L((.3,.15),(.3,.6)), arc(.38,.6,.08,.1,180,0)), L((.48,.45),(.6,.6)), STEM(.75)]
B["ta"]  = [cat(L((.25,.5),(.5,.5)), arc(.45,.58,.15,.1,0,200)), STEM(.68)]
B["tha"] = [cat(arc(.35,.42,.13,.15,-90,250), L((.4,.55),(.68,.55))), STEM(.68)]
B["da"]  = [cat(L((.45,.15),(.45,.38)), arc(.45,.55,.18,.17,-90,120), L((.36,.7),(.6,.85)))]
B["dha"] = [cat(arc(.35,.4,.13,.15,180,450), L((.35,.55),(.68,.48))), STEM(.68)]
B["na"]  = [cat(L((.3,.5),(.6,.5)), arc(.6,.6,.08,.1,-90,90)), STEM(.68)]
B["pa"]  = [cat(L((.32,.15),(.32,.55)), arc(.48,.55,.16,.15,180,90)), STEM(.68)]
B["pha"] = [cat(L((.32,.15),(.32,.55)), arc(.48,.55,.16,.15,180,90)), STEM(.68), arc(.78,.5,.1,.1,-90,120)]
B["ba"]  = [cat(L((.3,.15),(.3,.6)), arc(.48,.6,.18,.2,180,450)), STEM(.68)]
B["bha"] = [cat(L((.3,.15),(.3,.55)), L((.3,.55),(.55,.55))), arc(.42,.4,.1,.1,0,360), STEM(.68)]
B["ma"]  = [cat(L((.3,.15),(.3,.55)), arc(.45,.55,.15,.1,180,0)), STEM(.68)]
B["ya"]  = [cat(L((.25,.15),(.3,.5)), arc(.45,.5,.15,.12,180,0), L((.6,.5),(.68,.5))), STEM(.68)]
B["ra"]  = [cat(L((.35,.15),(.55,.4)), arc(.45,.55,.15,.15,-50,170))]
B["la"]  = [cat(arc(.35,.45,.12,.15,180,450), L((.35,.6),(.68,.55))), STEM(.68)]
B["va"]  = [cat(L((.3,.15),(.3,.55)), arc(.48,.55,.18,.2,180,450))] + [STEM(.68)]
B["sha"] = [cat(arc(.38,.4,.13,.13,180,450), L((.38,.53),(.25,.75))), L((.4,.6),(.68,.55)), STEM(.68)]
B["ssa"] = [cat(L((.3,.15),(.3,.55)), arc(.45,.55,.15,.1,180,0)), L((.25,.35),(.62,.7)), STEM(.68)]
B["sa"]  = [cat(arc(.32,.42,.12,.14,180,450), L((.32,.56),(.68,.56))), cat(L((.52,.15),(.52,.4))), STEM(.68)]
B["ha"]  = [cat(arc(.45,.35,.16,.15,190,420), arc(.45,.65,.2,.18,-90,150), L((.33,.8),(.6,.85)))]

B["ksha"] = [STEM(.55), arc(.38,.5,.14,.12,-10,350), L((.55,.5),(.85,.75)), L((.7,.38),(.62,.82))]
B["tra"]  = [cat(L((.25,.5),(.5,.5)), arc(.45,.58,.15,.1,0,200)), STEM(.68), L((.68,.6),(.45,.82))]
B["jnya"] = [cat(L((.25,.3),(.5,.42)), arc(.4,.55,.13,.12,-40,200)), L((.45,.62),(.68,.48)), STEM(.75)]
B["shra"] = [cat(arc(.35,.38,.12,.12,180,450), L((.35,.5),(.68,.5))), L((.68,.6),(.45,.8)), STEM(.68)]

D = {}  # Devanagari digits: no headline
D[0] = [arc(.5,.5,.25,.3,-90,-450)]
D[1] = [cat(arc(.45,.3,.15,.15,180,450), arc(.45,.6,.18,.2,-90,120), L((.33,.77),(.6,.9)))]
D[2] = [cat(arc(.45,.3,.17,.15,190,450), arc(.45,.6,.15,.15,-90,120), L((.33,.72),(.7,.9)))]
D[3] = [cat(arc(.45,.25,.15,.12,190,450), arc(.45,.5,.15,.12,-90,90), arc(.45,.72,.18,.15,-90,160))]
D[4] = [cat(arc(.45,.32,.18,.18,-30,200), arc(.45,.68,.18,.18,-200,30))]
D[5] = [cat(L((.3,.15),(.35,.6)), arc(.5,.6,.15,.2,180,420))]
D[6] = [cat(L((.35,.2),(.6,.4)), arc(.45,.6,.18,.2,-40,180), L((.27,.6),(.45,.9)))]
D[7] = [cat(L((.3,.2),(.5,.55)), arc(.55,.55,.2,.25,180,360), L((.75,.55),(.55,.9)))]
D[8] = [cat(L((.3,.2),(.5,.7)), arc(.6,.65,.15,.2,200,330))]
D[9] = [cat(arc(.45,.35,.18,.17,180,540), L((.63,.35),(.4,.9)))]

def clamp(v): return round(min(1.0, max(0.0, v)), 4)
def pts(s): return [[clamp(x), clamp(y)] for (x, y) in s]
templates = []
for sid, strokes in B.items():
    templates.append({"symbolId": f"deva.{sid}", "variant": "headline-first", "strokes": [pts(H())] + [pts(s) for s in strokes]})
    templates.append({"symbolId": f"deva.{sid}", "variant": "headline-last", "strokes": [pts(s) for s in strokes] + [pts(H())]})
for d, strokes in D.items():
    templates.append({"symbolId": f"deva.digit.{d}", "variant": "1", "strokes": [pts(s) for s in strokes]})

ids = {f"deva.{v[0]}" for v in VOWELS} | {f"deva.{c[0]}" for c in CONSONANTS} | {f"deva.{c[0]}" for c in CONJUNCTS} | {f"deva.digit.{i}" for i in range(10)}
missing = ids - {t["symbolId"] for t in templates}
assert not missing, missing
out = {"scriptId": "Deva", "version": "0.1.0", "source": "ROUGH hand-authored draft (scripts/gen_deva_templates.py); replace from recorded fixtures (Gate F)", "templates": templates}
# Digits go to the shared number templates in AirLearning.Recognition (US6, T129); letters stay in the pack.
_all = out["templates"]
out["templates"] = [t for t in _all if not t["symbolId"].startswith("deva.digit.")]
digits = dict(out, templates=[t for t in _all if t["symbolId"].startswith("deva.digit.")], source=out["source"] + " (digits)")
with open(os.path.join(os.path.dirname(__file__), "..", "src", "AirLearning.Recognition", "Numbers", "Templates", "digits-deva.json"), "w", encoding="utf-8") as f:
    json.dump(digits, f, ensure_ascii=False, separators=(",", ":"))
path = os.path.join(os.path.dirname(__file__), "..", "src", "AirLearning.Languages.Hindi", "Templates", "deva-templates.json")
with open(path, "w", encoding="utf-8") as f: json.dump(out, f, ensure_ascii=False, separators=(",", ":"))
print(f"{len({t['symbolId'] for t in templates})} symbols, {len(templates)} templates -> {os.path.normpath(path)}")
