"use client";

import { useMemo, useState } from "react";
import { ArrowRight, Flag, LayoutGrid, Plus, SlidersHorizontal, Trash2 } from "lucide-react";
import { CollapsibleSection, Field, SelectInput, TextArea, TextInput } from "@/components/ui";
import { AgentCanvas, computeDefaultPositions } from "@/components/studio/agent-canvas";
import type {
  AgentDefinition,
  BuiltInToolDescriptor,
  HttpToolDto,
  LlmProviderDto,
  McpServerDto,
  OrchestrationMode,
  UpsertWorkflowRequest,
} from "@/lib/types";

interface TopologyTabProps {
  draft: UpsertWorkflowRequest;
  onChange: (next: UpsertWorkflowRequest) => void;
  providers: LlmProviderDto[];
  httpTools: HttpToolDto[];
  mcpServers: McpServerDto[];
  builtIns: BuiltInToolDescriptor[];
}

const MODES: { id: OrchestrationMode; label: string; hint: string }[] = [
  { id: "Handoff", label: "Team Handoff", hint: "Agents route chats to specialists" },
  { id: "Sequential", label: "Step-by-Step", hint: "Agents run in sequence" },
  { id: "Concurrent", label: "Parallel", hint: "All agents reply at once" },
  { id: "Single", label: "Solo", hint: "One focused agent" },
];

export function TopologyTab({
  draft,
  onChange,
  providers,
  httpTools,
  mcpServers,
  builtIns,
}: TopologyTabProps) {
  const [selectedKey, setSelectedKey] = useState<string>(draft.agents[0]?.key ?? "");
  const [selectedRouteIndex, setSelectedRouteIndex] = useState<number | null>(null);
  const [showWorkflowSettings, setShowWorkflowSettings] = useState(false);

  const selectedAgent = draft.agents.find((a) => a.key === selectedKey) ?? draft.agents[0] ?? null;
  const selectedRoute =
    selectedRouteIndex !== null ? draft.handoffRoutes[selectedRouteIndex] ?? null : null;

  const toolNameById = useMemo(
    () => Object.fromEntries(httpTools.map((t) => [t.id, t.displayName || t.name])),
    [httpTools]
  );

  const updateAgent = (key: string, patch: Partial<AgentDefinition>) => {
    const nextAgents = draft.agents.map((a) => (a.key === key ? { ...a, ...patch } : a));
    let nextEntry = draft.entryAgentKey;
    let nextRoutes = draft.handoffRoutes;

    if (patch.key && patch.key !== key) {
      if (nextEntry === key) nextEntry = patch.key;
      nextRoutes = nextRoutes.map((r) => ({
        ...r,
        fromAgentKey: r.fromAgentKey === key ? patch.key! : r.fromAgentKey,
        toAgentKey: r.toAgentKey === key ? patch.key! : r.toAgentKey,
      }));
      setSelectedKey(patch.key);
    }

    onChange({ ...draft, entryAgentKey: nextEntry, agents: nextAgents, handoffRoutes: nextRoutes });
  };

  const addAgent = () => {
    const idx = draft.agents.length + 1;
    let key = `agent-${idx}`;
    while (draft.agents.some((a) => a.key === key)) {
      key = `agent-${Math.random().toString(36).slice(2, 6)}`;
    }
    const newAgent: AgentDefinition = {
      key,
      name: `Specialist ${idx}`,
      description: "Focused helper agent",
      systemPrompt: "You are a helpful specialist assistant.",
      order: draft.agents.length,
      temperature: 0.2,
      httpToolIds: [],
      mcpToolRefs: [],
      builtInToolNames: [],
      positionX: 585,
      positionY: 65 + Math.max(0, draft.agents.length - 1) * 165,
    };

    const nextRoutes =
      draft.mode === "Handoff" && draft.entryAgentKey
        ? [...draft.handoffRoutes, { fromAgentKey: draft.entryAgentKey, toAgentKey: key, reason: "Specialized question" }]
        : draft.handoffRoutes;

    onChange({
      ...draft,
      agents: [...draft.agents, newAgent],
      handoffRoutes: nextRoutes,
    });
    setSelectedRouteIndex(null);
    setSelectedKey(key);
  };

  const removeAgent = (key: string) => {
    if (draft.agents.length <= 1) return;
    const remaining = draft.agents.filter((a) => a.key !== key).map((a, idx) => ({ ...a, order: idx }));
    onChange({
      ...draft,
      entryAgentKey: draft.entryAgentKey === key ? remaining[0].key : draft.entryAgentKey,
      agents: remaining,
      handoffRoutes: draft.handoffRoutes.filter((r) => r.fromAgentKey !== key && r.toAgentKey !== key),
    });
    if (selectedKey === key) setSelectedKey(remaining[0].key);
    setSelectedRouteIndex(null);
  };

  const autoArrange = () => {
    const positions = computeDefaultPositions(draft.agents, draft.mode, draft.entryAgentKey);
    onChange({
      ...draft,
      agents: draft.agents.map((a) => ({
        ...a,
        positionX: positions[a.key]?.x ?? a.positionX,
        positionY: positions[a.key]?.y ?? a.positionY,
      })),
    });
  };

  const connectAgents = (fromKey: string, toKey: string) => {
    if (draft.handoffRoutes.some((r) => r.fromAgentKey === fromKey && r.toAgentKey === toKey)) {
      const existingIdx = draft.handoffRoutes.findIndex(
        (r) => r.fromAgentKey === fromKey && r.toAgentKey === toKey
      );
      setSelectedRouteIndex(existingIdx >= 0 ? existingIdx : null);
      return;
    }
    const targetName = draft.agents.find((a) => a.key === toKey)?.name ?? toKey;
    const nextRoutes = [
      ...draft.handoffRoutes,
      { fromAgentKey: fromKey, toAgentKey: toKey, reason: `Transfer to ${targetName}` },
    ];
    onChange({ ...draft, handoffRoutes: nextRoutes });
    setSelectedRouteIndex(nextRoutes.length - 1);
  };

  const removeRoute = (idx: number) => {
    onChange({
      ...draft,
      handoffRoutes: draft.handoffRoutes.filter((_, i) => i !== idx),
    });
    setSelectedRouteIndex(null);
  };

  const toggleItem = <T,>(items: T[], item: T, eq: (a: T, b: T) => boolean) =>
    items.some((x) => eq(x, item)) ? items.filter((x) => !eq(x, item)) : [...items, item];

  const activeMode = MODES.find((m) => m.id === draft.mode);

  return (
    <div className="space-y-4">
      {/* Compact Top Canvas Toolbar */}
      <div className="rounded-xl border border-[#26282E] bg-[#18191D] px-4 py-2.5 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-1.5">
          <span className="text-xs font-medium text-zinc-400 mr-1">Flow:</span>
          {MODES.map((m) => {
            const active = draft.mode === m.id;
            return (
              <button
                key={m.id}
                type="button"
                title={m.hint}
                onClick={() => {
                  setSelectedRouteIndex(null);
                  onChange({ ...draft, mode: m.id });
                }}
                className={`px-3 py-1.5 rounded-lg text-xs font-medium border transition-colors cursor-pointer ${
                  active
                    ? "bg-indigo-500/15 border-indigo-400/50 text-white"
                    : "border-transparent text-zinc-400 hover:text-zinc-200 hover:bg-[#22242A]"
                }`}
              >
                {m.label}
              </button>
            );
          })}
          {activeMode && (
            <span className="hidden lg:inline text-xs text-zinc-500 ml-2">
              {activeMode.hint}
            </span>
          )}
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={autoArrange}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg border border-[#26282E] bg-[#141518] hover:bg-[#22242A] text-xs font-medium text-zinc-300 cursor-pointer"
          >
            <LayoutGrid className="h-3.5 w-3.5" /> Auto-arrange
          </button>
          <button
            type="button"
            onClick={() => setShowWorkflowSettings((v) => !v)}
            className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg border text-xs font-medium cursor-pointer ${
              showWorkflowSettings
                ? "border-indigo-400/50 bg-indigo-500/15 text-indigo-200"
                : "border-[#26282E] bg-[#141518] hover:bg-[#22242A] text-zinc-300"
            }`}
          >
            <SlidersHorizontal className="h-3.5 w-3.5" /> Settings
          </button>
          <button
            type="button"
            onClick={addAgent}
            className="inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg bg-white hover:bg-zinc-200 text-[#111214] text-xs font-semibold cursor-pointer"
          >
            <Plus className="h-3.5 w-3.5" /> Add agent
          </button>
        </div>
      </div>

      {/* Collapsible Workflow-Level Settings */}
      {showWorkflowSettings && (
        <div className="rounded-xl border border-[#26282E] bg-[#18191D] p-4 grid grid-cols-1 md:grid-cols-4 gap-4">
          <Field label="Workflow name">
            <TextInput
              value={draft.name}
              onChange={(e) => onChange({ ...draft, name: e.target.value })}
            />
          </Field>
          <Field label="Default AI model">
            <SelectInput
              value={draft.defaultProviderId ?? ""}
              onChange={(e) => onChange({ ...draft, defaultProviderId: e.target.value || null })}
            >
              <option value="">Use Default / .env Provider</option>
              {providers.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name} ({p.defaultModel})
                </option>
              ))}
            </SelectInput>
          </Field>
          <Field label="Model override" hint="(optional)">
            <TextInput
              mono
              value={draft.defaultModel ?? ""}
              onChange={(e) => onChange({ ...draft, defaultModel: e.target.value || null })}
              placeholder="gpt-4o-mini"
            />
          </Field>
          <Field label="Max handoffs" hint="(safety limit)">
            <TextInput
              mono
              type="number"
              min={1}
              max={20}
              value={draft.maxHandoffs}
              onChange={(e) => onChange({ ...draft, maxHandoffs: Number(e.target.value) || 6 })}
            />
          </Field>
        </div>
      )}

      {/* Main Split: Interactive Canvas + Right Inspector */}
      <div className="flex flex-col xl:flex-row rounded-2xl border border-[#26282E] overflow-hidden bg-[#0E0F11]">
        <div className="flex-1 min-w-0 relative">
          <AgentCanvas
            draft={draft}
            selectedAgentKey={selectedKey}
            selectedRouteIndex={selectedRouteIndex}
            toolNameById={toolNameById}
            onSelectAgent={setSelectedKey}
            onSelectRoute={setSelectedRouteIndex}
            onMoveAgent={(key, x, y) => updateAgent(key, { positionX: x, positionY: y })}
            onConnectAgents={connectAgents}
            onSetEntryAgent={(key) => onChange({ ...draft, entryAgentKey: key })}
            onRemoveRoute={removeRoute}
          />
          <div className="pointer-events-none absolute bottom-3 left-14 px-2.5 py-1 rounded-md bg-[#18191D]/90 border border-[#26282E] text-[11px] text-zinc-400">
            {draft.mode === "Handoff"
              ? "Drag nodes to arrange · Drag from right handle ● to connect agents"
              : "Drag nodes to arrange · Mode links agents automatically"}
          </div>
        </div>

        {/* Right Side Inspector */}
        <aside className="w-full xl:w-[350px] shrink-0 border-t xl:border-t-0 xl:border-l border-[#26282E] bg-[#18191D] p-5 space-y-5 xl:max-h-[620px] overflow-y-auto">
          {selectedRoute && selectedRouteIndex !== null ? (
            <div className="space-y-4">
              <div className="flex items-center justify-between border-b border-[#26282E] pb-3">
                <div>
                  <div className="text-xs text-zinc-400">Connection rule</div>
                  <div className="text-sm font-semibold text-zinc-100 flex items-center gap-1.5 mt-0.5">
                    <span>{draft.agents.find((a) => a.key === selectedRoute.fromAgentKey)?.name ?? selectedRoute.fromAgentKey}</span>
                    <ArrowRight className="h-3.5 w-3.5 text-indigo-400" />
                    <span>{draft.agents.find((a) => a.key === selectedRoute.toAgentKey)?.name ?? selectedRoute.toAgentKey}</span>
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() => setSelectedRouteIndex(null)}
                  className="text-xs text-indigo-300 hover:text-indigo-200 cursor-pointer"
                >
                  Done
                </button>
              </div>

              <Field
                label="When should it transfer?"
                hint="(guides routing)"
              >
                <TextArea
                  rows={3}
                  value={selectedRoute.reason ?? ""}
                  onChange={(e) => {
                    const next = [...draft.handoffRoutes];
                    next[selectedRouteIndex] = { ...selectedRoute, reason: e.target.value };
                    onChange({ ...draft, handoffRoutes: next });
                  }}
                  placeholder="e.g. Customer asks about invoices, refunds, or billing plans"
                />
              </Field>

              <button
                type="button"
                onClick={() => removeRoute(selectedRouteIndex)}
                className="w-full inline-flex items-center justify-center gap-1.5 px-3 py-2 rounded-lg border border-rose-500/30 text-xs font-medium text-rose-300 hover:bg-rose-500/10 cursor-pointer"
              >
                <Trash2 className="h-3.5 w-3.5" /> Remove connection
              </button>
            </div>
          ) : selectedAgent ? (
            <div className="space-y-4">
              <div className="flex items-start justify-between gap-2 border-b border-[#26282E] pb-3">
                <div className="min-w-0">
                  <div className="text-xs text-zinc-400">Selected agent</div>
                  <div className="text-base font-semibold text-zinc-100 truncate">
                    {selectedAgent.name || "Untitled"}
                  </div>
                </div>
                <div className="flex items-center gap-1.5 shrink-0">
                  {draft.entryAgentKey === selectedAgent.key ? (
                    <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md bg-emerald-500/12 border border-emerald-500/30 text-emerald-400 text-xs font-medium">
                      <Flag className="h-3 w-3" /> Start
                    </span>
                  ) : (
                    <button
                      type="button"
                      onClick={() => onChange({ ...draft, entryAgentKey: selectedAgent.key })}
                      className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md border border-[#26282E] bg-[#141518] hover:bg-[#22242A] text-xs text-zinc-300 cursor-pointer"
                    >
                      Set as Start
                    </button>
                  )}
                  {draft.agents.length > 1 && (
                    <button
                      type="button"
                      onClick={() => removeAgent(selectedAgent.key)}
                      title="Remove agent"
                      className="p-1.5 rounded-md border border-rose-500/30 text-rose-300 hover:bg-rose-500/10 cursor-pointer"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  )}
                </div>
              </div>

              <Field label="Agent name">
                <TextInput
                  value={selectedAgent.name}
                  onChange={(e) => updateAgent(selectedAgent.key, { name: e.target.value })}
                />
              </Field>

              <Field label="What should this agent do?" hint="(instructions)">
                <TextArea
                  rows={5}
                  value={selectedAgent.systemPrompt}
                  onChange={(e) => updateAgent(selectedAgent.key, { systemPrompt: e.target.value })}
                  className="leading-relaxed"
                />
              </Field>

              {/* Compact Tool Toggles */}
              <div className="space-y-2.5">
                <div className="text-xs font-medium text-zinc-300">Connected tools</div>

                <div className="flex flex-wrap gap-1.5">
                  {httpTools.map((tool) => {
                    const active = selectedAgent.httpToolIds.includes(tool.id);
                    return (
                      <button
                        key={tool.id}
                        type="button"
                        onClick={() =>
                          updateAgent(selectedAgent.key, {
                            httpToolIds: toggleItem(selectedAgent.httpToolIds, tool.id, (a, b) => a === b),
                          })
                        }
                        className={`px-2.5 py-1 rounded-md border text-xs font-medium transition-colors cursor-pointer ${
                          active
                            ? "border-indigo-400/50 bg-indigo-500/15 text-indigo-200"
                            : "border-[#26282E] bg-[#141518] text-zinc-400 hover:text-zinc-200"
                        }`}
                      >
                        {active ? "✓ " : "+ "}
                        {tool.displayName || tool.name}
                      </button>
                    );
                  })}

                  {mcpServers.flatMap((srv) =>
                    srv.discoveredTools
                      .filter((t) => t.enabled)
                      .map((t) => {
                        const active = selectedAgent.mcpToolRefs.some(
                          (r) => r.serverId === srv.id && r.toolName === t.name
                        );
                        return (
                          <button
                            key={`${srv.id}-${t.name}`}
                            type="button"
                            onClick={() =>
                              updateAgent(selectedAgent.key, {
                                mcpToolRefs: toggleItem(
                                  selectedAgent.mcpToolRefs,
                                  { serverId: srv.id, toolName: t.name },
                                  (a, b) => a.serverId === b.serverId && a.toolName === b.toolName
                                ),
                              })
                            }
                            className={`px-2.5 py-1 rounded-md border text-xs font-medium transition-colors cursor-pointer ${
                              active
                                ? "border-indigo-400/50 bg-indigo-500/15 text-indigo-200"
                                : "border-[#26282E] bg-[#141518] text-zinc-400 hover:text-zinc-200"
                            }`}
                          >
                            {active ? "✓ " : "+ "}
                            {t.name}
                          </button>
                        );
                      })
                  )}

                  {builtIns.map((b) => {
                    const active = selectedAgent.builtInToolNames.includes(b.name);
                    return (
                      <button
                        key={b.name}
                        type="button"
                        onClick={() =>
                          updateAgent(selectedAgent.key, {
                            builtInToolNames: toggleItem(
                              selectedAgent.builtInToolNames,
                              b.name,
                              (a, x) => a === x
                            ),
                          })
                        }
                        className={`px-2.5 py-1 rounded-md border text-xs font-medium transition-colors cursor-pointer ${
                          active
                            ? "border-indigo-400/50 bg-indigo-500/15 text-indigo-200"
                            : "border-[#26282E] bg-[#141518] text-zinc-400 hover:text-zinc-200"
                        }`}
                      >
                        {active ? "✓ " : "+ "}
                        {b.displayName}
                      </button>
                    );
                  })}
                </div>
              </div>

              <CollapsibleSection title="Advanced settings" subtitle="Model, creativity, ID">
                <Field label="Short role description">
                  <TextInput
                    value={selectedAgent.description}
                    onChange={(e) =>
                      updateAgent(selectedAgent.key, { description: e.target.value })
                    }
                  />
                </Field>
                <Field label="Agent ID" hint="(unique key)">
                  <TextInput
                    mono
                    value={selectedAgent.key}
                    onChange={(e) =>
                      updateAgent(selectedAgent.key, { key: e.target.value.toLowerCase() })
                    }
                  />
                </Field>
                <div className="grid grid-cols-2 gap-3">
                  <Field label="AI Provider">
                    <SelectInput
                      value={selectedAgent.providerId ?? ""}
                      onChange={(e) =>
                        updateAgent(selectedAgent.key, { providerId: e.target.value || null })
                      }
                      className="text-xs px-2.5"
                    >
                      <option value="">Inherit</option>
                      {providers.map((p) => (
                        <option key={p.id} value={p.id}>
                          {p.name}
                        </option>
                      ))}
                    </SelectInput>
                  </Field>
                  <Field label="Model">
                    <TextInput
                      mono
                      value={selectedAgent.modelOverride ?? ""}
                      onChange={(e) =>
                        updateAgent(selectedAgent.key, { modelOverride: e.target.value || null })
                      }
                      placeholder="Inherit"
                      className="text-xs px-2.5"
                    />
                  </Field>
                  <Field label="Creativity" hint="(0–2)">
                    <TextInput
                      mono
                      type="number"
                      step="0.1"
                      min={0}
                      max={2}
                      value={selectedAgent.temperature ?? ""}
                      onChange={(e) =>
                        updateAgent(selectedAgent.key, {
                          temperature: e.target.value === "" ? null : Number(e.target.value),
                        })
                      }
                      placeholder="0.2"
                      className="text-xs px-2.5"
                    />
                  </Field>
                  <Field label="Max tokens">
                    <TextInput
                      mono
                      type="number"
                      min={1}
                      value={selectedAgent.maxTokens ?? ""}
                      onChange={(e) =>
                        updateAgent(selectedAgent.key, {
                          maxTokens: e.target.value === "" ? null : Number(e.target.value),
                        })
                      }
                      placeholder="Auto"
                      className="text-xs px-2.5"
                    />
                  </Field>
                </div>
              </CollapsibleSection>
            </div>
          ) : null}
        </aside>
      </div>
    </div>
  );
}
