"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import type { CSSProperties, ReactNode } from "react";
import { browserApi } from "@/lib/browser-api";
import type { ParollaLetter, ParollaState } from "@/lib/contracts";

const STATUS_LABEL: Record<string, string> = { Pending: "Sorulmadı", Correct: "Doğru", Passed: "Pas", Wrong: "Yanlış", Failed: "Başarısız" };

type HintKey = { code: string; label: string };
// Writing ile aynı kayıt: bir kez atanan ipucu tuşu iki sayfada da geçerli olur.
const KEY_STORAGE = "writing-hint-key";
const KEY_ON_STORAGE = "writing-hint-key-on";
const KEY_LABELS: Record<string, string> = {
  ShiftLeft: "Sol Shift", ShiftRight: "Sağ Shift", ControlLeft: "Sol Ctrl", ControlRight: "Sağ Ctrl",
  AltLeft: "Sol Alt", AltRight: "Sağ Alt", CapsLock: "Caps Lock", Tab: "Tab", Backquote: "`",
};
const keyLabel = (event: KeyboardEvent) => KEY_LABELS[event.code] ?? (event.key.length > 1 ? event.key : event.code);
/** Yazmayı engelleyecek tuşlar kısayol olamaz: harf/rakam/noktalama/boşluk ile Enter, Backspace, Esc. */
const isTypingKey = (event: KeyboardEvent) => event.key.length === 1 || ["Enter", "Backspace", "Escape", "Delete"].includes(event.key);
/** Açıklama uzadıkça yazı küçülür; metin saatin ortasına tam sığar, kaydırma çubuğu olmaz. */
const hintSize = (length: number) => (length <= 50 ? 22 : length <= 100 ? 19 : length <= 160 ? 16.5 : length <= 220 ? 14.5 : 13);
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
  const answerRef = useRef("");
  answerRef.current = answer;
  const [hinting, setHinting] = useState(false);
  const [hintKey, setHintKey] = useState<HintKey | null>(null);
  const [hintKeyOn, setHintKeyOn] = useState(false);
  const [capturing, setCapturing] = useState(false);
  const [keyError, setKeyError] = useState("");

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

  // İpucu: cevabın doğru başlangıcı kutuya yazılır (sınırsız). Cevap sunucuda durur; istemci yalnızca başlangıcı alır.
  async function takeHint() {
    if (busy || hinting) return;
    setHinting(true); setError("");
    try {
      const result = await browserApi<{ prefix: string }>("Games/parolla/hint", { method: "POST", body: JSON.stringify({ answer: answerRef.current }) });
      setAnswer(result.prefix);
      input.current?.focus();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "İpucu alınamadı.");
    } finally { setHinting(false); }
  }
  const takeHintRef = useRef<() => void>(() => undefined);
  takeHintRef.current = () => { void takeHint(); };

  // Kayıtlı ipucu tuşu ve açık/kapalı tercihi tarayıcıda hatırlanır.
  useEffect(() => {
    try {
      const saved = JSON.parse(localStorage.getItem(KEY_STORAGE) ?? "null") as HintKey | null;
      if (saved && typeof saved.code === "string" && typeof saved.label === "string") {
        setHintKey(saved);
        setHintKeyOn(localStorage.getItem(KEY_ON_STORAGE) !== "0");
      }
    } catch { /* yok say */ }
  }, []);
  function saveHintKey(next: HintKey) {
    setHintKey(next); setHintKeyOn(true);
    try { localStorage.setItem(KEY_STORAGE, JSON.stringify(next)); localStorage.setItem(KEY_ON_STORAGE, "1"); } catch { /* yok say */ }
  }
  function toggleHintKey(next: boolean) {
    setHintKeyOn(next);
    try { localStorage.setItem(KEY_ON_STORAGE, next ? "1" : "0"); } catch { /* yok say */ }
  }

  // Tuş atama: bir sonraki tuş kısayol olur (Esc iptal).
  useEffect(() => {
    if (!capturing) return;
    const onKey = (event: KeyboardEvent) => {
      event.preventDefault(); event.stopPropagation();
      if (event.repeat) return;
      if (event.key === "Escape") { setCapturing(false); setKeyError(""); return; }
      if (isTypingKey(event)) { setKeyError("Harf, rakam ve Enter atanamaz; Shift, Tab, Caps Lock gibi bir tuş seç."); return; }
      saveHintKey({ code: event.code, label: keyLabel(event) });
      setCapturing(false); setKeyError("");
    };
    window.addEventListener("keydown", onKey, true);
    return () => window.removeEventListener("keydown", onKey, true);
  }, [capturing]);

  // Kısayol tuşu: basınca ipucu verir (kutuya odaklı olmasa da).
  useEffect(() => {
    if (!playing || !hintKeyOn || !hintKey || capturing) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.code !== hintKey.code || event.repeat) return;
      event.preventDefault();
      takeHintRef.current();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [playing, hintKeyOn, hintKey, capturing]);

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
        else setFeedback(null);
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
    {state.canRestart && <button type="button" className="button" onClick={() => void act("start")} disabled={busy}>{busy ? "Hazırlanıyor…" : "Yeniden başla"}</button>}
    {error && <p className="cinema-error" role="alert">{error}</p>}
    <p className="stats-note" suppressHydrationWarning>{state.canRestart ? "Test modu: istediğin kadar tekrar oynayabilirsin. " : `Yeni oyun ${resetText} sonra açılır. `} <Link href="/learn/stats">Stats</Link> · <Link href="/learn/rankings">Sıralama</Link></p>
    <details className="parolla-details">
      <summary>Detaylar</summary>
      <ul className="parolla-answers">
        {state.letters.map((letter) => <li key={letter.letter} className={`is-${letter.status.toLowerCase()}`}><b>{letter.letter}</b> {letter.answer ?? "—"} <small>{STATUS_LABEL[letter.status]}</small></li>)}
      </ul>
    </details>
  </div>;

  const current = state.current;
  return <div className="parolla-stage">
    <div className="parolla-bar">
      <span className={`parolla-timer${remaining <= 30 ? " is-low" : ""}`} suppressHydrationWarning>⏱ {clock(remaining)}</span>
      <span>Doğru <b>{state.correct}</b></span>
      <span>Pas <b>{state.passed}</b></span>
      <span>Puan <b>{state.points}</b></span>
    </div>
    <Dial letters={state.letters} current={current?.letter}>
      {current && <p className="clock-hint" style={{ "--hint-size": hintSize(current.hint.length) } as CSSProperties}>{current.hint}</p>}
    </Dial>
    {feedback && <p className={`parolla-feedback ${feedback.ok ? "is-ok" : "is-bad"}`} role="status">{feedback.text}</p>}
    {current && <form className="parolla-form" onSubmit={(event) => { event.preventDefault(); if (answer.trim()) void act("guess"); }}>
      <input ref={input} value={answer} onChange={(event) => setAnswer(event.target.value)} placeholder={`${current.letter.toLowerCase()}…`}
        autoCapitalize="off" autoCorrect="off" autoComplete="off" spellCheck={false} disabled={busy} aria-label="Cevap" maxLength={30}/>
      {error && <p className="cinema-error" role="alert">{error}</p>}
      <div className="parolla-actions">
        <button type="submit" className="button" disabled={busy || !answer.trim()}>Cevapla</button>
        <button type="button" className="cinema-button write-hint" onClick={() => void takeHint()} disabled={busy || hinting}>💡 İpucu{hintKeyOn && hintKey ? <kbd className="write-kbd">{hintKey.label}</kbd> : null}</button>
        <button type="button" className="cinema-button" onClick={() => void act("pass")} disabled={busy}>{current.round === 2 ? "Vazgeç" : "Pas"}</button>
      </div>
      <div className="parolla-tools">
        <label className="cinema-switch write-repeat" title={hintKey ? "Kısayol tuşunu aç/kapat" : "Önce bir tuş ata"}>
          <input type="checkbox" role="switch" checked={hintKeyOn && !!hintKey} disabled={!hintKey} onChange={(event) => toggleHintKey(event.target.checked)}/><span>İpucu kısayolu</span>
        </label>
        <button type="button" className={`cinema-button write-key${capturing ? " is-capturing" : ""}`} onClick={() => { setKeyError(""); setCapturing((value) => !value); }} aria-label="İpucu kısayol tuşunu değiştir">
          {capturing ? "Bir tuşa bas… (Esc: iptal)" : hintKey ? `⌨ ${hintKey.label} · değiştir` : "⌨ Tuş ata"}
        </button>
        {keyError && <p className="write-key-error" role="alert">{keyError}</p>}
      </div>
      {current.round === 2 && <small className="parolla-round">Son tur: pas geçtiklerin. Artık pas yok; bilmiyorsan vazgeç.</small>}
    </form>}
  </div>;
}
