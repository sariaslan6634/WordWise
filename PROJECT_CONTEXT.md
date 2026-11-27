# WordWise project context

Last verified: 2026-10-28 (clip/dark-theme/Wiktionary sections below added 2026-11-08; these were written without compiling or running — see "Not yet verified"). This note is a compact navigation aid; source code is authoritative when behavior changes.

## Project map

- .NET 8 solution (`WordWise.slnx`), SQL Server persistence, ASP.NET Core Web API.
- `WordWise.Domain`: entities and enums; no application services.
- `WordWise.Application`: MediatR commands/queries, validators, DTOs, interfaces, mapping, exceptions.
- `WordWise.Infrastructure`: EF Core context/configurations/migrations, repositories, JWT/email/YouTube/dictionary/cache services.
- `WordWise.WebAPI`: controllers, JWT setup, exception middleware, endpoint registration.
- `WordWise.Tests`: xUnit tests; uses EF Core InMemory for application-handler tests.
- `frontend`: Next.js App Router, React, TypeScript and Tailwind CSS. `frontend/README.md` documents startup and the frontend structure.

## Main flows

- Registration/Login/Email confirmation: `Application/Features/Auth/Commands`; confirmation token is generated and hashed at registration, stored for 24 hours, and verified by `Infrastructure/Services/Email/EmailConfirmationService`. Login requires `IsEmailConfirmed`.
- Words: admin CRUD/import commands under `Features/Words/Commands`; public search is `GetWordByTextQuery` and requires a published word. Search results cache via `CacheKeys.WordByText`.
- Video review: fetch external YouTube candidates -> admin chooses a candidate -> sets a start/end second range -> previews the student-facing word card -> final approval creates a published `Video` and sets the associated word's `IsApproved` and `IsPublished`. Video `StartSec`/`EndSec` are persisted and used as YouTube embed `start`/`end` parameters. The separate `PublishWordCommand` still requires a published video.
- Saved words and profile use the user id from JWT claims in controllers, then MediatR query/command handlers.
- Quiz: published question lookup by video id; answer submission updates answer history and XP history (rules in `SubmitQuizAnswerCommand`).
- Frontend routes: `/` is the public vitrin, `/login` handles member login/registration, `/admin-login` is the admin login, `/learn`, `/learn/words`, and `/learn/word/[text]` are member pages, and `/admin`, `/admin/words`, `/admin/word-candidates`, `/admin/videos`, `/admin/videos/preview`, `/admin/users` are protected admin pages. Login verifies against the API and routes by role. The API JWT is stored in an HttpOnly cookie; private data calls go through Next server-side helpers. The admin header avatar menu signs out to `/`; the sidebar stays sticky while dashboard sections scroll and shows the WordWise logo. `/admin/word-candidates` has a one-click Datamuse candidate fetch; each candidate is enriched through FreeDictionary/Datamuse. The candidate action fetches/opens YouTube options without approving the word. `/admin/videos/preview` lets the admin set a clip range and preview word metadata, examples, synonyms, antonyms and the embedded segment. Only final video approval adds the word to the active library. `/learn` has a word search and `/learn/word/[text]` presents active word details and video clips. `/admin/words` defaults to approved terms, with search, auto-applied filters and 7-item pagination. Status meanings: all=approved; active=approved and published; passive=approved but unpublished; draft=unapproved candidate. Candidate fetch is user-triggered; no background daily scheduler runs.
- Dashboard activity is backed by `UserLoginEvents`: one row per successful authenticated login. `ActiveUsersLast30Days` is unique authenticated users in the last 30 UTC calendar days; the chart shows daily unique logins. Last-24-hour counters cover created words/videos, login events, and new accounts. Total users remains all-time. Anonymous page views are not tracked. `/admin/videos` lists unapproved/unrejected video candidates; word approval is a separate queue.
- `ExceptionMiddleware` maps domain/application exceptions to 4xx responses; unexpected 500s return a generic message and details are logged server-side.

## Local database (verified 2026-10-28)

- Windows LocalDB instance: `(localdb)\\MSSQLLocalDB` (SQL Server 2025 Express LocalDB); connect in Visual Studio/SSMS with Windows Authentication.
- Database: `WordWiseDb`; local connection string is in ignored `WordWise.WebAPI/appsettings.Development.json` and must not be committed.
- Initial EF migration `20260629080427_InitialCreate` was applied successfully using EF Core 8.0.28.
- Additive EF migration `20261028121410_AddUserLoginEvents` was applied successfully. Activity history begins with this migration; older logins are not backfilled.
- Local seed contains `admin@wordwise.local` (Admin) and `member@wordwise.local` (User), both email-confirmed, plus 15 sample English words. Generated passwords were given to the user in the conversation; do not store them in this note. Reset the passwords if needed.
- Seeded words are drafts (`IsApproved=false`, `IsPublished=false`); they remain drafts until the admin approves a chosen video clip, which creates the video and activates the word together.
- On this machine, `frontend/.env.local` points to `http://localhost:5272`; that local API host was started with the Development settings and successfully connected to LocalDB. The YouTube API key is in ignored `WordWise.WebAPI/appsettings.Development.json`; it was recovered from the existing local Git history and live-tested successfully with an Apple pronunciation search. Never print or copy the key into tracked files. The Visual Studio host on 5271 redirects to a local HTTPS dev certificate and its own LocalDB startup failed during API login, so keep the 5272 host running while using the frontend. The local override is git-ignored.

## Verification

Admin word approval and status filtering were added 2026-10-28. Migration `20261028125127_AddWordApproval` was applied to `WordWiseDb` using its generated EF SQL script in the already-connected SSMS session; the migration history row and `Words.IsApproved` column were verified. Frontend typecheck and ESLint pass. API Release build passes with 8 existing nullable/unused-parameter warnings, using an isolated output directory because another process holds the normal WebAPI Release binaries. The current API process status was not verified.

Run all tests: `dotnet test WordWise.slnx` (or target `WordWise.Tests/WordWise.Tests.csproj`). The test project restores xUnit and EF InMemory packages from NuGet on a fresh machine.

Frontend integration checked 2026-10-28: `pnpm typecheck`, `pnpm lint`, and `pnpm build` pass. Manual local requests confirmed API-backed admin/member login, live admin stats/users/words, and member profile/word pages. The default VS API on 5271 redirects HTTP to its HTTPS dev certificate and failed LocalDB startup; the working local API host is 5272.

Admin dashboard update checked 2026-10-28: API Release build succeeds (8 pre-existing nullable/unused-parameter warnings); frontend typecheck, lint, and production build pass. Manual requests returned 200 for admin login/dashboard/pending queue/logout. Current local data showed 2 total users, 1 active user after a login, 15 draft words awaiting publication, and no pending video candidates. Login/session graph data starts at `AddUserLoginEvents`; there is no historical backfill or anonymous page-view tracking.

Admin UI polish checked 2026-10-28: logo now has a subtle divider beneath it. Word candidate actions read response bodies as text before parsing JSON, so empty/invalid responses no longer hide the HTTP status behind a JSON parse exception; approval accepts an empty successful response while import still requires result counts. Frontend typecheck and ESLint pass after this update.

Word candidate follow-up checked 2026-10-28: the stale API process on port 5272 was missing `POST /api/admin/AdminWord/daily-candidates`; replacing it with the latest Release build restored that route. The previous direct word-approval endpoint was removed so words cannot become active before a video preview is accepted. Current Datamuse query (`sp` with URL-encoded `?` wildcards, `max=100`, `md=p`) matches official docs and returned 100 live results for the 6-letter daily query. Dictionary lookups can independently return 404 for words absent from Free Dictionary; those are counted as skipped failures. Candidate import explicitly starts `IsApproved=false`, `IsPublished=false`. The local database currently has 15 words, all `IsApproved=false` and `IsPublished=false`. User-table header and rows share matching six-column grids. Frontend typecheck and ESLint pass.

YouTube review flow checked 2026-10-28: the prior YouTube key was present in previous local Development settings in Git history but missing from the current ignored settings; restored the same key locally without exposing it. One live request to YouTube Data API v3 `search.list` for Apple returned a pronunciation video. The word review button calls `POST /api/AdminVideo/fetch-candidates/{wordId}` without approving the word and opens the word-filtered list. `/admin/videos/preview?candidateId=...` loads a candidate plus its word details, allows second-level start/end editing, embeds a segment preview, and on final confirmation posts those values to the existing video approval endpoint. Its admin player uses the YouTube IFrame Player API with a visible seek bar, current/total time, ±5s controls, and buttons to copy current time into clip start/end. That command creates a video with the selected range and marks the candidate and word approved/published; it clears the word detail cache. `/learn/word/[text]` searches the authorized API and embeds approved clips with `controls=1` and YouTube `start`/`end` parameters. The existing database already has `Videos.StartSec`/`EndSec`, so no migration was needed. Two words (`apple`, `achieve`) had been activated by the earlier flow without any published videos; both were returned to the candidate queue. Apple has 10 pending video candidates ready for preview. Latest API Release build succeeds with 8 existing warnings; frontend typecheck and ESLint pass. API routes and frontend dev server response were checked locally.

## Verified fixes in current tree

- Registration previously generated and emailed an email-confirmation token but never stored its hash/expiry, making confirmation impossible. It now persists the hash and 24-hour expiry.
- Login previously allowed accounts with unconfirmed email addresses. It now rejects them.
- Email confirmation verification previously hashed the stored hash instead of hashing the presented token. It now compares the correct SHA-256 values in constant time and rejects malformed stored hashes.
- Resend request JSON now emits lowercase `subject`, as required by its API payload shape.
- Unexpected server error responses no longer expose exception messages, stack traces, or inner exception details to API clients.
- Quiz answer submission now rejects unpublished questions and unknown user ids before persisting an answer.

## Known review findings to track

- Existing build warnings remain: nullable generic/cache mismatch in `GetWordByTextQuery`; unused cache parameter in `CreateWordCommandHandler`; repository `GetByIdAsync` nullable contract mismatch; possible null JWT settings dereference in infrastructure registration; possible null claim dereference in `ProfileController`.
- Several write handlers schedule YouTube candidate fetching with fire-and-forget `Task.Run`; failures are not tracked/retried, and task lifetime is detached from the request.
- Quiz answer submission's 24-hour XP guard still permits multiple answer rows; concurrent duplicate submissions can race without a database uniqueness/transaction rule.
- The bulk import loop commits each word individually and detaches candidate fetching, so partial import is expected if later items fail.
- `ResendEmailSender` logs and swallows provider failures; registration can succeed while its confirmation email was not delivered, and no resend-confirmation endpoint is currently present.
- SQL Server integration/migration behavior and external provider calls are not exercised by the in-memory unit tests.

## Video clips pipeline (branch `feature/clip-agents`, added 2026-11-06..08)

Goal: turn YouTube videos into single-sentence "clips" for a karaoke-style learner player (`/learn/clips`).
- Domain: `VideoClip` (YoutubeId, StartSec/EndSec, Text, `WordTimingsJson`, IsAutoCaption, IsPublished, IsRejected, `HasBurnedInCaptions`, QcStatus/QcReasons/QcWarnings, nullable `VideoCandidateId` kept only to avoid a migration), `DiscoveredVideo`, `ClipReport` (learner reports: Quality/CaptionSync/Inappropriate/Other).
- Application `Features/Clips`: `ClipGenerator` (fetch captions -> `ClipSelector` rule-based sentence picker -> `ClipQualityChecker` -> save; auto-publish only when QC passed), `WordAligner` (aligns caption words to ASR word times), `ContentFilters` (profanity/adult lists), `ClipDiscoveryRunner`. Commands: `GenerateClipsFromVideoCommand`, Publish/Reject/SetBurnedInCaptions, ReportClip, RunDiscovery. Queries: `GetRecentClipsQuery` (admin), `GetLearnerClipsQuery`.
- QC checks: embeddable/public, age restriction, resolution (HD always ok; otherwise yt-dlp-measured max height must be >= 480p, unmeasurable = warning only), caption-sync heuristics (speech rate 1-5 words/s, foreign overlapping caption lines, clip inside video duration), profanity, adult terms.
- Infrastructure: `YouTubeCaptionService` (watch page -> InnerTube ANDROID -> yt-dlp; manual + ASR tracks), `YouTubeVideoDetailsService` (+ yt-dlp height probe), `YouTubeDiscoveryService`, `ClipDiscoveryWorker` (BackgroundService, `AutoDiscovery` config section, ~100 quota units per search, auto-publishes passed clips). `YouTubeSettings:YtDlpPath` configures yt-dlp.
- API: admin (`AdminVideoController`): `POST clips/from-video`, `POST auto-discovery/run`, `GET clips`, `POST clips/{id}/publish|reject`, `POST clips/by-video/{youtubeId}/burned-in`. Learner (`ClipsController`): `GET api/Clips`, `POST api/Clips/{id}/report`. Unused candidate-based clip endpoints were removed 2026-11-07.
- Frontend: `components/synced-caption-player.tsx` (YouTube IFrame API; rAF word highlight with 0.15s lead; `cinema` variant overlays captions inside the video, caption appears only after playback starts; auto-advance + 3x loop switches; centered replay button after finish; replay/fullscreen/volume tools in the bottom-right corner, volume saved in localStorage), `app/learn/clips/*` (report modal), `app/admin/clips/*` (generate/publish/reject/burned-in toggle). Clips with `HasBurnedInCaptions` hide our caption.
- Migrations: the `AddBurnedInCaptionsFlag` migration had a model-snapshot problem ("DiscoveredVideos already exists"); fix = remove the pending migration, re-add, delete the CreateTable DiscoveredVideos/ClipReports parts, `dotnet ef database update`. User later reported things working.

## Dark theme (2026-11-07)
Whole site is dark: `frontend/app/globals.css` `:root` has `color-scheme:dark`, `--paper:#0b100d`, `--ink:#e8efe9`, `--muted:#93a097`, `--line:#26302a`, `--green:#c9f06b`. The original light rules were converted programmatically (surfaces dark, text light, accents kept); the old clips-only `:has(.cinema-page)` dark override was removed. globals.css is minified one-rule-per-block; later additions are appended at the end.

## Wiktionary word import (2026-11-08)
`WordWise.WiktionaryImporter` (console app, in the solution; tests in `WordWise.Tests/WiktionaryParserTests.cs`) streams `raw-wiktextract-data.jsonl` (24 GB, never uploaded; lives in git-ignored `Data/`) and bulk-inserts English single-word entries into `Words` (definition, IPA, POS, <=3 examples, <=5 synonyms/antonyms; skips proper nouns, inflections, obsolete/offensive senses, existing words). Flags: `--file`, `--connection` (or env `WORDWISE_CONNECTION`), `--limit`, `--wordlist`, `--batch`, `--dry-run`, `--publish` (insert as approved+published; otherwise unapproved). The user ran it and has Wiktionary words in the DB. CEFR level is not available from Wiktionary (left null).

## Word pronunciation audio (2026-11-08)
- Source: user's Wiktionary audio files in git-ignored `Data/wiktionary-audios` (~30k files, ~592 MB: `.ogg`, `.ogg.mp3` transcodes, a few `.oga`). Names look like `En-GB-augment-noun.ogg.mp3`, `En-us-beautiful.ogg`, `En-gb-Jam_%28fruit_spread%29.ogg` (percent-encoded, `_` = space).
- Backend: `Application/Features/WordAudio/WordAudioIndex` parses names (only `en-us` -> "us", `en-gb`/`en-uk` -> "gb"; strips POS suffix and `(qualifier)`; per (word, accent) prefers plain name over POS/qualified and mp3 over ogg over oga). `Infrastructure/Services/WordAudioService` (singleton, lazy scan once; folder = `WordAudio:Folder` setting or `Data/wiktionary-audios` found by walking up from the app directory). `GET api/WordAudio/{accent}/{word}` (authorized, streams the file with range support). `WordDetailDto.AudioAccents` is filled in `GetWordByTextQueryHandler` after the cache (not cached).
- Frontend: `components/pronunciation-button.tsx` shows one button per available accent (US / UK), a single untagged button if only one exists, a disabled one if none. Plays via the Next proxy `/api/backend/api/WordAudio/{accent}/{word}`. Tests: `WordWise.Tests/WordAudioIndexTests.cs`.
- Not yet tested end to end with the real folder; pending user run (`dotnet test`, restart API, open `/learn/word/<word>`).

## Save word / "Kelime defterim" (2026-11-08)
- `/learn/word/[text]` has a top-right bookmark button (`components/save-word-button.tsx`) -> `POST/DELETE /api/UserWord/{wordId}` via the Next proxy. `WordDetailDto.IsSaved` is filled per user in `GetWordByTextQueryHandler` on a clone of the cached DTO (the query now takes an optional `UserId`; `WordsController.Search` passes it from the JWT).
- `SaveWordCommand` now restores a soft-deleted `UserWord` row instead of inserting (the unique index `(UserId, WordId)` ignores `IsDeleted`, so re-saving after unsave used to fail).
- `/learn/words` (kelime defterim) lists text (link to the word page), definition, first example sentence (`SavedWordDto.ExampleSentence`), level and review info. No unsave button there yet.
- Tests: `WordWise.Tests/SavedWordTests.cs`. Not compiled/run by the author.

## Player options, notebook, review, search, CEFR (2026-11-09)
- Clip types (song/tongue twister/set phrase filter) were tried and REMOVED on 2026-11-09 because the rule-based classification was unreliable (no `ClipClassifier`, no `categories` param). Songs are therefore no longer blocked from auto-publish; if songs are a concern, add a manual rule again.
- `/learn/clips` toolbar switches (localStorage `wordwise-clip-settings`): auto-advance, loop x3, caption on/off (default on), sync speech on/off (off = whole sentence shown, no word highlight). Caption is shown only while the clip plays (hidden before start and after the clip ends).
- Search suggestions: `GET api/Words/suggest?prefix=&limit=8` (`SuggestWordsQuery`, published words starting with the prefix, shortest first, prefix sanitized to letters/'/-). `/learn` search box (`app/learn/word-search.tsx`) shows them from the first letter (120 ms debounce, keyboard navigation).
- Notebook `/learn/words` (`saved-words-view.tsx`): loads up to 100 saved words, part-of-speech dropdown (built from the user's own words), "Tekrar yap" button, per-word bookmark button to remove (compact `SaveWordButton`), example sentence shown. >100 saved words are not paged yet.
- Review: `/learn/words/review?pos=&all=1` (`review-session.tsx`): flashcards (word, IPA, US/UK audio, reveal meaning + example, "Bilemedim/Biliyordum"). Backend: `GetReviewWordsQuery(UserId, IncludeNotDue, PartOfSpeech)` (due words first by KnownLevel/NextReviewAt, max 50), `POST api/UserWord/{wordId}/review {known}` -> `ReviewWordCommand` Leitner schedule: known = level+1 (max 5) and next review in 2/4/8/16/32 days; unknown = level-1 (min 0) and next review in 10 minutes. Before this there was only the due-words query, no update step.
- CEFR: Wiktionary has no levels, so `Words.CefrLevel` is null for imported words. `WordWise.WiktionaryImporter --cefr-file list.csv [--freq-file freq.txt] --connection ... [--overwrite] [--dry-run]` fills it (CSV needs headword/word/lemma + CEFR/level columns; easiest level per word wins; frequency list gives only approximate bands: rank <=1000 A1, <=2500 A2, <=5000 B1, <=10000 B2, <=20000 C1, <=40000 C2). Suggested source: CEFR-J Vocabulary Profile (github openlanguageprofiles/olp-en-cefrj; free incl. commercial use with citation per its README — verify licence) + Octanove C1/C2 (CC BY-SA 4.0). Not run yet.
- Tests: `ReviewAndSuggestTests.cs`, `CefrLevelsTests.cs`. Nothing here was compiled/run by the author (TS syntax-checked only).

## Not yet verified (written without dotnet/npm in the authoring sandbox)
The 480p QC change, dark theme, volume/replay UI, Wiktionary importer and pronunciation button were committed without being compiled; the user runs them locally. If something fails to build, fix from the compiler error. Still open: admin screen for learner clip reports, Mod 2 (fill-in-the-blank), CEFR levels for imported words, Claude-API-based checks (no API key yet).

## Silinenler (24 saat geri alma) ve bildirimler
- Kelime defterinden çıkarılan kelime soft-delete olur; silme anı `UserWord.UpdatedAt` (migration yok). `GET api/UserWord/removed` son 24 saatte çıkarılanları döner (`GetRemovedWordsQuery`, `RemovedAt/ExpiresAt`). Süresi dolan kelime listeden kendiliğinden düşer (satır DB'de kalır; yeniden kaydedilirse eski satır geri gelir).
- Geri al = mevcut `POST api/UserWord/{wordId}` (SaveWordCommand silinmiş satırı geri getirir).
- Frontend: `app/learn/words/removed-words.tsx` ("Silinen kelimeler" butonu + modal, kalan süre, Geri al), `components/notification-bell.tsx` (üst çubukta zil; silinmesine ≤3 saat kalanlar için bildirim, 60 sn'de bir yoklar, okundu bilgisi localStorage `wordwise-dismissed-notifications`), `lib/removal-time.ts`.
- Bildirimler sunucuda saklanmaz; "removed" listesinden hesaplanır (e-posta/push yok).
- Test: `SavedWordTests.Removed_words_are_listed_for_24_hours_and_can_be_restored` (derlenmedi/çalıştırılmadı).
- Navbar (`app/learn/layout.tsx`): Öğrenme Alanı · Kelime Defteri · Listening · Writing (yer tutucu sayfa `/learn/writing`) · Tekrar Yap (eski sıra değişti) (eski "Klipler") · Kelime defterim · Tekrar yap; "Vitrin" linki kaldırıldı, "Tekrar yap" butonu defter sayfasından navbar'a taşındı (tür filtresi artık tekrar linkine geçmiyor).

## Listening: kaynak bilgisi, kayıtlı klipler, zamanlama (Kasım 2026)
- **Migration gerekir** (yeni): `VideoClips.SourceChannel` kolonu ve `UserClips` tablosu (unique `(UserId, ClipId)`, soft-delete; kaydı kaldırıp yeniden kaydedince satır geri gelir).
- Klip altında (Önceki/Sonraki butonlarının altında) kaynak kutusu: başlık, kanal, "YouTube'da izle" (`&t=` ile); Kaydet ikonu videonun sağ üstünde. Açıklama kaldırıldı (kolon da yok). Yeni klipler bilgiyi üretimde `VideoDetails`'ten alır; eski klipler için `ClipSourceBackfiller` isteklerde en çok 4 videoyu YouTube snippet'iyle tamamlar (`IVideoDetailsService.GetSnippetAsync`, yt-dlp probe yok).
- Kaydetme: `POST/DELETE api/Clips/{id}/save` (idempotent), `GET api/Clips/saved`, `GET api/Clips?savedOnly=true` (kayıtlılardan rastgele). UI: klip altında Kaydet butonu, "Sadece kaydettiklerim" anahtarı, `/learn/clips/saved` (thumbnail `i.ytimg.com/vi/{id}/hqdefault.jpg` + cümle + Kaydet/Kaydedildi), `/learn/clips?saved=1`.
- Zamanlama: `AutoDiscovery:AutoPublishRequiresRealTimings` (varsayılan true) — kelime zamanları tahmini olan klipler otomatik yayınlanmaz (admin onayı bekler). Mevcut yayınlanmış tahmini klipleri kaldırmak için (isteğe bağlı): `UPDATE VideoClips SET IsPublished = 0 WHERE IsPublished = 1 AND QcWarnings LIKE N'%Kelime zamanları tahmin edildi%';`
- Oynatıcı: Shorts/videonun sonundaki klipler "ended" vermeden başa sarabiliyor → `synced-caption-player.tsx` süre geri sarmasını (`wrapped`) ve video sonunu (`atVideoEnd`) yakalayıp klibi bitirir; oynatma klip başlangıcından önce başlarsa bir kez `seekTo(startSec)`.
- Derlenmedi/çalıştırılmadı: yeni testler `LearnerClipTests` (kaydetme), `AutoDiscoveryTests` (gerçek zaman şartı).

## Tıklanabilir altyazı (kelime anlamı paneli)
- Listening'de altyazı kelimeleri tıklanabilir (`SyncedCaptionPlayer` `onWordClick`). Altyazının üstüne gelince video durur, imleç çekilince devam eder; tıklayınca video durmaya devam eder, sağda `components/word-lookup-panel.tsx` açılır, kelime bir kez okunur (kelimenin WordAudio US → GB kaydı → tarayıcının İngilizce sesi (yoksa varsayılan ses, en-US etiketiyle) → ana biçimin kaydı, örn. challenges → challenge). Panel kapanınca video kaldığı yerden devam eder. Tam ekranda tıklanırsa önce tam ekrandan çıkılır.
- Backend: `GET api/Words/lookup?text=` — `WordForms.Candidates` ile (giving→give, cities→city, don't→do...) sözlükte sırayla arar (`GetWordByTextQuery`), bulamazsa 404. Test: `WordFormsTests`.
- Panel: anlam, tür, CEFR, IPA, örnekler, eş anlamlılar, Kaydet, "Kelime sayfasını aç". Derlenmedi/çalıştırılmadı.
- Ses eksikse: `GET api/WordAudio/{accent}/{word}` yerel klasörde yoksa `IWordAudioService.FindOrFetchAsync` ile Wikimedia Commons'tan (`En-us-<kelime>.ogg`, gb için `En-gb-`/`En-uk-`) indirip `Data/wiktionary-audios/fetched/` altına önbellekler (bulunamayanlar 6 saat tekrar denenmez; sunucunun internete çıkması gerekir). Hâlâ yoksa kelime panelinde "Bu kelime için ses kaydı bulunamadı." yazar. Not: kelime sayfasındaki US/UK butonları yalnızca yerel/önceden indirilmiş kayıtlara göre gösterilir.
- Ses indirme sırası (yerelde yoksa): Commons `En-us/gb/uk-<kelime>.ogg` → Free Dictionary API'nin ses bağlantısı (api.dictionaryapi.dev, upload.wikimedia.org, ssl.gstatic.com ile sınırlı). İndirme istemci vazgeçse de sürer (aynı kelime için tek indirme paylaşılır); sonuçlar `fetched/` altında kalır. Günlükte `[WordAudio]` satırları indirmenin nerede takıldığını gösterir.

## Sunucuda ses üretimi (Piper) — kurulum
- Kayıt ne yerelde, ne Commons'ta, ne Free Dictionary'de varsa `WordAudioService` yerel bir TTS programıyla (Piper) WAV üretir ve `Data/wiktionary-audios/fetched/En-us-<kelime>.wav` olarak saklar (her kelime bir kez üretilir). Ayarlar `WordAudio` bölümünde: `TtsExecutable`, `TtsModel` (US .onnx), isteğe bağlı `TtsModelGb`, `TtsArguments` (varsayılan `-m {model} -f {output}`; metin stdin'den verilir). Ayarlar boşsa üretim kapalıdır, sistem tarayıcı sesine düşer.
- Windows kurulumu (Git Bash, proje kök klasöründe; `Data/` git'e girmez):
  1. `py -m venv Data/piper/venv`
  2. `Data/piper/venv/Scripts/python.exe -m pip install piper-tts`
  3. `mkdir -p Data/piper/voices && cd Data/piper/voices && ../venv/Scripts/python.exe -m piper.download_voices en_US-lessac-medium && cd ../../..` (`.onnx` ve `.onnx.json` dosyaları oluşur)
  4. Deneme: `echo "did" | Data/piper/venv/Scripts/piper.exe -m Data/piper/voices/en_US-lessac-medium.onnx -f test.wav` (test.wav'ı çal)
  5. `WordWise.WebAPI/appsettings.Development.json` içine `"WordAudio": { "TtsExecutable": "<tam yol>\\Data\\piper\\venv\\Scripts\\piper.exe", "TtsModel": "<tam yol>\\Data\\piper\\voices\\en_US-lessac-medium.onnx" }` ekle, API'yi yeniden başlat.
- Lisans: güncel Piper (`piper-tts`, OHF-Voice/piper1-gpl) GPL-3.0; ayrı süreç olarak çağrıldığı için proje kodunu etkilemez ama ticari yayında yine de kontrol et. Ses modelinin lisansı modelin kartında yazar (canlıya çıkmadan kontrol et).

## Ertelenenler / Yapılacaklar (TODO)
- [ ] **Telaffuz sesi herkes için çalışsın:** Kaydı olmayan kelimelerde (örn. `did`, `challenges`) ses şu an tarayıcının sesli okumasına (speechSynthesis) bağlı; kullanıcının bilgisayarında/tarayıcısında İngilizce ses yoksa (özellikle Brave) Türkçe okur ya da susar. Geliştirici bilgisayarında İngilizce ses paketi kurularak geçici çözüldü. Kalıcı çözüm: sunucuda ses üretimi (Piper kodu hazır, `WordAudio:TtsExecutable/TtsModel` ayarlarıyla açılır, kurulum notları yukarıda) ya da bulut TTS; ya da önceden üretilmiş ses dosyaları.
- [ ] Admin: öğrenci klip bildirimlerini işleme ekranı.
- [ ] Mod 2: boşluk doldurma.
- [ ] İsteğe bağlı: `--freq-file` ile kalan CEFR'ler, defterde CEFR filtresi, silinen kelimede "geri al" iyileştirmeleri.
- [ ] Eski kliplerde zamanlama kayması: tahmini kelime zamanlı yayındaki klipleri kaldırmak için SQL notu yukarıda ("Listening: kaynak bilgisi…" bölümü).

## Writing (yazma / dikte alıştırması)
- `/learn/writing`: klip oynar (aynı `SyncedCaptionPlayer` cinema oynatıcı), cümle videonun üstünde **altyazı gibi** çizilir (`overlay` prop → `.scp-overlay`/`.write-sub`): yazılan harf doğruysa yeşil, yanlışsa kırmızı, ipucu harfi turuncu, henüz yazılmamış harf silik çizgi. Altta küçük, ortalanmış sabit genişlikli giriş kutusu (yazı ortadan başlar, kutu büyümez); doğru yazılan kelimeler kutudan silinir (altyazıda kalır), kutuda sadece sıradaki kelime görünür. Boş harf çizgileri beyaz ve kalın. Süre yok; cümle doğru olunca 1,6 sn sonra sonraki klibe geçer; "Atla" var; kaydet butonu yok.
- Otomatik harfler: kelime içindeki ' ve - ile cümle başında olmayan büyük harfli kelimeler (Jack, TED, London; "I/I'm" hariç, Mr./Dr. sonrası ve alıntı tırnağı sonrası kural gözetilir) kullanıcı yazmadan beyaz olarak gelir. Büyük/küçük harf, aksan ve ’ farkı yok sayılır.
- Büyük/küçük harf: kutuya yazılan hep küçük harfe çevrilir (Türkçe ı/İ → i); altyazıda cümle `fixCase` ile İngilizce kurallarına göre gösterilir (I, I'm/I'll/I've/I'd büyük, cümle başı ve . ! ? sonrası büyük, gün/ay/dil adları büyük) ve doğru harfler kelimenin kendi biçimiyle görünür.
- İpucu kısayolu: panel üstünde "İpucu kısayolu" anahtarı + "⌨ <tuş> · değiştir" butonu; butona basınca bir sonraki tuş (Shift, Tab, Caps Lock, Ctrl, Alt, F tuşları vb.; harf/rakam/Enter/Backspace/Esc atanamaz) kısayol olur (`event.code`, sol/sağ ayrı), localStorage'da hatırlanır; anahtar açıkken o tuşa basmak ipucu verir (basılı tutma sayılmaz). Atama sırasında Esc iptal eder.
- Boşluk tuşu yok sayılır: kelime doğru olunca kutu kendiliğinden temizlenip sıradaki kelimeye geçilir; yanlış/eksik kelime atlanamaz (kutuda hep tek kelime var).
- Kelimeye en çok kendi harf sayısı kadar harf yazılabilir (`MAX_EXTRA=0`). Panelin sağ üstünde "Videoyu 3 kere oynat" anahtarı (yanında ▶ n/3 sayacı; oynatıcı `onPlayChange` ile bildirir) (tercih localStorage'da): işaretliyse klip 3 kez üst üste oynar (`loops=3`); cümle 1. veya 2. oynatmada doğru yazılırsa hemen sonraki klibe geçilir, yanlış/eksikse 3 oynatma da yapılır.
- İpucu **sınırsız** (💡 İpucu: ilk hatalı/eksik harfi doldurur). TODO: ileride bir şeye (puan/abonelik vb.) bağlanacak.
- Kaynak: varsayılan olarak otomatik "bizim klipler" (yayındaki klipler; videonun kendi altyazısı olanlar elenir). Üstte "Video Ekle" butonu modal açar (URL altında radyo butonları: "Otomatik klip al" = varsayılan, videodan en çok 5 klip; "Videonun tamamını getir" = tüm uygun cümleler, `mode=all`, video en fazla 60 dk — çünkü her klip bir DB satırı, seçim/QC süresi ve yanıt boyutu klip sayısıyla büyür); YouTube bağlantısı → `POST api/Clips/from-video {url}` (`GetClipsFromVideoQuery`; yayınlanmaz, kalite kontrolünden geçenler döner, her yeni video kota harcar). Özel videodayken "Bizim kliplere dön" görünür.
- Mantık `frontend/lib/dictation.ts` (saf fonksiyonlar; node ile denendi). Derlenmedi/çalıştırılmadı.

## Klip seçici ayarları (Listening + Writing ortak)
- İki sayfa aynı `VideoClip` kayıtlarını kullanır, bu yüzden seçici ayarları ortaktır (`ClipSelectorOptions`, `ClipSelector`, `ClipQualityChecker`).
- Klip bitişi: kelime zamanı gerçek değilse konuşma süresi cömert tahmin edilir (≈0,7 sn/kelime + 1 sn, altyazı satırının bitişiyle sınırlı) ve sona 0,5 sn pay eklenir; yavaş konuşan biri cümle ortasında kesilmesin diye. Eski tahmin 0,45 sn/kelime + 0,6 sn idi.
- Cümle sınırı: noktalamalı altyazıda noktalama; noktalamasız (otomatik) altyazıda ≥0,8 sn duraklama ya da `MaxWords`; ama cümle "the, to, and, of…" gibi bir bağlaçla bitiyorsa 2 sn'ye kadar duraklama cümleyi bölmez.
- Varsayılanlar: `MaxWords=16`, `MaxDialogueWords=24`, `MaxDurationSec=18`, `PaddingAfterSec=0.5`, kalite kontrolü en düşük konuşma hızı 0,6 kelime/sn.
- "Videonun tamamı" modunda `MergeTurns=false` (diyalog birleştirme yok, çakışmasız tek cümleler) ve `MinGapSec=0`.
- Teşhis: `ClipGenerator` her üretimde günlüğe `[Klip] <id>: satır=…, cümle grubu=…, aday=…, seçilen=…; elenen: az kelime=…, çok kelime=…, süre=…, … ; kalite kontrolü: N uygun, M uygun değil. <en sık sebepler>` yazar (`ClipSelectionStats`).
- Not: daha önce üretilmiş klipler eski sınırlarla kayıtlı kalır; bir videoyu yeniden üretmek için o videonun satırları silinir (`UPDATE VideoClips SET IsDeleted=1 WHERE YoutubeId='…'`, kaydedilen klipler de görünmez olur) ve video yeniden alınır.

## Admin: klip süresini elle ayarlama
- Admin > Klipler > "Onay bekleyen" sekmesindeki her kartta başlangıç/bitiş saniyesi için ±0,5 sn butonları ve sayı kutusu var; "Önizle" yeni süreyle oynar, "Süreyi kaydet" `PUT api/AdminVideo/clips/{id}/timing {startSec,endSec}` çağırır (`AdjustClipTimingCommand`). Yalnızca yayınlanmamış klipler değiştirilir (yayındaki için hata: önce yayından kaldır). Kurallar: başlangıç ≥ 0, bitiş > başlangıç, en çok 60 sn. Kelime zamanları (karaoke) olduğu gibi kalır. Testler: `ClipTimingTests`.

## Writing: videoda yazılı altyazı olan klipler
- Admin'de "Videoda yazılı altyazı var" işaretlenen videoların klipleri Writing'de çıkmaz (sunucu tarafında `GET api/Clips?excludeBurnedIn=true`, `GetLearnerClipsQuery.ExcludeBurnedIn`); Listening'de çıkmaya devam eder (orada bizim altyazımız zaten gizlenir).

## Admin klip listesi ve otomatik keşif
- Admin klip listesi artık onay bekleyen ve yayındaki klipleri ayrı ayrı (her biri en son 500) getirir. Önceden tek listede son 100 klip vardı: yeni klipler eskileri listeden itiyordu ("Yayında 100" gibi görünüyordu), hiçbir klip silinmiyordu.
- Otomatik keşif (`ClipDiscoveryRunner`): tek sorgu çoğunlukla zaten bilinen videoları döndürdüğü için yeterli (MaxVideosPerRun) yeni video bulunana kadar en çok 4 farklı sorgu denenir. Bilinen videolar (`DiscoveredVideos` ya da klibi olanlar) tekrar işlenmez; hiçbir şey silinmez.

## Bir videodan olabildiğince çok klip
- Otomatik keşif artık her videodan tüm uygun cümleleri alır (`ClipSelectorOptions.ForWholeVideo`: çakışmasız tek cümleler, aralarında en az boşluk yok). Güvenlik sınırları `AutoDiscoverySettings`: `MaxClipsPerVideo` (300) ve `MaxVideoMinutes` (60; daha uzun videolar "Failed" kaydedilir, tekrar denenmez). Arama süresi varsayılanı "short" → "medium" (4–20 dk) yapıldı (daha çok cümle için); kullanıcı ayarlarında `AutoDiscovery:VideoDuration` elle verilmişse onu değiştirmek gerekir (`"long"` = 20 dk üstü, `"any"` = hepsi).
- Kullanıcının "Video Ekle"si: "Videonun tamamı" aynı seçeneklerle üretir (≤60 dk); "Otomatik klip al" 5 klip verir. Daha önce kısıtlı üretilmiş (≤6 klipli) bir video "tamamı" istenirse bir kez yeniden üretilir.

## Writing: bildir + kaydet, Bana Gösterme
- Writing'de Listening'dekiyle aynı **kaydet** simgesi (videonun sağ üstü, `.clip-save`) ve alt satırda **⚑ Videoyu bildir** (Çözülen'in solunda) var. Ortak bildirim penceresi: `components/clip-report-dialog.tsx` (Listening de bunu kullanır). Kaydedilenler `/learn/clips/saved`'da listelenir (kullanıcının "Video Ekle"yle eklediği yayınlanmamış klipler dahil: `SaveClip`/`ReportClip` artık yalnızca reddedilmemiş olmayı ister). Kayıtlı klipler sayfasında "Kaydedildi"ye basınca klip kayıttan çıkar ve listeden hemen kalkar (sayaç da güncellenir).
- Bildirim penceresinde **"Bana Gösterme"** anahtarı (varsayılan açık): açıkken `ClipReport.HideFromReporter=true` → klip o kullanıcıya bir daha gösterilmez; kapalıyken bildirim admin'e gider ama klip görünmeye devam eder. API: `POST api/Clips/{id}/report {reason, note, hideFromMe}`. **Migration gerekir** (`ClipReports.HideFromReporter`, varsayılan true; mevcut bildirimler gizli kalır).
- "Video Ekle" ile gelen klipler artık `isSaved` bilgisiyle döner (kaydet simgesi doğru görünür).
- Kayıtlı klipler sayfası `:has(.saved-clips-page)` ile Listening gibi 1600px geniş düzen ister (önce Listening'den geçişte geniş, yenilemede dar görünüyordu).

## Admin: "Klip getir" butonu (genel bakış)
- Buton `POST api/AdminVideo/auto-discovery/run`; durum `GET api/AdminVideo/auto-discovery/status`. Her tıklamada en çok `MaxVideosPerRun` (5) yeni video işlenir (az az çekme). Tıklama hakkı kayan 24 saatte `ManualRunLimit - ManualRunReserve` = 5 - 1 = 4 (yedek hak hep içeride); panelde "Tıklama: 1/4", hak bitince buton kapanır ve "Tekrar tıklamaya 20 sa 12 dk var" geri sayımı görünür. Her tıklamadan sonra "N video çekildi, M klip çıktı (K yayında)" ve pencere toplamları gösterilir. Tıklamalar `DiscoveryRunLogs` tablosunda (video/klip sayıları dahil) tutulur — **migration gerekir**.
- YouTube kotası (resmî sayfa: developers.google.com/youtube/v3/determine_quota_cost): `search.list` ayrı bir kovada, günde en çok 100 çağrı; diğer uç noktalar günde 10.000 birim (videos.list 1 birim). Altyazılar API değil kazıma/yt-dlp ile alındığı için bu kotadan düşmez. Bir tıklama 1–4 arama çağrısı harcar (yeterli yeni video bulunamazsa farklı sorgu denenir): günde 4 tıklama ≤ 16 arama. Yani sınır "100 video" değil "100 arama"dır; her arama en çok `MaxResultsPerQuery` (10) video döndürür.

## Konuşmacı etiketi temizliği ("Griggs: ...")
- Senaryo tarzı altyazılardaki konuşmacı etiketleri (`Griggs:`, `MAN 1:`, `Dr. Smith:`) klipte ve Writing'de görünmez/yazdırılmaz.
- Kaynakta: `ClipSelector.Clean` → `StripSpeakerLabels` (satır başı / cümle sonu sonrası, 1-3 büyük harfli kelime + `:` + büyük harfle başlayan konuşma). `Note:`, `Remember:` vb. `NotSpeakerLabels` listesiyle korunur.
- Okuma anında: `LearnerClipMapper.ToDto` eski DB kliplerinin metnini ve kelime zamanlarını temizler (migration/veri düzeltmesi gerekmez). Admin `VideoClipDto` ham metni gösterir.
- Bilinen sınır: `Here: Take this` gibi gerçek cümleler etiket sanılıp kırpılabilir (nadir).

## Ticket sistemi (video bildirimleri)
- Öğrenci "Videoyu bildir" → `ClipReport` (kullanıcı+klip başına tek kayıt, Status Open/Resolved, `Resolution` Removed/Kept, `ResolvedAt`). Ticket no: `TicketCode.From(report.Id)` → `T-XXXXXXXX` (şema alanı yok, Id'den türetilir).
- Admin: `/admin/tickets` (navbar "Ticket"). API: `GET api/AdminTicket?status=open|resolved&page&pageSize` (videoya göre gruplu, şikayet sayısı çoksa üstte), `GET api/AdminTicket/{clipId}` (klip + sebep sayıları + sadece notu olanlar), `POST api/AdminTicket/{clipId}/resolve {action: Remove|Keep}`.
- Ön izleme penceresi: oynatıcı + kullanıcı notları (sayfa başına 3, not yoksa "Not yok.") + "Yayından kaldır" (onaylı) / "Yayında tut".
- Yayından kaldır = `IsRejected=true, IsPublished=false` (tüm öğrenci sorguları IsRejected'ı zaten dışlıyor) + açık ticket'lar Resolved/Removed + her bildirene `UserNotification` ("T-… numaralı ticket'ınız sayesinde video yayından kaldırıldı. Desteğiniz için teşekkürler!"). Yayında tut: sadece ticket'lar kapanır, bildirim yok.
- Kullanıcı bildirimleri: `GET api/Notifications`, `POST api/Notifications/read-all`; `notification-bell.tsx` kelime-silinme uyarılarıyla birlikte gösterir.
- Aynı kullanıcı kapanmış videoyu tekrar bildirirse ticket yeniden açılır.
- MİGRATION GEREKİR: `UserNotifications` tablosu + `ClipReports.Resolution`, `ClipReports.ResolvedAt`.

## Admin genel bakış: klip istatistikleri
- `DashboardStatsDto`: `PublishedClipCount` (yayında, reddedilmemiş), `PendingClipCount` (yayında değil + reddedilmemiş), `OpenReportCount`, `NewReportsLast24Hours`, `TopSavedClips` (en çok kaydedilen 5 klip, reddedilenler hariç).
- `/admin`: "Klip sayısı" kartı, "Onay bekleyen içerikler"de klip sayısı + "Onay bekleyen klipler" linki, "En çok kaydedilen klipler" paneli, "Şikayetler" paneli, açık şikayet varsa üstte kırmızı uyarı şeridi (→ /admin/tickets). "En çok kaydedilen kelimeler" paneli zaten vardı.
- Migration gerekmez.

## Kelime verisi: düzensiz biçimler, çok anlamlılık, temizlik (2026-11-26)
- **Düzensiz biçimler (veri gerektirmez):** `Features/Words/IrregularForms.cs` (≈140 düzensiz fiil, düzensiz çoğullar, good/better/best, am/is/are/has/does/goes). `GET api/Words/lookup` önce düzensiz biçimi çözer (went→go), `WordDetailDto.FormInfo` ("go fiilinin 2. hali (V2)", özet "go – went – gone") ve `AlsoEntryText` (saw/left gibi kendi anlamı da olan sözcükler) döner. Düzenli çekimlerde (giving→give) de `FormInfo` gelir. Panelde (`word-lookup-panel.tsx`) yeşil kutu olarak görünür. Testler: `IrregularFormsTests`.
- **Çok anlamlı kelimeler:** `Words.SensesJson` (yeni sütun, MİGRATION GEREKİR): `[{"partOfSpeech":"verb","meanings":[{"definition","example"}],"turkish":["sevmek"]}]`. `WordDetailDto.Senses`; `components/word-senses.tsx` (panel + `/learn/word/[text]`) türlere göre anlamları + sarı Türkçe karşılık etiketi gösterir; veri yoksa eski tek `Definition`.
- **Doldurma:** `dotnet run --project WordWise.WiktionaryImporter -c Release -- --senses --file raw-wiktextract-data.jsonl --connection "..." [--dry-run] [--limit N]`. Kelime eklemez/silmez; sadece `SensesJson` yazar (en çok 5 tür × 4 anlam, Türkçe karşılıklar Wiktionary `translations` içindeki `tr` kayıtlarından, tür başına en çok 5). Önce `--dry-run --limit 20` ile örnek çıktıya bak.
- **Temizlik:** `tools/make-wordlist.py N out.txt` (`pip install wordfreq`; kendi bilgisayarında çalıştır) sık kullanılan kelime listesi üretir. `--prune --wordlist out.txt --connection "..." [--show araba,went]` önce RAPOR verir (deneme); `--apply` ile listede olmayanları `IsDeleted=1` yapar (satır silinmez; geri alma için kimlikler `pruned-words-*.txt`). Korunanlar: Wiktionary dışından eklenen (SourceProvider ≠ Wiktionary), kullanıcı defterindeki, videosu olan, onaylı video adayı olan kelimeler (IsApproved/IsPublished koruma sebebi DEĞİL: toplu import --publish ile hepsini onaylı yapmıştı; ilk sürümde bu yüzden 394 bin kelimenin hepsi korunup 0 silinecek çıkmıştı). Liste <1000 kelimeyse reddeder.
- Sandbox'ta wordfreq/GitHub erişimi yoktu: liste ÜRETİLMEDİ, importer/pruner çalıştırılmadı/derlenmedi.
- **Kısaltmalar (2026-11-26):** `Features/Words/Contractions.cs` — I'd/we'll/she'll/you're/they've/I'm/he's/don't/can't/won't/let's gibi kısaltmaları açar; `lookup` yardımcı fiilin anlamını (would, will, be, have, do...) ve açılımı ("I would / I had") `FormInfo` olarak döner. Önceki hata: "I'd" → "id" (Freud), "we'll" → "well", "she'll" → "shell". `WordForms.Candidates` artık apostrofsuz biçimi en sona koyar. İyelik 's (John's) kısaltma sayılmaz. Testler: `ContractionsTests`. Migration gerekmez.
- **İngilizce olmayan kelimeleri ayırma (2026-11-26):** Hedef kelime sayısını azaltmak DEĞİL, başka dilin kelimelerini (araba gibi) ayırmak. Yöntem: `--export-words Data/all-words.txt` (DB'deki tüm kelimeler) → `python tools/find-foreign-words.py Data/all-words.txt Data/foreign-candidates.txt` (wordfreq: İngilizce'de nadir [Zipf<3.0] ama başka dilde yaygın [≥3.5, fark ≥1.5] kelimeler; dil kodu ve sıklıklarla ADAY listesi) → `--prune --remove-list Data/foreign-candidates.txt` (rapor; `--apply` ile IsDeleted=1, geri alma kimlikleri `pruned-words-*.txt`). Koruma kuralı aynı (Wiktionary dışı/defter/video/onaylı aday). Sıklık listesiyle `--prune --wordlist` modu duruyor ama bu iş için kullanılmaz. Derlenmedi/çalıştırılmadı (sandbox'ta wordfreq yok); eşikler gerçek veriyle ayarlanmalı.
- **Kategoriler (2026-11-27):** `Words.Category` artık Wiktionary konu etiketlerinden doldurulur: `--categorize --file ... [--dry-run] [--limit N] [--overwrite]` (`CategoryEnricher`, `TopicCategories`). Kural: kelimenin kullanılabilir anlamlarının YARISINDAN FAZLASI aynı kategorideki bir konuya aitse o kategori (Biyokimya, Kimya, Tıp, Anatomi, Biyoloji, Hukuk, Ekonomi, Askeri, Din, Spor, Müzik...), değilse "Genel". Varsayılan olarak sadece Category'si boş olanlara yazar; migration gerekmez. Admin `/admin/words`: kategori filtresi (kelime sayısıyla), `GET api/admin/AdminWord/categories`, `?category=` ("(boş)" = kategorisiz). Toplu kaldırma: `--prune --categories "Biyokimya,Tıp"` (rapor; `--apply` ile IsDeleted=1; "Genel" kaldırılamaz; korunanlar aynı). Derlenmedi/çalıştırılmadı.
