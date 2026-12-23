"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { browserApi } from "@/lib/browser-api";
import { POINTS_EVENT } from "@/components/points-badge";
import SaveWordButton from "@/components/save-word-button";
import type { WordleState } from "@/lib/contracts";

const ROWS = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];
/** Harf başına en iyi işaret: doğru yer (c) > var (p) > yok (a). */
const RANK: Record<string, number> = { a: 1, p: 2, c: 3 };

export default function WordleGame({ initial }: { initial: WordleState }) {
  const [state, setState] = useState(initial);
  const [typed, setTyped] = useState("");
  const [error, setError] = useState("");
  const [shake, setShake] = useState(false);
  const [busy, setBusy] = useState(false);
  const typedRef = useRef("");
  const busyRef = useRef(false);
  const inputRef = useRef<HTMLInputElement>(null);
  const playing = state.status === "Playing";
  const length = state.wordLength;

  const setWord = (value: string) => { typedRef.current = value; setTyped(value); };

  const submit = useCallback(async () => {
    if (busyRef.current) return;
    if (typedRef.current.length !== length) { setError("5 harf yazmalısın."); setShake(true); return; }
    busyRef.current = true; setBusy(true); setError("");
    try {
      const next = await browserApi<WordleState>("Games/wordle/guess", { method: "POST", body: JSON.stringify({ guess: typedRef.current }) });
      setState(next); setWord("");
      if (next.status !== "Playing") window.dispatchEvent(new Event(POINTS_EVENT)); // navbar puanı güncellensin
    } catch (err) {
      setError(err instanceof Error ? err.message : "Tahmin gönderilemedi."); setShake(true);
    } finally { busyRef.current = false; setBusy(false); }
  }, [length]);

  const press = useCallback((key: string) => {
    if (busyRef.current) return;
    inputRef.current?.focus();
    if (key === "backspace") { setWord(typedRef.current.slice(0, -1)); setError(""); return; }
    if (/^[a-z]$/.test(key) && typedRef.current.length < length) { setWord(typedRef.current + key); setError(""); }
  }, [length, submit]);

  useEffect(() => { if (playing) inputRef.current?.focus(); }, [playing, state.guesses.length]);

  useEffect(() => { if (!shake) return; const t = setTimeout(() => setShake(false), 450); return () => clearTimeout(t); }, [shake]);

  async function restart() {
    setBusy(true);
    try { setState(await browserApi<WordleState>("Games/wordle/restart", { method: "POST" })); setWord(""); setError(""); }
    catch (err) { setError(err instanceof Error ? err.message : "Yeniden başlatılamadı."); }
    finally { setBusy(false); }
  }

  const keyMarks: Record<string, string> = {};
  for (const guess of state.guesses) {
    [...guess.word].forEach((letter, index) => {
      const mark = guess.marks[index];
      if ((RANK[mark] ?? 0) > (RANK[keyMarks[letter]] ?? 0)) keyMarks[letter] = mark;
    });
  }

  const rows = Array.from({ length: state.maxGuesses }, (_, row) => {
    const done = state.guesses[row];
    const active = playing && row === state.guesses.length;
    return Array.from({ length }, (_, col) => ({
      letter: done ? done.word[col] : active ? typed[col] ?? "" : "",
      mark: done ? done.marks[col] : "",
      active,
    }));
  });

  return <div className="wordle">
    <div className="wordle-board" aria-label="Wordle tahtası">
      {rows.map((row, r) => <div key={r} className={`wordle-row${row[0].active && shake ? " is-shake" : ""}`}>
        {row.map((cell, c) => <span key={c} className={`wordle-cell${cell.mark ? ` is-${cell.mark}` : ""}${cell.letter && !cell.mark ? " is-filled" : ""}`}>{cell.letter}</span>)}
      </div>)}
    </div>
    <p className="wordle-message" role="status" aria-live="polite">{error}</p>

    {playing && <form className="wordle-form" onSubmit={(event) => { event.preventDefault(); void submit(); }}>
      <input ref={inputRef} className="wordle-input" value={typed} maxLength={length} autoFocus autoComplete="off" autoCorrect="off" autoCapitalize="off" spellCheck={false}
        placeholder="5 harf yaz, Enter’a bas" aria-label="Tahminin"
        onChange={(event) => { setWord(event.target.value.toLowerCase().replace(/[^a-z]/g, "").slice(0, length)); setError(""); }}/>
    </form>}

    {playing && <div className="wordle-keyboard" aria-label="Klavye">
      {ROWS.map((row, index) => <div key={row} className="wordle-keys">
        {[...row].map((letter) => <button key={letter} type="button" className={`wordle-key${keyMarks[letter] ? ` is-${keyMarks[letter]}` : ""}`} onClick={() => press(letter)}>{letter}</button>)}
        {index === 2 && <button type="button" className="wordle-key is-wide" onClick={() => press("backspace")} aria-label="Sil">⌫</button>}
      </div>)}
    </div>}

    {!playing && <div className="wordle-result">
      <h2>{state.status === "Won" ? `Bildin! +${state.points} puan` : "Bu sefer olmadı"}</h2>
      <p className="wordle-answer">Kelime: <b>{state.answer}</b>
        {state.word && <SaveWordButton wordId={state.word.wordId} initialSaved={state.word.isSaved} compact iconOnly/>}
      </p>
      {state.word?.definition && <p>{state.word.definition}</p>}
      {state.word && state.word.turkish.length > 0 && <p className="wordle-turkish">Türkçesi: {state.word.turkish.join(", ")}</p>}
      <div className="wordle-actions">
        {state.word && <Link className="cinema-button" href={`/learn/word/${encodeURIComponent(state.answer ?? "")}`}>Kelime sayfası</Link>}
        {state.canRestart && <button type="button" className="button" onClick={restart} disabled={busy}>Yeniden başla</button>}
      </div>
      {!state.canRestart && <p className="wordle-next">Yeni kelime gece 00:00’da (Türkiye saati) gelir.</p>}
    </div>}
  </div>;
}
