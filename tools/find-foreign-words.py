"""WordWise: İngilizce olmayan (başka bir dilin) kelimelerini bulur.

Mantık: bir kelime İngilizce'de NADİR ama başka bir dilde (Türkçe, Almanca, Fransızca...) YAYGINSA büyük olasılıkla o dilin
kelimesidir (örn. "araba": Türkçe'de yaygın, İngilizce'de çok nadir). İngilizce'de sık geçen kelimeler (die, was, bad...)
hiçbir zaman işaretlenmez. Sonuç bir ADAY listesidir: kontrol edip --remove-list ile uygularsın; hiçbir şey otomatik silinmez.

Kullanım (kendi bilgisayarında):
    pip install wordfreq
    dotnet run --project WordWise.WiktionaryImporter -c Release -- --export-words Data/all-words.txt
    python tools/find-foreign-words.py Data/all-words.txt Data/foreign-candidates.txt
    # Seçenekler: --en-max 3.0 --other-min 3.5 --margin 1.5 --langs tr,de,fr
"""
import argparse
import collections
import sys

from wordfreq import zipf_frequency

DEFAULT_LANGS = "tr,de,fr,es,it,pt,nl,sv,da,nb,pl,fi,id,ro,hu,cs,ca"

parser = argparse.ArgumentParser()
parser.add_argument("input")
parser.add_argument("output")
parser.add_argument("--en-max", type=float, default=3.0, help="İngilizce Zipf sıklığı bunun ALTINDA olmalı (varsayılan 3.0 = nadir)")
parser.add_argument("--other-min", type=float, default=3.5, help="Diğer dilde Zipf sıklığı en az bu olmalı (varsayılan 3.5)")
parser.add_argument("--margin", type=float, default=1.5, help="Diğer dil İngilizce'den en az bu kadar sık olmalı")
parser.add_argument("--langs", default=DEFAULT_LANGS)
args = parser.parse_args()

langs = [l.strip() for l in args.langs.split(",") if l.strip()]
with open(args.input, encoding="utf-8") as handle:
    words = [line.strip().lower() for line in handle if line.strip()]

found = []
for index, word in enumerate(words, 1):
    if index % 50000 == 0:
        print(f"{index:,} / {len(words):,} kelime tarandı...", file=sys.stderr)
    english = zipf_frequency(word, "en")
    if english >= args.en_max:
        continue
    best_lang, best = max(((lang, zipf_frequency(word, lang)) for lang in langs), key=lambda item: item[1])
    if best >= args.other_min and best - english >= args.margin:
        found.append((best - english, word, best_lang, english, best))

found.sort(reverse=True)
with open(args.output, "w", encoding="utf-8", newline="\n") as handle:
    handle.write("# kelime\tdil\ten_zipf\tdiger_zipf  (kelime, dil kodu, İngilizce sıklığı, o dildeki sıklığı)\n")
    for _, word, lang, en, other in found:
        handle.write(f"{word}\t{lang}\t{en:.2f}\t{other:.2f}\n")

counts = collections.Counter(lang for _, _, lang, _, _ in found)
print(f"\n{len(found):,} aday bulundu ({len(words):,} kelimeden): {args.output}")
print("Dillere göre: " + ", ".join(f"{lang}={count:,}" for lang, count in counts.most_common()))
print("En güçlü 30 aday: " + ", ".join(f"{word}({lang})" for _, word, lang, _, _ in found[:30]))
