"use client";

import { useEffect, useState } from "react";
import { Plug, Plus, Trash2, RefreshCw, Loader2, ChevronDown, ChevronRight } from "lucide-react";
import { api } from "@/lib/api";
import { AuthConfigEditor } from "@/components/auth-config-editor";
import { Banner, Btn, Field, MasterDetailLayout, TextInput } from "@/components/ui";
import type { McpServerDto, UpsertMcpServerRequest } from "@/lib/types";

const emptyForm = (): UpsertMcpServerRequest => ({
  name: "",
  slug: "",
  description: "",
  endpointUrl: "",
  authType: "None",
  authConfig: {},
  clearAuthSecret: false,
  discoveredTools: [],
});

export default function McpServersPage() {
  const [servers, setServers] = useState<McpServerDto[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [form, setForm] = useState<UpsertMcpServerRequest>(emptyForm);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [discovering, setDiscovering] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [statusMsg, setStatusMsg] = useState<string | null>(null);
  const [expandedTool, setExpandedTool] = useState<string | null>(null);

  const selectServer = (s: McpServerDto | null) => {
    setSelectedId(s?.id ?? null);
    setForm(
      s
        ? {
            name: s.name,
            slug: s.slug,
            description: s.description,
            endpointUrl: s.endpointUrl,
            authType: s.authType,
            authConfig: {},
            clearAuthSecret: false,
            discoveredTools: s.discoveredTools,
          }
        : emptyForm()
    );
    setStatusMsg(null);
    setError(null);
  };

  const load = async (selectId?: string | null) => {
    try {
      setLoading(true);
      const list = await api.listMcpServers();
      setServers(list);
      const target = selectId !== undefined ? list.find((s) => s.id === selectId) ?? null : list[0] ?? null;
      selectServer(target);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load MCP servers.");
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
      setStatusMsg(null);
      const saved = selectedId ? await api.updateMcpServer(selectedId, form) : await api.createMcpServer(form);
      setStatusMsg("MCP server saved.");
      await load(saved.id);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to save MCP server.");
    } finally {
      setSaving(false);
    }
  };

  const handleDiscover = async () => {
    try {
      setDiscovering(true);
      setError(null);
      setStatusMsg(null);
      const res = await api.discoverMcpInline({
        endpointUrl: form.endpointUrl,
        authType: form.authType,
        authConfig: form.authConfig,
        existingServerId: selectedId,
      });
      if (!res.success) throw new Error(res.error ?? "Discovery failed.");

      const disabled = new Set((form.discoveredTools ?? []).filter((t) => !t.enabled).map((t) => t.name));
      const merged = res.tools.map((t) => ({ ...t, enabled: !disabled.has(t.name) }));
      setForm((f) => ({ ...f, discoveredTools: merged }));
      setStatusMsg(`Discovered ${merged.length} tool(s). Save to persist.`);
    } catch (e) {
      setError(e instanceof Error ? e.message : "MCP discovery failed.");
    } finally {
      setDiscovering(false);
    }
  };

  const handleDelete = async (id: string) => {
    if (!confirm("Delete this MCP server?")) return;
    try {
      await api.deleteMcpServer(id);
      await load(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Delete failed.");
    }
  };

  const selected = servers.find((s) => s.id === selectedId) ?? null;
  const tools = form.discoveredTools ?? [];

  return (
    <MasterDetailLayout
      title="MCP Servers"
      subtitle="Connect remote MCP tool servers and enable their tools for your agents."
      error={error}
      loading={loading}
      hasItems={servers.length > 0}
      emptyText="No MCP servers registered yet."
      actions={
        <Btn variant="primary" onClick={() => selectServer(null)}>
          <Plus className="h-4 w-4" /> New MCP Server
        </Btn>
      }
      list={servers.map((s) => (
        <div
          key={s.id}
          onClick={() => selectServer(s)}
          className={`p-4 rounded-xl border cursor-pointer transition-all ${
            selectedId === s.id ? "border-indigo-400 bg-indigo-500/10" : "border-[#26282E] bg-[#18191D] hover:border-[#363944]"
          }`}
        >
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Plug className="h-4 w-4 text-zinc-400" />
              <span className="font-medium text-sm text-zinc-100">{s.name}</span>
            </div>
            <span className="text-xs text-zinc-400">
              {s.discoveredTools.filter((t) => t.enabled).length}/{s.discoveredTools.length} tools
            </span>
          </div>
          <div className="mt-1.5 text-xs font-mono text-zinc-500 truncate">{s.endpointUrl}</div>
        </div>
      ))}
      detail={
        <div className="rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-5">
          <form onSubmit={handleSave} className="space-y-4">
            <div className="flex items-center justify-between border-b border-[#26282E] pb-3">
              <h2 className="text-base font-semibold text-zinc-100">{selectedId ? form.name : "Connect MCP server"}</h2>
              {selectedId && (
                <Btn type="button" variant="danger" onClick={() => handleDelete(selectedId)}>
                  <Trash2 className="h-3.5 w-3.5" /> Delete
                </Btn>
              )}
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              <Field label="Server name">
                <TextInput
                  required
                  value={form.name}
                  onChange={(e) => {
                    const name = e.target.value;
                    setForm((f) => ({
                      ...f,
                      name,
                      slug: selectedId ? f.slug : name.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "").slice(0, 48),
                    }));
                  }}
                  placeholder="GitHub / Notion MCP"
                />
              </Field>
              <Field label="Slug">
                <TextInput
                  mono
                  required
                  value={form.slug}
                  onChange={(e) => setForm({ ...form, slug: e.target.value.toLowerCase() })}
                  pattern="^[a-z0-9][a-z0-9_-]{0,48}$"
                  placeholder="custom-mcp"
                />
              </Field>
            </div>

            <Field label="Endpoint URL">
              <div className="flex gap-2">
                <TextInput
                  mono
                  required
                  type="url"
                  value={form.endpointUrl}
                  onChange={(e) => setForm({ ...form, endpointUrl: e.target.value })}
                  placeholder="https://mcp.example.com/mcp"
                />
                <Btn type="button" variant="subtle" disabled={discovering || !form.endpointUrl} onClick={handleDiscover} className="shrink-0">
                  {discovering ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <RefreshCw className="h-3.5 w-3.5" />}
                  Discover Tools
                </Btn>
              </div>
            </Field>

            <Field label="Description">
              <TextInput value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} placeholder="Tools exposed by this MCP server..." />
            </Field>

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

            <Banner kind="success" message={statusMsg} />

            <div className="space-y-2.5 pt-2">
              <span className="text-xs font-semibold text-zinc-200">Discovered tools ({tools.length})</span>
              {tools.length === 0 ? (
                <div className="rounded-xl border border-dashed border-[#26282E] p-5 text-center text-xs text-zinc-500">
                  Click <span className="text-indigo-300">Discover Tools</span> to fetch available tools.
                </div>
              ) : (
                <div className="space-y-2 max-h-80 overflow-y-auto pr-1">
                  {tools.map((tool, idx) => {
                    const isExpanded = expandedTool === tool.name;
                    return (
                      <div key={tool.name} className="rounded-xl border border-[#26282E] bg-[#141518] p-3">
                        <div className="flex items-center justify-between gap-2">
                          <button
                            type="button"
                            onClick={() => setExpandedTool(isExpanded ? null : tool.name)}
                            className="flex items-center gap-2 text-left flex-1 min-w-0 cursor-pointer"
                          >
                            {isExpanded ? <ChevronDown className="h-3.5 w-3.5 text-zinc-500 shrink-0" /> : <ChevronRight className="h-3.5 w-3.5 text-zinc-500 shrink-0" />}
                            <span className="font-mono text-xs font-semibold text-zinc-100 truncate">{tool.name}</span>
                            <span className="text-xs text-zinc-400 truncate">{tool.description}</span>
                          </button>
                          <label className="flex items-center gap-1.5 text-xs text-zinc-300 shrink-0 cursor-pointer">
                            <input
                              type="checkbox"
                              checked={tool.enabled}
                              onChange={(e) => {
                                const next = [...tools];
                                next[idx] = { ...tool, enabled: e.target.checked };
                                setForm({ ...form, discoveredTools: next });
                              }}
                            />
                            Enabled
                          </label>
                        </div>
                        {isExpanded && (
                          <pre className="mt-2.5 p-2.5 rounded-lg bg-[#111214] border border-[#26282E] text-xs font-mono text-zinc-300 overflow-x-auto">
                            {(() => {
                              try { return JSON.stringify(JSON.parse(tool.inputSchemaJson), null, 2); }
                              catch { return tool.inputSchemaJson; }
                            })()}
                          </pre>
                        )}
                      </div>
                    );
                  })}
                </div>
              )}
            </div>

            <div className="flex justify-end pt-3 border-t border-[#26282E]">
              <Btn type="submit" variant="primary" disabled={saving}>
                {saving ? "Saving..." : selectedId ? "Save changes" : "Save MCP server"}
              </Btn>
            </div>
          </form>
        </div>
      }
    />
  );
}
