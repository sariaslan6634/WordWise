import { getRandomWords } from "@/lib/server-api";
import { getSession } from "@/lib/session";
import WordHuntGame from "./wordhunt-game";

export const instant = false;

export default async function WordHuntPage() {
  const { token } = await getSession();
  const words = await getRandomWords(token, 15);

  return <section className="hunt-page" aria-label="Kelime Avı">
    {!words && <div className="learn-alert" role="status">Kelime Avı API’den alınamadı. Oturumunu ve API bağlantısını kontrol et.</div>}
    {words && <WordHuntGame initial={words}/>}
  </section>;
}
