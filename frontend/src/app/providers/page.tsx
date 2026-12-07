"use client";

import { useEffect, useState } from "react";
import { Cpu, Plus, Trash2, CheckCircle2, AlertCircle, Loader2, Star, PlugZap } from "lucide-react";
import { api } from "@/lib/api";
import { Banner, Btn, Field, MasterDetailLayout, SelectInput, TextInput } from "@/components/ui";
import type { LlmConnectionTestResult, LlmProviderDto, LlmProviderType, UpsertLlmProviderRequest } from "@/lib/types";

const PRESETS: { label: string; providerType: LlmProviderType; baseUrl: string; defaultModel: string }[] = [
  { label: "OpenAI", providerType: "OpenAI", baseUrl: "", defaultModel: "gpt-4o-mini" },
  { label: "OpenRouter", providerType: "OpenAICompatible", baseUrl: "https://openrouter.ai/api/v1", defaultModel: "openai/gpt-4o-mini" },
  { label: "Ollama (Local)", providerType: "OpenAICompatible", baseUrl: "http://localhost:11434/v1", defaultModel: "llama3.2" },
  { label: "Groq", providerType: "OpenAICompatible", baseUrl: "https://api.groq.com/openai/v1", defaultModel: "llama-3.3-70b-versatile" },
  { label: "Azure OpenAI", providerType: "AzureOpenAI", baseUrl: "https://YOUR-RESOURCE.openai.azure.com", defaultModel: "gpt-4o-mini" },
];

const emptyForm = (isDefault = false): UpsertLlmProviderRequest => ({
  name: "",
  providerType: "OpenAI",
  baseUrl: "",
  defaultModel: "gpt-4o-mini",
  apiKey: "",
  clearApiKey: false,
  isDefault,
});

export default function ProvidersPage() {
  const [providers, setProviders] = useState<LlmProviderDto[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [form, setForm] = useState<UpsertLlmProviderRequest>(emptyForm(true));
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [testingId, setTestingId] = useState<string | null>(null);
  const [testResult, setTestResult] = useState<LlmConnectionTestResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [savedMsg, setSavedMsg] = useState<string | null>(null);

  const selectProvider = (p: LlmProviderDto | null, isDefault = false) => {
    setSelectedId(p?.id ?? null);
    setForm(
      p
        ? { name: p.name, providerType: p.providerType, baseUrl: p.baseUrl ?? "", defaultModel: p.defaultModel, apiKey: "", clearApiKey: false, isDefault: p.isDefault }
        : emptyForm(isDefault)
    );
    setTestResult(null);
    setSavedMsg(null);
  };

  const load = async (selectId?: string | null) => {
    try {
      setLoading(true);
      const list = await api.listProviders();
      setProviders(list);
      const target = selectId !== undefined ? list.find((p) => p.id === selectId) ?? null : list[0] ?? null;
      selectProvider(target, list.length === 0);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load AI models.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      setSaving(true);
      setError(null);
      setSavedMsg(null);
      const payload = { ...form, baseUrl: form.baseUrl?.trim() || null, apiKey: form.apiKey?.trim() || null };
      const saved = selectedId ? await api.updateProvider(selectedId, payload) : await api.createProvider(payload);
      setSavedMsg("AI model saved.");
      await load(saved.id);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to save AI model.");
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (id: string) => {
    if (!confirm("Delete this AI model profile?")) return;
    try {
      await api.deleteProvider(id);
      await load(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Delete failed.");
    }
  };

  const handleTest = async (id: string) => {
    try {
      setTestingId(id);
      setTestResult(null);
      setError(null);
      setTestResult(await api.testProvider(id));
    } catch (e) {
      setError(e instanceof Error ? e.message : "Connection test failed.");
    } finally {
      setTestingId(null);
    }
  };

  const selected = providers.find((p) => p.id === selectedId) ?? null;

  return (
    <MasterDetailLayout
      title="AI Models"
      subtitle="Connect OpenAI, Azure OpenAI, OpenRouter, or local Ollama with encrypted keys."
      error={error}
      loading={loading}
      hasItems={providers.length > 0}
      emptyText="No AI models configured yet."
      actions={
        <Btn variant="primary" onClick={() => selectProvider(null, providers.length === 0)}>
          <Plus className="h-4 w-4" /> Add Model
        </Btn>
      }
      list={providers.map((p) => (
        <div
          key={p.id}
          onClick={() => selectProvider(p)}
          className={`p-4 rounded-xl border cursor-pointer transition-all ${
            selectedId === p.id ? "border-indigo-400 bg-indigo-500/10" : "border-[#26282E] bg-[#18191D] hover:border-[#363944]"
          }`}
        >
          <div className="flex items-start justify-between gap-2">
            <div className="flex items-center gap-2">
              <Cpu className="h-4 w-4 text-zinc-400 shrink-0" />
              <span className="font-medium text-sm text-zinc-100">{p.name}</span>
            </div>
            {p.isDefault && (
              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full bg-emerald-500/12 border border-emerald-500/25 text-emerald-400 text-[11px] font-medium">
                <Star className="h-2.5 w-2.5" /> Default
              </span>
            )}
          </div>
          <div className="mt-2 flex items-center justify-between text-xs text-zinc-400 font-mono">
            <span>{p.defaultModel}</span>
            <span>{p.providerType}</span>
          </div>
          {p.apiKeyMask && <div className="mt-1 text-xs font-mono text-zinc-500">Key: {p.apiKeyMask}</div>}
        </div>
      ))}
      detail={
        <div className="rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#26282E] pb-4">
            <h2 className="text-base font-semibold text-zinc-100">{selectedId ? form.name : "Add AI model"}</h2>
            <div className="flex flex-wrap gap-1.5">
              {PRESETS.map((pr) => (
                <button
                  key={pr.label}
                  type="button"
                  onClick={() => setForm((f) => ({ ...f, name: f.name || pr.label, providerType: pr.providerType, baseUrl: pr.baseUrl, defaultModel: pr.defaultModel }))}
                  className="px-2.5 py-1 rounded-md border border-[#26282E] bg-[#141518] hover:bg-[#22242A] text-xs text-zinc-300 cursor-pointer"
                >
                  {pr.label}
                </button>
              ))}
            </div>
          </div>

          <form onSubmit={handleSave} className="space-y-4">
            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              <Field label="Profile name">
                <TextInput required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder="My OpenAI / Ollama" />
              </Field>
              <Field label="Provider">
                <SelectInput value={form.providerType} onChange={(e) => setForm({ ...form, providerType: e.target.value as LlmProviderType })}>
                  <option value="OpenAI">OpenAI</option>
                  <option value="OpenAICompatible">OpenAI-Compatible (OpenRouter, Ollama, Groq)</option>
                  <option value="AzureOpenAI">Azure OpenAI</option>
                </SelectInput>
              </Field>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              <Field label="Model name">
                <TextInput mono required value={form.defaultModel} onChange={(e) => setForm({ ...form, defaultModel: e.target.value })} placeholder="gpt-4o-mini" />
              </Field>
              <Field label="Base URL" hint={form.providerType === "OpenAI" ? "(optional)" : undefined}>
                <TextInput
                  mono
                  value={form.baseUrl ?? ""}
                  onChange={(e) => setForm({ ...form, baseUrl: e.target.value })}
                  required={form.providerType !== "OpenAI"}
                  placeholder={form.providerType === "AzureOpenAI" ? "https://your-resource.openai.azure.com" : "https://api.openai.com/v1"}
                />
              </Field>
            </div>

            <Field
              label="API Key"
              hint={selected?.hasApiKey ? `(stored: ${selected.apiKeyMask} — leave blank to keep)` : undefined}
              right={
                selected?.hasApiKey && (
                  <label className="flex items-center gap-1.5 text-xs text-zinc-400 cursor-pointer">
                    <input type="checkbox" checked={form.clearApiKey} onChange={(e) => setForm({ ...form, clearApiKey: e.target.checked })} />
                    Clear key
                  </label>
                )
              }
            >
              <TextInput
                mono
                type="password"
                value={form.apiKey ?? ""}
                onChange={(e) => setForm({ ...form, apiKey: e.target.value })}
                placeholder={form.providerType === "OpenAICompatible" ? "Optional for local Ollama" : "sk-..."}
              />
            </Field>

            <label className="flex items-center gap-2 text-sm text-zinc-300 cursor-pointer">
              <input type="checkbox" checked={form.isDefault} onChange={(e) => setForm({ ...form, isDefault: e.target.checked })} />
              Use as default model for workflows
            </label>

            <Banner kind="success" message={savedMsg} />

            <div className="flex flex-wrap items-center justify-between gap-3 pt-2 border-t border-[#26282E]">
              <div className="flex items-center gap-2">
                {selectedId && (
                  <>
                    <Btn type="button" disabled={testingId === selectedId} onClick={() => handleTest(selectedId)}>
                      {testingId === selectedId ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <PlugZap className="h-3.5 w-3.5 text-indigo-300" />}
                      Test Connection
                    </Btn>
                    <Btn type="button" variant="danger" onClick={() => handleDelete(selectedId)}>
                      <Trash2 className="h-3.5 w-3.5" /> Delete
                    </Btn>
                  </>
                )}
              </div>
              <Btn type="submit" variant="primary" disabled={saving}>
                {saving ? "Saving..." : selectedId ? "Save changes" : "Add model"}
              </Btn>
            </div>
          </form>

          {testResult && (
            <div className={`rounded-xl border p-4 text-sm ${testResult.success ? "border-emerald-500/30 bg-emerald-500/10 text-emerald-200" : "border-rose-500/30 bg-rose-500/10 text-rose-200"}`}>
              <div className="flex items-center gap-2 font-medium">
                {testResult.success ? <CheckCircle2 className="h-4 w-4 text-emerald-400" /> : <AlertCircle className="h-4 w-4 text-rose-400" />}
                {testResult.success ? `Connected in ${testResult.latencyMs} ms (${testResult.modelResponded})` : `Connection failed (${testResult.latencyMs} ms)`}
              </div>
              {testResult.preview && <div className="mt-1 text-xs font-mono text-emerald-300/90">Response: {testResult.preview}</div>}
              {testResult.error && <div className="mt-1 text-xs font-mono text-rose-300">{testResult.error}</div>}
            </div>
          )}
        </div>
      }
    />
  );
}
