import { getParolla } from "@/lib/server-api";
import { getSession } from "@/lib/session";
import ParollaGame from "./parolla-game";

export const instant = false;

export default async function ParollaPage() {
  const { token } = await getSession();
  const state = await getParolla(token);

  return <section className="parolla-page" aria-label="Parolla">
    {!state && <div className="learn-alert" role="status">Parolla API’den alınamadı. Oturumunu ve API bağlantısını kontrol et.</div>}
    {state && <ParollaGame initial={state}/>}
  </section>;
}
