"use client";

import { useState } from "react";
import { browserApi, formatDayKey, GAME_LABELS } from "@/lib/browser-api";
import type { StatsDay, StatsDetail, StatsGame, StatsResponse } from "@/lib/contracts";

type DetailState = { loading: boolean; error?: string; items?: StatsDetail[] };

function Numbers({ total, success, fail, points }: { total: number; success: number; fail: number; points?: number }) {
  return <span className="stats-numbers">
    <span>Total <b>{total}</b></span>
    <span className="is-success">Success <b>{success}</b></span>
    <span className="is-fail">Fail <b>{fail}</b></span>
    {points !== undefined && <span>Puan <b>{points}</b></span>}
  </span>;
}

export default function StatsView({ stats }: { stats: StatsResponse }) {
  const [openDays, setOpenDays] = useState<Set<string>>(() => new Set());
  const [details, setDetails] = useState<Record<string, DetailState>>({});

  function toggleDay(dayKey: string) {
    setOpenDays((current) => {
      const next = new Set(current);
      if (next.has(dayKey)) next.delete(dayKey); else next.add(dayKey);
      return next;
    });
  }

  async function toggleDetails(day: StatsDay, game: StatsGame) {
    const key = `${day.dayKey}|${game.game}`;
    if (details[key]) { setDetails((current) => { const next = { ...current }; delete next[key]; return next; }); return; }
    setDetails((current) => ({ ...current, [key]: { loading: true } }));
    try {
      const items = await browserApi<StatsDetail[]>(`Games/stats/details?day=${encodeURIComponent(day.dayKey)}&game=${encodeURIComponent(game.game)}`);
      setDetails((current) => ({ ...current, [key]: { loading: false, items } }));
    } catch (failure) {
      setDetails((current) => ({ ...current, [key]: { loading: false, error: failure instanceof Error ? failure.message : "Ayrıntılar alınamadı." } }));
    }
  }

  if (stats.days.length === 0 && stats.totals.length === 0)
    return <p className="stats-empty">Henüz sonuç yok. Writing ya da Parolla oynadıkça burada günlük başarı ve başarısızlıkların görünür.</p>;

  return <>
    {stats.totals.length > 0 && <div className="stats-totals" aria-label="Tüm zamanlar">
      {stats.totals.map((game) => <article className="stats-card" key={game.game}>
        <h2>{GAME_LABELS[game.game] ?? game.game}</h2>
        <Numbers total={game.total} success={game.success} fail={game.fail} points={game.points}/>
        <small>Tüm zamanlar</small>
      </article>)}
    </div>}

    <h2 className="stats-heading">Son 30 gün</h2>
    <ul className="stats-days">
      {stats.days.map((day) => {
        const open = openDays.has(day.dayKey);
        return <li key={day.dayKey} className="stats-day">
          <div className="stats-day-row">
            <div><b>{formatDayKey(day.dayKey)}</b>{day.dayKey === stats.today && <em className="stats-today">Bugün</em>}</div>
            <Numbers total={day.total} success={day.success} fail={day.fail} points={day.points}/>
            <button type="button" className="stats-toggle" onClick={() => toggleDay(day.dayKey)} aria-expanded={open}>{open ? "Hide Details" : "Show Details"}</button>
          </div>
          {open && <ul className="stats-games">
            {day.games.map((game) => {
              const key = `${day.dayKey}|${game.game}`;
              const detail = details[key];
              return <li key={game.game}>
                <div className="stats-game-row">
                  <b>{GAME_LABELS[game.game] ?? game.game}</b>
                  <Numbers total={game.total} success={game.success} fail={game.fail} points={game.points}/>
                  <button type="button" className="stats-toggle" onClick={() => void toggleDetails(day, game)} aria-expanded={Boolean(detail)}>{detail ? "Hide Details" : "Show Details"}</button>
                </div>
                {detail?.loading && <p className="stats-note">Yükleniyor…</p>}
                {detail?.error && <p className="stats-note is-error" role="alert">{detail.error}</p>}
                {detail?.items && <ol className="stats-items">
                  {detail.items.map((item, i) => <li key={i} className={item.success ? "is-success" : "is-fail"}>
                    <span aria-hidden="true">{item.success ? "✓" : "✗"}</span>
                    <span className="stats-item-label">{item.label}</span>
                    {item.points > 0 && <small>+{item.points}</small>}
                  </li>)}
                </ol>}
              </li>;
            })}
          </ul>}
        </li>;
      })}
    </ul>
  </>;
}
