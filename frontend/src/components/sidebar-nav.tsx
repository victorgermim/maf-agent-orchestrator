"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";
import { Workflow, Wrench, Plug, Cpu, Radio } from "lucide-react";
import { api } from "@/lib/api";

const NAV_ITEMS = [
  { href: "/", label: "Workflows", icon: Workflow },
  { href: "/channels", label: "Channels", icon: Radio },
  { href: "/tools", label: "API Tools", icon: Wrench },
  { href: "/mcps", label: "MCP Servers", icon: Plug },
  { href: "/providers", label: "AI Models", icon: Cpu },
];

export function SidebarNav() {
  const pathname = usePathname();
  const [healthy, setHealthy] = useState<boolean | null>(null);

  useEffect(() => {
    let mounted = true;
    const check = async () => {
      try {
        await api.health();
        if (mounted) setHealthy(true);
      } catch {
        if (mounted) setHealthy(false);
      }
    };
    check();
    const timer = setInterval(check, 15000);
    return () => {
      mounted = false;
      clearInterval(timer);
    };
  }, []);

  return (
    <aside className="w-60 shrink-0 border-r border-[#26282E] bg-[#141518] flex flex-col">
      <div className="px-5 py-5 border-b border-[#26282E]">
        <Link href="/" className="flex items-center gap-3 group">
          <div className="h-8 w-8 rounded-lg bg-white text-[#111214] flex items-center justify-center text-sm font-bold tracking-tight shrink-0">
            M
          </div>
          <div>
            <div className="text-sm font-semibold tracking-tight text-zinc-100 group-hover:text-white transition-colors">
              MAF Studio
            </div>
            <div className="text-xs text-zinc-500">Orchestrator</div>
          </div>
        </Link>
      </div>

      <nav className="flex-1 p-3 space-y-1">
        {NAV_ITEMS.map((item) => {
          const Icon = item.icon;
          const active =
            item.href === "/"
              ? pathname === "/" || pathname.startsWith("/workflows")
              : pathname.startsWith(item.href);

          return (
            <Link
              key={item.href}
              href={item.href}
              className={`flex items-center gap-3 px-3 py-2 rounded-lg text-sm font-medium transition-colors ${
                active
                  ? "bg-[#22242A] text-white border border-[#2E3138]"
                  : "text-zinc-400 hover:text-zinc-100 hover:bg-[#1B1D22] border border-transparent"
              }`}
            >
              <Icon className="h-4 w-4 shrink-0" />
              <span>{item.label}</span>
            </Link>
          );
        })}
      </nav>

      <div className="p-4 border-t border-[#26282E]">
        <div className="flex items-center justify-between px-3 py-2 rounded-lg bg-[#18191D] border border-[#26282E] text-xs">
          <span className="text-zinc-400">Server</span>
          {healthy === null ? (
            <span className="text-zinc-500">Checking...</span>
          ) : healthy ? (
            <span className="inline-flex items-center gap-1.5 font-medium text-emerald-400">
              <span className="h-2 w-2 rounded-full bg-emerald-400" />
              Online
            </span>
          ) : (
            <span className="inline-flex items-center gap-1.5 font-medium text-rose-400">
              <span className="h-2 w-2 rounded-full bg-rose-400" />
              Offline
            </span>
          )}
        </div>
      </div>
    </aside>
  );
}
