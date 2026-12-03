import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const AuditArgs = z.object({
  action: z.literal("run"),
  zeroLengthTolerance: z.number().nonnegative().optional(),
  minTextHeight: z.number().nonnegative().optional(),
});

export const AUDIT_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "audit",
  actions: {
    run: {
      action: "run",
      inputSchema: AuditArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "analyze", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["auditDrawing"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("auditDrawing", {
          zeroLengthTolerance: args.zeroLengthTolerance,
          minTextHeight: args.minTextHeight,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_audit",
      displayName: "Civil 3D Audit",
      description: "Summarizes the drawing and reports common issues: zero-length and duplicate lines, unclosed contours, entities on layer 0, text-height outliers and invalid hatches.",
      inputShape: {
        action: z.enum(["run"]),
        zeroLengthTolerance: z.number().nonnegative().optional(),
        minTextHeight: z.number().nonnegative().optional(),
      },
      supportedActions: ["run"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
