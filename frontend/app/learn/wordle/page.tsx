import { getWordle } from "@/lib/server-api";
import { getSession } from "@/lib/session";
import WordleGame from "./wordle-game";

export const instant = false;

export default async function WordlePage() {
  const { token } = await getSession();
  const state = await getWordle(token);

  return <section className="wordle-page" aria-label="Wordle">
    {!state && <div className="learn-alert" role="status">Wordle API’den alınamadı. Oturumunu ve API bağlantısını kontrol et.</div>}
    {state && <WordleGame initial={state}/>}
  </section>;
}
