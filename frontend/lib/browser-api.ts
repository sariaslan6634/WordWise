/** Tarayıcıdan API çağrısı (proxy: /api/backend/api/...). Başarısızlıkta sunucu mesajıyla hata fırlatır. */
type Envelope<T> = { success?: boolean; message?: string; data?: T };

export async function browserApi<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/backend/api/${path}`, {
    cache: "no-store",
    ...init,
    headers: { ...(init?.body ? { "Content-Type": "application/json" } : {}), ...init?.headers },
  });
  const body = await response.text();
  let parsed: Envelope<T> | null = null;
  try { parsed = body ? (JSON.parse(body) as Envelope<T>) : null; } catch { parsed = null; }
  if (!response.ok || !parsed || parsed.success === false) {
    throw new Error(parsed?.message || `İstek başarısız oldu (HTTP ${response.status}).`);
  }
  return parsed.data as T;
}

export const GAME_LABELS: Record<string, string> = { Writing: "Writing", Parolla: "Parolla", WordHunt: "Kelime Avı", Wordle: "Wordle" };

/** "2026-12-12" → "12 Aralık 2026 Cumartesi" (gün anahtarı Türkiye saatine göredir). */
export function formatDayKey(dayKey: string): string {
  const [year, month, day] = dayKey.split("-").map(Number);
  if (!year || !month || !day) return dayKey;
  return new Date(year, month - 1, day).toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric", weekday: "long" });
}
