"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import type { CSSProperties, ReactNode } from "react";
import { browserApi } from "@/lib/browser-api";
import type { ParollaLetter, ParollaState } from "@/lib/contracts";

const STATUS_LABEL: Record<string, string> = { Pending: "Sorulmadı", Correct: "Doğru", Passed: "Pas", Wrong: "Yanlış", Failed: "Başarısız" };
const ALPHABET = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".split("");

const clock = (seconds: number) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
function untilReset(nextResetUtc: string, now: number) {
  const minutes = Math.max(0, Math.ceil((new Date(nextResetUtc).getTime() - now) / 60000));
  return `${Math.floor(minutes / 60)} sa ${minutes % 60} dk`;
}

/** Duvar saati: harfler rakamların yerinde (en üstte ilk harf, saat yönünde); ortası çocuk olarak verilir. */
function Dial({ letters, current, children }: { letters: Pick<ParollaLetter, "letter" | "status">[]; current?: string; children: ReactNode }) {
  return <div className="clock-dial">
    <ol className="clock-letters" aria-label="Harfler">
      {letters.map((item, index) => <li key={item.letter}
        className={`clock-letter is-${item.status.toLowerCase()}${current === item.letter ? " is-current" : ""}`}
        style={{ "--angle": `${(index * 360) / letters.length}deg` } as CSSProperties}
        title={`${item.letter} · ${STATUS_LABEL[item.status]}`}>{item.letter}</li>)}
    </ol>
    <div className="clock-center">{children}</div>
  </div>;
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

  // Başlamadan: saat yüzü ve ortada yalnızca "Başla" (süre Başla'ya basınca işler).
  if (state.status === "NotStarted") return <div className="parolla-stage">
    <Dial letters={ALPHABET.map((letter) => ({ letter, status: "Pending" as const }))}>
      <button type="button" className="button clock-start" onClick={() => void act("start")} disabled={busy}>{busy ? "Hazırlanıyor…" : "Başla"}</button>
    </Dial>
    {error && <p className="cinema-error" role="alert">{error}</p>}
  </div>;

  if (state.status === "Finished") return <div className="parolla-stage">
    <Dial letters={state.letters}>
      <small className="clock-prompt">Bugünkü Parolla bitti</small>
      <p className="clock-score">{state.points}<small> puan</small></p>
      <p className="clock-sub">Doğru {state.correct} · Yanlış {state.wrong} · Başarısız {state.failed}</p>
    </Dial>
    <p className="stats-note" suppressHydrationWarning>Yeni oyun {resetText} sonra açılır. <Link href="/learn/stats">Stats</Link> · <Link href="/learn/rankings">Sıralama</Link></p>
    <details className="parolla-details">
      <summary>Detaylar</summary>
      <ul className="parolla-answers">
        {state.letters.map((letter) => <li key={letter.letter} className={`is-${letter.status.toLowerCase()}`}><b>{letter.letter}</b> {letter.answer ?? "—"} <small>{STATUS_LABEL[letter.status]}</small></li>)}
      </ul>
    </details>
  </div>;

  const current = state.current;
  const typed = answer.trim().toLowerCase();
  return <div className="parolla-stage">
    <div className="parolla-bar">
      <span className={`parolla-timer${remaining <= 30 ? " is-low" : ""}`} suppressHydrationWarning>⏱ {clock(remaining)}</span>
      <span>Doğru <b>{state.correct}</b></span>
      <span>Pas <b>{state.passed}</b></span>
      <span>Puan <b>{state.points}</b></span>
    </div>
    <Dial letters={state.letters} current={current?.letter}>
      {current && <>
        <small className="clock-prompt">{current.letter} ile başlar{current.round === 2 ? " · son tur" : ""}</small>
        <p className={`clock-hint${current.hint.length > 120 ? " is-long" : ""}`}>{current.hint}</p>
        <p className="clock-blanks" aria-label="Cevap kutucukları">
          {Array.from({ length: current.length }, (_, i) => <span key={i} className={typed[i] ? "is-filled" : undefined}>{typed[i] ?? "_"}</span>)}
        </p>
      </>}
    </Dial>
    {feedback && <p className={`parolla-feedback ${feedback.ok ? "is-ok" : "is-bad"}`} role="status">{feedback.text}</p>}
    {current && <form className="parolla-form" onSubmit={(event) => { event.preventDefault(); if (answer.trim()) void act("guess"); }}>
      <input ref={input} value={answer} onChange={(event) => setAnswer(event.target.value)} placeholder={`${current.letter.toLowerCase()}…`}
        autoCapitalize="off" autoCorrect="off" autoComplete="off" spellCheck={false} disabled={busy} aria-label="Cevap" maxLength={30}/>
      {error && <p className="cinema-error" role="alert">{error}</p>}
      <div className="parolla-actions">
        <button type="submit" className="button" disabled={busy || !answer.trim()}>Cevapla</button>
        <button type="button" className="cinema-button" onClick={() => void act("pass")} disabled={busy}>{current.round === 2 ? "Vazgeç" : "Pas"}</button>
      </div>
      {current.round === 2 && <small className="parolla-round">Son tur: pas geçtiklerin. Artık pas yok; bilmiyorsan vazgeç.</small>}
    </form>}
  </div>;
}
