"use client";
import { useEffect, useState } from "react";
import { IconMoon, IconSun } from "@/components/brand/Icons";

type Theme = "light" | "dark";

export function ThemeToggle() {
  const [theme, setTheme] = useState<Theme>("light");

  useEffect(() => {
    setTheme(document.documentElement.getAttribute("data-theme") === "dark" ? "dark" : "light");
  }, []);

  function toggle() {
    const next: Theme = theme === "dark" ? "light" : "dark";
    document.documentElement.setAttribute("data-theme", next);
    try { localStorage.setItem("ch_theme", next); } catch { /* storage blocked: the choice just lasts for this visit */ }
    setTheme(next);
  }

  return (
    <button onClick={toggle} aria-label={theme === "dark" ? "Switch to light theme" : "Switch to dark theme"}
      className="no-print grid h-9 w-9 place-items-center rounded-lg text-muted transition-colors hover:bg-brand-soft hover:text-ink">
      {theme === "dark" ? <IconSun /> : <IconMoon />}
    </button>
  );
}
