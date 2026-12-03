import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const SelectArgs = z.object({
  action: z.literal("select"),
  windowX1: z.number().optional(),
  windowY1: z.number().optional(),
  windowX2: z.number().optional(),
  windowY2: z.number().optional(),
  crossing: z.boolean().optional(),
  filterType: z.string().optional(),
  filterLayer: z.string().optional(),
  limit: z.number().int().positive().max(5000).optional(),
});

export const SELECTION_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "selection",
  actions: {
    select: {
      action: "select",
      inputSchema: SelectArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["selectEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("selectEntities", {
          windowX1: args.windowX1,
          windowY1: args.windowY1,
          windowX2: args.windowX2,
          windowY2: args.windowY2,
          crossing: args.crossing ?? false,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          limit: args.limit,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_selection",
      displayName: "Civil 3D Selection",
      description: "Selects model-space entities by window bounds and type/layer filters, returning handles for follow-up edits.",
      inputShape: {
        action: z.enum(["select"]),
        windowX1: z.number().optional(),
        windowY1: z.number().optional(),
        windowX2: z.number().optional(),
        windowY2: z.number().optional(),
        crossing: z.boolean().optional(),
        filterType: z.string().optional(),
        filterLayer: z.string().optional(),
        limit: z.number().int().positive().max(5000).optional(),
      },
      supportedActions: ["select"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
