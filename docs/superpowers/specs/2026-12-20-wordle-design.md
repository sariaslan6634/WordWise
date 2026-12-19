# Wordle (günlük 5 harfli oyun) — kısa tasarım

## Amaç
İngilizce öğrenenler için günlük, Wordle tarzı bir oyun: 5 harfli gizli kelime, 6 hak, harf renkleri (yeşil/sarı/gri). Parolla'nın yanında günlük oyun olarak yer alır.

## Hedefler / hedef olmayanlar
- Hedef: herkese aynı gün aynı kelime; cevap sunucuda kalır; puan + istatistik + sıralamaya girer.
- Hedef olmayan: Türkçe karşılığa göre filtreleme (sonra), puan sistemi revizyonu (sonra), paylaşım kartı.
- Kötü sonuç: cevabın tarayıcıya sızması; geçersiz tahminin hak yakması.

## Kısıtlar
- Havuz: yayındaki, 5 harfli, yalnızca A–Z kelimeler (1747 kelime).
- Mevcut yapı: GameClock/DayKey, GameResult, GameType enum, Parolla katmanları örnek alınır.

## Yaklaşımlar
1. Parolla gibi sunucu taraflı durum (`WordleGame`, kullanıcı/gün başına bir satır, tahminler JSON) — SEÇİLDİ: hile yok, sayfa yenilense durum korunur.
2. İstemci taraflı oyun, sonuç sonda bildirilir — hile kolay, reddedildi.

## Tasarım
- Yeni `GameType.Wordle = 4`, yeni `WordleGame` entity (UserId, DayKey, Answer, GuessesJson, Status; unique UserId+DayKey).
- Endpoint'ler: `GET api/Games/wordle`, `POST wordle/guess`, `POST wordle/start` (yalnızca test modunda yeniden başlatma).
- Tahmin kuralları: 5 harf, listede olmalı (değilse hata, hak yanmaz); renk hesabı standart Wordle (tekrarlı harflerde doğru işlem).
- Bitişte cevap, anlam, Türkçesi ve kelime defterine kaydet ikonu döner.
- Puan: 1. tahmin 30, 2: 25, 3: 20, 4: 15, 5: 10, 6: 5; kaybedene 0. Kazanınca `GameResult` yazılır (Wordle=4).
- Test modu: `Games:ParollaUnlimited` ayarı yeniden başlatmayı açar (aynı bayrak).
- Frontend: `/learn/wordle`, 6x5 ızgara, ekran + fiziksel klavye, renkli klavye, Parolla CSS diline uyumlu; menüye "Wordle".
- Stats/Rankings'te oyun etiketi "Wordle".

## Builder'a bırakılanlar
Animasyon detayları, hata mesajı metinleri.
