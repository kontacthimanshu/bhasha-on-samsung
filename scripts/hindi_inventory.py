"""Single source of the DRAFT introductory Hindi inventory (T116).
Used by gen_deva_templates.py, gen_hi_content.py and the docs table. Approval pending (DEP-003)."""

VOWELS = [  # id, independent letter, matra (dependent sign) or None, translit
    ("a", "अ", None, "a"), ("aa", "आ", "ा", "aa"), ("i", "इ", "ि", "i"), ("ii", "ई", "ी", "ii"),
    ("u", "उ", "ु", "u"), ("uu", "ऊ", "ू", "uu"), ("ri", "ऋ", "ृ", "ri"), ("e", "ए", "े", "e"),
    ("ai", "ऐ", "ै", "ai"), ("o", "ओ", "ो", "o"), ("au", "औ", "ौ", "au"),
]
CONSONANTS = [
    ("ka","क"),("kha","ख"),("ga","ग"),("gha","घ"),("nga","ङ"),
    ("ca","च"),("cha","छ"),("ja","ज"),("jha","झ"),("nya","ञ"),
    ("tta","ट"),("ttha","ठ"),("dda","ड"),("ddha","ढ"),("nna","ण"),
    ("ta","त"),("tha","थ"),("da","द"),("dha","ध"),("na","न"),
    ("pa","प"),("pha","फ"),("ba","ब"),("bha","भ"),("ma","म"),
    ("ya","य"),("ra","र"),("la","ल"),("va","व"),
    ("sha","श"),("ssa","ष"),("sa","स"),("ha","ह"),
]
CONJUNCTS = [("ksha", "क्ष", ["ka","virama","ssa"]), ("tra", "त्र", ["ta","virama","ra"]), ("jnya", "ज्ञ", ["ja","virama","nya"]), ("shra", "श्र", ["sha","virama","ra"])]
SIGNS = [("anusvara", "ं"), ("chandrabindu", "ँ"), ("visarga", "ः"), ("virama", "्")]
DIGITS = ["०","१","२","३","४","५","६","७","८","९"]
