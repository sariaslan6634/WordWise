import { getRankings } from "@/lib/server-api";
import { getSession } from "@/lib/session";
import RankingsView from "./rankings-view";

export const instant = false;

export default async function RankingsPage() {
  const { token } = await getSession();
  const initial = await getRankings(token, "today");

  return <section className="learn-panel rankings-page">
    <div className="learn-panel-heading"><div><span className="panel-kicker">YARIŞ</span><h1>Scores and Rankings</h1></div></div>
    {!initial && <div className="learn-alert" role="status">Sıralama API’den alınamadı. Oturumunu ve API bağlantısını kontrol et.</div>}
    {initial && <RankingsView initial={initial}/>}
  </section>;
}
