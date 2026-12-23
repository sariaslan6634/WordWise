export interface ApiEnvelope<T> {
  success: boolean;
  message: string;
  data: T | null;
  errors: string[];
  statusCode: number;
}

export interface AuthResponse {
  userId: string;
  email: string;
  name: string;
  role: "User" | "Admin";
  token: string;
  expiresAt: string;
}

/** Admin "Klip getir" butonunun günlük tıklama hakkı durumu. */
export interface DiscoveryRunStatus {
  allowedPerWindow: number;
  used: number;
  remaining: number;
  windowHours: number;
  nextAvailableAt: string | null;
  serverNow: string;
  videosPerClick: number;
  videosInWindow: number;
  clipsInWindow: number;
  publishedInWindow: number;
}

export interface DiscoveryRunResult {
  query: string;
  videosFound: number;
  videosProcessed: number;
  clipsCreated: number;
  clipsPublished: number;
  failures: string[];
}

export interface DashboardStats {
  totalWords: number;
  totalVideos: number;
  totalQuizQuestions: number;
  totalUsers: number;
  newUsersToday: number;
  activeUsersLast7Days: number;
  activeUsersLast30Days: number;
  quizAnswersLast7Days: number;
  wordsAddedLast24Hours: number;
  videosAddedLast24Hours: number;
  sessionsOpenedLast24Hours: number;
  usersRegisteredLast24Hours: number;
  pendingWordCount: number;
  dailyUserActivity: { date: string; activeUsers: number; sessions: number }[];
  pendingVideoCandidates: number;
  todayCorrectAnswers: number;
  todayWrongAnswers: number;
  todayTotalAnswers: number;
  totalXpEarned: number;
  topSearchedWords: { text: string; saveCount: number }[];
  hardestQuestions: { quizQuestionId: string; questionText: string; totalAnswers: number; wrongAnswers: number; wrongRate: number }[];
  publishedClipCount: number;
  pendingClipCount: number;
  openReportCount: number;
  newReportsLast24Hours: number;
  topSavedClips: { clipId: string; youtubeId: string; text: string; sourceTitle: string | null; saveCount: number }[];
}

export interface PendingContent {
  words: { id: string; text: string; definition: string; createdAt: string }[];
  videoCandidates: VideoCandidate[];
}

export interface VideoCandidate {
  id: string;
  wordId: string;
  wordText: string;
  youtubeId: string;
  title: string;
  channelTitle: string | null;
  thumbnailUrl: string | null;
  description: string | null;
  durationSeconds: number | null;
  isApproved?: boolean;
  isRejected?: boolean;
  fetchedAt: string;
}

export interface WordDetail {
  id: string;
  text: string;
  definition: string;
  ipa: string | null;
  /** Ses dosyası olan aksanlar: "us" (Amerikan), "gb" (İngiliz). */
  audioAccents?: string[];
  /** Giriş yapan üye bu kelimeyi kelime defterine kaydetmiş mi. */
  isSaved?: boolean;
  partOfSpeech: string | null;
  cefrLevel: string | null;
  /** Kelimenin türlere ayrılmış tüm anlamları (like: fiil, edat, isim...). Veri yoksa boş. */
  senses?: WordSenseGroup[];
  /** Tıklanan sözcük çekimli/düzensiz bir biçimse (went → go) açıklaması. */
  formInfo?: WordFormInfo | null;
  /** Tıklanan sözcüğün (saw, left...) kendi başına da anlamı varsa o sözcük. */
  alsoEntryText?: string | null;
  exampleSentences: string[];
  synonyms: string[];
  antonyms: string[];
  category: string | null;
  videos: { id: string; youtubeId: string; title: string; channelTitle: string | null; thumbnailUrl: string | null; startSec: number; endSec: number; displayOrder: number }[];
}

export interface WordSenseGroup {
  partOfSpeech: string;
  meanings: { definition: string; example: string | null }[];
  /** Türkçe karşılıklar (sevmek, hoşlanmak). */
  turkish: string[];
}

export interface WordFormInfo {
  form: string;
  base: string;
  description: string;
  /** "go – went – gone" gibi özet; yoksa null. */
  summary: string | null;
}

export interface VideoClip {
  id: string;
  videoCandidateId: string | null;
  sourceTitle: string | null;
  youtubeId: string;
  startSec: number;
  endSec: number;
  text: string;
  words: { text: string; start: number; end: number }[];
  isAutoCaption: boolean;
  isPublished: boolean;
  isRejected: boolean;
  hasBurnedInCaptions: boolean;
  createdAt: string;
  qcStatus: "Passed" | "Failed" | "Pending";
  qcReasons: string[];
  qcWarnings: string[];
}

export interface LearnerClip {
  id: string;
  youtubeId: string;
  startSec: number;
  endSec: number;
  text: string;
  words: { text: string; start: number; end: number }[];
  hasBurnedInCaptions: boolean;
  sourceTitle?: string | null;
  sourceChannel?: string | null;
  /** Kelimeye göre aranan kliplerde cümlede geçen biçim (anything, went...). */
  matchedWord?: string | null;
  isSaved?: boolean;
  savedAt?: string | null;
}

export type ClipReportReason = "Quality" | "CaptionSync" | "Inappropriate" | "Other";

export interface VideoCandidateReview {
  candidate: VideoCandidate;
  word: WordDetail;
}

export interface WordCategoryCount {
  /** Kategori adı; kategorisi olmayanlar için "(boş)". */
  name: string;
  count: number;
}

export interface WordSummary {
  id: string;
  text: string;
  definition: string;
  partOfSpeech: string | null;
  cefrLevel: string | null;
  category: string | null;
  isPublished: boolean;
  isApproved: boolean;
  createdAt: string;
}

export interface UserProfile {
  id: string;
  name: string;
  email: string;
  memberSince: string;
  totalXp: number;
  savedWordCount: number;
  masteredWordCount: number;
  pendingReviewCount: number;
  totalQuizAnswers: number;
  correctAnswers: number;
  quizAccuracy: number;
}

export interface SavedWord {
  id: string;
  wordId: string;
  text: string;
  definition: string;
  partOfSpeech: string | null;
  exampleSentence?: string | null;
  cefrLevel: string | null;
  knownLevel: number;
  nextReviewAt: string | null;
  reviewCount: number;
  personalNote: string | null;
  savedAt: string;
}

export interface RemovedWord {
  wordId: string;
  text: string;
  definition: string;
  partOfSpeech: string | null;
  removedAt: string;
  expiresAt: string;
}

export interface ReviewWord {
  userWordId: string;
  wordId: string;
  text: string;
  definition: string;
  ipa: string | null;
  partOfSpeech: string | null;
  audioAccents: string[];
  exampleSentences: string[];
  knownLevel: number;
  nextReviewAt: string | null;
}

export interface AdminUser {
  id: string;
  name: string;
  email: string;
  role: "User" | "Admin";
  totalXp: number;
  memberSince: string;
  lastActiveAt: string | null;
}

export interface PagedResponse<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export type ClipReportReasonKey = "Quality" | "CaptionSync" | "Inappropriate" | "Other";

/** Admin ticket tablosunda bir satır: tek video + hakkındaki bildirimlerin özeti. */
export interface ClipTicketRow {
  clipId: string;
  youtubeId: string;
  sourceTitle: string | null;
  sourceChannel: string | null;
  text: string;
  reportCount: number;
  lastReportedAt: string;
  reasonCounts: Partial<Record<ClipReportReasonKey, number>>;
  isActive: boolean;
}

export interface TicketNote {
  ticketNo: string;
  reason: ClipReportReasonKey;
  note: string;
  createdAt: string;
}

export interface ClipTicketDetail {
  clip: VideoClip;
  reportCount: number;
  reasonCounts: Partial<Record<ClipReportReasonKey, number>>;
  isActive: boolean;
  notes: TicketNote[];
}

export interface UserNotification {
  id: string;
  type: string;
  title: string;
  message: string;
  isRead: boolean;
  createdAt: string;
}

/** Admin "Kontrol et" (klip dil kontrolü) durumu: pendingVideos 0 ise buton pasif. */
export interface LanguageCheckStatus { pendingVideos: number; pendingClips: number; totalVideos: number }
export interface FlaggedVideo { youtubeId: string; title?: string | null; reason: string; clipCount: number }
export interface LanguageCheckResult { checkedVideos: number; unverifiedVideos: number; flaggedVideos: number; clipsDeactivated: number; remainingVideos: number; flagged: FlaggedVideo[] }


// ---- Oyunlar (Parolla), istatistik ve sıralama ----
export type GameKey = "Writing" | "Parolla" | "WordHunt" | "Wordle";
export interface WordleGuess { word: string; marks: string }
export interface WordleState {
  status: "Playing" | "Won" | "Lost";
  dayKey: string;
  maxGuesses: number;
  wordLength: number;
  guesses: WordleGuess[];
  answer?: string | null;
  word?: { wordId: string; definition: string; turkish: string[]; isSaved: boolean } | null;
  points: number;
  canRestart: boolean;
  nextResetUtc: string;
}
export type ParollaLetterStatus = "Pending" | "Correct" | "Passed" | "Wrong" | "Failed";
export interface ParollaLetter { letter: string; status: ParollaLetterStatus; length: number; answer?: string | null }
export interface ParollaCurrent { letter: string; hint: string; length: number; round: 1 | 2 | 3 }
export interface ParollaState {
  status: "NotStarted" | "Playing" | "Finished";
  dayKey: string;
  canRestart?: boolean;
  timeLimitSeconds: number;
  remainingSeconds: number;
  nextResetUtc: string;
  letters: ParollaLetter[];
  current?: ParollaCurrent | null;
  correct: number;
  wrong: number;
  failed: number;
  passed: number;
  points: number;
}
export interface StatsGame { game: GameKey; total: number; success: number; fail: number; points: number }
export interface StatsDay { dayKey: string; total: number; success: number; fail: number; points: number; games: StatsGame[] }
export interface StatsResponse { today: string; days: StatsDay[]; totals: StatsGame[] }
export interface StatsDetail { label: string; success: boolean; points: number; at: string }
export interface RankingRow { rank: number; name: string; points: number; success: number; total: number; isMe: boolean }
export interface RankingsResponse { period: "today" | "week" | "all"; game?: GameKey | null; top: RankingRow[]; me?: RankingRow | null }

export interface ParollaWordInsight { letter: string; word: string; wordId: string; status: ParollaLetterStatus; attempts: number; knownPercent: number; isSaved: boolean }
export interface ParollaInsights {
  otherPlayers: number;
  myCorrect: number;
  mySeconds: number;
  averageCorrect?: number | null;
  averageSeconds?: number | null;
  words: ParollaWordInsight[];
  hardest?: ParollaWordInsight | null;
}

/** Kelime Avı kartı. */
export interface HuntWord {
  wordId: string;
  text: string;
  ipa?: string | null;
  partOfSpeech?: string | null;
  cefrLevel?: string | null;
  definition: string;
  turkish: string[];
  example?: string | null;
  audioAccents: string[];
  isSaved: boolean;
}
