"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";

/** Sağ üstteki profil simgesi: Ayarlar, Stats, Scores and Rankings ve çıkış. */
export default function ProfileMenu({ name, email }: { name: string; email: string }) {
  const router = useRouter();
  const pathname = usePathname();
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const initial = (name.trim()[0] ?? "?").toLocaleUpperCase("tr-TR");

  // Sayfa değişince (çıkış/giriş dahil) menü her zaman kapalı başlar.
  useEffect(() => { setOpen(false); }, [pathname]);

  useEffect(() => {
    if (!open) return;
    const onPointer = (event: MouseEvent) => { if (root.current && !root.current.contains(event.target as Node)) setOpen(false); };
    const onKey = (event: KeyboardEvent) => { if (event.key === "Escape") setOpen(false); };
    document.addEventListener("mousedown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => { document.removeEventListener("mousedown", onPointer); document.removeEventListener("keydown", onKey); };
  }, [open]);

  async function logout() {
    setOpen(false);
    await fetch("/api/auth/logout", { method: "POST" });
    router.push("/login");
    router.refresh();
  }

  return <div className="profile-menu" ref={root}>
    <button type="button" className="profile-button" onClick={() => setOpen((value) => !value)} aria-haspopup="menu" aria-expanded={open} aria-label="Profil menüsü">{initial}</button>
    {open && <div className="profile-panel" role="menu">
      <div className="profile-panel-head"><b>{name}</b>{email && <span>{email}</span>}</div>
      <Link role="menuitem" href="/learn/settings" onClick={() => setOpen(false)}>Ayarlar</Link>
      <Link role="menuitem" href="/learn/stats" onClick={() => setOpen(false)}>Stats</Link>
      <Link role="menuitem" href="/learn/rankings" onClick={() => setOpen(false)}>Scores and Rankings</Link>
      <button type="button" role="menuitem" className="profile-logout" onClick={() => void logout()}>Çıkış yap</button>
    </div>}
  </div>;
}
