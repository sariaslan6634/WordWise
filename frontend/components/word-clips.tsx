"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import SyncedCaptionPlayer from "@/components/synced-caption-player";
import WordLookupPanel from "@/components/word-lookup-panel";
import ClipReportDialog from "@/components/clip-report-dialog";
import ClipReportButton from "@/components/clip-report-button";
import { AUTO_NEXT_DELAY_MS, LOOP_COUNT, defaultSettings, loadSettings, saveSettings, type Settings } from "@/lib/clip-settings";
import type { LearnerClip } from "@/lib/contracts";

type Envelope<T> = { success?: boolean; message?: string; data?: T };

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/backend/api/${path}`, init);
  const body = await response.text();
  let parsed: Envelope<T> | null = null;
  try { parsed = body ? (JSON.parse(body) as Envelope<T>) : null; } catch { parsed = null; }
  if (!response.ok || !parsed || parsed.success === false) {
    throw new Error(parsed?.message || `İstek başarısız oldu (HTTP ${response.status}).`);
  }
  return parsed.data as T;
}

/**
 * Kelime sayfasında: kelimenin gerçek konuşmalarda geçtiği klipler. Video doğrudan görünür; birden fazla klip için Önceki/Sonraki.
 * Ayarlar (otomatik geçiş, döngü) Dinleme sayfasıyla ortaktır. Altyazı her zaman açık, düz beyaz; aranan kelime farklı renkte.
 */
export default function WordClips({ word, clips: initialClips }: { word: string; clips: LearnerClip[] }) {
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const [clips, setClips] = useState(initialClips);
  const [index, setIndex] = useState(0);
  const [settings, setSettings] = useState<Settings>(defaultSettings);
  const { autoNext, loop } = settings;
  const [waiting, setWaiting] = useState(false);
  const [hasInteracted, setHasInteracted] = useState(false);
  const [reportOpen, setReportOpen] = useState(false);
  const [lookup, setLookup] = useState<{ word: string; n: number } | null>(null);
  const [savingClip, setSavingClip] = useState(false);
  const [error, setError] = useState("");

  const clip = clips[index];
  const last = clips.length - 1;

  useEffect(() => { setSettings(loadSettings()); }, []);

  // Klip değişince açık kelime penceresini kapat.
  const clipId = clip?.id;
  useEffect(() => { setLookup(null); }, [clipId]);
  const closeLookup = useCallback(() => setLookup(null), []);

  const clearTimer = useCallback(() => {
    if (timer.current) { clearTimeout(timer.current); timer.current = null; }
    setWaiting(false);
  }, []);
  useEffect(() => clearTimer, [clearTimer]);

  function update(patch: Partial<Settings>) {
    const next = { ...settings, ...patch };
    setSettings(next);
    saveSettings(next);
    if (patch.autoNext === false) clearTimer();
  }

  const goTo = useCallback((next: number) => {
    clearTimer();
    setError("");
    setHasInteracted(true);
    setIndex(Math.min(Math.max(0, next), Math.max(0, clips.length - 1)));
  }, [clearTimer, clips.length]);

  const handleFinished = useCallback(() => {
    if (!autoNext || index >= clips.length - 1) return; // son klipte durur
    setWaiting(true);
    timer.current = setTimeout(() => {
      timer.current = null;
      setWaiting(false);
      setIndex((current) => Math.min(current + 1, clips.length - 1));
    }, AUTO_NEXT_DELAY_MS);
  }, [autoNext, index, clips.length]);

  function openLookup(text: string) {
    clearTimer();
    setHasInteracted(true);
    setLookup((current) => ({ word: text, n: (current?.n ?? 0) + 1 }));
  }

  function openReport() { clearTimer(); setHasInteracted(true); setError(""); setReportOpen(true); }
  function closeReport(hidden: boolean) {
    if (hidden && clip) {
      setClips((current) => current.filter((item) => item.id !== clip.id)); // "Bana Gösterme" açıksa bildirilen klip kalkar
      setIndex((current) => Math.max(0, Math.min(current, clips.length - 2)));
    }
    setReportOpen(false);
    setError("");
  }

  async function toggleSaveClip() {
    if (!clip || savingClip) return;
    const next = !clip.isSaved;
    const id = clip.id;
    const mark = (value: boolean) => setClips((current) => current.map((item) => (item.id === id ? { ...item, isSaved: value } : item)));
    setSavingClip(true); setError("");
    mark(next); // anında tepki ver; hata olursa geri al
    try {
      await request<unknown>(`Clips/${encodeURIComponent(id)}/save`, { method: next ? "POST" : "DELETE" });
    } catch (value) {
      mark(!next);
      setError(value instanceof Error ? value.message : "Klip kaydedilemedi.");
    } finally { setSavingClip(false); }
  }

  if (!clip) return null;

  return <section className="word-clips">
    <div className="word-learning-section-heading"><div><span className="panel-kicker">GERÇEK KONUŞMALARDA</span><h2>{word} nasıl kullanılıyor?</h2></div></div>
    <div className="cinema-stage word-clips-stage">
      <div className="cinema-bar">
        <label className="cinema-switch">
          <input type="checkbox" role="switch" checked={autoNext} onChange={(event) => update({ autoNext: event.target.checked })}/>
          <span>Otomatik geçiş<small>Klip bitince 2 sn bekle, sonrakine geç</small></span>
        </label>
        <label className="cinema-switch">
          <input type="checkbox" role="switch" checked={loop} onChange={(event) => update({ loop: event.target.checked })}/>
          <span>Döngü<small>{LOOP_COUNT} kez tekrar oynat</small></span>
        </label>
      </div>

      <div className="clip-stage">
        <SyncedCaptionPlayer
          key={clip.id}
          variant="cinema"
          videoId={clip.youtubeId}
          startSec={clip.startSec}
          endSec={clip.endSec}
          text={clip.text}
          words={clip.words.length > 0 ? clip.words : undefined}
          loops={loop ? LOOP_COUNT : 1}
          autoPlay={hasInteracted || index > 0}
          paused={reportOpen || lookup !== null}
          showCaption={!clip.hasBurnedInCaptions}
          sync={false}
          emphasize={clip.matchedWord}
          onFinished={handleFinished}
          onWordClick={openLookup}
        />
        <ClipReportButton onClick={openReport}/>
        <button type="button" className={`clip-save${clip.isSaved ? " is-saved" : ""}`} onClick={toggleSaveClip} disabled={savingClip} aria-pressed={clip.isSaved === true} aria-label={clip.isSaved ? "Kayıtlılardan çıkar" : "Klibi kaydet"} title={clip.isSaved ? "Kayıtlılardan çıkar" : "Klibi kaydet"}>
          <svg viewBox="0 0 24 24" width="20" height="20" fill={clip.isSaved ? "currentColor" : "none"} stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M6 3h12a1 1 0 0 1 1 1v17l-7-4.5L5 21V4a1 1 0 0 1 1-1z" /></svg>
        </button>
      </div>

      {clips.length > 1 && <div className="cinema-nav">
        <button type="button" className="cinema-button" onClick={() => goTo(index - 1)} disabled={index === 0}>← Önceki</button>
        <span>{index + 1} / {clips.length}{waiting ? " · sonraki klip geliyor…" : ""}</span>
        <button type="button" className="cinema-button primary" onClick={() => goTo(index + 1)} disabled={index >= last}>Sonraki →</button>
      </div>}

      {error && <p className="cinema-error" role="alert">{error}</p>}

      <div className="clip-source">
        <div className="clip-source-meta">
          <strong>{clip.sourceTitle || "YouTube videosu"}</strong>
          {clip.sourceChannel && <span className="clip-source-channel">Kanal: {clip.sourceChannel}</span>}
        </div>
        <a className="cinema-button" href={`https://www.youtube.com/watch?v=${encodeURIComponent(clip.youtubeId)}&t=${Math.floor(clip.startSec)}s`} target="_blank" rel="noopener noreferrer">YouTube’da izle ↗</a>
      </div>
    </div>

    {lookup && <WordLookupPanel word={lookup.word} playKey={lookup.n} onClose={closeLookup}/>}
    {reportOpen && <ClipReportDialog clipId={clip.id} onClose={closeReport}/>}
  </section>;
}
