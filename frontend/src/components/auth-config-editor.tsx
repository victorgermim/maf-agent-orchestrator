"use client";

import { Plus, Trash2, Shield } from "lucide-react";
import type { AuthConfigPayload, KeyValueEntry, ToolAuthType } from "@/lib/types";

interface AuthConfigEditorProps {
  authType: ToolAuthType;
  onAuthTypeChange: (type: ToolAuthType) => void;
  authConfig: AuthConfigPayload;
  onAuthConfigChange: (next: AuthConfigPayload) => void;
  hasExistingSecret?: boolean;
  existingMask?: string | null;
  clearSecret: boolean;
  onClearSecretChange: (clear: boolean) => void;
  allowedTypes?: ToolAuthType[];
}

const ALL_AUTH_TYPES: { value: ToolAuthType; label: string }[] = [
  { value: "None", label: "No Auth" },
  { value: "Bearer", label: "Bearer Token" },
  { value: "ApiKeyHeader", label: "API Key (Header)" },
  { value: "ApiKeyQuery", label: "API Key (Query)" },
  { value: "Basic", label: "Basic Auth" },
  { value: "CustomHeaders", label: "Custom Headers" },
];

const FIELD_CLS =
  "w-full rounded-lg border border-[#26282E] bg-[#111214] px-3 py-2 text-sm text-zinc-100 focus:border-indigo-400 focus:outline-none";

export function AuthConfigEditor({
  authType,
  onAuthTypeChange,
  authConfig,
  onAuthConfigChange,
  hasExistingSecret,
  existingMask,
  clearSecret,
  onClearSecretChange,
  allowedTypes,
}: AuthConfigEditorProps) {
  const options = allowedTypes
    ? ALL_AUTH_TYPES.filter((t) => allowedTypes.includes(t.value))
    : ALL_AUTH_TYPES;

  const customHeaders: KeyValueEntry[] = authConfig.customHeaders ?? [];

  return (
    <div className="space-y-3 rounded-xl border border-[#26282E] bg-[#141518] p-4">
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-2 text-xs font-semibold text-zinc-200">
          <Shield className="h-3.5 w-3.5 text-indigo-400" />
          Authentication
        </div>
        {hasExistingSecret && authType !== "None" && (
          <label className="flex items-center gap-2 text-xs text-zinc-400 cursor-pointer">
            <input
              type="checkbox"
              checked={clearSecret}
              onChange={(e) => onClearSecretChange(e.target.checked)}
              className="rounded border-[#26282E] bg-[#111214]"
            />
            Clear saved secret ({existingMask ?? "stored"})
          </label>
        )}
      </div>

      <div>
        <label className="block text-xs text-zinc-400 mb-1">Auth Scheme</label>
        <select
          value={authType}
          onChange={(e) => onAuthTypeChange(e.target.value as ToolAuthType)}
          className={FIELD_CLS}
        >
          {options.map((opt) => (
            <option key={opt.value} value={opt.value}>
              {opt.label}
            </option>
          ))}
        </select>
      </div>

      {authType === "Bearer" && (
        <div>
          <label className="block text-xs text-zinc-400 mb-1">
            Bearer Token{" "}
            {hasExistingSecret && !clearSecret && (
              <span className="text-zinc-500">(leave blank to keep)</span>
            )}
          </label>
          <input
            type="password"
            value={authConfig.bearerToken ?? ""}
            onChange={(e) =>
              onAuthConfigChange({ ...authConfig, bearerToken: e.target.value })
            }
            placeholder={existingMask ?? "eyJhbGciOi..."}
            className={`${FIELD_CLS} font-mono`}
          />
        </div>
      )}

      {(authType === "ApiKeyHeader" || authType === "ApiKeyQuery") && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          <div>
            <label className="block text-xs text-zinc-400 mb-1">
              {authType === "ApiKeyHeader" ? "Header Name" : "Query Parameter Name"}
            </label>
            <input
              type="text"
              value={authConfig.apiKeyName ?? ""}
              onChange={(e) =>
                onAuthConfigChange({ ...authConfig, apiKeyName: e.target.value })
              }
              placeholder={authType === "ApiKeyHeader" ? "X-API-Key" : "api_key"}
              className={`${FIELD_CLS} font-mono`}
            />
          </div>
          <div>
            <label className="block text-xs text-zinc-400 mb-1">
              API Key Value{" "}
              {hasExistingSecret && !clearSecret && (
                <span className="text-zinc-500">(leave blank to keep)</span>
              )}
            </label>
            <input
              type="password"
              value={authConfig.apiKeyValue ?? ""}
              onChange={(e) =>
                onAuthConfigChange({ ...authConfig, apiKeyValue: e.target.value })
              }
              placeholder={existingMask ?? "sk_live_..."}
              className={`${FIELD_CLS} font-mono`}
            />
          </div>
        </div>
      )}

      {authType === "Basic" && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          <div>
            <label className="block text-xs text-zinc-400 mb-1">Username</label>
            <input
              type="text"
              value={authConfig.username ?? ""}
              onChange={(e) =>
                onAuthConfigChange({ ...authConfig, username: e.target.value })
              }
              className={`${FIELD_CLS} font-mono`}
            />
          </div>
          <div>
            <label className="block text-xs text-zinc-400 mb-1">Password</label>
            <input
              type="password"
              value={authConfig.password ?? ""}
              onChange={(e) =>
                onAuthConfigChange({ ...authConfig, password: e.target.value })
              }
              className={`${FIELD_CLS} font-mono`}
            />
          </div>
        </div>
      )}

      {authType === "CustomHeaders" && (
        <div className="space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs text-zinc-400">Encrypted Auth Headers</span>
            <button
              type="button"
              onClick={() =>
                onAuthConfigChange({
                  ...authConfig,
                  customHeaders: [...customHeaders, { key: "", value: "" }],
                })
              }
              className="inline-flex items-center gap-1 text-xs text-indigo-300 hover:text-indigo-200 cursor-pointer"
            >
              <Plus className="h-3.5 w-3.5" /> Add Header
            </button>
          </div>
          {customHeaders.map((h, idx) => (
            <div key={idx} className="flex gap-2">
              <input
                type="text"
                placeholder="Header Name"
                value={h.key}
                onChange={(e) => {
                  const next = [...customHeaders];
                  next[idx] = { ...h, key: e.target.value };
                  onAuthConfigChange({ ...authConfig, customHeaders: next });
                }}
                className="flex-1 rounded-lg border border-[#26282E] bg-[#111214] px-3 py-1.5 text-xs font-mono text-zinc-100 focus:border-indigo-400 focus:outline-none"
              />
              <input
                type="password"
                placeholder="Header Value"
                value={h.value}
                onChange={(e) => {
                  const next = [...customHeaders];
                  next[idx] = { ...h, value: e.target.value };
                  onAuthConfigChange({ ...authConfig, customHeaders: next });
                }}
                className="flex-1 rounded-lg border border-[#26282E] bg-[#111214] px-3 py-1.5 text-xs font-mono text-zinc-100 focus:border-indigo-400 focus:outline-none"
              />
              <button
                type="button"
                onClick={() => {
                  const next = customHeaders.filter((_, i) => i !== idx);
                  onAuthConfigChange({ ...authConfig, customHeaders: next });
                }}
                className="p-1.5 text-zinc-500 hover:text-rose-400 cursor-pointer"
              >
                <Trash2 className="h-4 w-4" />
              </button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
