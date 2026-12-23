import "server-only";

import type { ClipTicketRow, LanguageCheckStatus, WordCategoryCount, ReviewWord, LearnerClip, VideoClip, AdminUser, ApiEnvelope, AuthResponse, DashboardStats, DiscoveryRunStatus, PagedResponse, PendingContent, RemovedWord, SavedWord, HuntWord, ParollaState, WordleState, RankingsResponse, StatsResponse, UserProfile, VideoCandidate, VideoCandidateReview, WordDetail, WordSummary } from "./contracts";

export const apiBaseUrl = (process.env.WORDWISE_API_URL || "http://localhost:5271").replace(/\/$/, "");

export async function apiRequest<T>(path: string, token?: string, init?: RequestInit): Promise<T | null> {
  try {
    const response = await fetch(`${apiBaseUrl}${path}`, {
      ...init,
      cache: "no-store",
      headers: {
        ...(init?.body ? { "Content-Type": "application/json" } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...init?.headers,
      },
    });
    if (!response.ok) return null;
    const envelope = (await response.json()) as ApiEnvelope<T>;
    return envelope.success ? envelope.data : null;
  } catch {
    return null;
  }
}

export function readAuthResponse(value: unknown): AuthResponse | null {
  if (!value || typeof value !== "object") return null;
  const envelope = value as ApiEnvelope<AuthResponse>;
  if (!envelope.success || !envelope.data?.token) return null;
  return envelope.data;
}

export async function getAdminDiscoveryStatus(token?: string) {
  return apiRequest<DiscoveryRunStatus>("/api/AdminVideo/auto-discovery/status", token);
}

export async function getAdminStats(token?: string) {
  return apiRequest<DashboardStats>("/api/AdminDashboard/stats", token);
}

export async function getAdminWords(token?: string, options: { page?: number; pageSize?: number; searchText?: string; isApproved?: boolean; cefrLevel?: string; partOfSpeech?: string; status?: string; category?: string } = {}) {
  const params = new URLSearchParams({ page: String(options.page ?? 1), pageSize: String(options.pageSize ?? 7) });
  if (options.searchText) params.set("searchText", options.searchText);
  if (options.isApproved !== undefined) params.set("isApproved", String(options.isApproved));
  if (options.cefrLevel) params.set("cefrLevel", options.cefrLevel);
  if (options.partOfSpeech) params.set("partOfSpeech", options.partOfSpeech);
  if (options.status) params.set("status", options.status);
  if (options.category) params.set("category", options.category);
  return apiRequest<PagedResponse<WordSummary>>(`/api/admin/AdminWord?${params}`, token);
}

export async function getAdminWordCategories(token?: string) {
  return apiRequest<WordCategoryCount[]>("/api/admin/AdminWord/categories", token);
}

export async function getAdminUsers(token?: string) {
  return apiRequest<PagedResponse<AdminUser>>("/api/AdminDashboard/users?page=1&pageSize=20", token);
}

export async function getAdminPendingContent(token?: string) {
  return apiRequest<PendingContent>("/api/AdminDashboard/pending-content", token);
}

export async function getAdminVideoCandidatesByWordId(wordId: string, token?: string) {
  return apiRequest<VideoCandidate[]>(`/api/AdminVideo/candidates/${encodeURIComponent(wordId)}`, token);
}

export async function getLearnerClips(token?: string, count = 20, savedOnly = false, excludeBurnedIn = false) {
  return apiRequest<LearnerClip[]>(`/api/Clips?count=${count}${savedOnly ? "&savedOnly=true" : ""}${excludeBurnedIn ? "&excludeBurnedIn=true" : ""}`, token);
}

/** Bir kelimenin (çekimleriyle) geçtiği yayındaki klipler: kelime sayfasındaki klip örnekleri. */
export async function getClipsByWord(text: string, token?: string, count = 8) {
  return apiRequest<LearnerClip[]>(`/api/Clips/by-word?text=${encodeURIComponent(text)}&count=${count}`, token);
}

export async function getSavedClips(token?: string) {
  return apiRequest<LearnerClip[]>("/api/Clips/saved", token);
}

export async function getAdminLanguageCheckStatus(token?: string) {
  return apiRequest<LanguageCheckStatus>("/api/AdminVideo/clips/language-check/status", token);
}

export async function getAdminClips(token?: string) {
  return apiRequest<VideoClip[]>("/api/AdminVideo/clips", token);
}

export async function getAdminVideoCandidateReview(candidateId: string, token?: string) {
  return apiRequest<VideoCandidateReview>(`/api/AdminVideo/candidates/${encodeURIComponent(candidateId)}/review`, token);
}

export async function getWordByText(text: string, token?: string) {
  return apiRequest<WordDetail>(`/api/Words/search?text=${encodeURIComponent(text)}`, token);
}

export async function getUserProfile(token?: string) {
  return apiRequest<UserProfile>("/api/Profile", token);
}

export async function getReviewWords(token?: string, options: { includeNotDue?: boolean; partOfSpeech?: string } = {}) {
  const params = new URLSearchParams();
  if (options.includeNotDue) params.set("includeNotDue", "true");
  if (options.partOfSpeech) params.set("partOfSpeech", options.partOfSpeech);
  return apiRequest<ReviewWord[]>(`/api/UserWord/review?${params}`, token);
}

export async function getSavedWords(token?: string, pageSize = 5) {
  return apiRequest<PagedResponse<SavedWord>>(`/api/UserWord?page=1&pageSize=${pageSize}`, token);
}

export async function getRemovedWords(token?: string) {
  return apiRequest<RemovedWord[]>("/api/UserWord/removed", token);
}

export async function getAdminTickets(token?: string, status: "open" | "resolved" = "open", page = 1, pageSize = 10) {
  return apiRequest<PagedResponse<ClipTicketRow>>(`/api/AdminTicket?status=${status}&page=${page}&pageSize=${pageSize}`, token);
}

export async function getParolla(token?: string) {
  return apiRequest<ParollaState>("/api/Games/parolla", token);
}

export async function getWordle(token?: string) {
  return apiRequest<WordleState>("/api/Games/wordle", token);
}

export async function getMyStats(token?: string, days = 30) {
  return apiRequest<StatsResponse>(`/api/Games/stats?days=${days}`, token);
}

export async function getRankings(token?: string, period: "today" | "week" | "all" = "today", game?: string) {
  return apiRequest<RankingsResponse>(`/api/Games/rankings?period=${period}${game ? `&game=${encodeURIComponent(game)}` : ""}`, token);
}

export async function getRandomWords(token?: string, count = 15) {
  return apiRequest<HuntWord[]>(`/api/Words/random?count=${count}`, token);
}
