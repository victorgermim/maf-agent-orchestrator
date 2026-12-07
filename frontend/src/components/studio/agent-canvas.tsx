"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import {
  Background,
  BackgroundVariant,
  BaseEdge,
  Controls,
  EdgeLabelRenderer,
  Handle,
  MarkerType,
  Position,
  ReactFlow,
  getBezierPath,
  useNodesState,
  type Connection,
  type Edge,
  type EdgeProps,
  type EdgeTypes,
  type Node,
  type NodeProps,
  type NodeTypes,
} from "@xyflow/react";
import { Bot, MessageSquare, X } from "lucide-react";
import type { AgentDefinition, OrchestrationMode, UpsertWorkflowRequest } from "@/lib/types";

interface TriggerNodeData extends Record<string, unknown> {
  label: string;
}

interface AgentNodeData extends Record<string, unknown> {
  agent: AgentDefinition;
  isEntry: boolean;
  isSelected: boolean;
  mode: OrchestrationMode;
  orderIndex: number;
  toolLabels: string[];
  allowOutgoing: boolean;
}

interface HandoffEdgeData extends Record<string, unknown> {
  label: string;
  selected: boolean;
  onSelect: () => void;
  onRemove: () => void;
}

type StudioNode = Node<TriggerNodeData, "trigger"> | Node<AgentNodeData, "agent">;
type StudioEdge = Edge<HandoffEdgeData, "handoff"> | Edge;

export function computeDefaultPositions(
  agents: AgentDefinition[],
  mode: OrchestrationMode,
  entryKey: string
): Record<string, { x: number; y: number }> {
  const positions: Record<string, { x: number; y: number }> = {};

  if (mode === "Sequential") {
    agents.forEach((a, idx) => {
      positions[a.key] = { x: 250 + idx * 290, y: 165 };
    });
    return positions;
  }

  if (mode === "Concurrent") {
    const startY = Math.max(40, 210 - (agents.length * 145) / 2);
    agents.forEach((a, idx) => {
      positions[a.key] = { x: 320, y: startY + idx * 145 };
    });
    return positions;
  }

  // Single or Handoff: entry agent first, specialists stacked cleanly to the right
  const entry = agents.find((a) => a.key === entryKey) ?? agents[0];
  const others = agents.filter((a) => a.key !== entry?.key);

  if (entry) {
    const midY = others.length > 1 ? 55 + ((others.length - 1) * 190) / 2 : 165;
    positions[entry.key] = { x: 245, y: midY };
  }

  others.forEach((a, idx) => {
    positions[a.key] = { x: 675, y: 55 + idx * 190 };
  });

  return positions;
}

function TriggerNode({ selected }: NodeProps<Node<TriggerNodeData, "trigger">>) {
  return (
    <div
      className={`w-[164px] rounded-xl border bg-[#18191D] px-3.5 py-3 shadow-sm transition-colors ${
        selected ? "border-indigo-400 ring-1 ring-indigo-400/50" : "border-[#26282E]"
      }`}
    >
      <div className="flex items-center gap-2 text-xs font-semibold text-zinc-100">
        <span className="h-6 w-6 rounded-md bg-[#22242A] border border-[#2E3138] flex items-center justify-center text-zinc-300 shrink-0">
          <MessageSquare className="h-3.5 w-3.5" />
        </span>
        <div>
          <div>Chat / Webhook</div>
          <div className="text-[11px] font-normal text-zinc-400">User message</div>
        </div>
      </div>
      <Handle
        type="source"
        position={Position.Right}
        className="!w-3 !h-3 !bg-[#18191D] !border-2 !border-indigo-400"
      />
    </div>
  );
}

function AgentFlowNode({ data }: NodeProps<Node<AgentNodeData, "agent">>) {
  const { agent, isEntry, isSelected, mode, orderIndex, toolLabels, allowOutgoing } = data;
  const summary = agent.description?.trim() || agent.systemPrompt?.trim() || "Describe what this agent does";

  return (
    <div
      className={`w-[232px] rounded-xl border bg-[#18191D] p-3.5 shadow-md transition-all cursor-grab active:cursor-grabbing ${
        isSelected
          ? "border-indigo-400 ring-1 ring-indigo-400/60"
          : "border-[#26282E] hover:border-[#363944]"
      }`}
    >
      <Handle
        type="target"
        position={Position.Left}
        className="!w-3 !h-3 !bg-[#18191D] !border-2 !border-zinc-500 hover:!border-indigo-400"
      />

      <div className="flex items-center justify-between gap-2 mb-1">
        <div className="flex items-center gap-2 min-w-0">
          <Bot className="h-3.5 w-3.5 text-zinc-400 shrink-0" />
          <span className="text-sm font-semibold text-zinc-100 truncate">
            {agent.name || "Untitled"}
          </span>
        </div>
        {isEntry && (
          <span className="shrink-0 px-2 py-0.5 rounded-full bg-emerald-500/12 border border-emerald-500/30 text-emerald-400 text-[11px] font-medium">
            Start
          </span>
        )}
        {!isEntry && mode === "Sequential" && (
          <span className="shrink-0 px-2 py-0.5 rounded-full bg-[#22242A] text-zinc-300 text-[11px] font-mono">
            #{orderIndex + 1}
          </span>
        )}
      </div>

      <p className="text-xs text-zinc-400 truncate mb-2.5">{summary}</p>

      <div className="flex flex-wrap items-center gap-1">
        {toolLabels.length === 0 ? (
          <span className="text-[11px] text-zinc-500">No tools attached</span>
        ) : (
          <>
            {toolLabels.slice(0, 2).map((label, idx) => (
              <span
                key={`${label}-${idx}`}
                className="px-2 py-0.5 rounded-md bg-[#22242A] text-zinc-200 text-[11px] truncate max-w-[100px]"
              >
                {label}
              </span>
            ))}
            {toolLabels.length > 2 && (
              <span className="px-1.5 py-0.5 text-[11px] text-zinc-400">
                +{toolLabels.length - 2}
              </span>
            )}
          </>
        )}
      </div>

      {allowOutgoing && (
        <Handle
          type="source"
          position={Position.Right}
          className="!w-3 !h-3 !bg-[#18191D] !border-2 !border-indigo-400"
        />
      )}
    </div>
  );
}

function HandoffEdge({
  id,
  sourceX,
  sourceY,
  targetX,
  targetY,
  sourcePosition,
  targetPosition,
  markerEnd,
  data,
}: EdgeProps<Edge<HandoffEdgeData, "handoff">>) {
  const [edgePath, labelX, labelY] = getBezierPath({
    sourceX,
    sourceY,
    sourcePosition,
    targetX,
    targetY,
    targetPosition,
  });

  const isReturnEdge = sourceX > targetX;
  const pillY = labelY + (isReturnEdge ? 18 : -16);
  const selected = Boolean(data?.selected);

  return (
    <>
      <BaseEdge
        id={id}
        path={edgePath}
        markerEnd={markerEnd}
        style={{
          stroke: selected ? "#818CF8" : isReturnEdge ? "#3B3F4A" : "#525663",
          strokeWidth: selected ? 2.4 : isReturnEdge ? 1.4 : 1.9,
          strokeDasharray: isReturnEdge ? "4 4" : undefined,
        }}
      />
      <EdgeLabelRenderer>
        <div
          style={{
            position: "absolute",
            transform: `translate(-50%, -50%) translate(${labelX}px,${pillY}px)`,
            pointerEvents: "all",
          }}
          className="nodrag nopan flex items-center gap-1"
        >
          <button
            type="button"
            onClick={(e) => {
              e.stopPropagation();
              data?.onSelect();
            }}
            className={`px-2.5 py-0.5 rounded-full border text-[11px] font-medium transition-colors cursor-pointer max-w-[125px] truncate ${
              selected
                ? "bg-indigo-500/20 border-indigo-400 text-indigo-200"
                : "bg-[#18191D] border-[#2E3138] text-zinc-300 hover:border-zinc-500"
            }`}
            title="Click to edit transfer rule"
          >
            {data?.label || "Transfer"}
          </button>
          <button
            type="button"
            onClick={(e) => {
              e.stopPropagation();
              data?.onRemove();
            }}
            className="h-5 w-5 rounded-full border border-[#2E3138] bg-[#18191D] text-zinc-400 hover:text-rose-300 hover:border-rose-500/40 flex items-center justify-center cursor-pointer"
            title="Remove connection"
          >
            <X className="h-3 w-3" />
          </button>
        </div>
      </EdgeLabelRenderer>
    </>
  );
}

const NODE_TYPES: NodeTypes = {
  trigger: TriggerNode,
  agent: AgentFlowNode,
};

const EDGE_TYPES: EdgeTypes = {
  handoff: HandoffEdge,
};

interface AgentCanvasProps {
  draft: UpsertWorkflowRequest;
  selectedAgentKey: string;
  selectedRouteIndex: number | null;
  toolNameById: Record<string, string>;
  onSelectAgent: (key: string) => void;
  onSelectRoute: (index: number | null) => void;
  onMoveAgent: (key: string, x: number, y: number) => void;
  onConnectAgents: (fromKey: string, toKey: string) => void;
  onSetEntryAgent: (key: string) => void;
  onRemoveRoute: (index: number) => void;
}

export function AgentCanvas({
  draft,
  selectedAgentKey,
  selectedRouteIndex,
  toolNameById,
  onSelectAgent,
  onSelectRoute,
  onMoveAgent,
  onConnectAgents,
  onSetEntryAgent,
  onRemoveRoute,
}: AgentCanvasProps) {
  const defaultPositions = useMemo(
    () => computeDefaultPositions(draft.agents, draft.mode, draft.entryAgentKey),
    [draft.agents, draft.mode, draft.entryAgentKey]
  );

  const computedNodes = useMemo<StudioNode[]>(() => {
    const entryPos = defaultPositions[draft.entryAgentKey] ?? { x: 255, y: 165 };
    const triggerNode: StudioNode = {
      id: "__trigger__",
      type: "trigger",
      position: { x: 24, y: Math.max(40, entryPos.y + 8) },
      data: { label: "Chat / Webhook" },
      draggable: false,
      selectable: false,
    };

    const agentNodes: StudioNode[] = draft.agents.map((agent, idx) => {
      const def = defaultPositions[agent.key] ?? { x: 280 + idx * 240, y: 160 };
      const toolLabels = [
        ...agent.httpToolIds.map((id) => toolNameById[id] ?? "API"),
        ...agent.mcpToolRefs.map((r) => r.toolName),
        ...agent.builtInToolNames,
      ];
      return {
        id: agent.key,
        type: "agent",
        position: {
          x: agent.positionX ?? def.x,
          y: agent.positionY ?? def.y,
        },
        data: {
          agent,
          isEntry: draft.entryAgentKey === agent.key,
          isSelected: selectedRouteIndex === null && selectedAgentKey === agent.key,
          mode: draft.mode,
          orderIndex: idx,
          toolLabels,
          allowOutgoing: draft.mode === "Handoff" || draft.mode === "Sequential",
        },
      };
    });

    return [triggerNode, ...agentNodes];
  }, [draft.agents, draft.entryAgentKey, draft.mode, defaultPositions, selectedAgentKey, selectedRouteIndex, toolNameById]);

  const [nodes, setNodes, onNodesChange] = useNodesState<StudioNode>(computedNodes);

  useEffect(() => {
    setNodes(computedNodes);
  }, [computedNodes, setNodes]);

  const edges = useMemo<StudioEdge[]>(() => {
    const list: StudioEdge[] = [];
    const entryKey = draft.entryAgentKey || draft.agents[0]?.key;

    if (draft.mode === "Concurrent") {
      draft.agents.forEach((a) => {
        list.push({
          id: `trigger-${a.key}`,
          source: "__trigger__",
          target: a.key,
          animated: true,
          style: { stroke: "#818CF8", strokeWidth: 1.8 },
          markerEnd: { type: MarkerType.ArrowClosed, color: "#818CF8" },
        });
      });
    } else if (entryKey) {
      list.push({
        id: `trigger-${entryKey}`,
        source: "__trigger__",
        target: entryKey,
        animated: true,
        style: { stroke: "#34D399", strokeWidth: 2 },
        markerEnd: { type: MarkerType.ArrowClosed, color: "#34D399" },
      });
    }

    if (draft.mode === "Sequential") {
      for (let i = 0; i < draft.agents.length - 1; i++) {
        list.push({
          id: `seq-${draft.agents[i].key}-${draft.agents[i + 1].key}`,
          source: draft.agents[i].key,
          target: draft.agents[i + 1].key,
          style: { stroke: "#818CF8", strokeWidth: 2 },
          markerEnd: { type: MarkerType.ArrowClosed, color: "#818CF8" },
        });
      }
    } else if (draft.mode === "Handoff") {
      draft.handoffRoutes.forEach((route, idx) => {
        const targetAgent = draft.agents.find((a) => a.key === route.toAgentKey);
        list.push({
          id: `handoff-${idx}-${route.fromAgentKey}-${route.toAgentKey}`,
          type: "handoff",
          source: route.fromAgentKey,
          target: route.toAgentKey,
          markerEnd: {
            type: MarkerType.ArrowClosed,
            color: selectedRouteIndex === idx ? "#818CF8" : "#525663",
          },
          data: {
            label: route.reason?.trim() || (targetAgent ? `To ${targetAgent.name}` : "Transfer"),
            selected: selectedRouteIndex === idx,
            onSelect: () => onSelectRoute(idx),
            onRemove: () => onRemoveRoute(idx),
          },
        });
      });
    }

    return list;
  }, [draft.agents, draft.entryAgentKey, draft.handoffRoutes, draft.mode, onRemoveRoute, onSelectRoute, selectedRouteIndex]);

  const handleConnect = useCallback(
    (conn: Connection) => {
      if (!conn.source || !conn.target || conn.source === conn.target) return;
      if (conn.source === "__trigger__") {
        onSetEntryAgent(conn.target);
        return;
      }
      if (conn.target === "__trigger__") return;
      if (draft.mode === "Handoff") {
        onConnectAgents(conn.source, conn.target);
      }
    },
    [draft.mode, onConnectAgents, onSetEntryAgent]
  );

  return (
    <div className="w-full h-[560px] xl:h-[620px] bg-[#0E0F11]">
      <ReactFlow
        nodes={nodes}
        edges={edges}
        nodeTypes={NODE_TYPES}
        edgeTypes={EDGE_TYPES}
        onNodesChange={onNodesChange}
        onConnect={handleConnect}
        onNodeClick={(_, node) => {
          if (node.id === "__trigger__") return;
          onSelectRoute(null);
          onSelectAgent(node.id);
        }}
        onNodeDragStop={(_, node) => {
          if (node.id === "__trigger__") return;
          onMoveAgent(node.id, Math.round(node.position.x), Math.round(node.position.y));
        }}
        onPaneClick={() => onSelectRoute(null)}
        fitView
        fitViewOptions={{ padding: 0.2 }}
        proOptions={{ hideAttribution: true }}
        forceColorMode="dark"
      >
        <Background variant={BackgroundVariant.Dots} gap={20} size={1} color="rgba(255,255,255,0.12)" />
        <Controls showInteractive={false} />
      </ReactFlow>
    </div>
  );
}
