"use client";

import { useEffect, useState } from "react";
import { Radio, Plus, Trash2, Copy, Check, Play, Loader2, MessageSquare, Webhook, CheckCircle2, AlertCircle } from "lucide-react";
import { api, API_BASE_URL } from "@/lib/api";
import { AuthConfigEditor } from "@/components/auth-config-editor";
import { Banner, Btn, CollapsibleSection, Field, KeyValueEditor, MasterDetailLayout, SelectInput, TextArea, TextInput } from "@/components/ui";
import type { ChannelDto, ChannelType, HttpToolMethod, UpsertChannelRequest, WebhookHandleResult, WorkflowSummaryDto } from "@/lib/types";

const SAMPLE_CHATWOOT = JSON.stringify(
  {
    event: "message_created",
    id: 9001,
    content: "Hi! My API returns 401 and my country is Brazil.",
    message_type: "incoming",
    private: false,
    sender: { id: 42, name: "Alice Johnson", email: "alice@example.com", type: "contact" },
    account: { id: 1 },
    inbox: { id: 3 },
    conversation: { id: 105, status: "pending" },
  },
  null,
  2
);

const SAMPLE_GENERIC = JSON.stringify(
  {
    event: "message.received",
    id: "msg-7741",
    conversationId: "wa-5511999990000",
    senderName: "Bob",
    text: "What is 25 * 4 + 12?",
  },
  null,
  2
);

const emptyForm = (type: ChannelType, workflowId: string): UpsertChannelRequest => ({
  name: type === "Chatwoot" ? "Chatwoot Agent Bot" : "Custom Channel Webhook",
  slug: type === "Chatwoot" ? "chatwoot-bot" : "custom-webhook",
  description: "",
  channelType: type,
  workflowId,
  useWorkingDraft: true,
  enabled: true,
  asyncProcessing: true,
  inboundSecret: "",
  clearInboundSecret: false,
  authType: type === "Chatwoot" ? "ApiKeyHeader" : "Bearer",
  authConfig: type === "Chatwoot" ? { apiKeyName: "api_access_token", apiKeyValue: "" } : {},
  clearAuthSecret: false,
  chatwootConfig: { baseUrl: "https://app.chatwoot.com", accountId: null, ignoreNonIncoming: true, onlyWhenStatuses: ["pending"], sendPrivateNoteOnError: true },
  genericConfig: {
    messagePath: "text",
    sessionIdPath: "conversationId",
    messageIdPath: "id",
    eventFilterPath: "event",
    eventFilterValue: "message.received",
    contextMappings: [{ key: "customerName", value: "senderName" }],
    replyUrlTemplate: "",
    replyMethod: "POST",
    replyHeaders: [],
    replyBodyTemplate: '{\n  "conversationId": "{{rawSessionId}}",\n  "message": "{{reply}}"\n}',
  },
});

export default function ChannelsPage() {
  const [channels, setChannels] = useState<ChannelDto[]>([]);
  const [workflows, setWorkflows] = useState<WorkflowSummaryDto[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [form, setForm] = useState<UpsertChannelRequest>(() => emptyForm("Chatwoot", ""));
  const [simPayload, setSimPayload] = useState(SAMPLE_CHATWOOT);
  const [sendRealReply, setSendRealReply] = useState(false);
  const [simResult, setSimResult] = useState<WebhookHandleResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [simulating, setSimulating] = useState(false);
  const [copiedUrl, setCopiedUrl] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [savedMsg, setSavedMsg] = useState<string | null>(null);

  const selectChannel = (c: ChannelDto | null, presetType: ChannelType = "Chatwoot", fallbackWfId = workflows[0]?.id ?? "") => {
    setSelectedId(c?.id ?? null);
    setForm(
      c
        ? {
            name: c.name,
            slug: c.slug,
            description: c.description,
            channelType: c.channelType,
            workflowId: c.workflowId,
            useWorkingDraft: c.useWorkingDraft,
            enabled: c.enabled,
            asyncProcessing: c.asyncProcessing,
            inboundSecret: "",
            clearInboundSecret: false,
            authType: c.authType,
            authConfig: c.channelType === "Chatwoot" && c.authType === "ApiKeyHeader" ? { apiKeyName: "api_access_token", apiKeyValue: "" } : {},
            clearAuthSecret: false,
            chatwootConfig: c.chatwootConfig,
            genericConfig: c.genericConfig,
          }
        : emptyForm(presetType, fallbackWfId)
    );
    setSimPayload((c?.channelType ?? presetType) === "Chatwoot" ? SAMPLE_CHATWOOT : SAMPLE_GENERIC);
    setSimResult(null);
    setSavedMsg(null);
    setError(null);
  };

  const load = async (selectId?: string | null) => {
    try {
      setLoading(true);
      const [chList, wfList] = await Promise.all([api.listChannels(), api.listWorkflows()]);
      setChannels(chList);
      setWorkflows(wfList);
      const target = selectId !== undefined ? chList.find((c) => c.id === selectId) ?? null : chList[0] ?? null;
      selectChannel(target, "Chatwoot", wfList[0]?.id ?? "");
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load channels.");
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
      const payload = { ...form, inboundSecret: form.inboundSecret?.trim() || null };
      const saved = selectedId ? await api.updateChannel(selectedId, payload) : await api.createChannel(payload);
      setSavedMsg("Channel saved.");
      await load(saved.id);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to save channel.");
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (id: string) => {
    if (!confirm("Delete this channel connection?")) return;
    try {
      await api.deleteChannel(id);
      await load(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Delete failed.");
    }
  };

  const handleSimulate = async () => {
    if (!selectedId) {
      setError("Save the channel first before running the webhook simulator.");
      return;
    }
    try {
      setSimulating(true);
      setError(null);
      setSimResult(await api.simulateChannel(selectedId, simPayload, sendRealReply));
    } catch (e) {
      setError(e instanceof Error ? e.message : "Simulation failed.");
    } finally {
      setSimulating(false);
    }
  };

  const selected = channels.find((c) => c.id === selectedId) ?? null;
  const webhookUrl = `${API_BASE_URL}/api/v1/channels/${form.slug || "your-slug"}/webhook`;
  const cw = form.chatwootConfig!;
  const gen = form.genericConfig!;

  return (
    <MasterDetailLayout
      title="Channels"
      subtitle="Connect workflows to Chatwoot or custom chat webhooks."
      error={error}
      loading={loading}
      hasItems={channels.length > 0}
      emptyText="No channels connected yet. Use a preset above to connect Chatwoot or a webhook."
      actions={
        <>
          <Btn variant="primary" onClick={() => selectChannel(null, "Chatwoot")}>
            <Plus className="h-4 w-4" /> Chatwoot
          </Btn>
          <Btn onClick={() => selectChannel(null, "GenericWebhook")}>
            <Plus className="h-4 w-4" /> Webhook
          </Btn>
        </>
      }
      list={channels.map((c) => (
        <div
          key={c.id}
          onClick={() => selectChannel(c)}
          className={`p-4 rounded-xl border cursor-pointer transition-all ${
            selectedId === c.id ? "border-indigo-400 bg-indigo-500/10" : "border-[#26282E] bg-[#18191D] hover:border-[#363944]"
          }`}
        >
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 min-w-0">
              <Radio className="h-4 w-4 text-zinc-400 shrink-0" />
              <span className="font-medium text-sm text-zinc-100 truncate">{c.name}</span>
            </div>
            <span className="px-2 py-0.5 rounded-full bg-[#22242A] text-zinc-300 text-[11px] font-medium">
              {c.channelType === "Chatwoot" ? "Chatwoot" : "Webhook"}
            </span>
          </div>
          <div className="mt-1.5 flex items-center justify-between text-xs text-zinc-500">
            <span className="font-mono">/{c.slug}</span>
            <span className={c.enabled ? "text-emerald-400 font-medium" : "text-zinc-500"}>
              {c.enabled ? "Active" : "Paused"}
            </span>
          </div>
        </div>
      ))}
      detail={
        <>
          <form onSubmit={handleSave} className="rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-5">
            <div className="flex items-center justify-between border-b border-[#26282E] pb-3">
              <div className="flex items-center gap-2">
                {form.channelType === "Chatwoot" ? <MessageSquare className="h-4 w-4 text-indigo-400" /> : <Webhook className="h-4 w-4 text-indigo-400" />}
                <h2 className="text-base font-semibold text-zinc-100">{selectedId ? form.name : "Connect channel"}</h2>
              </div>
              {selectedId && (
                <Btn type="button" variant="danger" onClick={() => handleDelete(selectedId)}>
                  <Trash2 className="h-3.5 w-3.5" /> Delete
                </Btn>
              )}
            </div>

            <div className="rounded-xl border border-indigo-400/35 bg-indigo-500/8 p-3.5 space-y-1.5">
              <div className="text-xs font-medium text-indigo-200">
                Step 1 · Paste this Webhook URL into {form.channelType === "Chatwoot" ? "Chatwoot Agent Bot" : "your platform"}
              </div>
              <div className="flex items-center justify-between gap-2 bg-[#111214] rounded-lg px-3 py-2 border border-[#26282E]">
                <code className="text-xs font-mono text-zinc-200 truncate">{webhookUrl}</code>
                <button
                  type="button"
                  onClick={async () => { await navigator.clipboard.writeText(webhookUrl); setCopiedUrl(true); setTimeout(() => setCopiedUrl(false), 1800); }}
                  className="text-xs font-medium text-indigo-300 hover:text-indigo-200 shrink-0 cursor-pointer inline-flex items-center gap-1"
                >
                  {copiedUrl ? <><Check className="h-3.5 w-3.5 text-emerald-400" /> Copied</> : <><Copy className="h-3.5 w-3.5" /> Copy</>}
                </button>
              </div>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              <Field label="Channel name">
                <TextInput required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
              </Field>
              <Field label="Workflow to run">
                <SelectInput required value={form.workflowId} onChange={(e) => setForm({ ...form, workflowId: e.target.value })}>
                  {workflows.map((wf) => (
                    <option key={wf.id} value={wf.id}>
                      {wf.name} {wf.liveVersionNumber ? `(Live v${wf.liveVersionNumber})` : "(Draft)"}
                    </option>
                  ))}
                </SelectInput>
              </Field>
            </div>

            {form.channelType === "Chatwoot" ? (
              <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                <Field label="Chatwoot URL" className="md:col-span-2">
                  <TextInput mono required value={cw.baseUrl} onChange={(e) => setForm({ ...form, chatwootConfig: { ...cw, baseUrl: e.target.value } })} placeholder="https://app.chatwoot.com" />
                </Field>
                <Field label="Account ID" hint="(optional)">
                  <TextInput mono type="number" value={cw.accountId ?? ""} onChange={(e) => setForm({ ...form, chatwootConfig: { ...cw, accountId: e.target.value === "" ? null : Number(e.target.value) } })} placeholder="Auto" />
                </Field>
              </div>
            ) : (
              <div className="space-y-4">
                <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
                  <Field label="Message field">
                    <TextInput mono required value={gen.messagePath} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, messagePath: e.target.value } })} placeholder="text" />
                  </Field>
                  <Field label="Session ID field">
                    <TextInput mono value={gen.sessionIdPath} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, sessionIdPath: e.target.value } })} placeholder="conversationId" />
                  </Field>
                  <Field label="Message ID field">
                    <TextInput mono value={gen.messageIdPath ?? ""} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, messageIdPath: e.target.value || null } })} placeholder="id" />
                  </Field>
                </div>
                <div className="grid grid-cols-12 gap-3">
                  <Field label="Method" className="col-span-3">
                    <SelectInput mono value={gen.replyMethod} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, replyMethod: e.target.value as HttpToolMethod } })}>
                      <option value="POST">POST</option>
                      <option value="PUT">PUT</option>
                      <option value="PATCH">PATCH</option>
                    </SelectInput>
                  </Field>
                  <Field label="Reply callback URL" className="col-span-9">
                    <TextInput mono value={gen.replyUrlTemplate ?? ""} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, replyUrlTemplate: e.target.value || null } })} placeholder="https://api.platform.com/reply" />
                  </Field>
                </div>
              </div>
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

            <CollapsibleSection title="Advanced webhook rules" subtitle="Slug, secret, status filters, async mode">
              <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                <Field label="Webhook slug">
                  <TextInput mono required value={form.slug} onChange={(e) => setForm({ ...form, slug: e.target.value.toLowerCase() })} pattern="^[a-z0-9][a-z0-9_-]{0,48}$" />
                </Field>
                <Field label="Platform type">
                  <SelectInput value={form.channelType} onChange={(e) => setForm({ ...form, channelType: e.target.value as ChannelType })}>
                    <option value="Chatwoot">Chatwoot</option>
                    <option value="GenericWebhook">Generic Webhook</option>
                  </SelectInput>
                </Field>
                <Field
                  label="Inbound secret"
                  right={selected?.hasInboundSecret && (
                    <label className="flex items-center gap-1 text-xs text-zinc-400 cursor-pointer">
                      <input type="checkbox" checked={form.clearInboundSecret} onChange={(e) => setForm({ ...form, clearInboundSecret: e.target.checked })} />
                      Clear
                    </label>
                  )}
                >
                  <TextInput mono type="password" value={form.inboundSecret ?? ""} onChange={(e) => setForm({ ...form, inboundSecret: e.target.value })} placeholder={selected?.hasInboundSecret ? "Keep stored" : "Optional"} />
                </Field>
              </div>

              <div className="flex flex-wrap gap-5 text-xs text-zinc-300">
                <label className="flex items-center gap-2 cursor-pointer">
                  <input type="checkbox" checked={form.enabled} onChange={(e) => setForm({ ...form, enabled: e.target.checked })} /> Channel enabled
                </label>
                <label className="flex items-center gap-2 cursor-pointer">
                  <input type="checkbox" checked={form.useWorkingDraft} onChange={(e) => setForm({ ...form, useWorkingDraft: e.target.checked })} /> Use working draft
                </label>
                <label className="flex items-center gap-2 cursor-pointer">
                  <input type="checkbox" checked={form.asyncProcessing} onChange={(e) => setForm({ ...form, asyncProcessing: e.target.checked })} /> Async processing (202 Accepted)
                </label>
              </div>

              {form.channelType === "Chatwoot" ? (
                <div className="grid grid-cols-1 md:grid-cols-2 gap-3 items-center">
                  <Field label="Only reply on statuses">
                    <TextInput mono value={cw.onlyWhenStatuses.join(", ")} onChange={(e) => setForm({ ...form, chatwootConfig: { ...cw, onlyWhenStatuses: e.target.value.split(",").map((s) => s.trim()).filter(Boolean) } })} placeholder="pending, open" />
                  </Field>
                  <div className="space-y-2 pt-3 text-xs text-zinc-300">
                    <label className="flex items-center gap-2 cursor-pointer">
                      <input type="checkbox" checked={cw.ignoreNonIncoming} onChange={(e) => setForm({ ...form, chatwootConfig: { ...cw, ignoreNonIncoming: e.target.checked } })} />
                      Ignore outgoing / bot / private messages
                    </label>
                    <label className="flex items-center gap-2 cursor-pointer">
                      <input type="checkbox" checked={cw.sendPrivateNoteOnError} onChange={(e) => setForm({ ...form, chatwootConfig: { ...cw, sendPrivateNoteOnError: e.target.checked } })} />
                      Post private error note on failure
                    </label>
                  </div>
                </div>
              ) : (
                <div className="space-y-3">
                  <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                    <Field label="Event filter path">
                      <TextInput mono value={gen.eventFilterPath ?? ""} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, eventFilterPath: e.target.value || null } })} placeholder="event" />
                    </Field>
                    <Field label="Expected event value">
                      <TextInput mono value={gen.eventFilterValue ?? ""} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, eventFilterValue: e.target.value || null } })} placeholder="message.received" />
                    </Field>
                  </div>
                  <KeyValueEditor
                    title="Context mappings"
                    entries={gen.contextMappings}
                    onChange={(contextMappings) => setForm({ ...form, genericConfig: { ...gen, contextMappings } })}
                    keyPlaceholder="customerName"
                    valPlaceholder="sender.name"
                  />
                  <Field label="Reply JSON body template">
                    <TextArea mono rows={3} value={gen.replyBodyTemplate ?? ""} onChange={(e) => setForm({ ...form, genericConfig: { ...gen, replyBodyTemplate: e.target.value || null } })} />
                  </Field>
                </div>
              )}
            </CollapsibleSection>

            <Banner kind="success" message={savedMsg} />

            <div className="flex justify-end pt-2 border-t border-[#26282E]">
              <Btn type="submit" variant="primary" disabled={saving}>{saving ? "Saving..." : selectedId ? "Save changes" : "Save channel"}</Btn>
            </div>
          </form>

          <CollapsibleSection title="Test with sample webhook" subtitle="Simulate an incoming message without leaving Studio">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <Btn type="button" onClick={() => setSimPayload(SAMPLE_CHATWOOT)}>Chatwoot sample</Btn>
                <Btn type="button" onClick={() => setSimPayload(SAMPLE_GENERIC)}>Webhook sample</Btn>
              </div>
              <Btn type="button" variant="primary" disabled={simulating || !selectedId} onClick={handleSimulate}>
                {simulating ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Play className="h-3.5 w-3.5" />} Simulate
              </Btn>
            </div>

            <TextArea mono rows={6} value={simPayload} onChange={(e) => setSimPayload(e.target.value)} />

            <label className="flex items-center gap-2 text-xs text-zinc-400 cursor-pointer">
              <input type="checkbox" checked={sendRealReply} onChange={(e) => setSendRealReply(e.target.checked)} />
              Also send real outbound HTTP reply
            </label>

            {simResult && (
              <div className="rounded-xl border border-[#26282E] bg-[#111214] p-4 space-y-2 text-xs">
                <div className="flex items-center justify-between font-mono">
                  <span className="inline-flex items-center gap-1.5 text-indigo-300">
                    {simResult.status === "replied" || simResult.status === "deduplicated" ? <CheckCircle2 className="h-3.5 w-3.5 text-emerald-400" /> : <AlertCircle className="h-3.5 w-3.5 text-amber-400" />}
                    status: {simResult.status}
                  </span>
                  {simResult.externalSessionId && <span className="text-zinc-500">{simResult.externalSessionId}</span>}
                </div>
                {simResult.reason && <div className="text-zinc-400">Reason: {simResult.reason}</div>}
                {simResult.replyText && (
                  <div className="p-3 rounded-lg bg-[#18191D] border border-[#26282E] text-zinc-100 whitespace-pre-wrap">
                    {simResult.agentName && <div className="text-xs font-medium text-indigo-300 mb-1">{simResult.agentName}</div>}
                    {simResult.replyText}
                  </div>
                )}
              </div>
            )}
          </CollapsibleSection>
        </>
      }
    />
  );
}
