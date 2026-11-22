"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import SyncedCaptionPlayer from "@/components/synced-caption-player";
import type { ClipReportReasonKey, ClipTicketDetail, ClipTicketRow, PagedResponse } from "@/lib/contracts";

type Envelope<T> = { success?: boolean; message?: string; data?: T };
type Status = "open" | "resolved";

const NOTES_PER_PAGE = 3;
const dateTime = new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium", timeStyle: "short" });

const reasonLabels: Record<ClipReportReasonKey, string> = {
  Quality: "Kalite",
  CaptionSync: "Altyazı uyumsuz",
  Inappropriate: "Uygunsuz",
  Other: "Diğer",
};

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/backend/api/AdminTicket${path}`, { cache: "no-store", ...init });
  const body = await response.text();
  let parsed: Envelope<T> | null = null;
  try { parsed = body ? (JSON.parse(body) as Envelope<T>) : null; } catch { parsed = null; }
  if (!response.ok || !parsed || parsed.success === false) {
    throw new Error(parsed?.message || `İstek başarısız oldu (HTTP ${response.status}).`);
  }
  return parsed.data as T;
}

function ReasonChips({ counts }: { counts: Partial<Record<ClipReportReasonKey, number>> }) {
  const entries = (Object.entries(counts) as [ClipReportReasonKey, number][]).filter(([, count]) => count > 0);
  return <span className="ticket-chips">{entries.map(([reason, count]) => <span key={reason} className="ticket-chip">{reasonLabels[reason] ?? reason} <b>{count}</b></span>)}</span>;
}

export default function TicketManager({ initial }: { initial: PagedResponse<ClipTicketRow> | null }) {
  const [status, setStatus] = useState<Status>("open");
  const [page, setPage] = useState(1);
  const [data, setData] = useState<PagedResponse<ClipTicketRow> | null>(initial);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [previewId, setPreviewId] = useState<string | null>(null);
  const first = useRef(true);

  const load = useCallback(async (nextStatus: Status, nextPage: number) => {
    setLoading(true); setError("");
    try {
      setData(await request<PagedResponse<ClipTicketRow>>(`?status=${nextStatus}&page=${nextPage}&pageSize=10`));
    } catch (value) { setError(value instanceof Error ? value.message : "Ticket'lar alınamadı."); }
    finally { setLoading(false); }
  }, []);

  useEffect(() => {
    if (first.current) { first.current = false; if (initial) return; }
    void load(status, page);
  }, [status, page, load]); // eslint-disable-line react-hooks/exhaustive-deps

  function switchStatus(next: Status) { if (next !== status) { setNotice(""); setPage(1); setStatus(next); } }

  async function onResolved(message: string) {
    setPreviewId(null); setNotice(message);
    // Son sayfadaki son satır kapandıysa bir önceki sayfaya dön.
    const remaining = (data?.items.length ?? 1) - 1;
    const nextPage = remaining === 0 && page > 1 ? page - 1 : page;
    if (nextPage !== page) setPage(nextPage); else await load(status, page);
  }

  const items = data?.items ?? [];

  return <div className="ticket-page">
    <div className="clip-tabs" role="tablist" aria-label="Ticket durumu">
      <button type="button" role="tab" aria-selected={status === "open"} className={status === "open" ? "active" : ""} onClick={() => switchStatus("open")}>Açık</button>
      <button type="button" role="tab" aria-selected={status === "resolved"} className={status === "resolved" ? "active" : ""} onClick={() => switchStatus("resolved")}>Sonuçlanan</button>
    </div>

    {notice && <p className="clip-notice" role="status">{notice}</p>}
    {error && <p className="preview-error" role="alert">{error}</p>}

    <div className="word-table panel ticket-table" aria-busy={loading}>
      <div className="ticket-row ticket-head"><span>VİDEO</span><span>ŞİKAYET</span><span>NEDENLER</span><span>SON BİLDİRİM</span><span>DURUM</span><span/></div>
      {items.map((row) => <div className="ticket-row" key={row.clipId}>
        <div className="ticket-video"><b>{row.sourceTitle || `youtu.be/${row.youtubeId}`}</b><small>{row.sourceChannel ? `${row.sourceChannel} · ` : ""}“{row.text}”</small></div>
        <span className="ticket-count" title={`${row.reportCount} şikayet`}>{row.reportCount}</span>
        <ReasonChips counts={row.reasonCounts}/>
        <span className="ticket-date">{dateTime.format(new Date(row.lastReportedAt))}</span>
        <span className={`ticket-state ${row.isActive ? "live" : "off"}`}>{row.isActive ? "Yayında" : "Kaldırıldı"}</span>
        <button type="button" className="ticket-preview-button" onClick={() => setPreviewId(row.clipId)}>Ön izle</button>
      </div>)}
      {items.length === 0 && <p className="learn-empty">{loading ? "Yükleniyor…" : status === "open" ? "Açık ticket yok. Öğrenciler bir videoyu bildirdiğinde burada görünür." : "Henüz sonuçlanan ticket yok."}</p>}
    </div>

    {data && data.totalPages > 0 && <div className="table-pagination">
      <span>Toplam <b>{data.totalCount}</b> video · Sayfa {data.page} / {data.totalPages}</span>
      <span className="ticket-pager">
        <button type="button" disabled={!data.hasPreviousPage || loading} onClick={() => setPage((value) => value - 1)}>‹ Önceki</button>
        <button type="button" disabled={!data.hasNextPage || loading} onClick={() => setPage((value) => value + 1)}>Sonraki ›</button>
      </span>
    </div>}

    {previewId && <TicketPreview clipId={previewId} status={status} onClose={() => setPreviewId(null)} onResolved={onResolved}/>}
  </div>;
}

function TicketPreview({ clipId, status, onClose, onResolved }: { clipId: string; status: Status; onClose: () => void; onResolved: (message: string) => void | Promise<void> }) {
  const [detail, setDetail] = useState<ClipTicketDetail | null>(null);
  const [error, setError] = useState("");
  const [notePage, setNotePage] = useState(0);
  const [confirmRemove, setConfirmRemove] = useState(false);
  const [acting, setActing] = useState(false);
  const modalRef = useRef<HTMLDivElement>(null);
  const closeRef = useRef(onClose);
  closeRef.current = onClose;

  useEffect(() => {
    let cancelled = false;
    request<ClipTicketDetail>(`/${encodeURIComponent(clipId)}?status=${status}`)
      .then((value) => { if (!cancelled) setDetail(value); })
      .catch((value) => { if (!cancelled) setError(value instanceof Error ? value.message : "Ayrıntılar alınamadı."); });
    return () => { cancelled = true; };
  }, [clipId, status]);

  useEffect(() => {
    modalRef.current?.focus();
    const onKey = (event: KeyboardEvent) => { if (event.key === "Escape") closeRef.current(); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  async function resolve(action: "Remove" | "Keep") {
    setActing(true); setError("");
    try {
      const closed = await request<number>(`/${encodeURIComponent(clipId)}/resolve`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ action }),
      });
      await onResolved(action === "Remove"
        ? `Video yayından kaldırıldı (pasif). ${closed} kullanıcıya teşekkür bildirimi gönderildi.`
        : `Video yayında tutuldu. ${closed} ticket kapatıldı.`);
    } catch (value) {
      setError(value instanceof Error ? value.message : "İşlem başarısız oldu.");
      setActing(false);
    }
  }

  const notes = detail?.notes ?? [];
  const pages = Math.max(1, Math.ceil(notes.length / NOTES_PER_PAGE));
  const shown = notes.slice(notePage * NOTES_PER_PAGE, (notePage + 1) * NOTES_PER_PAGE);
  const clip = detail?.clip;

  return <div className="cinema-backdrop" onMouseDown={(event) => { if (event.target === event.currentTarget && !acting) onClose(); }}>
    <div className="cinema-modal ticket-modal" role="dialog" aria-modal="true" aria-labelledby="ticket-title" tabIndex={-1} ref={modalRef}>
      <div className="ticket-modal-head">
        <div><h2 id="ticket-title">Ön izleme</h2>{detail && <p>{detail.reportCount} şikayet · <ReasonChips counts={detail.reasonCounts}/></p>}</div>
        <button type="button" className="ticket-close" onClick={onClose} aria-label="Kapat" disabled={acting}>✕</button>
      </div>

      {!detail && !error && <p className="learn-empty">Yükleniyor…</p>}

      {clip && <div className="ticket-player">
        <SyncedCaptionPlayer videoId={clip.youtubeId} startSec={clip.startSec} endSec={clip.endSec} text={clip.text} words={clip.words} showCaption={!clip.hasBurnedInCaptions}/>
      </div>}

      {detail && <section className="ticket-notes" aria-label="Kullanıcı notları">
        <h3>Kullanıcı notları</h3>
        {notes.length === 0
          ? <p className="ticket-no-notes">Not yok.</p>
          : <>
            <ul>{shown.map((item) => <li key={item.ticketNo}>
              <div><span className="ticket-chip">{reasonLabels[item.reason] ?? item.reason}</span><small>{item.ticketNo} · {dateTime.format(new Date(item.createdAt))}</small></div>
              <p>{item.note}</p>
            </li>)}</ul>
            {pages > 1 && <div className="ticket-pager">
              <button type="button" disabled={notePage === 0} onClick={() => setNotePage((value) => value - 1)}>‹</button>
              <span>{notePage + 1} / {pages}</span>
              <button type="button" disabled={notePage >= pages - 1} onClick={() => setNotePage((value) => value + 1)}>›</button>
            </div>}
          </>}
      </section>}

      {error && <p className="cinema-error" role="alert">{error}</p>}

      {detail && (status === "open"
        ? <div className="cinema-modal-actions ticket-actions">
          {confirmRemove
            ? <>
              <span className="ticket-confirm">Video pasif olacak ve bildirenlere teşekkür bildirimi gidecek. Emin misin?</span>
              <button type="button" className="cinema-button" onClick={() => setConfirmRemove(false)} disabled={acting}>Vazgeç</button>
              <button type="button" className="cinema-button danger" onClick={() => void resolve("Remove")} disabled={acting}>{acting ? "Kaldırılıyor…" : "Evet, kaldır"}</button>
            </>
            : <>
              <button type="button" className="cinema-button" onClick={() => void resolve("Keep")} disabled={acting}>Yayında tut</button>
              <button type="button" className="cinema-button danger" onClick={() => setConfirmRemove(true)} disabled={acting}>Yayından kaldır</button>
            </>}
        </div>
        : <p className="ticket-confirm">Bu ticket sonuçlandı · video şu an {detail.isActive ? "yayında" : "yayından kaldırılmış (pasif)"}.</p>)}
    </div>
  </div>;
}
