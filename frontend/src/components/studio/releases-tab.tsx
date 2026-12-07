"use client";

import { useEffect, useState } from "react";
import { Rocket, KeyRound, Copy, Check, RotateCcw, Trash2, Code2 } from "lucide-react";
import { api, API_BASE_URL } from "@/lib/api";
import type { WorkflowDto, WorkflowReleaseDto } from "@/lib/types";

interface ReleasesTabProps {
  workflow: WorkflowDto;
  onWorkflowUpdated: () => Promise<void>;
}

export function ReleasesTab({
  workflow,
  onWorkflowUpdated,
}: ReleasesTabProps) {
  const [releases, setReleases] = useState<WorkflowReleaseDto[]>([]);
  const [notes, setNotes] = useState("");
  const [deploying, setDeploying] = useState(false);
  const [generatedKey, setGeneratedKey] = useState<string | null>(null);
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadReleases = async () => {
    try {
      setReleases(await api.listReleases(workflow.id));
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to load releases.");
    }
  };

  useEffect(() => {
    loadReleases();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [workflow.id]);

  const handleCreateRelease = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      setDeploying(true);
      setError(null);
      await api.createRelease(workflow.id, notes);
      setNotes("");
      await loadReleases();
      await onWorkflowUpdated();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to create release.");
    } finally {
      setDeploying(false);
    }
  };

  const handleActivate = async (releaseId: string) => {
    try {
      setError(null);
      await api.activateRelease(workflow.id, releaseId);
      await loadReleases();
      await onWorkflowUpdated();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to activate release.");
    }
  };

  const handleGenerateKey = async () => {
    try {
      setError(null);
      const res = await api.generateApiKey(workflow.id);
      setGeneratedKey(res.apiKey);
      await onWorkflowUpdated();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to generate API key.");
    }
  };

  const handleRevokeKey = async () => {
    if (!confirm("Revoke this workflow's API key?")) return;
    try {
      await api.revokeApiKey(workflow.id);
      setGeneratedKey(null);
      await onWorkflowUpdated();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Failed to revoke API key.");
    }
  };

  const copyText = async (id: string, text: string) => {
    await navigator.clipboard.writeText(text);
    setCopiedId(id);
    setTimeout(() => setCopiedId(null), 2000);
  };

  const liveEndpoint = `${API_BASE_URL}/api/v1/workflows/${workflow.slug}/chat`;
  const liveStreamEndpoint = `${API_BASE_URL}/api/v1/workflows/${workflow.slug}/chat/stream`;
  const keyHeader = workflow.hasApiKey
    ? `  -H "X-API-Key: ${generatedKey ?? "<YOUR_WORKFLOW_API_KEY>"}" \\\n`
    : "";

  const curlSnippet = `curl -N -X POST "${liveStreamEndpoint}" \\\n  -H "Content-Type: application/json" \\\n${keyHeader}  -d '{\n    "externalSessionId": "channel:conv-123",\n    "message": "Hello! What can you help me with?",\n    "context": { "customerName": "Alice" }\n  }'`;

  const tsSnippet = `const res = await fetch("${liveEndpoint}", {\n  method: "POST",\n  headers: {\n    "Content-Type": "application/json",${
    workflow.hasApiKey
      ? `\n    "X-API-Key": "${generatedKey ?? "<YOUR_WORKFLOW_API_KEY>"}",`
      : ""
  }\n  },\n  body: JSON.stringify({\n    externalSessionId: "channel:conv-123",\n    message: "Hello!",\n    context: { customerName: "Alice" },\n  }),\n});\nconst data = await res.json();\nconsole.log(data.finalAgentName, data.text);`;

  const csharpSnippet = `using System.Net.Http.Json;\n\nusing var client = new HttpClient();\n${
    workflow.hasApiKey
      ? `client.DefaultRequestHeaders.Add("X-API-Key", "${generatedKey ?? "<YOUR_WORKFLOW_API_KEY>"}");\n`
      : ""
  }var res = await client.PostAsJsonAsync("${liveEndpoint}", new {\n  externalSessionId = "channel:conv-123",\n  message = "Hello!",\n  context = new Dictionary<string, string> { ["customerName"] = "Alice" }\n});\nvar body = await res.Content.ReadAsStringAsync();\nConsole.WriteLine(body);`;

  return (
    <div className="space-y-6">
      {error && (
        <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-200">
          {error}
        </div>
      )}

      <section className="rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-4">
        <div>
          <h3 className="text-base font-semibold text-zinc-100">Publish Version</h3>
          <p className="text-xs text-zinc-400 mt-0.5">
            Save a live snapshot so you can keep editing safely or roll back anytime.
          </p>
        </div>

        <form onSubmit={handleCreateRelease} className="flex flex-col sm:flex-row gap-3">
          <input
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            placeholder="What changed in this version? (optional)"
            className="flex-1 rounded-lg border border-[#26282E] bg-[#111214] px-3 py-2 text-sm text-zinc-100 focus:border-indigo-400 focus:outline-none"
          />
          <button
            type="submit"
            disabled={deploying}
            className="inline-flex items-center justify-center gap-2 px-4 py-2 rounded-lg bg-white hover:bg-zinc-200 text-[#111214] font-semibold text-sm disabled:opacity-50 cursor-pointer shrink-0"
          >
            <Rocket className="h-4 w-4" />
            {deploying ? "Publishing..." : "Publish New Version"}
          </button>
        </form>

        <div className="space-y-2 pt-2">
          {releases.length === 0 ? (
            <div className="rounded-xl border border-dashed border-[#26282E] p-6 text-center text-xs text-zinc-500">
              No versions published yet.
            </div>
          ) : (
            releases.map((rel) => (
              <div
                key={rel.id}
                className={`rounded-xl border p-4 flex flex-col gap-2 ${
                  rel.isLive
                    ? "border-emerald-500/35 bg-emerald-500/8"
                    : "border-[#26282E] bg-[#141518]"
                }`}
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2.5">
                    <span className="font-mono text-sm font-semibold text-zinc-100">v{rel.versionNumber}</span>
                    {rel.isLive && (
                      <span className="px-2 py-0.5 rounded-full bg-emerald-500/15 text-emerald-400 text-xs font-medium">
                        Live
                      </span>
                    )}
                    <span className="text-xs text-zinc-400">{rel.notes || "No release notes"}</span>
                  </div>

                  <div className="flex items-center gap-2">
                    <span className="text-xs font-mono text-zinc-500">
                      {new Date(rel.createdAtUtc).toLocaleString()}
                    </span>
                    {!rel.isLive && (
                      <button
                        type="button"
                        onClick={() => handleActivate(rel.id)}
                        className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md border border-[#26282E] bg-[#18191D] hover:bg-[#22242A] text-xs text-zinc-200 cursor-pointer"
                      >
                        <RotateCcw className="h-3 w-3 text-indigo-400" /> Set Live
                      </button>
                    )}
                  </div>
                </div>

                <details className="text-xs text-zinc-400">
                  <summary className="cursor-pointer inline-flex items-center gap-1 hover:text-zinc-200">
                    <Code2 className="h-3.5 w-3.5" /> View Snapshot JSON
                  </summary>
                  <pre className="mt-2 p-3 rounded-lg bg-[#111214] border border-[#26282E] font-mono text-xs text-zinc-300 overflow-x-auto max-h-60">
                    {JSON.stringify(JSON.parse(rel.snapshotJson), null, 2)}
                  </pre>
                </details>
              </div>
            ))
          )}
        </div>
      </section>

      <section className="rounded-2xl border border-[#26282E] bg-[#18191D] p-6 space-y-5">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#26282E] pb-4">
          <div>
            <div className="flex items-center gap-2 text-base font-semibold text-zinc-100">
              <KeyRound className="h-4 w-4 text-indigo-400" />
              API Access &amp; Code Examples
            </div>
            <p className="text-xs text-zinc-400 mt-0.5">
              Call your live workflow from any app or webhook.
            </p>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={handleGenerateKey}
              className="px-3.5 py-2 rounded-lg border border-[#26282E] bg-[#141518] hover:bg-[#22242A] text-xs font-medium text-zinc-200 cursor-pointer"
            >
              {workflow.hasApiKey ? "Rotate API Key" : "Generate API Key"}
            </button>
            {workflow.hasApiKey && (
              <button
                type="button"
                onClick={handleRevokeKey}
                className="inline-flex items-center gap-1 px-3 py-2 rounded-lg border border-rose-500/30 text-xs text-rose-300 hover:bg-rose-500/10 cursor-pointer"
              >
                <Trash2 className="h-3.5 w-3.5" /> Revoke
              </button>
            )}
          </div>
        </div>

        {generatedKey && (
          <div className="rounded-xl border border-amber-500/35 bg-amber-500/10 p-4 space-y-2">
            <div className="text-xs font-semibold text-amber-200">
              Copy your API key now — it will not be shown again:
            </div>
            <div className="flex items-center justify-between gap-2 bg-[#111214] rounded-lg px-3 py-2 border border-[#26282E]">
              <code className="font-mono text-xs text-amber-300 break-all">{generatedKey}</code>
              <button
                type="button"
                onClick={() => copyText("key", generatedKey)}
                className="text-xs text-zinc-300 hover:text-white shrink-0 cursor-pointer"
              >
                {copiedId === "key" ? <Check className="h-4 w-4 text-emerald-400" /> : <Copy className="h-4 w-4" />}
              </button>
            </div>
          </div>
        )}

        <div className="text-xs text-zinc-400 font-mono">
          Auth Status:{" "}
          {workflow.hasApiKey ? (
            <span className="text-amber-300">Protected ({workflow.apiKeyPrefix}...)</span>
          ) : (
            <span className="text-zinc-300">Open (no API key required)</span>
          )}
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
          <SnippetBox title="cURL (Streaming SSE)" code={curlSnippet} copied={copiedId === "curl"} onCopy={() => copyText("curl", curlSnippet)} />
          <SnippetBox title="TypeScript" code={tsSnippet} copied={copiedId === "ts"} onCopy={() => copyText("ts", tsSnippet)} />
          <SnippetBox title="C# (HttpClient)" code={csharpSnippet} copied={copiedId === "cs"} onCopy={() => copyText("cs", csharpSnippet)} />
        </div>
      </section>
    </div>
  );
}

function SnippetBox({
  title,
  code,
  copied,
  onCopy,
}: {
  title: string;
  code: string;
  copied: boolean;
  onCopy: () => void;
}) {
  return (
    <div className="rounded-xl border border-[#26282E] bg-[#141518] p-4 space-y-2">
      <div className="flex items-center justify-between">
        <span className="text-xs font-semibold text-zinc-200">{title}</span>
        <button
          type="button"
          onClick={onCopy}
          className="inline-flex items-center gap-1 text-xs text-indigo-300 hover:text-indigo-200 cursor-pointer"
        >
          {copied ? <><Check className="h-3.5 w-3.5 text-emerald-400" /> Copied</> : <><Copy className="h-3.5 w-3.5" /> Copy</>}
        </button>
      </div>
      <pre className="text-xs font-mono text-zinc-300 overflow-x-auto leading-relaxed">{code}</pre>
    </div>
  );
}
