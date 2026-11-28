"use client";

import { useState } from "react";
import type { LanguageCheckResult, LanguageCheckStatus } from "@/lib/contracts";

type Envelope<T> = { success?: boolean; message?: string; data?: T };

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/backend/api/AdminVideo/${path}`, init);
  const body = await response.text();
  let parsed: Envelope<T> | null = null;
  try { parsed = body ? (JSON.parse(body) as Envelope<T>) : null; } catch { parsed = null; }
  if (!response.ok || !parsed || parsed.success === false) {
    throw new Error(parsed?.message || `İstek başarısız oldu (HTTP ${response.status}).`);
  }
  return parsed.data as T;
}

/**
 * "Kontrol et": henüz dil kontrolünden geçmemiş ilk 50 videonun kliplerini tarar, İngilizce konuşulmayanları pasife alır.
 * Her tıklamada sıradaki 50 video alınır; kontrol edilecek video kalmayınca buton pasif olur. Yeni eklenen kliplerde yeniden aktif olur.
 */
export default function LanguageCheckButton({ initialStatus }: { initialStatus: LanguageCheckStatus | null }) {
  const [status, setStatus] = useState(initialStatus);
  const [running, setRunning] = useState(false);
  const [result, setResult] = useState<LanguageCheckResult | null>(null);
  const [error, setError] = useState("");

  async function run() {
    if (running || !status || status.pendingVideos <= 0) return;
    setRunning(true); setError("");
    try {
      const next = await request<LanguageCheckResult>("clips/language-check", { method: "POST" });
      setResult(next);
      setStatus((current) => current ? { ...current, pendingVideos: next.remainingVideos } : current);
      try { setStatus(await request<LanguageCheckStatus>("clips/language-check/status")); } catch { /* kalan sayı sonuçtan alındı */ }
    } catch (value) {
      setError(value instanceof Error ? value.message : "Kontrol yapılamadı.");
    } finally {
      setRunning(false);
    }
  }

  const pending = status?.pendingVideos ?? 0;
  const disabled = running || !status || pending <= 0;
  return <div className="language-check">
    <button type="button" className="button" onClick={run} disabled={disabled} aria-describedby="language-check-info">
      {running ? "Kontrol ediliyor…" : "🔎 Kontrol et"}
    </button>
    <small id="language-check-info" aria-live="polite">
      {!status
        ? "Durum alınamadı."
        : pending > 0
          ? <>Dili kontrol edilmemiş <b>{pending}</b> video var (her tıklamada 50 video taranır)</>
          : <>Kontrol edilecek video yok</>}
    </small>
    {result && <small className="language-check-ok" role="status">
      {result.checkedVideos} video kontrol edildi
      {result.flaggedVideos > 0 ? `, ${result.flaggedVideos} video İngilizce değil (${result.clipsDeactivated} klip pasife alındı)` : ", hepsi İngilizce görünüyor"}
      {result.unverifiedVideos > 0 ? `; ${result.unverifiedVideos} video YouTube'dan doğrulanamadı (silinmiş/gizli olabilir)` : ""}.
    </small>}
    {result && result.flagged.length > 0 && <>
      <ul className="language-check-list">
        {result.flagged.map((item) => <li key={item.youtubeId}>
          <a href={`https://www.youtube.com/watch?v=${item.youtubeId}`} target="_blank" rel="noreferrer">{item.title || item.youtubeId}</a>
          <span>{item.reason} · {item.clipCount} klip</span>
        </li>)}
      </ul>
      <button type="button" className="button secondary" onClick={() => window.location.reload()}>Klip listesini yenile</button>
    </>}
    {error && <small className="language-check-error" role="alert">{error}</small>}
  </div>;
}
