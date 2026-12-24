"""Merges chunks of text into i18n. Run: python3 tools/merge_i18n.py chunk.ru.json chunk.en.json [more pairs]. A chunk given later wins."""
import json, re, sys
def load(p): return json.load(open(p, encoding="utf-8"))
ru, en = load("i18n/ru.json"), load("i18n/default.json")
for a, b in zip(sys.argv[1::2], sys.argv[2::2]):
    for base, part, lang in ((ru, load(a), "ru"), (en, load(b), "en")):
        for k, v in part.items():
            if k in base and base[k] != v: print(f"replaced {lang} {k}: {base[k][:50]!r} -> {v[:50]!r}")
            base[k] = v
tok = lambda s: sorted(set(re.findall(r"\{\{(\w+)\}\}", s)))
bad = sorted(set(ru) ^ set(en)); print("no pair:", bad) if bad else None
for k in sorted(set(ru) & set(en)):
    if tok(ru[k]) != tok(en[k]): print("tokens", k, tok(ru[k]), tok(en[k]))
    if re.search("[—→×–]", ru[k] + en[k]): print("not in the game font:", k)
for p, d in (("i18n/ru.json", ru), ("i18n/default.json", en)): open(p, "w", encoding="utf-8").write(json.dumps(d, ensure_ascii=False, indent=2) + "\n")
print("keys", len(ru))
