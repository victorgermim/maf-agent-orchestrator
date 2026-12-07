"use client";

import { useState } from "react";
import { ChevronDown, ChevronRight, Plus, Trash2 } from "lucide-react";
import type { KeyValueEntry } from "@/lib/types";

export const INPUT_CLS =
  "w-full rounded-lg border border-[#26282E] bg-[#111214] px-3 py-2 text-sm text-zinc-100 placeholder:text-zinc-500 focus:border-indigo-400 focus:outline-none";

export function Field({
  label,
  hint,
  right,
  children,
  className = "",
}: {
  label: string;
  hint?: string;
  right?: React.ReactNode;
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={className}>
      <div className="flex items-center justify-between mb-1 gap-2">
        <label className="block text-xs font-medium text-zinc-300">
          {label} {hint && <span className="font-normal text-zinc-500">{hint}</span>}
        </label>
        {right}
      </div>
      {children}
    </div>
  );
}

export function TextInput({
  mono = false,
  className = "",
  ...props
}: React.InputHTMLAttributes<HTMLInputElement> & { mono?: boolean }) {
  return (
    <input
      {...props}
      className={`${INPUT_CLS} ${mono ? "font-mono" : ""} ${className}`}
    />
  );
}

export function TextArea({
  mono = false,
  className = "",
  ...props
}: React.TextareaHTMLAttributes<HTMLTextAreaElement> & { mono?: boolean }) {
  return (
    <textarea
      {...props}
      className={`${INPUT_CLS} ${mono ? "font-mono text-xs" : ""} ${className}`}
    />
  );
}

export function SelectInput({
  mono = false,
  className = "",
  children,
  ...props
}: React.SelectHTMLAttributes<HTMLSelectElement> & { mono?: boolean }) {
  return (
    <select
      {...props}
      className={`${INPUT_CLS} ${mono ? "font-mono" : ""} ${className}`}
    >
      {children}
    </select>
  );
}

const BTN_VARIANTS = {
  primary:
    "bg-white hover:bg-zinc-200 text-[#111214] font-semibold border border-transparent",
  secondary:
    "border border-[#26282E] bg-[#18191D] hover:bg-[#22242A] text-zinc-100 font-medium",
  light:
    "bg-white hover:bg-zinc-200 text-[#111214] font-semibold border border-transparent",
  danger:
    "border border-rose-500/30 text-rose-300 hover:bg-rose-500/10 font-medium",
  subtle:
    "border border-indigo-400/40 bg-indigo-500/12 hover:bg-indigo-500/20 text-indigo-300 font-medium",
};

export function Btn({
  variant = "secondary",
  className = "",
  children,
  ...props
}: React.ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: keyof typeof BTN_VARIANTS;
}) {
  return (
    <button
      {...props}
      className={`inline-flex items-center justify-center gap-1.5 px-3.5 py-2 rounded-lg text-xs transition-colors disabled:opacity-50 cursor-pointer ${BTN_VARIANTS[variant]} ${className}`}
    >
      {children}
    </button>
  );
}

export function Banner({
  kind = "error",
  message,
}: {
  kind?: "error" | "success";
  message: string | null;
}) {
  if (!message) return null;
  const cls =
    kind === "error"
      ? "border-rose-500/30 bg-rose-500/10 text-rose-200"
      : "border-emerald-500/30 bg-emerald-500/10 text-emerald-300";
  return (
    <div className={`rounded-xl border px-4 py-3 text-sm ${cls}`}>{message}</div>
  );
}

export function CollapsibleSection({
  title,
  subtitle,
  defaultOpen = false,
  children,
}: {
  title: string;
  subtitle?: string;
  defaultOpen?: boolean;
  children: React.ReactNode;
}) {
  const [open, setOpen] = useState(defaultOpen);
  return (
    <div className="rounded-xl border border-[#26282E] bg-[#141518]">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        className="w-full px-4 py-3 flex items-center justify-between gap-3 text-left hover:bg-[#1C1D22] rounded-xl transition-colors cursor-pointer"
      >
        <div>
          <div className="text-xs font-semibold text-zinc-200">{title}</div>
          {subtitle && <div className="text-xs text-zinc-500 mt-0.5">{subtitle}</div>}
        </div>
        {open ? (
          <ChevronDown className="h-4 w-4 text-zinc-400 shrink-0" />
        ) : (
          <ChevronRight className="h-4 w-4 text-zinc-400 shrink-0" />
        )}
      </button>
      {open && <div className="px-4 pb-4 pt-2 border-t border-[#26282E] space-y-4">{children}</div>}
    </div>
  );
}

export function MasterDetailLayout({
  title,
  subtitle,
  actions,
  error,
  loading,
  emptyText,
  hasItems,
  list,
  detail,
}: {
  title: string;
  subtitle: React.ReactNode;
  actions?: React.ReactNode;
  error: string | null;
  loading: boolean;
  emptyText: string;
  hasItems: boolean;
  list: React.ReactNode;
  detail: React.ReactNode;
}) {
  return (
    <div className="flex-1 p-6 lg:p-8 max-w-7xl w-full mx-auto space-y-6">
      <header className="flex flex-wrap items-center justify-between gap-4 border-b border-[#26282E] pb-5">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-zinc-100">
            {title}
          </h1>
          <p className="text-sm text-zinc-400 mt-1">{subtitle}</p>
        </div>
        {actions && <div className="flex items-center gap-2">{actions}</div>}
      </header>

      <Banner kind="error" message={error} />

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
        <div className="lg:col-span-4 space-y-2.5">
          {loading ? (
            <div className="h-32 rounded-xl border border-[#26282E] bg-[#18191D] animate-pulse" />
          ) : !hasItems ? (
            <div className="rounded-xl border border-dashed border-[#26282E] p-6 text-center text-sm text-zinc-400">
              {emptyText}
            </div>
          ) : (
            list
          )}
        </div>
        <div className="lg:col-span-8 space-y-6">{detail}</div>
      </div>
    </div>
  );
}

export function KeyValueEditor({
  title,
  entries,
  onChange,
  keyPlaceholder = "Key",
  valPlaceholder = "Value",
}: {
  title: string;
  entries: KeyValueEntry[];
  onChange: (next: KeyValueEntry[]) => void;
  keyPlaceholder?: string;
  valPlaceholder?: string;
}) {
  return (
    <div className="rounded-xl border border-[#26282E] bg-[#141518] p-3.5 space-y-2">
      <div className="flex items-center justify-between">
        <span className="text-xs font-semibold text-zinc-300">{title}</span>
        <button
          type="button"
          onClick={() => onChange([...entries, { key: "", value: "" }])}
          className="inline-flex items-center gap-1 text-xs text-indigo-300 hover:text-indigo-200 cursor-pointer"
        >
          <Plus className="h-3 w-3" /> Add
        </button>
      </div>
      {entries.length === 0 ? (
        <div className="text-xs text-zinc-500">None configured.</div>
      ) : (
        entries.map((entry, idx) => (
          <div key={idx} className="flex gap-1.5">
            <input
              placeholder={keyPlaceholder}
              value={entry.key}
              onChange={(e) => {
                const next = [...entries];
                next[idx] = { ...entry, key: e.target.value };
                onChange(next);
              }}
              className="flex-1 min-w-0 rounded border border-[#26282E] bg-[#111214] px-2 py-1 text-xs font-mono text-zinc-100 focus:border-indigo-400 focus:outline-none"
            />
            <input
              placeholder={valPlaceholder}
              value={entry.value}
              onChange={(e) => {
                const next = [...entries];
                next[idx] = { ...entry, value: e.target.value };
                onChange(next);
              }}
              className="flex-1 min-w-0 rounded border border-[#26282E] bg-[#111214] px-2 py-1 text-xs font-mono text-zinc-100 focus:border-indigo-400 focus:outline-none"
            />
            <button
              type="button"
              onClick={() => onChange(entries.filter((_, i) => i !== idx))}
              className="p-1 text-zinc-500 hover:text-rose-400 cursor-pointer"
            >
              <Trash2 className="h-3.5 w-3.5" />
            </button>
          </div>
        ))
      )}
    </div>
  );
}
