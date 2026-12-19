"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";
import { browserApi } from "@/lib/browser-api";

/** Oyunlar puan değiştirince bu olay yayılır; rozet yeniden okur. */
export const POINTS_EVENT = "wordwise:points";

/** Bildirim butonunun yanında kullanıcının toplam puanı. */
export default function PointsBadge() {
  const pathname = usePathname();
  const [points, setPoints] = useState<number | null>(null);

  useEffect(() => {
    let cancelled = false;
    const load = () => browserApi<number>("Games/points").then((value) => { if (!cancelled) setPoints(value); }).catch(() => undefined);
    void load();
    window.addEventListener(POINTS_EVENT, load);
    return () => { cancelled = true; window.removeEventListener(POINTS_EVENT, load); };
  }, [pathname]);

  if (points === null) return null;
  return <Link className="points-badge" href="/learn/rankings" title="Toplam puanın" aria-label={`Toplam puanın: ${points}`}>★ {points}</Link>;
}
