import { getMyStats } from "@/lib/server-api";
import { getSession } from "@/lib/session";
import StatsView from "./stats-view";

export const instant = false;

export default async function StatsPage() {
  const { token } = await getSession();
  const stats = await getMyStats(token, 3650);

  return <section className="learn-panel stats-page">
    <div className="learn-panel-heading"><div><span className="panel-kicker">İLERLEME</span><h1>Stats</h1></div></div>
    {!stats && <div className="learn-alert" role="status">İstatistikler API’den alınamadı. Oturumunu ve API bağlantısını kontrol et.</div>}
    {stats && <StatsView stats={stats}/>}
  </section>;
}
