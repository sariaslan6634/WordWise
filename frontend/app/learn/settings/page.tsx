import { getUserProfile } from "@/lib/server-api";
import { getSession } from "@/lib/session";

export const instant = false;

export default async function SettingsPage() {
  const { token, user } = await getSession();
  const profile = await getUserProfile(token);
  const name = profile?.name ?? user?.name ?? "";
  const email = profile?.email ?? user?.email ?? "";
  const since = profile?.memberSince ? new Date(profile.memberSince).toLocaleDateString("tr-TR", { day: "numeric", month: "long", year: "numeric" }) : null;

  return <section className="learn-panel settings-page">
    <div className="learn-panel-heading"><div><span className="panel-kicker">HESAP</span><h1>Ayarlar</h1></div></div>
    <dl className="settings-list">
      <div><dt>Ad</dt><dd>{name}</dd></div>
      <div><dt>E-posta</dt><dd>{email}</dd></div>
      {since && <div><dt>Üyelik</dt><dd>{since}</dd></div>}
      <div><dt>Oyunlar</dt><dd>Parolla ve puanlar her gün 00:00’da (Türkiye saati) sıfırlanır.</dd></div>
    </dl>
    <p className="stats-note">Ad ve şifre değiştirme yakında eklenecek. Listening ve Writing oynatıcı ayarları ilgili sayfalardan değiştirilir.</p>
  </section>;
}
