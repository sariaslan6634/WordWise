"use client";

import Link from "next/link";
import { useState } from "react";
import PronunciationButton from "@/components/pronunciation-button";
import SaveWordButton from "@/components/save-word-button";
import { browserApi } from "@/lib/browser-api";
import { cefrLabel } from "@/lib/cefr";
import type { HuntWord } from "@/lib/contracts";
import { posLabel } from "@/lib/pos";

const BATCH = 15;

/** Stats için kısa bildirim (puan yok: kendi beyanın). Hata oyunu engellemez. */
function report(word: HuntWord, known: boolean) {
  void browserApi<number>("Games/results", {
    method: "POST",
    body: JSON.stringify({ game: "WordHunt", success: known, label: word.text }),
  }).catch(() => undefined);
}

export default function WordHuntGame({ initial }: { initial: HuntWord[] }) {
  const [words, setWords] = useState(initial);
  const [index, setIndex] = useState(0);
  const [known, setKnown] = useState<HuntWord[]>([]);
  const [unknown, setUnknown] = useState<HuntWord[]>([]);
  const [saved, setSaved] = useState<Set<string>>(() => new Set());
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  const word = words[index];
  const finished = !word;

  function answer(isKnown: boolean) {
    if (!word) return;
    report(word, isKnown);
    if (isKnown) setKnown((current) => [...current, word]); else setUnknown((current) => [...current, word]);
    setIndex((value) => value + 1);
  }

  async function newHunt() {
    setLoading(true); setError("");
    try {
      const next = await browserApi<HuntWord[]>(`Words/random?count=${BATCH}`);
      setWords(next); setIndex(0); setKnown([]); setUnknown([]); setSaved(new Set());
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "Yeni kelimeler alınamadı.");
    } finally { setLoading(false); }
  }

  async function saveAllUnknown() {
    setSaving(true); setError("");
    const done = new Set(saved);
    for (const item of unknown) {
      if (done.has(item.wordId)) continue;
      try {
        const response = await fetch(`/api/backend/api/UserWord/${encodeURIComponent(item.wordId)}`, { method: "POST" });
        if (response.ok || response.status === 409) done.add(item.wordId); // 409: zaten kayıtlı
      } catch { /* sıradaki kelimeye geç */ }
    }
    setSaved(done);
    if (unknown.some((item) => !done.has(item.wordId))) setError("Bazı kelimeler kaydedilemedi, tekrar dene.");
    setSaving(false);
  }

  if (words.length === 0) return <div className="hunt-empty">
    <p>Şu an gösterilecek kelime bulunamadı.</p>
    {error && <p className="cinema-error" role="alert">{error}</p>}
    <button type="button" className="button" onClick={() => void newHunt()} disabled={loading}>{loading ? "Aranıyor…" : "Tekrar dene"}</button>
  </div>;

  if (finished) {
    const pending = unknown.filter((item) => !saved.has(item.wordId)).length;
    return <div className="hunt-summary">
      <h1>Av bitti</h1>
      <p className="stats-numbers">
        <span className="is-success">Biliyorum <b>{known.length}</b></span>
        <span className="is-fail">Bilmiyorum <b>{unknown.length}</b></span>
      </p>
      {unknown.length > 0 && <>
        <div className="hunt-summary-head">
          <h2>Bilmediklerin</h2>
          <button type="button" className="cinema-button" onClick={() => void saveAllUnknown()} disabled={saving || pending === 0}>{pending === 0 ? "Hepsi kaydedildi" : saving ? "Kaydediliyor…" : `Hepsini kaydet (${pending})`}</button>
        </div>
        <ul className="hunt-list">
          {unknown.map((item) => <li key={item.wordId}>
            <Link className="hunt-list-word" href={`/learn/word/${encodeURIComponent(item.text)}`}>{item.text}</Link>
            <span className="hunt-list-tr">{item.turkish.length > 0 ? item.turkish.join(", ") : item.definition}</span>
            <SaveWordButton key={`${item.wordId}-${saved.has(item.wordId)}`} wordId={item.wordId} initialSaved={saved.has(item.wordId)} compact iconOnly/>
          </li>)}
        </ul>
      </>}
      {error && <p className="cinema-error" role="alert">{error}</p>}
      <button type="button" className="button" onClick={() => void newHunt()} disabled={loading}>{loading ? "Aranıyor…" : "Yeni av"}</button>
    </div>;
  }

  const level = cefrLabel(word.cefrLevel);
  return <div className="hunt-stage">
    <div className="hunt-bar">
      <span>{index + 1} / {words.length}</span>
      <span className="is-success">Biliyorum <b>{known.length}</b></span>
      <span className="is-fail">Bilmiyorum <b>{unknown.length}</b></span>
    </div>
    <article className="hunt-card" key={word.wordId}>
      <div className="hunt-card-top">
        <span className="hunt-meta">{[word.partOfSpeech ? posLabel(word.partOfSpeech) : null, level || null].filter(Boolean).join(" · ")}</span>
        <SaveWordButton wordId={word.wordId} initialSaved={word.isSaved} compact iconOnly/>
      </div>
      <h1 className="hunt-word">{word.text}</h1>
      <div className="hunt-sound">
        {word.ipa && <span className="hunt-ipa">/{word.ipa.replace(/^\/|\/$/g, "")}/</span>}
        <PronunciationButton word={word.text} accents={word.audioAccents}/>
      </div>
      <p className="hunt-tr">{word.turkish.length > 0 ? word.turkish.join(", ") : <span className="hunt-tr-none">Türkçe karşılığı yok</span>}</p>
      <p className="hunt-def">{word.definition}</p>
      {word.example && <p className="hunt-example">“{word.example}”</p>}
    </article>
    <div className="hunt-actions">
      <button type="button" className="cinema-button hunt-unknown" onClick={() => answer(false)}>Bilmiyorum</button>
      <button type="button" className="button hunt-known" onClick={() => answer(true)}>Biliyorum</button>
    </div>
  </div>;
}
