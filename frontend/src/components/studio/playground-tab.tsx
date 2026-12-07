"use client";

import { useEffect, useRef, useState } from "react";
import {
  Send,
  Plus,
  Trash2,
  Bot,
  User,
  Wrench,
  ArrowRight,
  CheckCircle2,
  AlertCircle,
  Loader2,
  Activity,
} from "lucide-react";
import { api } from "@/lib/api";
import type {
  AgentUsageSummary,
  ConversationSessionDto,
  ExecutionStreamEvent,
  UpsertWorkflowRequest,
} from "@/lib/types";

interface PlaygroundTabProps {
  workflowId: string;
  draft: UpsertWorkflowRequest;
  hasLiveRelease: boolean;
}

interface ChatMessageView {
  id: string;
  role: "User" | "Assistant";
  content: string;
  agentKey?: string | null;
  agentName?: string | null;
}

interface TraceLogItem {
  id: string;
  kind: "agent" | "handoff" | "tool" | "error";
  title: string;
  subtitle?: string;
  source?: string;
  success?: boolean;
  durationMs?: number;
  argsJson?: string;
  resultPreview?: string;
}

export function PlaygroundTab({
  workflowId,
  draft,
  hasLiveRelease,
}: PlaygroundTabProps) {
  const [sessions, setSessions] = useState<ConversationSessionDto[]>([]);
  const [sessionId, setSessionId] = useState<string | null>(null);
  const [messages, setMessages] = useState<ChatMessageView[]>([]);
  const [input, setInput] = useState("");
  const [streaming, setStreaming] = useState(false);
  const [useLiveRelease, setUseLiveRelease] = useState(false);
  const [traces, setTraces] = useState<TraceLogItem[]>([]);
  const [usageSummary, setUsageSummary] = useState<{
    inTokens: number;
    outTokens: number;
    durationMs: number;
    byAgent: AgentUsageSummary[];
  } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const bottomRef = useRef<HTMLDivElement>(null);

  const loadSessions = async () => {
    try {
      setSessions(await api.listSessions(workflowId));
    } catch {
      // ignore initial session list failure
    }
  };

  useEffect(() => {
    loadSessions();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [workflowId]);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [messages, streaming]);

  const startNewSession = () => {
    setSessionId(null);
    setMessages([]);
    setTraces([]);
    setUsageSummary(null);
    setError(null);
  };

  const selectSession = (s: ConversationSessionDto) => {
    setSessionId(s.id);
    setMessages(
      s.messages
        .filter((m) => m.role === "User" || m.role === "Assistant")
        .map((m) => ({
          id: m.id,
          role: m.role === "User" ? "User" : "Assistant",
          content: m.content,
          agentKey: m.agentKey,
          agentName: m.agentName,
        }))
    );
    setTraces([]);
    setUsageSummary(null);
  };

  const handleSend = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!input.trim() || streaming) return;

    const userText = input.trim();
    setInput("");
    setError(null);
    setStreaming(true);
    setTraces([]);
    setUsageSummary(null);

    const userMsgId = `u-${Date.now()}`;
    const assistantMsgId = `a-${Date.now()}`;

    setMessages((prev) => [
      ...prev,
      { id: userMsgId, role: "User", content: userText },
      { id: assistantMsgId, role: "Assistant", content: "", agentName: "Thinking..." },
    ]);

    try {
      await api.streamSandboxChat(
        workflowId,
        {
          sessionId,
          message: userText,
          overrideConfig: useLiveRelease ? null : draft,
          useLiveRelease,
        },
        (ev: ExecutionStreamEvent) => {
          if (ev.type === "run_started" && ev.sessionId) {
            setSessionId(ev.sessionId);
          } else if (ev.type === "agent_started") {
            setTraces((prev) => [
              ...prev,
              {
                id: `ag-${Date.now()}-${Math.random()}`,
                kind: "agent",
                title: `Agent active: ${ev.agentName ?? ev.agentKey}`,
                subtitle: ev.agentKey,
              },
            ]);
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantMsgId
                  ? { ...m, agentKey: ev.agentKey, agentName: ev.agentName }
                  : m
              )
            );
          } else if (ev.type === "handoff") {
            setTraces((prev) => [
              ...prev,
              {
                id: `hf-${Date.now()}-${Math.random()}`,
                kind: "handoff",
                title: `${ev.fromAgentKey} → ${ev.toAgentKey}`,
                subtitle: ev.reason ?? "Transferred",
              },
            ]);
          } else if (ev.type === "delta" && ev.text) {
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantMsgId
                  ? {
                      ...m,
                      content: m.content + ev.text,
                      agentKey: ev.agentKey ?? m.agentKey,
                      agentName: ev.agentName ?? m.agentName,
                    }
                  : m
              )
            );
          } else if (ev.type === "tool_call") {
            setTraces((prev) => [
              ...prev,
              {
                id: ev.callId ?? `tc-${Date.now()}`,
                kind: "tool",
                title: ev.toolName ?? "tool",
                source: ev.source,
                argsJson: ev.argumentsJson,
                subtitle: `Agent: ${ev.agentKey}`,
              },
            ]);
          } else if (ev.type === "tool_result") {
            setTraces((prev) =>
              prev.map((t) =>
                t.id === ev.callId
                  ? { ...t, success: ev.success, durationMs: ev.durationMs, resultPreview: ev.resultPreview }
                  : t
              )
            );
          } else if (ev.type === "done") {
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantMsgId
                  ? { ...m, content: ev.text || m.content, agentKey: ev.finalAgentKey, agentName: ev.finalAgentName }
                  : m
              )
            );
            setUsageSummary({
              inTokens: ev.totalInputTokens ?? 0,
              outTokens: ev.totalOutputTokens ?? 0,
              durationMs: ev.durationMs ?? 0,
              byAgent: ev.agentUsage ?? [],
            });
          } else if (ev.type === "error") {
            setError(ev.message ?? "Execution failed.");
            setTraces((prev) => [
              ...prev,
              { id: `err-${Date.now()}`, kind: "error", title: ev.code ?? "Error", subtitle: ev.message },
            ]);
          }
        }
      );

      await loadSessions();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to stream chat.");
      setMessages((prev) => prev.filter((m) => m.id !== assistantMsgId || m.content));
    } finally {
      setStreaming(false);
    }
  };

  const handleDeleteSession = async (sid: string) => {
    await api.deleteSession(workflowId, sid);
    if (sessionId === sid) startNewSession();
    await loadSessions();
  };

  return (
    <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 h-[calc(100vh-14rem)] min-h-[560px]">
      {/* Sessions Sidebar */}
      <div className="lg:col-span-3 rounded-2xl border border-[#26282E] bg-[#18191D] p-4 flex flex-col">
        <div className="flex items-center justify-between mb-3">
          <span className="text-xs font-semibold text-zinc-300">Chats</span>
          <button
            type="button"
            onClick={startNewSession}
            className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md border border-[#26282E] bg-[#141518] hover:bg-[#22242A] text-xs text-zinc-200 cursor-pointer"
          >
            <Plus className="h-3 w-3" /> New chat
          </button>
        </div>

        <div className="mb-3 p-1.5 rounded-xl border border-[#26282E] bg-[#141518] grid grid-cols-2 gap-1">
          <button
            type="button"
            onClick={() => setUseLiveRelease(false)}
            className={`py-1.5 rounded-lg text-xs font-medium cursor-pointer ${
              !useLiveRelease ? "bg-white text-[#111214]" : "text-zinc-400 hover:text-zinc-200"
            }`}
          >
            Draft
          </button>
          <button
            type="button"
            disabled={!hasLiveRelease}
            onClick={() => setUseLiveRelease(true)}
            className={`py-1.5 rounded-lg text-xs font-medium cursor-pointer disabled:opacity-40 ${
              useLiveRelease ? "bg-emerald-500/20 text-emerald-300" : "text-zinc-400 hover:text-zinc-200"
            }`}
          >
            Live
          </button>
        </div>

        <div className="flex-1 overflow-y-auto space-y-1.5 pr-1">
          {sessions.length === 0 ? (
            <div className="text-xs text-zinc-500 text-center py-6">No saved chats yet.</div>
          ) : (
            sessions.map((s) => (
              <div
                key={s.id}
                onClick={() => selectSession(s)}
                className={`group flex items-center justify-between gap-2 p-2.5 rounded-lg border cursor-pointer text-xs ${
                  sessionId === s.id
                    ? "border-indigo-400 bg-indigo-500/12 text-zinc-100"
                    : "border-[#26282E] bg-[#141518] text-zinc-400 hover:border-[#363944]"
                }`}
              >
                <span className="truncate">{s.title}</span>
                <button
                  type="button"
                  onClick={(e) => {
                    e.stopPropagation();
                    handleDeleteSession(s.id);
                  }}
                  className="opacity-0 group-hover:opacity-100 p-1 text-zinc-500 hover:text-rose-400 cursor-pointer"
                >
                  <Trash2 className="h-3 w-3" />
                </button>
              </div>
            ))
          )}
        </div>
      </div>

      {/* Chat Panel */}
      <div className="lg:col-span-5 rounded-2xl border border-[#26282E] bg-[#18191D] flex flex-col overflow-hidden">
        <div className="px-4 py-3 border-b border-[#26282E] flex items-center justify-between text-xs">
          <span className="font-medium text-zinc-200">Test Chat</span>
          <span className="text-zinc-500">{useLiveRelease ? "Live release" : "Working draft"}</span>
        </div>

        <div className="flex-1 overflow-y-auto p-4 space-y-4">
          {messages.length === 0 ? (
            <div className="h-full flex flex-col items-center justify-center text-center text-zinc-500 space-y-2">
              <Bot className="h-8 w-8 text-zinc-700" />
              <p className="text-sm text-zinc-300">Send a message to test your agents live.</p>
              <p className="text-xs max-w-xs">Replies, handoffs, and tool calls stream in real time.</p>
            </div>
          ) : (
            messages.map((m) => (
              <div key={m.id} className={`flex gap-3 ${m.role === "User" ? "justify-end" : "justify-start"}`}>
                {m.role === "Assistant" && (
                  <div className="h-7 w-7 rounded-lg bg-[#22242A] border border-[#2E3138] flex items-center justify-center text-zinc-300 shrink-0 mt-0.5">
                    <Bot className="h-3.5 w-3.5" />
                  </div>
                )}
                <div
                  className={`max-w-[85%] rounded-2xl px-4 py-2.5 text-sm leading-relaxed whitespace-pre-wrap ${
                    m.role === "User"
                      ? "bg-white text-[#111214] font-medium"
                      : "bg-[#141518] border border-[#26282E] text-zinc-100"
                  }`}
                >
                  {m.role === "Assistant" && m.agentName && (
                    <div className="text-xs font-medium text-indigo-300 mb-1">{m.agentName}</div>
                  )}
                  {m.content || (streaming ? "Thinking..." : "")}
                </div>
                {m.role === "User" && (
                  <div className="h-7 w-7 rounded-lg bg-[#22242A] flex items-center justify-center text-zinc-300 shrink-0 mt-0.5">
                    <User className="h-3.5 w-3.5" />
                  </div>
                )}
              </div>
            ))
          )}
          <div ref={bottomRef} />
        </div>

        {error && (
          <div className="mx-4 mb-2 rounded-lg border border-rose-500/30 bg-rose-500/10 px-3 py-2 text-xs text-rose-200">
            {error}
          </div>
        )}

        <form onSubmit={handleSend} className="p-3 border-t border-[#26282E] flex gap-2">
          <input
            value={input}
            onChange={(e) => setInput(e.target.value)}
            placeholder="Message your agents..."
            className="flex-1 rounded-xl border border-[#26282E] bg-[#111214] px-3.5 py-2.5 text-sm text-zinc-100 focus:border-indigo-400 focus:outline-none"
          />
          <button
            type="submit"
            disabled={streaming || !input.trim()}
            className="px-4 py-2.5 rounded-xl bg-white hover:bg-zinc-200 text-[#111214] font-semibold text-sm disabled:opacity-50 inline-flex items-center gap-1.5 cursor-pointer"
          >
            {streaming ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
          </button>
        </form>
      </div>

      {/* Live Execution Inspector */}
      <div className="lg:col-span-4 rounded-2xl border border-[#26282E] bg-[#18191D] p-4 flex flex-col overflow-hidden">
        <div className="flex items-center justify-between pb-3 border-b border-[#26282E]">
          <div className="flex items-center gap-2 text-xs font-semibold text-zinc-200">
            <Activity className="h-3.5 w-3.5 text-indigo-400" />
            Activity Trace
          </div>
          {usageSummary && (
            <span className="text-xs font-mono text-zinc-400">{usageSummary.durationMs} ms</span>
          )}
        </div>

        <div className="flex-1 overflow-y-auto py-3 space-y-2.5 pr-1">
          {traces.length === 0 ? (
            <div className="text-xs text-zinc-500 text-center py-8">
              Agent switches, handoffs, tool calls, and token counts appear here.
            </div>
          ) : (
            traces.map((t) => (
              <div key={t.id} className="rounded-xl border border-[#26282E] bg-[#141518] p-3 text-xs space-y-1.5">
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-1.5 font-medium text-zinc-200">
                    {t.kind === "handoff" && <ArrowRight className="h-3.5 w-3.5 text-indigo-400" />}
                    {t.kind === "tool" && <Wrench className="h-3.5 w-3.5 text-amber-400" />}
                    {t.kind === "agent" && <Bot className="h-3.5 w-3.5 text-emerald-400" />}
                    {t.kind === "error" && <AlertCircle className="h-3.5 w-3.5 text-rose-400" />}
                    <span className="font-mono">{t.title}</span>
                  </div>

                  {t.kind === "tool" && (
                    <div className="flex items-center gap-1.5">
                      <span className="px-1.5 py-0.5 rounded bg-[#22242A] text-[10px] font-mono uppercase text-zinc-300">
                        {t.source}
                      </span>
                      {t.success !== undefined && (
                        <span>
                          {t.success ? <CheckCircle2 className="h-3.5 w-3.5 text-emerald-400" /> : <AlertCircle className="h-3.5 w-3.5 text-rose-400" />}
                        </span>
                      )}
                    </div>
                  )}
                </div>

                {t.subtitle && <div className="text-xs text-zinc-400">{t.subtitle}</div>}

                {t.argsJson && (
                  <details className="pt-1">
                    <summary className="cursor-pointer text-xs text-indigo-300">
                      Inputs &amp; Result {t.durationMs !== undefined ? `(${t.durationMs} ms)` : ""}
                    </summary>
                    <pre className="mt-1 p-2 rounded bg-[#111214] border border-[#26282E] text-[11px] font-mono text-zinc-300 overflow-x-auto max-h-40">
                      Args: {t.argsJson}
                      {t.resultPreview ? `\nResult: ${t.resultPreview}` : ""}
                    </pre>
                  </details>
                )}
              </div>
            ))
          )}
        </div>

        {usageSummary && (
          <div className="pt-3 border-t border-[#26282E] space-y-2">
            <div className="flex items-center justify-between text-xs font-mono">
              <span className="text-zinc-400">Total Tokens</span>
              <span className="text-indigo-300">
                {usageSummary.inTokens} in / {usageSummary.outTokens} out
              </span>
            </div>
            {usageSummary.byAgent.map((u) => (
              <div key={u.agentKey} className="flex items-center justify-between text-xs font-mono text-zinc-500">
                <span>{u.agentName}</span>
                <span>{u.totalTokens} tok</span>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
