import type {
  AuthConfigPayload,
  BuiltInToolDescriptor,
  ChannelDto,
  ConversationSessionDto,
  ExecutionStreamEvent,
  GeneratedApiKeyDto,
  HttpToolDto,
  HttpToolExecutionResult,
  LlmConnectionTestResult,
  LlmProviderDto,
  McpDiscoveryResult,
  McpServerDto,
  ToolAuthType,
  UpsertChannelRequest,
  UpsertHttpToolRequest,
  UpsertLlmProviderRequest,
  UpsertMcpServerRequest,
  UpsertWorkflowRequest,
  WebhookHandleResult,
  WorkflowDto,
  WorkflowReleaseDto,
  WorkflowSummaryDto,
} from "./types";

export const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_URL?.replace(/\/+$/, "") || "http://localhost:5080";

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: {
      "Content-Type": "application/json",
      ...(init?.headers ?? {}),
    },
    cache: "no-store",
  });

  if (!res.ok) {
    let message = `Request failed (${res.status})`;
    try {
      const data = await res.json();
      if (Array.isArray(data?.errors) && data.errors.length > 0) {
        message = data.errors.join("; ");
      } else if (data?.title) {
        message = data.title;
      }
    } catch {
      // keep fallback status text
    }
    throw new Error(message);
  }

  if (res.status === 204) {
    return undefined as T;
  }

  return res.json() as Promise<T>;
}

export const api = {
  health: () =>
    request<{ status: string; service: string; framework: string }>("/health"),

  // Providers
  listProviders: () => request<LlmProviderDto[]>("/api/providers"),
  createProvider: (body: UpsertLlmProviderRequest) =>
    request<LlmProviderDto>("/api/providers", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  updateProvider: (id: string, body: UpsertLlmProviderRequest) =>
    request<LlmProviderDto>(`/api/providers/${id}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  deleteProvider: (id: string) =>
    request<void>(`/api/providers/${id}`, { method: "DELETE" }),
  testProvider: (id: string) =>
    request<LlmConnectionTestResult>(`/api/providers/${id}/test`, {
      method: "POST",
    }),

  // Tools
  listBuiltIns: () => request<BuiltInToolDescriptor[]>("/api/tools/builtins"),
  listHttpTools: () => request<HttpToolDto[]>("/api/tools/http"),
  createHttpTool: (body: UpsertHttpToolRequest) =>
    request<HttpToolDto>("/api/tools/http", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  updateHttpTool: (id: string, body: UpsertHttpToolRequest) =>
    request<HttpToolDto>(`/api/tools/http/${id}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  deleteHttpTool: (id: string) =>
    request<void>(`/api/tools/http/${id}`, { method: "DELETE" }),
  testSavedHttpTool: (id: string, args: Record<string, unknown>) =>
    request<HttpToolExecutionResult>(`/api/tools/http/${id}/test`, {
      method: "POST",
      body: JSON.stringify({ arguments: args }),
    }),
  testInlineHttpTool: (
    inlineTool: UpsertHttpToolRequest,
    args: Record<string, unknown>
  ) =>
    request<HttpToolExecutionResult>("/api/tools/http/test-inline", {
      method: "POST",
      body: JSON.stringify({ inlineTool, arguments: args }),
    }),

  // MCP Servers
  listMcpServers: () => request<McpServerDto[]>("/api/tools/mcp"),
  createMcpServer: (body: UpsertMcpServerRequest) =>
    request<McpServerDto>("/api/tools/mcp", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  updateMcpServer: (id: string, body: UpsertMcpServerRequest) =>
    request<McpServerDto>(`/api/tools/mcp/${id}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  deleteMcpServer: (id: string) =>
    request<void>(`/api/tools/mcp/${id}`, { method: "DELETE" }),
  discoverMcpServer: (id: string) =>
    request<McpServerDto>(`/api/tools/mcp/${id}/discover`, { method: "POST" }),
  discoverMcpInline: (payload: {
    endpointUrl: string;
    authType: ToolAuthType;
    authConfig?: AuthConfigPayload | null;
    existingServerId?: string | null;
  }) =>
    request<McpDiscoveryResult>("/api/tools/mcp/discover-inline", {
      method: "POST",
      body: JSON.stringify(payload),
    }),

  // Workflows & Releases
  listWorkflows: () => request<WorkflowSummaryDto[]>("/api/workflows"),
  getWorkflow: (id: string) => request<WorkflowDto>(`/api/workflows/${id}`),
  createWorkflow: (body: UpsertWorkflowRequest) =>
    request<WorkflowDto>("/api/workflows", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  updateWorkflow: (id: string, body: UpsertWorkflowRequest) =>
    request<WorkflowDto>(`/api/workflows/${id}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  deleteWorkflow: (id: string) =>
    request<void>(`/api/workflows/${id}`, { method: "DELETE" }),
  listReleases: (id: string) =>
    request<WorkflowReleaseDto[]>(`/api/workflows/${id}/releases`),
  createRelease: (id: string, notes: string) =>
    request<WorkflowReleaseDto>(`/api/workflows/${id}/releases`, {
      method: "POST",
      body: JSON.stringify({ notes }),
    }),
  activateRelease: (id: string, releaseId: string) =>
    request<WorkflowReleaseDto>(
      `/api/workflows/${id}/releases/${releaseId}/activate`,
      { method: "POST" }
    ),
  generateApiKey: (id: string) =>
    request<GeneratedApiKeyDto>(`/api/workflows/${id}/api-key`, {
      method: "POST",
    }),
  revokeApiKey: (id: string) =>
    request<void>(`/api/workflows/${id}/api-key`, { method: "DELETE" }),
  listSessions: (id: string) =>
    request<ConversationSessionDto[]>(`/api/workflows/${id}/sessions`),
  deleteSession: (id: string, sessionId: string) =>
    request<void>(`/api/workflows/${id}/sessions/${sessionId}`, {
      method: "DELETE",
    }),

  // Messaging Channels (Chatwoot & Generic Webhooks)
  listChannels: () => request<ChannelDto[]>("/api/channels"),
  createChannel: (body: UpsertChannelRequest) =>
    request<ChannelDto>("/api/channels", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  updateChannel: (id: string, body: UpsertChannelRequest) =>
    request<ChannelDto>(`/api/channels/${id}`, {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  deleteChannel: (id: string) =>
    request<void>(`/api/channels/${id}`, { method: "DELETE" }),
  simulateChannel: (id: string, payloadJson: string, sendOutboundReply = false) =>
    request<WebhookHandleResult>(`/api/channels/${id}/simulate`, {
      method: "POST",
      body: JSON.stringify({ payloadJson, sendOutboundReply }),
    }),

  async streamSandboxChat(
    workflowId: string,
    payload: {
      sessionId?: string | null;
      message: string;
      overrideConfig?: UpsertWorkflowRequest | null;
      useLiveRelease?: boolean;
    },
    onEvent: (ev: ExecutionStreamEvent) => void,
    signal?: AbortSignal
  ): Promise<void> {
    const res = await fetch(
      `${API_BASE_URL}/api/workflows/${workflowId}/sandbox/chat/stream`,
      {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(payload),
        signal,
      }
    );

    if (!res.ok || !res.body) {
      let msg = `Stream failed (${res.status})`;
      try {
        const err = await res.json();
        msg = err?.errors?.join("; ") || err?.title || msg;
      } catch {
        // ignore
      }
      throw new Error(msg);
    }

    const reader = res.body.getReader();
    const decoder = new TextDecoder();
    let buffer = "";

    while (true) {
      const { value, done } = await reader.read();
      if (done) break;
      buffer += decoder.decode(value, { stream: true });

      const frames = buffer.split("\n\n");
      buffer = frames.pop() ?? "";

      for (const frame of frames) {
        const lines = frame.split("\n");
        const dataLines = lines
          .filter((l) => l.startsWith("data:"))
          .map((l) => l.slice(5).trimStart());
        if (dataLines.length === 0) continue;

        try {
          const parsed = JSON.parse(dataLines.join("\n")) as ExecutionStreamEvent;
          onEvent(parsed);
        } catch {
          // ignore malformed keep-alive frames
        }
      }
    }
  },
};
