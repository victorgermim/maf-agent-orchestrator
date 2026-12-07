export type OrchestrationMode = "Single" | "Handoff" | "Sequential" | "Concurrent";
export type LlmProviderType = "OpenAI" | "AzureOpenAI" | "OpenAICompatible";
export type ToolAuthType =
  | "None"
  | "Bearer"
  | "ApiKeyHeader"
  | "ApiKeyQuery"
  | "Basic"
  | "CustomHeaders";
export type HttpToolMethod = "GET" | "POST" | "PUT" | "PATCH" | "DELETE";
export type ParameterValueType =
  | "String"
  | "Number"
  | "Integer"
  | "Boolean"
  | "Array"
  | "Object";

export interface KeyValueEntry {
  key: string;
  value: string;
}

export interface AuthConfigPayload {
  bearerToken?: string | null;
  apiKeyName?: string | null;
  apiKeyValue?: string | null;
  username?: string | null;
  password?: string | null;
  customHeaders?: KeyValueEntry[] | null;
}

export interface LlmProviderDto {
  id: string;
  name: string;
  providerType: LlmProviderType;
  baseUrl?: string | null;
  defaultModel: string;
  apiKeyMask?: string | null;
  hasApiKey: boolean;
  isDefault: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertLlmProviderRequest {
  name: string;
  providerType: LlmProviderType;
  baseUrl?: string | null;
  defaultModel: string;
  apiKey?: string | null;
  clearApiKey: boolean;
  isDefault: boolean;
}

export interface LlmConnectionTestResult {
  success: boolean;
  latencyMs: number;
  modelResponded?: string | null;
  preview?: string | null;
  error?: string | null;
}

export interface ToolParameterDefinition {
  name: string;
  type: ParameterValueType;
  description: string;
  required: boolean;
  defaultValue?: string | null;
  enumValues: string[];
}

export interface HttpToolDto {
  id: string;
  name: string;
  displayName: string;
  description: string;
  method: HttpToolMethod;
  urlTemplate: string;
  parameters: ToolParameterDefinition[];
  queryParams: KeyValueEntry[];
  headers: KeyValueEntry[];
  bodyTemplate?: string | null;
  authType: ToolAuthType;
  authMask?: string | null;
  hasAuthSecret: boolean;
  timeoutSeconds: number;
  maxResponseBytes: number;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertHttpToolRequest {
  name: string;
  displayName: string;
  description: string;
  method: HttpToolMethod;
  urlTemplate: string;
  parameters: ToolParameterDefinition[];
  queryParams: KeyValueEntry[];
  headers: KeyValueEntry[];
  bodyTemplate?: string | null;
  authType: ToolAuthType;
  authConfig?: AuthConfigPayload | null;
  clearAuthSecret: boolean;
  timeoutSeconds: number;
  maxResponseBytes: number;
}

export interface HttpToolExecutionResult {
  success: boolean;
  statusCode?: number | null;
  durationMs: number;
  contentType?: string | null;
  body: string;
  truncated: boolean;
  error?: string | null;
}

export interface McpToolDescriptor {
  name: string;
  description: string;
  inputSchemaJson: string;
  enabled: boolean;
}

export interface McpServerDto {
  id: string;
  name: string;
  slug: string;
  description: string;
  endpointUrl: string;
  authType: ToolAuthType;
  authMask?: string | null;
  hasAuthSecret: boolean;
  discoveredTools: McpToolDescriptor[];
  lastDiscoveredAtUtc?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertMcpServerRequest {
  name: string;
  slug: string;
  description: string;
  endpointUrl: string;
  authType: ToolAuthType;
  authConfig?: AuthConfigPayload | null;
  clearAuthSecret: boolean;
  discoveredTools?: McpToolDescriptor[] | null;
}

export interface McpDiscoveryResult {
  success: boolean;
  tools: McpToolDescriptor[];
  error?: string | null;
}

export interface BuiltInToolDescriptor {
  name: string;
  displayName: string;
  description: string;
  parametersSchemaJson: string;
}

export interface McpToolReference {
  serverId: string;
  toolName: string;
}

export interface AgentDefinition {
  key: string;
  name: string;
  description: string;
  systemPrompt: string;
  order: number;
  providerId?: string | null;
  modelOverride?: string | null;
  temperature?: number | null;
  topP?: number | null;
  maxTokens?: number | null;
  httpToolIds: string[];
  mcpToolRefs: McpToolReference[];
  builtInToolNames: string[];
  positionX?: number | null;
  positionY?: number | null;
}

export interface HandoffRouteDefinition {
  fromAgentKey: string;
  toAgentKey: string;
  reason?: string | null;
}

export interface WorkflowSummaryDto {
  id: string;
  name: string;
  slug: string;
  description: string;
  mode: OrchestrationMode;
  agentCount: number;
  liveVersionNumber?: number | null;
  hasApiKey: boolean;
  apiKeyPrefix?: string | null;
  updatedAtUtc: string;
}

export interface WorkflowDto {
  id: string;
  name: string;
  slug: string;
  description: string;
  mode: OrchestrationMode;
  entryAgentKey: string;
  defaultProviderId?: string | null;
  defaultModel?: string | null;
  maxHandoffs: number;
  hasApiKey: boolean;
  apiKeyPrefix?: string | null;
  agents: AgentDefinition[];
  handoffRoutes: HandoffRouteDefinition[];
  liveReleaseId?: string | null;
  liveVersionNumber?: number | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertWorkflowRequest {
  name: string;
  slug: string;
  description: string;
  mode: OrchestrationMode;
  entryAgentKey: string;
  defaultProviderId?: string | null;
  defaultModel?: string | null;
  maxHandoffs: number;
  agents: AgentDefinition[];
  handoffRoutes: HandoffRouteDefinition[];
}

export interface WorkflowReleaseDto {
  id: string;
  workflowId: string;
  versionNumber: number;
  notes: string;
  snapshotJson: string;
  isLive: boolean;
  createdAtUtc: string;
}

export interface GeneratedApiKeyDto {
  apiKey: string;
  prefix: string;
}

export interface AgentUsageSummary {
  agentKey: string;
  agentName: string;
  inputTokens: number;
  outputTokens: number;
  totalTokens: number;
}

export interface ToolTraceItem {
  callId: string;
  agentKey: string;
  toolName: string;
  source: string;
  argumentsJson: string;
  success: boolean;
  durationMs: number;
  resultPreview: string;
}

export interface HandoffTraceItem {
  fromAgentKey: string;
  toAgentKey: string;
  reason?: string | null;
}

export interface ExecutionStreamEvent {
  type:
    | "run_started"
    | "agent_started"
    | "handoff"
    | "delta"
    | "tool_call"
    | "tool_result"
    | "usage"
    | "done"
    | "error";
  sessionId?: string;
  workflowSlug?: string;
  mode?: string;
  releaseVersion?: number | null;
  agentKey?: string;
  agentName?: string;
  fromAgentKey?: string;
  toAgentKey?: string;
  reason?: string | null;
  text?: string;
  callId?: string;
  toolName?: string;
  source?: string;
  argumentsJson?: string;
  success?: boolean;
  durationMs?: number;
  resultPreview?: string;
  inputTokens?: number;
  outputTokens?: number;
  totalTokens?: number;
  finalAgentKey?: string;
  finalAgentName?: string;
  totalInputTokens?: number;
  totalOutputTokens?: number;
  agentUsage?: AgentUsageSummary[];
  toolCalls?: ToolTraceItem[];
  handoffs?: HandoffTraceItem[];
  code?: string;
  message?: string;
}

export interface ConversationMessageDto {
  id: string;
  role: "User" | "Assistant" | "System";
  content: string;
  agentKey?: string | null;
  agentName?: string | null;
  metadataJson?: string | null;
  createdAtUtc: string;
}

export interface ConversationSessionDto {
  id: string;
  workflowId: string;
  releaseVersion?: number | null;
  title: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  messages: ConversationMessageDto[];
}

export type ChannelType = "Chatwoot" | "GenericWebhook";

export interface ChatwootChannelConfig {
  baseUrl: string;
  accountId?: number | null;
  ignoreNonIncoming: boolean;
  onlyWhenStatuses: string[];
  sendPrivateNoteOnError: boolean;
}

export interface GenericWebhookChannelConfig {
  messagePath: string;
  sessionIdPath: string;
  messageIdPath?: string | null;
  eventFilterPath?: string | null;
  eventFilterValue?: string | null;
  contextMappings: KeyValueEntry[];
  replyUrlTemplate?: string | null;
  replyMethod: HttpToolMethod;
  replyHeaders: KeyValueEntry[];
  replyBodyTemplate?: string | null;
}

export interface ChannelDto {
  id: string;
  name: string;
  slug: string;
  description: string;
  channelType: ChannelType;
  workflowId: string;
  useWorkingDraft: boolean;
  enabled: boolean;
  asyncProcessing: boolean;
  inboundSecretMask?: string | null;
  hasInboundSecret: boolean;
  authType: ToolAuthType;
  authMask?: string | null;
  hasAuthSecret: boolean;
  chatwootConfig: ChatwootChannelConfig;
  genericConfig: GenericWebhookChannelConfig;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface UpsertChannelRequest {
  name: string;
  slug: string;
  description: string;
  channelType: ChannelType;
  workflowId: string;
  useWorkingDraft: boolean;
  enabled: boolean;
  asyncProcessing: boolean;
  inboundSecret?: string | null;
  clearInboundSecret: boolean;
  authType: ToolAuthType;
  authConfig?: AuthConfigPayload | null;
  clearAuthSecret: boolean;
  chatwootConfig?: ChatwootChannelConfig;
  genericConfig?: GenericWebhookChannelConfig;
}

export interface WebhookHandleResult {
  status: string;
  reason?: string | null;
  sessionId?: string | null;
  externalSessionId?: string | null;
  externalMessageId?: string | null;
  replyText?: string | null;
  agentName?: string | null;
  replyDispatched: boolean;
}
