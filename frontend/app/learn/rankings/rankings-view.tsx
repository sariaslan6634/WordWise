"use client";

import { useState } from "react";
import { browserApi } from "@/lib/browser-api";
import type { RankingRow, RankingsResponse } from "@/lib/contracts";

type Period = "today" | "week" | "all";
const PERIODS: { key: Period; label: string }[] = [{ key: "today", label: "Bugün" }, { key: "week", label: "Son 7 gün" }, { key: "all", label: "Tüm zamanlar" }];
const GAMES: { key: string; label: string }[] = [{ key: "", label: "Tümü" }, { key: "Writing", label: "Writing" }, { key: "Parolla", label: "Parolla" }];

export default function RankingsView({ initial }: { initial: RankingsResponse }) {
  const [data, setData] = useState(initial);
  const [period, setPeriod] = useState<Period>("today");
  const [game, setGame] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  async function load(nextPeriod: Period, nextGame: string) {
    setPeriod(nextPeriod); setGame(nextGame); setLoading(true); setError("");
    try {
      setData(await browserApi<RankingsResponse>(`Games/rankings?period=${nextPeriod}${nextGame ? `&game=${nextGame}` : ""}`));
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "Sıralama alınamadı.");
    } finally { setLoading(false); }
  }

  const row = (item: RankingRow) => <tr key={`${item.rank}-${item.name}-${item.isMe}`} className={item.isMe ? "is-me" : undefined}>
    <td className="rank-no">{item.rank}</td>
    <td>{item.name}{item.isMe && <em className="stats-today">Sen</em>}</td>
    <td>{item.success}/{item.total}</td>
    <td className="rank-points">{item.points}</td>
  </tr>;

  return <>
    <div className="rank-filters">
      <div role="group" aria-label="Dönem">{PERIODS.map((p) => <button key={p.key} type="button" className={`rank-chip${period === p.key ? " active" : ""}`} aria-pressed={period === p.key} disabled={loading} onClick={() => void load(p.key, game)}>{p.label}</button>)}</div>
      <div role="group" aria-label="Oyun">{GAMES.map((g) => <button key={g.key} type="button" className={`rank-chip${game === g.key ? " active" : ""}`} aria-pressed={game === g.key} disabled={loading} onClick={() => void load(period, g.key)}>{g.label}</button>)}</div>
    </div>
    {error && <p className="stats-note is-error" role="alert">{error}</p>}
    {data.top.length === 0 && !loading && <p className="stats-empty">Bu dönemde henüz puan yok. İlk puanı sen kazan!</p>}
    {data.top.length > 0 && <table className="rank-table">
      <thead><tr><th>#</th><th>Kullanıcı</th><th>Doğru</th><th>Puan</th></tr></thead>
      <tbody>
        {data.top.map(row)}
        {data.me && <><tr className="rank-gap"><td colSpan={4}>…</td></tr>{row(data.me)}</>}
      </tbody>
    </table>}
    <p className="stats-note">Puanlar: Parolla’da her doğru harf 10 puan, Writing’de her çözülen klip 5 puan (günlük en fazla 200). Sıralama yalnızca görünen adları gösterir.</p>
  </>;
}
