"""WordWise: sık kullanılan İngilizce kelime listesi üretir (veri seti temizliği için).

Kullanım (kendi bilgisayarında):
    pip install wordfreq
    python tools/make-wordlist.py 60000 WordWise.WiktionaryImporter/wordlists/en-top.txt

Çıktı: satır başına bir kelime (küçük harf, sadece a-z ' -). Sonra:
    dotnet run --project WordWise.WiktionaryImporter -c Release -- --prune --wordlist <liste> --connection "<bağlantı>"
(önce --apply olmadan çalıştır: sadece rapor verir, hiçbir şey silmez.)
"""
import re
import sys

from wordfreq import top_n_list

count = int(sys.argv[1]) if len(sys.argv) > 1 else 60000
out = sys.argv[2] if len(sys.argv) > 2 else "en-top.txt"

pattern = re.compile(r"^[a-z][a-z'\-]{0,38}[a-z]$")
words = [w for w in top_n_list("en", count * 2) if pattern.match(w)][:count]

with open(out, "w", encoding="utf-8", newline="\n") as handle:
    handle.write("\n".join(words) + "\n")

print(f"{len(words)} kelime yazıldı: {out}")
