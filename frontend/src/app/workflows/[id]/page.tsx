"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import {
  ArrowLeft,
  Save,
  Network,
  MessageSquare,
  Rocket,
  Loader2,
  CheckCircle2,
} from "lucide-react";
import { api } from "@/lib/api";
import { TopologyTab } from "@/components/studio/topology-tab";
import { PlaygroundTab } from "@/components/studio/playground-tab";
import { ReleasesTab } from "@/components/studio/releases-tab";
import type {
  BuiltInToolDescriptor,
  HttpToolDto,
  LlmProviderDto,
  McpServerDto,
  UpsertWorkflowRequest,
  WorkflowDto,
} from "@/lib/types";

type StudioTab = "topology" | "playground" | "releases";

export default function WorkflowStudioPage() {
  const params = useParams<{ id: string }>();
  const workflowId = params.id;

  const [tab, setTab] = useState<StudioTab>("topology");
  const [workflow, setWorkflow] = useState<WorkflowDto | null>(null);
  const [draft, setDraft] = useState<UpsertWorkflowRequest | null>(null);
  const [providers, setProviders] = useState<LlmProviderDto[]>([]);
  const [httpTools, setHttpTools] = useState<HttpToolDto[]>([]);
  const [mcpServers, setMcpServers] = useState<McpServerDto[]>([]);
  const [builtIns, setBuiltIns] = useState<BuiltInToolDescriptor[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [savedNotice, setSavedNotice] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const loadAll = async () => {
    try {
      setLoading(true);
      setError(null);
      const [wf, provs, tools, mcps, builtins] = await Promise.all([
        api.getWorkflow(workflowId),
        api.listProviders(),
        api.listHttpTools(),
        api.listMcpServers(),
        api.listBuiltIns(),
      ]);
      setWorkflow(wf);
      setDraft({
        name: wf.name,
        slug: wf.slug,
        description: wf.description,
        mode: wf.mode,
        entryAgentKey: wf.entryAgentKey,
        defaultProviderId: wf.defaultProviderId,
        defaultModel: wf.defaultModel,
        maxHandoffs: wf.maxHandoffs,
        agents: wf.agents,
        handoffRoutes: wf.handoffRoutes,
      });
      setProviders(provs);
      setHttpTools(tools);
      setMcpServers(mcps);
      setBuiltIns(builtins);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load workflow.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadAll();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [workflowId]);

  const handleSave = async () => {
    if (!draft) return;
    try {
      setSaving(true);
      setError(null);
      const updated = await api.updateWorkflow(workflowId, draft);
      setWorkflow(updated);
      setSavedNotice(true);
      setTimeout(() => setSavedNotice(false), 2500);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to save workflow.");
    } finally {
      setSaving(false);
    }
  };

  if (loading || !workflow || !draft) {
    return (
      <div className="flex-1 p-8 flex items-center justify-center text-zinc-400">
        {error ? (
          <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-200">
            {error}
          </div>
        ) : (
          <div className="inline-flex items-center gap-2 text-sm">
            <Loader2 className="h-4 w-4 animate-spin text-indigo-400" />
            Loading Studio...
          </div>
        )}
      </div>
    );
  }

  return (
    <div className="flex-1 p-6 lg:p-8 max-w-[1440px] w-full mx-auto space-y-5">
      {/* Studio Top Bar */}
      <header className="flex flex-wrap items-center justify-between gap-4 border-b border-[#26282E] pb-4">
        <div className="flex items-center gap-3">
          <Link
            href="/"
            className="p-2 rounded-lg border border-[#26282E] bg-[#18191D] hover:bg-[#22242A] text-zinc-300"
          >
            <ArrowLeft className="h-4 w-4" />
          </Link>
          <div>
            <div className="flex items-center gap-2.5">
              <h1 className="text-xl font-semibold text-zinc-100">
                {draft.name}
              </h1>
              {workflow.liveVersionNumber && (
                <span className="px-2.5 py-0.5 rounded-full bg-emerald-500/12 border border-emerald-500/30 text-emerald-400 text-xs font-medium">
                  Live v{workflow.liveVersionNumber}
                </span>
              )}
            </div>
            <p className="text-xs text-zinc-400 mt-0.5">
              {draft.agents.length} {draft.agents.length === 1 ? "agent" : "agents"} · /{draft.slug}
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          {/* 3-Step Studio Switcher */}
          <div className="inline-flex items-center rounded-xl border border-[#26282E] bg-[#141518] p-1 gap-1">
            <TabButton
              active={tab === "topology"}
              onClick={() => setTab("topology")}
              icon={<Network className="h-3.5 w-3.5" />}
              label="1. Canvas"
            />
            <TabButton
              active={tab === "playground"}
              onClick={() => setTab("playground")}
              icon={<MessageSquare className="h-3.5 w-3.5" />}
              label="2. Test"
            />
            <TabButton
              active={tab === "releases"}
              onClick={() => setTab("releases")}
              icon={<Rocket className="h-3.5 w-3.5" />}
              label="3. Publish"
            />
          </div>

          {savedNotice && (
            <span className="inline-flex items-center gap-1 text-xs text-emerald-400 font-medium">
              <CheckCircle2 className="h-3.5 w-3.5" /> Saved
            </span>
          )}
          <button
            type="button"
            disabled={saving}
            onClick={handleSave}
            className="inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-white hover:bg-zinc-200 text-[#111214] font-semibold text-xs disabled:opacity-50 cursor-pointer"
          >
            {saving ? (
              <Loader2 className="h-3.5 w-3.5 animate-spin" />
            ) : (
              <Save className="h-3.5 w-3.5" />
            )}
            Save
          </button>
        </div>
      </header>

      {error && (
        <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-200">
          {error}
        </div>
      )}

      {tab === "topology" && (
        <TopologyTab
          draft={draft}
          onChange={setDraft}
          providers={providers}
          httpTools={httpTools}
          mcpServers={mcpServers}
          builtIns={builtIns}
        />
      )}

      {tab === "playground" && (
        <PlaygroundTab
          workflowId={workflow.id}
          draft={draft}
          hasLiveRelease={Boolean(workflow.liveReleaseId)}
        />
      )}

      {tab === "releases" && (
        <ReleasesTab workflow={workflow} onWorkflowUpdated={loadAll} />
      )}
    </div>
  );
}

function TabButton({
  active,
  onClick,
  icon,
  label,
}: {
  active: boolean;
  onClick: () => void;
  icon: React.ReactNode;
  label: string;
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-medium transition-colors cursor-pointer ${
        active
          ? "bg-[#22242A] text-white border border-[#2E3138]"
          : "text-zinc-400 hover:text-zinc-200 border border-transparent"
      }`}
    >
      {icon}
      {label}
    </button>
  );
}
