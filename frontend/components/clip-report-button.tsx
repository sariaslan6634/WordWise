/** Videonun sol üstünde, "Kaydet" ikonunun yanında duran yalnızca-ikon "Videoyu bildir" butonu (Listening, Writing ve kelime sayfası ortak). */
export default function ClipReportButton({ onClick }: { onClick: () => void }) {
  return <button type="button" className="clip-report" onClick={onClick} aria-label="Videoyu bildir" title="Videoyu bildir">
    <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M5 21V4" /><path d="M5 4h12l-2.5 4L17 12H5" /></svg>
  </button>;
}
