"use client";

import { useEffect, useMemo, useState } from "react";
import { Wrench, Plus, Trash2, Play, Loader2, CheckCircle2, AlertCircle, Code2 } from "lucide-react";
import { api } from "@/lib/api";
import { AuthConfigEditor } from "@/components/auth-config-editor";
import { Banner, Btn, CollapsibleSection, Field, KeyValueEditor, MasterDetailLayout, SelectInput, TextArea, TextInput } from "@/components/ui";
import type { HttpToolDto, HttpToolExecutionResult, HttpToolMethod, ParameterValueType, UpsertHttpToolRequest } from "@/lib/types";

const METHOD_COLORS: Record<HttpToolMethod, string> = {
  GET: "bg-emerald-500/12 text-emerald-400 border-emerald-500/25",
  POST: "bg-indigo-500/12 text-indigo-300 border-indigo-400/30",
  PUT: "bg-amber-500/12 text-amber-300 border-amber-500/25",
  PATCH: "bg-indigo-500/12 text-indigo-300 border-indigo-400/30",
  DELETE: "bg-rose-500/12 text-rose-300 border-rose-500/25",
};

const emptyForm = (): UpsertHttpToolRequest => ({
  name: "",
  displayName: "",
  description: "",
  method: "GET",
  urlTemplate: "https://",
  parameters: [],
  queryParams: [],
  headers: [],
  bodyTemplate: "",
  authType: "None",
  authConfig: {},
  clearAuthSecret: false,
  timeoutSeconds: 30,
  maxResponseBytes: 131072,
});

export default function HttpToolsPage() {
  const [tools, setTools] = useState<HttpToolDto[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [form, setForm] = useState<UpsertHttpToolRequest>(emptyForm);
  const [testArgs, setTestArgs] = useState<Record<string, string>>({});
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [testing, setTesting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [savedMsg, setSavedMsg] = useState<string | null>(null);
  const [testResult, setTestResult] = useState<HttpToolExecutionResult | null>(null);

  const selectTool = (t: HttpToolDto | null) => {
    setSelectedId(t?.id ?? null);
    setForm(
      t
        ? {
            name: t.name,
            displayName: t.displayName,
            description: t.description,
            method: t.method,
            urlTemplate: t.urlTemplate,
            parameters: t.parameters,
            queryParams: t.queryParams,
            headers: t.headers,
            bodyTemplate: t.bodyTemplate ?? "",
            authType: t.authType,
            authConfig: {},
            clearAuthSecret: false,
            timeoutSeconds: t.timeoutSeconds,
            maxResponseBytes: t.maxResponseBytes,
          }
        : emptyForm()
    );
    const args: Record<string, string> = {};
    t?.parameters.forEach((p) => { args[p.name] = p.defaultValue ?? (p.name === "country_code" ? "BR" : ""); });
    setTestArgs(args);
    setTestResult(null);
    setSavedMsg(null);
    setError(null);
  };

  const load = async (selectId?: string | null) => {
    try {
      setLoading(true);
      const list = await api.listHttpTools();
      setTools(list);
      const target = selectId !== undefined ? list.find((t) => t.id === selectId) ?? null : list[0] ?? null;
      selectTool(target);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load API tools.");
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
      const payload = { ...form, displayName: form.displayName || form.name, bodyTemplate: form.bodyTemplate?.trim() || null };
      const saved = selectedId ? await api.updateHttpTool(selectedId, payload) : await api.createHttpTool(payload);
      setSavedMsg("API Tool saved.");
      await load(saved.id);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to save API tool.");
    } finally {
      setSaving(false);
    }
  };

  const handleTest = async () => {
    try {
      setTesting(true);
      setError(null);
      setTestResult(null);
      const parsed: Record<string, unknown> = {};
      for (const p of form.parameters) {
        const raw = testArgs[p.name];
        if (!raw) continue;
        parsed[p.name] = p.type === "Integer" ? parseInt(raw, 10) : p.type === "Number" ? parseFloat(raw) : p.type === "Boolean" ? raw === "true" : raw;
      }

      const auth = form.authConfig ?? {};
      const hasNewSecrets = Boolean(auth.bearerToken || auth.apiKeyValue || auth.password || auth.customHeaders?.length);
      const payload = { ...form, displayName: form.displayName || form.name, bodyTemplate: form.bodyTemplate?.trim() || null };
      setTestResult(selectedId && !hasNewSecrets ? await api.testSavedHttpTool(selectedId, parsed) : await api.testInlineHttpTool(payload, parsed));
    } catch (e) {
      setError(e instanceof Error ? e.message : "Tool test failed.");
    } finally {
      setTesting(false);
    }
  };

  const handleDelete = async (id: string) => {
    if (!confirm("Delete this API tool?")) return;
    try {
      await api.deleteHttpTool(id);
      await load(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Delete failed.");
    }
  };

  const schemaPreview = useMemo(() => {
    const props: Record<string, unknown> = {};
    const required: string[] = [];
    for (const p of form.parameters) {
      if (!p.name) continue;
      props[p.name] = { type: p.type.toLowerCase(), description: p.description, ...(p.enumValues.length ? { enum: p.enumValues } : {}) };
      if (p.required) required.push(p.name);
    }
    return JSON.stringify({ type: "object", properties: props, required }, null, 2);
  }, [form.parameters]);

  const selected = tools.find((t) => t.id === selectedId) ?? null;

  return (
    <MasterDetailLayout
      title="API Tools"
      subtitle="Connect any REST endpoint so your agents can fetch data or trigger actions."
      error={error}
      loading={loading}
      hasItems={tools.length > 0}
      emptyText="No API tools registered yet."
      actions={
        <Btn variant="primary" onClick={() => selectTool(null)}>
          <Plus className="h-4 w-4" /> New API Tool
        </Btn>
      }
      list={tools.map((t) => (
        <div
          key={t.id}
          onClick={() => selectTool(t)}
          className={`p-4 rounded-xl border cursor-pointer transition-all ${
            selectedId === t.id ? "border-indigo-400 bg-indigo-500/10" : "border-[#26282E] bg-[#18191D] hover:border-[#363944]"
          }`}
        >
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 min-w-0">
              <Wrench className="h-3.5 w-3.5 text-zinc-400 shrink-0" />
              <span className="text-sm font-medium text-zinc-100 truncate">{t.displayName || t.name}</span>
            </div>
            <span className={`px-2 py-0.5 rounded-full border text-[11px] font-mono ${METHOD_COLORS[t.method]}`}>{t.method}</span>
          </div>
          <p className="mt-1.5 text-xs text-zinc-400 line-clamp-2">{t.description}</p>
          <div className="mt-2 text-xs font-mono text-zinc-500 truncate">{t.urlTemplate}</div>
        </div>
      ))}
      detail={
        <>
          <form onSubmit={handleSave} className="rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-5">
            <div className="flex items-center justify-between border-b border-[#26282E] pb-3">
              <h2 className="text-base font-semibold text-zinc-100">{selectedId ? (form.displayName || form.name) : "Create API tool"}</h2>
              {selectedId && (
                <Btn type="button" variant="danger" onClick={() => handleDelete(selectedId)}>
                  <Trash2 className="h-3.5 w-3.5" /> Delete
                </Btn>
              )}
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              <Field label="Tool name">
                <TextInput value={form.displayName} onChange={(e) => setForm({ ...form, displayName: e.target.value })} placeholder="Lookup Country Info" />
              </Field>
              <Field label="Function ID" hint="(for AI calls)">
                <TextInput mono required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder="lookup_country_info" pattern="^[a-zA-Z_][a-zA-Z0-9_-]{0,63}$" />
              </Field>
            </div>

            <Field label="When should an agent use this tool?">
              <TextArea required rows={2} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} placeholder="Fetches current status for an order ID." />
            </Field>

            <div className="grid grid-cols-12 gap-3">
              <Field label="Method" className="col-span-3">
                <SelectInput mono value={form.method} onChange={(e) => setForm({ ...form, method: e.target.value as HttpToolMethod })}>
                  {(["GET", "POST", "PUT", "PATCH", "DELETE"] as HttpToolMethod[]).map((m) => <option key={m} value={m}>{m}</option>)}
                </SelectInput>
              </Field>
              <Field label="Endpoint URL" hint="(use {{param}})" className="col-span-9">
                <TextInput mono required value={form.urlTemplate} onChange={(e) => setForm({ ...form, urlTemplate: e.target.value })} placeholder="https://api.example.com/v1/orders/{{orderId}}" />
              </Field>
            </div>

            <div className="rounded-xl border border-[#26282E] bg-[#141518] p-4 space-y-3">
              <div className="flex items-center justify-between">
                <span className="text-xs font-semibold text-zinc-200">Inputs the AI fills in ({form.parameters.length})</span>
                <button
                  type="button"
                  onClick={() => setForm({ ...form, parameters: [...form.parameters, { name: "", type: "String", description: "", required: true, defaultValue: "", enumValues: [] }] })}
                  className="inline-flex items-center gap-1 text-xs text-indigo-300 hover:text-indigo-200 cursor-pointer"
                >
                  <Plus className="h-3.5 w-3.5" /> Add input
                </button>
              </div>

              {form.parameters.map((p, idx) => (
                <div key={idx} className="grid grid-cols-12 gap-2 items-start p-2.5 rounded-lg border border-[#26282E] bg-[#18191D]">
                  <input
                    placeholder="paramName"
                    value={p.name}
                    onChange={(e) => { const next = [...form.parameters]; next[idx] = { ...p, name: e.target.value }; setForm({ ...form, parameters: next }); }}
                    className="col-span-3 rounded border border-[#26282E] bg-[#111214] px-2.5 py-1.5 text-xs font-mono text-zinc-100 focus:border-indigo-400 focus:outline-none"
                  />
                  <select
                    value={p.type}
                    onChange={(e) => { const next = [...form.parameters]; next[idx] = { ...p, type: e.target.value as ParameterValueType }; setForm({ ...form, parameters: next }); }}
                    className="col-span-2 rounded border border-[#26282E] bg-[#111214] px-2 py-1.5 text-xs text-zinc-100 focus:border-indigo-400 focus:outline-none"
                  >
                    <option value="String">string</option>
                    <option value="Integer">integer</option>
                    <option value="Number">number</option>
                    <option value="Boolean">boolean</option>
                  </select>
                  <input
                    placeholder="What is this value?"
                    value={p.description}
                    onChange={(e) => { const next = [...form.parameters]; next[idx] = { ...p, description: e.target.value }; setForm({ ...form, parameters: next }); }}
                    className="col-span-4 rounded border border-[#26282E] bg-[#111214] px-2.5 py-1.5 text-xs text-zinc-100 focus:border-indigo-400 focus:outline-none"
                  />
                  <label className="col-span-2 flex items-center gap-1.5 text-xs text-zinc-300 py-1.5 justify-center cursor-pointer">
                    <input type="checkbox" checked={p.required} onChange={(e) => { const next = [...form.parameters]; next[idx] = { ...p, required: e.target.checked }; setForm({ ...form, parameters: next }); }} />
                    Req
                  </label>
                  <button type="button" onClick={() => setForm({ ...form, parameters: form.parameters.filter((_, i) => i !== idx) })} className="col-span-1 p-1.5 text-zinc-500 hover:text-rose-400 cursor-pointer">
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              ))}
            </div>

            <CollapsibleSection title="Authentication, headers & limits" subtitle="Query params, HTTP headers, secrets, timeouts, JSON Schema">
              <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                <KeyValueEditor title="Query Params" entries={form.queryParams} onChange={(queryParams) => setForm({ ...form, queryParams })} valPlaceholder="Value / {{param}}" />
                <KeyValueEditor title="Static / Template Headers" entries={form.headers} onChange={(headers) => setForm({ ...form, headers })} valPlaceholder="Value / {{param}}" />
              </div>

              {(form.method === "POST" || form.method === "PUT" || form.method === "PATCH") && (
                <Field label="JSON Body Template">
                  <TextArea mono rows={4} value={form.bodyTemplate ?? ""} onChange={(e) => setForm({ ...form, bodyTemplate: e.target.value })} placeholder={'{\n  "customerId": "{{customerId}}"\n}'} />
                </Field>
              )}

              <AuthConfigEditor
                authType={form.authType}
                onAuthTypeChange={(authType) => setForm({ ...form, authType })}
                authConfig={form.authConfig ?? {}}
                onAuthConfigChange={(authConfig) => setForm({ ...form, authConfig })}
                hasExistingSecret={selected?.hasAuthSecret}
                existingMask={selected?.authMask}
                clearSecret={form.clearAuthSecret}
                onClearSecretChange={(clearAuthSecret) => setForm({ ...form, clearAuthSecret })}
              />

              <div className="grid grid-cols-2 gap-4">
                <Field label="Timeout (seconds)">
                  <TextInput mono type="number" min={1} max={120} value={form.timeoutSeconds} onChange={(e) => setForm({ ...form, timeoutSeconds: Number(e.target.value) })} />
                </Field>
                <Field label="Max Response Bytes">
                  <TextInput mono type="number" min={1024} max={1048576} value={form.maxResponseBytes} onChange={(e) => setForm({ ...form, maxResponseBytes: Number(e.target.value) })} />
                </Field>
              </div>

              <details className="text-xs text-zinc-400">
                <summary className="cursor-pointer inline-flex items-center gap-1.5 hover:text-zinc-200">
                  <Code2 className="h-3.5 w-3.5 text-indigo-400" /> View Generated JSON Schema
                </summary>
                <pre className="mt-2 p-3 rounded-lg bg-[#111214] border border-[#26282E] font-mono text-xs text-zinc-300 overflow-x-auto">{schemaPreview}</pre>
              </details>
            </CollapsibleSection>

            <Banner kind="success" message={savedMsg} />

            <div className="flex justify-end pt-2 border-t border-[#26282E]">
              <Btn type="submit" variant="primary" disabled={saving}>{saving ? "Saving..." : selectedId ? "Save changes" : "Save tool"}</Btn>
            </div>
          </form>

          <div className="rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-4">
            <div className="flex items-center justify-between">
              <div>
                <h3 className="text-sm font-semibold text-zinc-100">Test API tool</h3>
                <p className="text-xs text-zinc-400">Run a live request with sample inputs.</p>
              </div>
              <Btn type="button" variant="primary" disabled={testing || !form.urlTemplate} onClick={handleTest}>
                {testing ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Play className="h-3.5 w-3.5" />} Run Test
              </Btn>
            </div>

            {form.parameters.length > 0 && (
              <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                {form.parameters.map((p) => (
                  <Field key={p.name} label={`${p.name} (${p.type})`}>
                    <TextInput mono value={testArgs[p.name] ?? ""} onChange={(e) => setTestArgs({ ...testArgs, [p.name]: e.target.value })} placeholder={p.description} />
                  </Field>
                ))}
              </div>
            )}

            {testResult && (
              <div className="rounded-xl border border-[#26282E] bg-[#111214] p-4 space-y-2">
                <div className="flex items-center justify-between text-xs font-mono">
                  <span className={`inline-flex items-center gap-1.5 ${testResult.success ? "text-emerald-400" : "text-rose-400"}`}>
                    {testResult.success ? <CheckCircle2 className="h-3.5 w-3.5" /> : <AlertCircle className="h-3.5 w-3.5" />}
                    {testResult.statusCode ? `HTTP ${testResult.statusCode}` : "Failed"}
                    {testResult.error ? ` — ${testResult.error}` : ""}
                  </span>
                  <span className="text-zinc-500">{testResult.durationMs} ms</span>
                </div>
                {testResult.body && (
                  <pre className="p-3 rounded-lg bg-[#141518] border border-[#26282E] text-xs font-mono text-zinc-300 overflow-x-auto max-h-72">
                    {(() => {
                      try { return JSON.stringify(JSON.parse(testResult.body), null, 2); }
                      catch { return testResult.body; }
                    })()}
                  </pre>
                )}
              </div>
            )}
          </div>
        </>
      }
    />
  );
}
