"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import {
  Plus,
  ArrowRight,
  Trash2,
  GitBranch,
  Bot,
  Layers,
  KeyRound,
  X,
} from "lucide-react";
import { api } from "@/lib/api";
import type { OrchestrationMode, WorkflowSummaryDto } from "@/lib/types";

const MODE_META: Record<
  OrchestrationMode,
  { label: string; color: string; desc: string }
> = {
  Single: {
    label: "Solo",
    color: "bg-[#22242A] text-zinc-200 border-[#2E3138]",
    desc: "One focused agent answers everything.",
  },
  Handoff: {
    label: "Team Handoff",
    color: "bg-indigo-500/12 text-indigo-300 border-indigo-400/35",
    desc: "Agents pass chats to specialists automatically.",
  },
  Sequential: {
    label: "Step-by-Step",
    color: "bg-[#22242A] text-zinc-200 border-[#2E3138]",
    desc: "Each agent refines the previous reply in order.",
  },
  Concurrent: {
    label: "Parallel",
    color: "bg-[#22242A] text-zinc-200 border-[#2E3138]",
    desc: "All agents run at once and combine answers.",
  },
};

export default function WorkflowsDashboardPage() {
  const router = useRouter();
  const [workflows, setWorkflows] = useState<WorkflowSummaryDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [showModal, setShowModal] = useState(false);

  const [name, setName] = useState("");
  const [slug, setSlug] = useState("");
  const [description, setDescription] = useState("");
  const [mode, setMode] = useState<OrchestrationMode>("Handoff");
  const [creating, setCreating] = useState(false);

  const load = async () => {
    try {
      setLoading(true);
      setError(null);
      setWorkflows(await api.listWorkflows());
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load workflows.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const handleNameChange = (val: string) => {
    setName(val);
    const autoSlug = val
      .toLowerCase()
      .replace(/[^a-z0-9]+/g, "-")
      .replace(/^-+|-+$/g, "")
      .slice(0, 48);
    setSlug(autoSlug);
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      setCreating(true);
      setError(null);
      const agents =
        mode === "Single"
          ? [
              {
                key: "assistant",
                name: "Assistant",
                description: "Primary AI agent",
                systemPrompt: "You are a helpful AI assistant.",
                order: 0,
                temperature: 0.3,
                httpToolIds: [],
                mcpToolRefs: [],
                builtInToolNames: [],
                positionX: 280,
                positionY: 165,
              },
            ]
          : [
              {
                key: "agent-a",
                name: "Frontdesk",
                description: "Entry agent",
                systemPrompt:
                  mode === "Handoff"
                    ? "Handle general questions or transfer specialized requests to Specialist."
                    : "Analyze the user's request and produce structured initial notes.",
                order: 0,
                temperature: 0.2,
                httpToolIds: [],
                mcpToolRefs: [],
                builtInToolNames: [],
                positionX: 255,
                positionY: 165,
              },
              {
                key: "agent-b",
                name: "Specialist",
                description: "Specialist agent",
                systemPrompt:
                  mode === "Handoff"
                    ? "Provide detailed specialist assistance."
                    : "Refine and deliver the final polished answer.",
                order: 1,
                temperature: 0.2,
                httpToolIds: [],
                mcpToolRefs: [],
                builtInToolNames: [],
                positionX: 585,
                positionY: 165,
              },
            ];

      const handoffRoutes =
        mode === "Handoff"
          ? [
              {
                fromAgentKey: "agent-a",
                toAgentKey: "agent-b",
                reason: "Specialized request.",
              },
            ]
          : [];

      const created = await api.createWorkflow({
        name,
        slug,
        description,
        mode,
        entryAgentKey: agents[0].key,
        maxHandoffs: 6,
        agents,
        handoffRoutes,
      });

      setShowModal(false);
      router.push(`/workflows/${created.id}`);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to create workflow.");
    } finally {
      setCreating(false);
    }
  };

  const handleDelete = async (id: string, wfName: string) => {
    if (!confirm(`Delete workflow "${wfName}" and all its releases & sessions?`)) {
      return;
    }
    try {
      await api.deleteWorkflow(id);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Delete failed.");
    }
  };

  return (
    <div className="flex-1 p-6 lg:p-8 max-w-7xl w-full mx-auto space-y-8">
      <header className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-[#26282E] pb-5">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight text-zinc-100">
            Workflows
          </h1>
          <p className="text-sm text-zinc-400 mt-1">
            Build visual AI agents and multi-agent teams.
          </p>
        </div>

        <button
          onClick={() => {
            setName("");
            setSlug("");
            setDescription("");
            setMode("Handoff");
            setShowModal(true);
          }}
          className="inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-white hover:bg-zinc-200 text-[#111214] font-semibold text-sm transition-colors shrink-0 cursor-pointer"
        >
          <Plus className="h-4 w-4" />
          New workflow
        </button>
      </header>

      {error && (
        <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-200">
          {error}
        </div>
      )}

      {loading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {[1, 2, 3].map((i) => (
            <div
              key={i}
              className="h-44 rounded-xl border border-[#26282E] bg-[#18191D] animate-pulse"
            />
          ))}
        </div>
      ) : workflows.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-[#26282E] bg-[#141518] p-12 text-center space-y-3">
          <Bot className="h-10 w-10 text-zinc-600 mx-auto" />
          <h2 className="text-base font-medium text-zinc-200">No workflows yet</h2>
          <p className="text-sm text-zinc-400 max-w-md mx-auto">
            Create your first workflow to design agents visually on the canvas.
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
          {workflows.map((wf) => {
            const meta = MODE_META[wf.mode];
            return (
              <div
                key={wf.id}
                className="group rounded-xl border border-[#26282E] bg-[#18191D] hover:border-[#363944] p-5 flex flex-col justify-between transition-all"
              >
                <div className="space-y-3">
                  <div className="flex items-start justify-between gap-2">
                    <span
                      className={`inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full border text-xs font-medium ${meta.color}`}
                    >
                      <GitBranch className="h-3 w-3" />
                      {meta.label}
                    </span>

                    <button
                      onClick={() => handleDelete(wf.id, wf.name)}
                      className="p-1.5 rounded-md text-zinc-500 hover:text-rose-400 hover:bg-[#22242A] transition-colors cursor-pointer"
                      title="Delete workflow"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>

                  <div>
                    <h2 className="text-base font-semibold text-zinc-100 group-hover:text-white transition-colors">
                      {wf.name}
                    </h2>
                    <div className="text-xs font-mono text-zinc-500 mt-0.5">
                      /{wf.slug}
                    </div>
                  </div>

                  <p className="text-sm text-zinc-400 line-clamp-2 min-h-[2.5rem]">
                    {wf.description || "No description provided."}
                  </p>
                </div>

                <div className="pt-4 mt-4 border-t border-[#26282E] flex items-center justify-between">
                  <div className="flex items-center gap-3 text-xs text-zinc-400">
                    <span className="inline-flex items-center gap-1">
                      <Layers className="h-3.5 w-3.5 text-zinc-500" />
                      {wf.agentCount} {wf.agentCount === 1 ? "agent" : "agents"}
                    </span>
                    {wf.liveVersionNumber ? (
                      <span className="px-2 py-0.5 rounded-full bg-emerald-500/12 text-emerald-400 text-xs font-medium">
                        Live v{wf.liveVersionNumber}
                      </span>
                    ) : (
                      <span className="text-zinc-500 text-xs">Draft</span>
                    )}
                    {wf.hasApiKey && (
                      <span title={`Protected (${wf.apiKeyPrefix}...)`}>
                        <KeyRound className="h-3.5 w-3.5 text-amber-400" />
                      </span>
                    )}
                  </div>

                  <Link
                    href={`/workflows/${wf.id}`}
                    className="inline-flex items-center gap-1 text-xs font-semibold text-indigo-300 hover:text-indigo-200"
                  >
                    Open Canvas <ArrowRight className="h-3.5 w-3.5" />
                  </Link>
                </div>
              </div>
            );
          })}
        </div>
      )}

      {showModal && (
        <div className="fixed inset-0 z-50 bg-black/75 backdrop-blur-sm flex items-center justify-center p-4">
          <div className="w-full max-w-lg rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-5 shadow-2xl">
            <div className="flex items-center justify-between">
              <h2 className="text-lg font-semibold text-zinc-100">
                Create workflow
              </h2>
              <button
                onClick={() => setShowModal(false)}
                className="p-1 text-zinc-400 hover:text-zinc-200 cursor-pointer"
              >
                <X className="h-4 w-4" />
              </button>
            </div>

            <form onSubmit={handleCreate} className="space-y-4">
              <div>
                <label className="block text-xs font-medium text-zinc-300 mb-1">
                  Workflow name
                </label>
                <input
                  required
                  value={name}
                  onChange={(e) => handleNameChange(e.target.value)}
                  placeholder="Customer Triage Team"
                  className="w-full rounded-lg border border-[#26282E] bg-[#111214] px-3 py-2 text-sm text-zinc-100 focus:border-indigo-400 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-xs font-medium text-zinc-300 mb-1">
                  What will it do?
                </label>
                <textarea
                  rows={2}
                  value={description}
                  onChange={(e) => setDescription(e.target.value)}
                  placeholder="Describe this assistant or team in one line..."
                  className="w-full rounded-lg border border-[#26282E] bg-[#111214] px-3 py-2 text-sm text-zinc-100 focus:border-indigo-400 focus:outline-none"
                />
              </div>

              <div>
                <label className="block text-xs font-medium text-zinc-300 mb-2">
                  Team behavior
                </label>
                <div className="grid grid-cols-2 gap-2.5">
                  {(Object.keys(MODE_META) as OrchestrationMode[]).map((m) => (
                    <button
                      type="button"
                      key={m}
                      onClick={() => setMode(m)}
                      className={`text-left p-3 rounded-xl border transition-all cursor-pointer ${
                        mode === m
                          ? "border-indigo-400 bg-indigo-500/12"
                          : "border-[#26282E] bg-[#141518] hover:border-[#363944]"
                      }`}
                    >
                      <div className="text-xs font-semibold text-zinc-100">
                        {MODE_META[m].label}
                      </div>
                      <div className="text-xs text-zinc-400 mt-1">
                        {MODE_META[m].desc}
                      </div>
                    </button>
                  ))}
                </div>
              </div>

              <div>
                <label className="block text-xs font-medium text-zinc-400 mb-1">
                  URL slug <span className="text-zinc-500 font-normal">(used for API endpoints)</span>
                </label>
                <input
                  required
                  value={slug}
                  onChange={(e) => setSlug(e.target.value.toLowerCase())}
                  placeholder="customer-triage-team"
                  pattern="^[a-z0-9][a-z0-9_-]{0,48}$"
                  className="w-full rounded-lg border border-[#26282E] bg-[#111214] px-3 py-2 text-xs font-mono text-zinc-200 focus:border-indigo-400 focus:outline-none"
                />
              </div>

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setShowModal(false)}
                  className="px-4 py-2 rounded-lg border border-[#26282E] text-sm text-zinc-300 hover:bg-[#22242A] cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  disabled={creating}
                  className="px-4 py-2 rounded-lg bg-white hover:bg-zinc-200 text-[#111214] font-semibold text-sm disabled:opacity-50 cursor-pointer"
                >
                  {creating ? "Creating..." : "Create & Open Canvas"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
