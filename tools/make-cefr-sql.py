"""WordWise: Words.CefrLevel alanını açık bir CEFR veri setiyle doldurmak için SQL üretir.

Kullanım (kendi bilgisayarında, isteğe bağlı; hazır çıktı tools/cefr-import.sql içinde):
    pip install cefrpy
    python tools/make-cefr-sql.py tools/cefr-import.sql

Kaynak: cefrpy (MIT, github.com/Maximax67/cefrpy; veri CEFR-J ve sıklık kaynaklarından derlenmiş).
Bir kelimenin birden çok türü (isim/fiil/sıfat…) varsa EN KOLAY (en düşük) seviye alınır; Parolla için
"tanıdık kelime" önemli. Değerler: A1=1 … C2=6 (CefrLevel enum'u ile aynı).
Üretilen SQL yalnızca CefrLevel'i NULL olan satırlara yazar; mevcut değerlere dokunmaz.
"""
import re
import sys

from cefrpy import CEFRAnalyzer

OK = re.compile(r"^[a-z][a-z'-]{0,99}$")
BATCH = 1000  # SQL Server'da tek INSERT ... VALUES en fazla 1000 satır


def main(path: str) -> None:
    analyzer = CEFRAnalyzer()
    rows = []
    for word in analyzer.yield_words():
        text = word.lower()
        if not OK.match(text):
            continue
        levels = analyzer.get_pos_level_dict_for_word(word)
        if not levels:
            continue
        rows.append((text, min(int(level) for level in levels.values())))
    rows = sorted(set(rows))

    # Aynı küçük harfli kelime birden çok kez gelirse en kolay seviyeyi tut.
    best: dict[str, int] = {}
    for text, level in rows:
        best[text] = min(level, best.get(text, 6))

    with open(path, "w", encoding="utf-8") as out:
        out.write("-- WordWise CEFR içe aktarma (otomatik üretildi: tools/make-cefr-sql.py)\n")
        out.write("-- Yalnızca Words.CefrLevel IS NULL olan satırlara yazar. Güvenle tekrar çalıştırılabilir.\n")
        out.write("SET NOCOUNT ON;\nIF OBJECT_ID('tempdb..#Cefr') IS NOT NULL DROP TABLE #Cefr;\n")
        out.write("CREATE TABLE #Cefr (Word nvarchar(100) COLLATE DATABASE_DEFAULT NOT NULL PRIMARY KEY, Level int NOT NULL);\n")
        items = sorted(best.items())
        for start in range(0, len(items), BATCH):
            chunk = items[start:start + BATCH]
            out.write("INSERT INTO #Cefr (Word, Level) VALUES " + ",".join(f"(N'{w.replace(chr(39), chr(39) * 2)}',{l})" for w, l in chunk) + ";\n")
        out.write("""
SELECT COUNT(*) AS DatasetWords FROM #Cefr;
SELECT COUNT(*) AS WordsBefore_NullCefr FROM Words WHERE CefrLevel IS NULL;

UPDATE w SET w.CefrLevel = c.Level
FROM Words w
JOIN #Cefr c ON c.Word = w.Text
WHERE w.CefrLevel IS NULL;
SELECT @@ROWCOUNT AS UpdatedWords;

SELECT COUNT(*) AS WordsAfter_NullCefr FROM Words WHERE CefrLevel IS NULL;
SELECT CefrLevel, COUNT(*) AS Adet FROM Words WHERE IsPublished = 1 GROUP BY CefrLevel ORDER BY CefrLevel;
DROP TABLE #Cefr;
""")
    print(f"{len(best)} kelime yazıldı -> {path}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "cefr-import.sql")
