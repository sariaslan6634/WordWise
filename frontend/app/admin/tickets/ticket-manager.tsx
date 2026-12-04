"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import SyncedCaptionPlayer from "@/components/synced-caption-player";
import type { ClipReportReasonKey, ClipTicketDetail, ClipTicketRow, PagedResponse, VideoClip } from "@/lib/contracts";

type Envelope<T> = { success?: boolean; message?: string; data?: T };
type Status = "open" | "resolved";

const NOTES_PER_PAGE = 3;
const STEP = 0.5;
const MAX_CLIP_SECONDS = 60;
const round1 = (value: number) => Math.round(value * 10) / 10;
const dateTime = new Intl.DateTimeFormat("tr-TR", { dateStyle: "medium", timeStyle: "short" });

const reasonLabels: Record<ClipReportReasonKey, string> = {
  Quality: "Kalite",
  CaptionSync: "Altyazı uyumsuz",
  Inappropriate: "Uygunsuz",
  Other: "Diğer",
};

async function requestAt<T>(controller: string, path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`/api/backend/api/${controller}${path}`, { cache: "no-store", ...init });
  const body = await response.text();
  let parsed: Envelope<T> | null = null;
  try { parsed = body ? (JSON.parse(body) as Envelope<T>) : null; } catch { parsed = null; }
  if (!response.ok || !parsed || parsed.success === false) {
    throw new Error(parsed?.message || `İstek başarısız oldu (HTTP ${response.status}).`);
  }
  return parsed.data as T;
}

const request = <T,>(path: string, init?: RequestInit) => requestAt<T>("AdminTicket", path, init);
/** "Videoda yazılı altyazı var" işareti Video klipleri sayfasıyla aynı uçtan gider (videonun tüm kliplerine uygulanır). */
const requestVideo = <T,>(path: string, init?: RequestInit) => requestAt<T>("AdminVideo", path, init);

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
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState<{ start: number; end: number } | null>(null);
  const [burnedDraft, setBurnedDraft] = useState<boolean | null>(null);
  const [saving, setSaving] = useState(false);
  const [editNotice, setEditNotice] = useState("");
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

  // ---- Videoyu düzenle (Video klipleri sayfasındaki süre + yazılı altyazı ayarları) ----
  const timing = clip ? (draft ?? { start: clip.startSec, end: clip.endSec }) : { start: 0, end: 0 };
  const burned = clip ? (burnedDraft ?? clip.hasBurnedInCaptions) : false;
  const timingChanged = clip ? timing.start !== clip.startSec || timing.end !== clip.endSec : false;
  const burnedChanged = clip ? burned !== clip.hasBurnedInCaptions : false;
  const dirty = timingChanged || burnedChanged;
  const length = round1(timing.end - timing.start);
  const timingValid = timing.start >= 0 && timing.end > timing.start && timing.end - timing.start <= MAX_CLIP_SECONDS;

  function nudge(field: "start" | "end", delta: number) {
    if (!clip) return;
    setDraft({ ...timing, [field]: Math.max(0, round1(timing[field] + delta)) });
    setEditNotice("");
  }
  function setTime(field: "start" | "end", raw: string) {
    const value = Number(raw);
    if (!clip || raw.trim() === "" || !Number.isFinite(value) || value < 0) return;
    setDraft({ ...timing, [field]: value });
    setEditNotice("");
  }
  function discardEdit() { setDraft(null); setBurnedDraft(null); setEditNotice(""); }
  function toggleEdit() { if (editing) discardEdit(); setError(""); setEditing((value) => !value); }

  async function saveEdit() {
    if (!clip || !dirty || !timingValid) return;
    setSaving(true); setError(""); setEditNotice("");
    try {
      let updated: VideoClip = clip;
      if (timingChanged) {
        updated = await request<VideoClip>(`/${encodeURIComponent(clip.id)}/timing`, {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ startSec: timing.start, endSec: timing.end }),
        });
      }
      if (burnedChanged) {
        await requestVideo<number>(`/clips/by-video/${encodeURIComponent(clip.youtubeId)}/burned-in`, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ value: burned }),
        });
        updated = { ...updated, hasBurnedInCaptions: burned };
      }
      setDetail((current) => current ? { ...current, clip: updated } : current);
      setDraft(null); setBurnedDraft(null);
      setEditNotice("Video güncellendi.");
    } catch (value) {
      setError(value instanceof Error ? value.message : "Video güncellenemedi.");
    } finally { setSaving(false); }
  }

  return <div className="cinema-backdrop" onMouseDown={(event) => { if (event.target === event.currentTarget && !acting) onClose(); }}>
    <div className="cinema-modal ticket-modal" role="dialog" aria-modal="true" aria-labelledby="ticket-title" tabIndex={-1} ref={modalRef}>
      <div className="ticket-modal-head">
        <div><h2 id="ticket-title">Ön izleme</h2>{detail && <p>{detail.reportCount} şikayet · <ReasonChips counts={detail.reasonCounts}/></p>}</div>
        <button type="button" className="ticket-close" onClick={onClose} aria-label="Kapat" disabled={acting}>✕</button>
      </div>

      {!detail && !error && <p className="learn-empty">Yükleniyor…</p>}

      {clip && <div className="ticket-player">
        <SyncedCaptionPlayer key={`${timing.start}-${timing.end}`} videoId={clip.youtubeId} startSec={timing.start} endSec={timing.end} text={clip.text} words={clip.words} showCaption/>
      </div>}

      {clip && editing && <section className="ticket-edit" aria-label="Videoyu düzenle">
        <h3>Videoyu düzenle</h3>
        <div className="clip-timing" role="group" aria-label="Klip süresini ayarla">
          {(["start", "end"] as const).map((field) => <div className="clip-timing-field" key={field}>
            <span>{field === "start" ? "Başlangıç" : "Bitiş"} (sn)</span>
            <button type="button" className="clip-button" onClick={() => nudge(field, -STEP)} disabled={saving} aria-label={`${field === "start" ? "Başlangıcı" : "Bitişi"} ${STEP} sn geri al`}>−{STEP}</button>
            <input type="number" min={0} step={0.1} value={timing[field]} onChange={(event) => setTime(field, event.target.value)} disabled={saving} aria-label={field === "start" ? "Başlangıç saniyesi" : "Bitiş saniyesi"}/>
            <button type="button" className="clip-button" onClick={() => nudge(field, STEP)} disabled={saving} aria-label={`${field === "start" ? "Başlangıcı" : "Bitişi"} ${STEP} sn ilerlet`}>+{STEP}</button>
          </div>)}
          <small>Klip süresi: {length} sn{!timingValid ? ` · bitiş başlangıçtan sonra olmalı, en fazla ${MAX_CLIP_SECONDS} sn` : ""}. Önizleme yeni süreyle oynar.</small>
        </div>
        <label className="clip-burned"><input type="checkbox" checked={burned} disabled={saving} onChange={(event) => { setBurnedDraft(event.target.checked); setEditNotice(""); }}/> Videoda yazılı altyazı var <small>(bizim altyazımız yine gösterilir; ama Writing'de bu video çıkmaz. Bu videonun tüm kliplerine uygulanır)</small></label>
        <div className="clip-timing-actions">
          <button type="button" className="clip-button primary" disabled={!dirty || !timingValid || saving} onClick={() => void saveEdit()}>{saving ? "Kaydediliyor…" : "Değişiklikleri kaydet"}</button>
          {dirty && <button type="button" className="clip-button" onClick={discardEdit} disabled={saving}>Geri al</button>}
          {editNotice && <small className="ticket-edit-ok" role="status">{editNotice}</small>}
        </div>
      </section>}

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
              {detail.isActive && <button type="button" className={`cinema-button${editing ? " active" : ""}`} onClick={toggleEdit} disabled={acting || saving} aria-expanded={editing}>{editing ? "Düzenlemeyi kapat" : "Videoyu düzenle"}</button>}
              <button type="button" className="cinema-button" onClick={() => void resolve("Keep")} disabled={acting || saving || dirty} title={dirty ? "Önce değişiklikleri kaydet ya da geri al" : undefined}>Yayında tut</button>
              <button type="button" className="cinema-button danger" onClick={() => setConfirmRemove(true)} disabled={acting || saving || dirty} title={dirty ? "Önce değişiklikleri kaydet ya da geri al" : undefined}>Yayından kaldır</button>
            </>}
        </div>
        : <div className="cinema-modal-actions ticket-actions">
          <span className="ticket-confirm">Bu ticket sonuçlandı · video şu an {detail.isActive ? "yayında" : "yayından kaldırılmış (pasif)"}.</span>
          {detail.isActive && <button type="button" className={`cinema-button${editing ? " active" : ""}`} onClick={toggleEdit} disabled={saving} aria-expanded={editing}>{editing ? "Düzenlemeyi kapat" : "Videoyu düzenle"}</button>}
        </div>)}
    </div>
  </div>;
}
