import { connection } from "next/server";
import { getAdminTickets } from "@/lib/server-api";
import { getSession } from "@/lib/session";
import TicketManager from "./ticket-manager";

export const instant = false;

export default async function AdminTicketsPage() {
  await connection();
  const { token } = await getSession();
  const tickets = await getAdminTickets(token, "open", 1);

  return <div className="admin-content">
    <div className="admin-page-heading"><div><div className="eyebrow"><span className="eyebrow-dot"/> GERİ BİLDİRİM</div><h1>Ticket <span>✳</span></h1><p>Öğrencilerin bildirdiği videolar. En çok şikayet edilen en üstte; ön izleyip yayından kaldır ya da yayında tut.</p></div><div className="heading-actions"><span className={`data-pill ${tickets ? "live" : "preview"}`}><i/>{tickets ? "Canlı API verisi" : "API bağlantısı yok"}</span></div></div>
    {!tickets && <div className="preview-banner warning"><span>ⓘ</span><div><b>Ticket'lar alınamadı.</b><small>API bağlantısını ve admin oturumunu kontrol et.</small></div></div>}
    <TicketManager initial={tickets}/>
  </div>;
}
