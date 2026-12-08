import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const HealthResponseSchema = z.object({
  connected: z.boolean(),
  civil3dVersion: z.string().optional(),
  pluginVersion: z.string().optional(),
  drawingLoaded: z.boolean(),
  operationInProgress: z.boolean(),
  currentOperation: z.string().nullable(),
  queueDepth: z.number(),
  queueCapacity: z.number(),
  currentOperationStartedAtUnixMs: z.number().nullable(),
  currentRequestId: z.string().nullable(),
  currentOperationDurationMs: z.number().nullable(),
  memoryUsageMb: z.number(),
  logFilePath: z.string(),
  fileLoggingHealthy: z.boolean(),
  fileLoggingError: z.string().nullable(),
  jobs: z.object({
    total: z.number(),
    running: z.number(),
    completed: z.number(),
    failed: z.number(),
    cancelled: z.number(),
    capacity: z.number(),
    terminalRetentionMinutes: z.number(),
  }),
});

export const PLUGIN_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "plugin",
  actions: {
    health: {
      action: "health",
      inputSchema: z.object({ action: z.literal("health") }),
      responseSchema: HealthResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: false,
      safeForRetry: true,
      pluginMethods: ["getCivil3DHealth"],
      execute: async () => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("getCivil3DHealth", {}),
      ),
    },
    performance_stats: {
      action: "performance_stats",
      inputSchema: z.object({
        action: z.literal("performance_stats"),
        reset: z.boolean().optional(),
        limit: z.number().int().min(1).max(200).optional(),
      }),
      responseSchema: z.object({}).passthrough(),
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: false,
      safeForRetry: true,
      pluginMethods: ["performanceStats"],
      execute: async (args) => await withApplicationConnection(
        async (appClient) => await appClient.sendCommand("performanceStats", { reset: args.reset, limit: args.limit }),
      ),
    },
  },
  exposures: [
    {
      toolName: "civil3d_health",
      displayName: "Civil 3D Health",
      description: "Reports the status of the Civil 3D connection and plugin.",
      inputShape: {},
      supportedActions: ["health"],
      resolveAction: () => ({ action: "health", args: { action: "health" } }),
    },
    {
      toolName: "civil3d_performance",
      displayName: "Civil 3D Performance",
      description: "Reports per-method call counts and timings recorded by the plugin since the last reset.",
      inputShape: {
        action: z.enum(["performance_stats"]),
        reset: z.boolean().optional(),
        limit: z.number().int().min(1).max(200).optional(),
      },
      supportedActions: ["performance_stats"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? "performance_stats"), args: rawArgs }),
    },
  ],
};
