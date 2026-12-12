"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { browserApi } from "@/lib/browser-api";
import type { ParollaState } from "@/lib/contracts";

const STATUS_LABEL: Record<string, string> = { Pending: "Sorulmadı", Correct: "Doğru", Passed: "Pas", Wrong: "Yanlış", Failed: "Başarısız" };

const clock = (seconds: number) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
function untilReset(nextResetUtc: string, now: number) {
  const minutes = Math.max(0, Math.ceil((new Date(nextResetUtc).getTime() - now) / 60000));
  return `${Math.floor(minutes / 60)} sa ${minutes % 60} dk`;
}

export default function ParollaGame({ initial }: { initial: ParollaState }) {
  const [state, setState] = useState(initial);
  const [answer, setAnswer] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [feedback, setFeedback] = useState<{ ok: boolean; text: string } | null>(null);
  const [now, setNow] = useState(() => Date.now());
  const deadline = useRef(Date.now() + initial.remainingSeconds * 1000);
  const input = useRef<HTMLInputElement>(null);

  const apply = useCallback((next: ParollaState) => {
    deadline.current = Date.now() + next.remainingSeconds * 1000;
    setState(next);
  }, []);

  const playing = state.status === "Playing";
  const remaining = playing ? Math.max(0, Math.ceil((deadline.current - now) / 1000)) : state.remainingSeconds;

  // Süre sayacı: saniyede birkaç kez güncellenir; süre bitince sunucudan sonuç alınır (sunucu oyunu bitirir).
  useEffect(() => {
    if (!playing) return;
    const id = setInterval(() => setNow(Date.now()), 250);
    return () => clearInterval(id);
  }, [playing]);
  useEffect(() => {
    if (!playing || remaining > 0) return;
    browserApi<ParollaState>("Games/parolla").then(apply).catch(() => undefined);
  }, [playing, remaining, apply]);

  useEffect(() => { if (playing) input.current?.focus(); }, [playing, state.current?.letter, state.current?.round]);

  async function act(path: "start" | "guess" | "pass") {
    if (busy) return;
    const acted = state.current?.letter;
    setBusy(true); setError("");
    try {
      const next = await browserApi<ParollaState>(`Games/parolla/${path}`, {
        method: "POST",
        ...(path === "guess" ? { body: JSON.stringify({ answer }) } : {}),
      });
      if (acted && path !== "start") {
        const done = next.letters.find((letter) => letter.letter === acted);
        if (done?.status === "Correct") setFeedback({ ok: true, text: `${acted}: doğru! (${done.answer})` });
        else if (done?.status === "Wrong" || done?.status === "Failed") setFeedback({ ok: false, text: `${acted}: doğru cevap “${done.answer}” idi.` });
        else if (done?.status === "Passed") setFeedback({ ok: false, text: `${acted}: pas geçildi, sonda tekrar sorulacak.` });
      } else setFeedback(null);
      setAnswer("");
      apply(next);
      setNow(Date.now());
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "İşlem başarısız oldu.");
    } finally { setBusy(false); }
  }

  const resetText = untilReset(state.nextResetUtc, now);

  if (state.status === "NotStarted") return <div className="parolla-intro">
    <p>Her harf için o harfle başlayan bir kelimenin açıklaması gelir; kelimeyi bul. Bildiğin harf <b className="p-green">yeşil</b>, pas geçtiğin <b className="p-orange">turuncu</b> olur; pas geçilenler en sonda tekrar sorulur. Yanlış cevap <b className="p-red">kırmızıdır</b>.</p>
    <ul>
      <li suppressHydrationWarning>Süre: <b>{clock(state.timeLimitSeconds)}</b> (Başla’ya basınca işlemeye başlar)</li>
      <li>Her doğru harf <b>10 puan</b></li>
      <li suppressHydrationWarning>Günde bir kez oynanır; yeni oyun {resetText} sonra (00:00, Türkiye saati)</li>
    </ul>
    {error && <p className="cinema-error" role="alert">{error}</p>}
    <button type="button" className="button" onClick={() => void act("start")} disabled={busy}>{busy ? "Hazırlanıyor…" : "Başla"}</button>
  </div>;

  const ring = <ol className="parolla-ring" aria-label="Harfler">
    {state.letters.map((letter) => <li key={letter.letter}
      className={`parolla-letter is-${letter.status.toLowerCase()}${playing && state.current?.letter === letter.letter ? " is-current" : ""}`}
      title={`${letter.letter} · ${STATUS_LABEL[letter.status]}`}>{letter.letter}</li>)}
  </ol>;

  if (state.status === "Finished") return <div className="parolla-finish">
    {ring}
    <div className="parolla-summary">
      <h2>Bugünkü Parolla bitti</h2>
      <p className="stats-numbers">
        <span className="is-success">Doğru <b>{state.correct}</b></span>
        <span className="is-fail">Yanlış <b>{state.wrong}</b></span>
        <span className="is-fail">Başarısız <b>{state.failed}</b></span>
        <span>Puan <b>{state.points}</b></span>
      </p>
      <p className="stats-note" suppressHydrationWarning>Yeni oyun {resetText} sonra açılır. <Link href="/learn/stats">Stats</Link> · <Link href="/learn/rankings">Sıralama</Link></p>
    </div>
    <ul className="parolla-answers">
      {state.letters.map((letter) => <li key={letter.letter} className={`is-${letter.status.toLowerCase()}`}><b>{letter.letter}</b> {letter.answer ?? "—"} <small>{STATUS_LABEL[letter.status]}</small></li>)}
    </ul>
  </div>;

  const current = state.current;
  return <div className="parolla-play">
    {ring}
    <div className="parolla-bar">
      <span className={`parolla-timer${remaining <= 30 ? " is-low" : ""}`} suppressHydrationWarning>⏱ {clock(remaining)}</span>
      <span>Doğru <b>{state.correct}</b></span>
      <span>Pas <b>{state.passed}</b></span>
      <span>Puan <b>{state.points}</b></span>
    </div>
    {feedback && <p className={`parolla-feedback ${feedback.ok ? "is-ok" : "is-bad"}`} role="status">{feedback.text}</p>}
    {current && <form className="parolla-card" onSubmit={(event) => { event.preventDefault(); if (answer.trim()) void act("guess"); }}>
      {current.round === 2 && <small className="parolla-round">Son tur: pas geçtiklerin. Artık pas yok; bilmiyorsan vazgeç.</small>}
      <p className="parolla-prompt"><span className="parolla-bigletter">{current.letter}</span> ile başlar · {current.length} harf</p>
      <p className="parolla-hint">{current.hint}</p>
      <input ref={input} value={answer} onChange={(event) => setAnswer(event.target.value)} placeholder={`${current.letter}…`}
        autoCapitalize="off" autoCorrect="off" autoComplete="off" spellCheck={false} disabled={busy} aria-label="Cevap" maxLength={30}/>
      {error && <p className="cinema-error" role="alert">{error}</p>}
      <div className="parolla-actions">
        <button type="submit" className="button" disabled={busy || !answer.trim()}>Cevapla</button>
        <button type="button" className="cinema-button" onClick={() => void act("pass")} disabled={busy}>{current.round === 2 ? "Vazgeç" : "Pas"}</button>
      </div>
    </form>}
  </div>;
}
