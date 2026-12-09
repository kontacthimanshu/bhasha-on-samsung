"""Generates the DRAFT Hindi content package content/hi/package.json (T123) and the inventory table
docs/hindi-inventory.md (T116). Both stay DRAFT until a Hindi early-years educator and a native
speaker approve them (DEP-003, T161). Words marked "review:" are flagged for the reviewers."""
import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from hindi_inventory import VOWELS, CONSONANTS, CONJUNCTS, SIGNS

ASSOC = {  # id -> (word, objectId, note)
    "a": ("अनार", "pomegranate", None), "aa": ("आम", "mango", None), "i": ("इमली", "tamarind", None), "ii": ("ईख", "sugarcane", None),
    "u": ("उल्लू", "owl", None), "uu": ("ऊन", "wool", None), "ri": ("ऋषि", "sage", None), "e": ("एड़ी", "heel", None),
    "ai": ("ऐनक", "spectacles", None), "o": ("ओखली", "mortar", None), "au": ("औज़ार", "tools", "review: some charts use औरत"),
    "ka": ("कबूतर", "pigeon", None), "kha": ("खरगोश", "rabbit", None), "ga": ("गमला", "flowerpot", None), "gha": ("घड़ी", "clock", None),
    "nga": ("रङ्ग", "colours", "review: no common word starts with ङ; shown inside a word"),
    "ca": ("चम्मच", "spoon", None), "cha": ("छतरी", "umbrella", None), "ja": ("जहाज़", "ship", None), "jha": ("झंडा", "flag", None),
    "nya": ("चञ्चल", "playful", "review: no common word starts with ञ; shown inside a word"),
    "tta": ("टमाटर", "tomato", None), "ttha": ("ठठेरा", "metalsmith", None), "dda": ("डमरू", "damru-drum", None), "ddha": ("ढक्कन", "lid", None),
    "nna": ("बाण", "arrow", "review: no common word starts with ण; shown at the end of a word"),
    "ta": ("तरबूज़", "watermelon", None), "tha": ("थरमस", "flask", None), "da": ("दवात", "inkpot", None), "dha": ("धनुष", "bow", None),
    "na": ("नल", "tap", None), "pa": ("पतंग", "kite", None), "pha": ("फल", "fruit", None), "ba": ("बतख", "duck", None),
    "bha": ("भालू", "bear", None), "ma": ("मछली", "fish", None), "ya": ("यज्ञ", "havan", "review: consider a more concrete word"),
    "ra": ("रथ", "chariot", None), "la": ("लड्डू", "laddoo", None), "va": ("वन", "forest", None), "sha": ("शेर", "lion", None),
    "ssa": ("षट्कोण", "hexagon", None), "sa": ("सेब", "apple", None), "ha": ("हाथी", "elephant", None),
    "ksha": ("क्षत्रिय", "warrior", "review: consider क्षमा or a concrete object"), "tra": ("त्रिशूल", "trident", None),
    "jnya": ("ज्ञानी", "wise-person", None), "shra": ("श्रमिक", "worker", None),
}
MATRA_NAMES = {"aa": "आ की मात्रा", "i": "इ की मात्रा", "ii": "ई की मात्रा", "u": "उ की मात्रा", "uu": "ऊ की मात्रा", "ri": "ऋ की मात्रा",
               "e": "ए की मात्रा", "ai": "ऐ की मात्रा", "o": "ओ की मात्रा", "au": "औ की मात्रा"}
SIGN_NAMES = {"anusvara": "अनुस्वार", "chandrabindu": "चंद्रबिंदु", "visarga": "विसर्ग", "virama": "हलंत"}
SIGN_EXAMPLE = {"anusvara": ("अंगूर", "grapes"), "chandrabindu": ("चाँद", "moon"), "visarga": ("दुःख", "sad-face"), "virama": ("क्षत्रिय", "warrior")}

def speech(sid, text): return {"speechId": sid, "text": text, "ttsAllowed": True}
def assoc(sid, letter, word, obj):
    return [{"associationId": f"hi.{sid}.{obj}", "locale": "hi-IN", "word": word, "phrase": speech(f"hi.{sid}.{obj}.phrase", f"{letter} से {word}।"),
             "objectId": f"obj.{obj}", "animationId": f"anim.{obj}", "difficulty": 1}]

symbols, rows = [], []
for vid, letter, matra, tr in VOWELS:
    w, o, note = ASSOC[vid]
    symbols.append({"symbolId": f"deva.{vid}", "unicode": letter, "name": speech(f"hi.{vid}.name", letter), "difficulty": 1, "associations": assoc(vid, letter, w, o)})
    rows.append(("स्वर", f"deva.{vid}", letter, f"{letter} से {w}।", note))
for cid, letter in CONSONANTS:
    w, o, note = ASSOC[cid]
    phrase_letter = letter
    a = assoc(cid, phrase_letter, w, o)
    if note and "inside" in note or note and "end of" in note:
        a[0]["phrase"]["text"] = f"{letter} — जैसे {w} में।"
    symbols.append({"symbolId": f"deva.{cid}", "unicode": letter, "name": speech(f"hi.{cid}.name", letter), "difficulty": 2, "associations": a})
    rows.append(("व्यंजन", f"deva.{cid}", letter, a[0]["phrase"]["text"], note))
for jid, text, parts in CONJUNCTS:
    w, o, note = ASSOC[jid]
    symbols.append({"symbolId": f"deva.{jid}", "unicode": text, "name": speech(f"hi.{jid}.name", text), "difficulty": 4, "associations": assoc(jid, text, w, o)})
    rows.append(("संयुक्त", f"deva.{jid}", text, f"{text} से {w}।", note))
for vid, letter, matra, tr in VOWELS:
    if matra is None: continue
    ex = "क" + matra
    symbols.append({"symbolId": f"deva.m.{vid}", "unicode": matra, "name": speech(f"hi.m.{vid}.name", MATRA_NAMES[vid]), "difficulty": 3,
                    "associations": [{"associationId": f"hi.m.{vid}.ka", "locale": "hi-IN", "word": ex, "phrase": speech(f"hi.m.{vid}.ka.phrase", f"क + {MATRA_NAMES[vid]} = {ex}"),
                                      "objectId": "obj.matra-demo", "animationId": "anim.matra-join", "difficulty": 3}]})
    rows.append(("मात्रा", f"deva.m.{vid}", "क" + matra, f"क + {MATRA_NAMES[vid]} = {ex}", None))
for sid, text in SIGNS:
    w, o = SIGN_EXAMPLE[sid]
    symbols.append({"symbolId": f"deva.{sid}", "unicode": text, "name": speech(f"hi.{sid}.name", SIGN_NAMES[sid]), "difficulty": 4,
                    "associations": [{"associationId": f"hi.{sid}.{o}", "locale": "hi-IN", "word": w, "phrase": speech(f"hi.{sid}.{o}.phrase", f"{SIGN_NAMES[sid]} — जैसे {w} में।"),
                                      "objectId": f"obj.{o}", "animationId": f"anim.{o}", "difficulty": 4}]})
    rows.append(("चिह्न", f"deva.{sid}", "क" + text if sid != "virama" else "क्", f"{SIGN_NAMES[sid]} — जैसे {w} में।", None))

pkg = {"packageId": "bhasha.content.hi", "version": "0.1.0", "languageId": "hi", "locales": ["hi-IN"], "scripts": ["Deva"],
       "review": {"status": "draft", "notes": "Generated draft (scripts/gen_hi_content.py). Needs approval by a Hindi early-years educator and a native speaker (DEP-003). Items marked 'review:' in docs/hindi-inventory.md need a decision. Consonant+matra combinations (e.g. कि) reuse the consonant association plus the matra explanation."},
       "symbols": symbols,
       "phrases": [speech("hi.try-again", "बहुत अच्छा प्रयास! चलो, एक बार फिर लिखते हैं।"), speech("hi.not-sure", "मुझे ठीक से समझ नहीं आया। क्या तुम इसे एक बार और लिखोगे?"),
                   speech("hi.great", "शाबाश! बहुत सुंदर लिखा।"), speech("hi.out-of-range", "चलो, शून्य से सौ तक की संख्याएँ लिखते हैं।"),
                   # T170: supportive phrases (FR-092). DRAFT: native-speaker review pending (DEP-003).
                   speech("hi.well-done", "वाह! तुमने खुद लिखा।"), speech("hi.keep-going", "तुम बहुत अच्छा कर रहे हो। लिखते रहो!"),
                   speech("hi.almost", "बस थोड़ा सा! चलो, साथ में फिर से लिखते हैं।"), speech("hi.slow-down", "चलो, धीरे-धीरे, एक-एक रेखा लिखते हैं।"),
                   speech("hi.bigger", "क्या तुम इसे थोड़ा बड़ा लिख सकते हो?"), speech("hi.finish-hint", "लिखने के बाद थोड़ा रुको, या 'हो गया' दबाओ।"),
                   speech("hi.start-hint", "एक उँगली उठाओ और हवा में लिखो।"), speech("hi.hand-lost", "मुझे तुम्हारा हाथ नहीं दिख रहा। फिर से सामने आओ।"),
                   speech("hi.break", "चलो, थोड़ा आराम करते हैं। आज बहुत अच्छा किया!")],
       "assets": []}
root = os.path.join(os.path.dirname(__file__), "..")
with open(os.path.join(root, "content", "hi", "package.json"), "w", encoding="utf-8") as f: json.dump(pkg, f, ensure_ascii=False, indent=2)

md = ["# Introductory Hindi inventory (DRAFT, T116)", "",
      "**Status: DRAFT. Final approval is BLOCKED until a qualified Hindi early-years educator and a native-speaker reviewer sign off (DEP-003).**",
      "Generated from `scripts/hindi_inventory.py` and `scripts/gen_hi_content.py`. Change the scripts, not this file.", "",
      "Also in scope: every consonant and conjunct combined with each मात्रा (e.g. कि, की, कु) and with ं ँ ः, which are recognized compositionally; and the Devanagari digits ०–९ (number package, US6).", "",
      "| Group | Symbol id | Text | Example (draft) | Reviewer note | Educator approval | Native-speaker approval |",
      "|-------|-----------|------|-----------------|---------------|-------------------|-------------------------|"]
for g, sid, text, ex, note in rows: md.append(f"| {g} | `{sid}` | {text} | {ex} | {note or ''} | ☐ | ☐ |")
md += ["", "Similar-looking pairs the recognizer must keep apart (FR-058): ब/व, घ/ध, म/भ, प/ष.", "",
       "Sign-off: Name / role: ____________  Date: ________  (both reviewers)"]
with open(os.path.join(root, "docs", "hindi-inventory.md"), "w", encoding="utf-8") as f: f.write("\n".join(md) + "\n")
print(f"{len(symbols)} symbols; {len(rows)} inventory rows")
