import Link from "next/link";
import type { ReactNode } from "react";
import { redirect } from "next/navigation";
import { getSession } from "@/lib/session";
import NotificationBell from "@/components/notification-bell";
import PointsBadge from "@/components/points-badge";
import ProfileMenu from "@/components/profile-menu";

export const instant = false;

export default async function LearnLayout({ children }: { children: ReactNode }) {
  const { user } = await getSession();
  if (!user) redirect("/login");
  if (user.role === "Admin") redirect("/admin");

  return <div className="learn-shell">
    <header className="learn-header-bar"><div className="learn-header wrap">
      <Link className="brand" href="/"><span className="brand-mark">w.</span><span>wordwise</span></Link>
      <nav aria-label="Öğrenme menüsü"><Link href="/learn">Öğrenme Alanı</Link><Link href="/learn/words">Kelime Defteri</Link><Link href="/learn/clips">Listening</Link><Link href="/learn/writing">Writing</Link><Link href="/learn/parolla">Parolla</Link><Link href="/learn/wordle">Wordle</Link><Link href="/learn/wordhunt">Kelime Avı</Link></nav>
      <div className="learn-account"><PointsBadge/><NotificationBell/><ProfileMenu name={user.name} email={user.email}/></div>
    </div></header>
    <main className="learn-content wrap">{children}</main>
  </div>;
}
