"use client";

import { useState } from "react";
import SyncedCaptionPlayer from "@/components/synced-caption-player";
import type { LearnerClip } from "@/lib/contracts";

const FIRST_PAGE = 3;

/** Cümlede kelimeyi (çekimiyle) tam sözcük olarak vurgular. */
function Highlighted({ text, matched }: { text: string; matched?: string | null }) {
  if (!matched) return <>{text}</>;
  const escaped = matched.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
  const parts = text.split(new RegExp(`((?<![\\p{L}\\p{N}])${escaped}(?![\\p{L}\\p{N}]))`, "giu"));
  return <>{parts.map((part, index) => part.toLowerCase() === matched.toLowerCase() ? <mark key={index}>{part}</mark> : <span key={index}>{part}</span>)}</>;
}

/** Kelime sayfasında: kelimenin gerçek konuşmalarda geçtiği klipler. Oynatıcı yalnızca "Dinle"ye basılınca yüklenir. */
export default function WordClips({ word, clips }: { word: string; clips: LearnerClip[] }) {
  const [openId, setOpenId] = useState<string | null>(null);
  const [showAll, setShowAll] = useState(false);
  const visible = showAll ? clips : clips.slice(0, FIRST_PAGE);

  return <section className="word-clips">
    <div className="word-learning-section-heading"><div><span className="panel-kicker">GERÇEK KONUŞMALARDA</span><h2>{word} nasıl kullanılıyor?</h2></div><small>{clips.length} klip</small></div>
    <ul className="word-clips-list">
      {visible.map((clip) => {
        const open = openId === clip.id;
        return <li key={clip.id} className={open ? "word-clip open" : "word-clip"}>
          <p className="word-clip-text"><Highlighted text={clip.text} matched={clip.matchedWord}/></p>
          <div className="word-clip-meta">
            <span>{clip.sourceTitle || "YouTube"}{clip.sourceChannel ? ` · ${clip.sourceChannel}` : ""}</span>
            <button type="button" className="word-clip-play" onClick={() => setOpenId(open ? null : clip.id)} aria-expanded={open}>{open ? "✕ Kapat" : "▶ Dinle"}</button>
          </div>
          {open && <div className="word-clip-player"><SyncedCaptionPlayer videoId={clip.youtubeId} startSec={clip.startSec} endSec={clip.endSec} text={clip.text} words={clip.words} showCaption={!clip.hasBurnedInCaptions} autoPlay/></div>}
        </li>;
      })}
    </ul>
    {clips.length > FIRST_PAGE && <button type="button" className="word-clips-more" onClick={() => setShowAll((value) => !value)}>{showAll ? "Daha az göster" : `${clips.length - FIRST_PAGE} klip daha göster`}</button>}
  </section>;
}
