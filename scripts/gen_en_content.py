"""Generates the DRAFT English content package content/en/package.json (T111).

review.status stays "draft" until a qualified educator and a native-speaker reviewer approve it
(constitution §4.7, FR-076). Draft packages validate but are never activated as reviewed content.
No audio is recorded yet. Every speech item is ttsAllowed and has no "audio" asset; recorded audio
is added at review (Gate H).
"""
import json, os

# letter, word, object id, sound hint (introductory phonics; distinct from the letter NAME)
WORDS = [
    ("A","Apple","apple","a, as in apple"), ("B","Ball","ball","b, as in ball"), ("C","Cat","cat","c, as in cat"),
    ("D","Dog","dog","d, as in dog"), ("E","Elephant","elephant","e, as in elephant"), ("F","Fish","fish","f, as in fish"),
    ("G","Goat","goat","g, as in goat"), ("H","Hat","hat","h, as in hat"), ("I","Igloo","igloo","i, as in igloo"),
    ("J","Jug","jug","j, as in jug"), ("K","Kite","kite","k, as in kite"), ("L","Lion","lion","l, as in lion"),
    ("M","Mango","mango","m, as in mango"), ("N","Nest","nest","n, as in nest"), ("O","Octopus","octopus","o, as in octopus"),
    ("P","Parrot","parrot","p, as in parrot"), ("Q","Queen","queen","q, as in queen"), ("R","Rabbit","rabbit","r, as in rabbit"),
    ("S","Sun","sun","s, as in sun"), ("T","Tiger","tiger","t, as in tiger"), ("U","Umbrella","umbrella","u, as in umbrella"),
    ("V","Van","van","v, as in van"), ("W","Watch","watch","w, as in watch"), ("X","Box","box","x, as at the end of box"),
    ("Y","Yak","yak","y, as in yak"), ("Z","Zebra","zebra","z, as in zebra"),
]
# A second reviewed-candidate example for some letters (multiple associations, FR-051)
EXTRA = {"A": ("Ant","ant"), "B": ("Bus","bus"), "C": ("Car","car"), "D": ("Duck","duck"), "E": ("Egg","egg"), "F": ("Frog","frog")}

def speech(sid, text): return {"speechId": sid, "text": text, "ttsAllowed": True}

symbols = []
for upper, word, obj, sound in WORDS:
    for ch in (upper, upper.lower()):
        sid = f"latn.{ch}"
        kind = "capital" if ch.isupper() else "small"
        assoc = [{
            "associationId": f"en.{ch}.{obj}", "locale": "en", "word": word,
            "phrase": speech(f"en.{ch}.{obj}.phrase", f"{upper} for {word}" if ch.isupper() else f"{ch} for {word.lower()}"),
            "objectId": f"obj.{obj}", "animationId": f"anim.{obj}", "difficulty": 1}]
        if upper in EXTRA:
            w2, o2 = EXTRA[upper]
            assoc.append({
                "associationId": f"en.{ch}.{o2}", "locale": "en", "word": w2,
                "phrase": speech(f"en.{ch}.{o2}.phrase", f"{upper} for {w2}" if ch.isupper() else f"{ch} for {w2.lower()}"),
                "objectId": f"obj.{o2}", "animationId": f"anim.{o2}", "difficulty": 1})
        symbols.append({
            "symbolId": sid, "unicode": ch,
            "name": speech(f"en.{ch}.name", f"{kind} {upper}"),
            "sound": speech(f"en.{ch}.sound", sound),
            "difficulty": 1 if ch.isupper() else 2,
            "associations": assoc,
        })

pkg = {
    "packageId": "bhasha.content.en",
    "version": "0.1.0",
    "languageId": "en",
    "locales": ["en-IN", "en-US"],
    "scripts": ["Latn"],
    "review": {"status": "draft", "notes": "Generated draft (scripts/gen_en_content.py). Associations and sounds need review by an English early-years educator and a native speaker before approval. 'X for Box' uses the final /ks/ sound on purpose: few child-friendly words start with that sound."},
    "symbols": symbols,
    "phrases": [
        speech("en.try-again", "Nice try! Let's write it again."),
        speech("en.not-sure", "I'm not sure what that was. Can you write it once more?"),
        speech("en.great", "Great writing!"),
        speech("en.out-of-range", "Let's use numbers from zero to one hundred."),
        # T170: encouragement, instructions and retry prompts. Supportive, never shaming (FR-092); draft until review.
        speech("en.well-done", "Well done! You wrote it yourself."),
        speech("en.keep-going", "You're doing great. Keep going!"),
        speech("en.almost", "Almost! Let's try that one together again."),
        speech("en.slow-down", "Let's write it slowly, one line at a time."),
        speech("en.bigger", "Can you write it a little bigger?"),
        speech("en.finish-hint", "When you finish, wait a moment, or press Done."),
        speech("en.start-hint", "Hold up one finger and write in the air."),
        speech("en.hand-lost", "I can't see your hand. Come back into the picture."),
        speech("en.break", "Time for a little break. Great work today!"),
    ],
    "assets": [],
}
path = os.path.join(os.path.dirname(__file__), "..", "content", "en", "package.json")
with open(path, "w", encoding="utf-8") as f: json.dump(pkg, f, ensure_ascii=False, indent=2)
print(f"{len(symbols)} symbols -> {os.path.normpath(path)}")
