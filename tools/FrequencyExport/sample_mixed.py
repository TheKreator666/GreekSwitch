"""Collect long sentences that mix Greek and English, for the evaluation harness.

    curl -LO https://downloads.tatoeba.org/exports/per_language/ell/ell_sentences.tsv.bz2
    python tools/FrequencyExport/sample_mixed.py ell_sentences.tsv.bz2

Writes tests/GreekSwitch.Evaluation/Data/sentences.mixed.tsv as "source<TAB>text":

- "elwiki:<revision>": Greek Wikipedia, Greek prose with English terms;
- "enwiki:<revision>": English Wikipedia, English prose with Greek words;
- "tatoeba:<id>": every suitable Tatoeba sentence.

Wikipedia text is CC BY-SA 4.0: https://el.wikipedia.org/?oldid=<revision> (or en.) is the
article version a sentence was taken from. Tatoeba is CC BY 2.0 FR. The articles change over
time, so a new run gives other sentences: commit the output together with a new baseline.
"""

import bz2
import hashlib
import json
import pathlib
import random
import re
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request

SEED = 42
PER_ARTICLE = 4
BATCH = 20  # article introductions per request, the most the API allows
CACHE = pathlib.Path(tempfile.gettempdir()) / "greekswitch-sample-mixed"  # replies, so a stopped run can go on
OUT = pathlib.Path(__file__).resolve().parents[2] / "tests" / "GreekSwitch.Evaluation" / "Data" / "sentences.mixed.tsv"

# (sentences wanted, searches)
WIKIS = {
    "el": (200, [
        "λογισμικό open source", "γλώσσα προγραμματισμού compiler", "λειτουργικό σύστημα kernel",
        "web browser εφαρμογή", "cloud υπηρεσία server", "machine learning αλγόριθμος",
        "marketing επιχείρηση brand", "video game παίκτης online", "smartphone οθόνη android",
        "social media χρήστες", "hip hop άλμπουμ single", "startup επενδυτές", "ασφάλεια δικτύου firewall",
        "e-commerce ηλεκτρονικό εμπόριο", "βάση δεδομένων SQL", "project management διαχείριση έργου",
    ]),
    "en": (100, [
        "Greek cuisine dish ingredients", "Greek etymology word meaning", "rebetiko Greek music",
        "ancient Greek philosophy term", "Greek folk dance", "Greek mythology name derived",
        "Modern Greek grammar", "Greek Orthodox feast", "Greek newspaper", "village Greece municipality name",
    ]),
}

LATIN = re.compile(r"[A-Za-z]+(?:'[a-z]+)?\Z")
GREEK = re.compile(r"[ΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩΆΈΉΊΌΎΏαβγδεζηθικλμνξοπρσςτυφχψωάέήίόύώϊϋΐΰ]+\Z")


def script_counts(text: str) -> tuple[int, int] | None:
    """(Greek words, English words of 2+ letters), or None if a word mixes scripts or can't be typed."""
    greek = latin = 0
    for word in re.split(r"[ ,.()!?\"-]+", text):
        if not word:
            continue
        if GREEK.match(word):
            greek += 1
        elif LATIN.match(word):
            latin += len(word) > 1
        else:
            return None
    return greek, latin


def api(lang: str, **query: object) -> dict:
    query |= {"format": "json", "formatversion": 2, "action": "query"}
    request = urllib.request.Request(
        f"https://{lang}.wikipedia.org/w/api.php?{urllib.parse.urlencode(query)}",
        headers={"User-Agent": "sentence-sampler/1.0"})
    saved = CACHE / (hashlib.sha256(request.full_url.encode()).hexdigest() + ".json")
    if saved.exists():
        return json.loads(saved.read_text(encoding="utf-8"))
    for _ in range(8):
        time.sleep(3)  # and as long as Wikipedia asks for when that's too fast
        try:
            with urllib.request.urlopen(request, timeout=60) as response:
                data = json.load(response)
        except urllib.error.HTTPError as error:
            if error.code != 429:
                raise
            wait = error.headers.get("Retry-After", "")
            time.sleep(int(wait) if wait.isdigit() else 30)
            continue
        if "query" in data:
            CACHE.mkdir(exist_ok=True)
            saved.write_text(json.dumps(data), encoding="utf-8")
            return data
        time.sleep(30)  # an error in the reply body: overloaded search
    raise RuntimeError(f"{lang}.wikipedia.org keeps refusing; try again later")


def suitable(text: str, minor: int) -> bool:
    if not 14 <= len(text.split()) <= 40 or "  " in text or text.count("(") != text.count(")"):
        return False
    if (counts := script_counts(text)) is None:
        return False
    return min(counts) >= minor and max(counts) >= 8


def wikipedia(lang: str, wanted: int, searches: list[str]) -> list[tuple[str, str]]:
    pages = set()
    for search in searches:
        pages |= {hit["pageid"] for hit in api(lang, list="search", srsearch=search, srlimit=200)["query"]["search"]}

    found = []
    order = sorted(pages)
    random.Random(SEED).shuffle(order)
    for i in range(0, len(order), BATCH):
        if len(found) >= wanted:
            break
        batch = api(lang, prop="extracts|revisions", rvprop="ids", exintro=1, explaintext=1, exlimit=BATCH,
                    pageids="|".join(map(str, order[i:i + BATCH])))["query"]["pages"]
        for page in batch:
            sentences = re.split(r"(?<=[^\W\d_]{3}[.])\s+(?=[^\W\d_])|\n+", page.get("extract", ""))
            good = [s.strip() for s in sentences if s.strip().endswith(".") and suitable(s.strip(), 3 if lang == "el" else 1)]
            good = random.Random(page["pageid"]).sample(good, min(PER_ARTICLE, len(good)))
            found += [(f"{lang}wiki:{page['revisions'][0]['revid']}", s) for s in good]

    found = list({text: (source, text) for source, text in found}.values())[:wanted]
    print(f"{lang}wiki: {len(found)} sentences, {len(pages)} articles found", file=sys.stderr)
    return sorted(found)


def tatoeba(path: str) -> list[tuple[str, str]]:
    with bz2.open(path, "rt", encoding="utf-8") as f:
        rows = [line.rstrip("\n").split("\t") for line in f]
    found = []
    for sid, _, text in rows:
        counts = script_counts(text)
        if counts and counts[0] >= 4 and counts[1] >= 1 and "  " not in text:
            found.append((f"tatoeba:{sid}", text))
    return sorted(found)


if __name__ == "__main__":
    lines = [row for lang, (wanted, searches) in WIKIS.items() for row in wikipedia(lang, wanted, searches)]
    lines += tatoeba(sys.argv[1])
    header = (
        "# Real sentences mixing Greek and English, collected by tools/FrequencyExport/sample_mixed.py\n"
        "# elwiki:/enwiki:<revision>: Wikipedia, CC BY-SA 4.0, https://el.wikipedia.org/?oldid=<revision> (or en.)\n"
        "# tatoeba:<id>: Tatoeba, CC BY 2.0 FR, https://tatoeba.org/sentences/show/<id>\n")
    OUT.write_text(header + "".join(f"{s}\t{t}\n" for s, t in lines), encoding="utf-8", newline="\n")
    print(f"{OUT}: {len(lines)} sentences", file=sys.stderr)
