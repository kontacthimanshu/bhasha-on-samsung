"""Generates the DRAFT shared numbers package content/numbers/package.json (T133).
101 values x {Latn (English names), Deva (Hindi names)}; counting count == value, groupSize 10.
Hindi number names are irregular. They need native-speaker review (DEP-003, T161) before approval."""
import json, os

ONES = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".split()
TENS = {2: "twenty", 3: "thirty", 4: "forty", 5: "fifty", 6: "sixty", 7: "seventy", 8: "eighty", 9: "ninety"}
def en(n):
    if n < 20: return ONES[n]
    if n == 100: return "one hundred"
    t, o = divmod(n, 10)
    return TENS[t] + ("" if o == 0 else "-" + ONES[o])

HI = ("शून्य एक दो तीन चार पाँच छह सात आठ नौ दस ग्यारह बारह तेरह चौदह पंद्रह सोलह सत्रह अठारह उन्नीस बीस "
      "इक्कीस बाईस तेईस चौबीस पच्चीस छब्बीस सत्ताईस अट्ठाईस उनतीस तीस इकतीस बत्तीस तैंतीस चौंतीस पैंतीस छत्तीस सैंतीस अड़तीस उनतालीस चालीस "
      "इकतालीस बयालीस तैंतालीस चवालीस पैंतालीस छियालीस सैंतालीस अड़तालीस उनचास पचास इक्यावन बावन तिरपन चौवन पचपन छप्पन सत्तावन अट्ठावन उनसठ साठ "
      "इकसठ बासठ तिरसठ चौंसठ पैंसठ छियासठ सड़सठ अड़सठ उनहत्तर सत्तर इकहत्तर बहत्तर तिहत्तर चौहत्तर पचहत्तर छिहत्तर सतहत्तर अठहत्तर उन्यासी अस्सी "
      "इक्यासी बयासी तिरासी चौरासी पचासी छियासी सत्तासी अट्ठासी नवासी नब्बे इक्यानवे बानवे तिरानवे चौरानवे पंचानवे छियानवे सत्तानवे अट्ठानवे निन्यानवे").split()
HI.append("एक सौ")
assert len(HI) == 101, len(HI)

OBJECTS = {1: ("sun", "सूरज", "सूरज"), 2: ("bird", "पक्षी", "पक्षी"), 5: ("apple", "सेब", "सेब"), 10: ("balloon", "गुब्बारा", "गुब्बारे"), 25: ("star", "तारा", "तारे"), 100: ("star", "तारा", "तारे")}
ROTATION = [("apple", "सेब", "सेब"), ("ball", "गेंद", "गेंदें"), ("star", "तारा", "तारे"), ("balloon", "गुब्बारा", "गुब्बारे"), ("fish", "मछली", "मछलियाँ")]
def obj(n): return OBJECTS.get(n, ROTATION[n % len(ROTATION)])
def deva(n): return "".join(chr(0x0966 + int(c)) for c in str(n))
def plural(word, n): return word if n == 1 else word + "s"

numbers = []
for n in range(101):
    o = obj(n)
    for script in ("Latn", "Deva"):
        text = str(n) if script == "Latn" else deva(n)
        if script == "Latn":
            name = {"speechId": f"num.en.{n}", "text": en(n).capitalize() + ".", "ttsAllowed": True}
            zero = {"speechId": "num.en.zero.explain", "text": "Zero means none at all. The basket is empty!", "ttsAllowed": True}
        else:
            name = {"speechId": f"num.hi.{n}", "text": f"{HI[n]}।", "ttsAllowed": True}
            zero = {"speechId": "num.hi.zero.explain", "text": "शून्य का मतलब है कुछ भी नहीं। टोकरी खाली है!", "ttsAllowed": True}
        counting = {"objectId": f"obj.{o[0]}", "animationId": f"anim.count.{o[0]}", "count": n, "groupSize": 10}
        if n == 0:
            counting = {"objectId": "obj.basket-empty", "animationId": "anim.count.empty", "count": 0, "zeroExplanation": zero}
        numbers.append({"value": n, "script": script, "text": text, "name": name, "counting": counting})

symbols = []
for d in range(10):
    for script, prefix, glyph, phrase in (("Latn", "latn", str(d), f"{en(d).capitalize()} {plural(obj(d)[0], d)}."),
                                          ("Deva", "deva", deva(d), f"{HI[d]} {obj(d)[2] if d != 1 else obj(d)[1]}।")):
        symbols.append({"symbolId": f"{prefix}.digit.{d}", "unicode": glyph,
                        "name": {"speechId": f"num.{prefix}.digit.{d}.name", "text": en(d) if script == "Latn" else HI[d], "ttsAllowed": True},
                        "difficulty": 1,
                        "associations": [{"associationId": f"num.{prefix}.{d}.{obj(d)[0]}", "locale": "en-US" if script == "Latn" else "hi-IN",
                                          "word": glyph, "phrase": {"speechId": f"num.{prefix}.{d}.phrase", "text": phrase, "ttsAllowed": True},
                                          "objectId": f"obj.{obj(d)[0]}", "animationId": f"anim.count.{obj(d)[0]}", "difficulty": 1}]})

pkg = {"packageId": "bhasha.content.numbers", "version": "0.1.0", "languageId": "mul", "locales": ["en-US", "hi-IN"], "scripts": ["Latn", "Deva"],
       "review": {"status": "draft", "notes": "Generated draft (scripts/gen_numbers_content.py). English names for Latn and Hindi names for Deva. Hindi names need native-speaker review (DEP-003)."},
       "symbols": symbols, "numbers": numbers,
       "phrases": [{"speechId": "num.en.out-of-range", "text": "Let's write numbers from zero to one hundred.", "ttsAllowed": True},
                   {"speechId": "num.hi.out-of-range", "text": "चलो, शून्य से सौ तक की संख्याएँ लिखते हैं।", "ttsAllowed": True},
                   {"speechId": "num.en.mixed", "text": "Let's write all the digits the same way. Try again!", "ttsAllowed": True},
                   {"speechId": "num.hi.mixed", "text": "चलो, सारे अंक एक ही तरह से लिखते हैं। फिर से कोशिश करो!", "ttsAllowed": True}],
       "assets": []}
path = os.path.join(os.path.dirname(__file__), "..", "content", "numbers", "package.json")
with open(path, "w", encoding="utf-8") as f: json.dump(pkg, f, ensure_ascii=False, indent=2)
print(len(numbers), "number entries,", len(symbols), "digit symbols")
