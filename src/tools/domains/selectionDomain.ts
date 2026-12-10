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
  textContains: z.string().optional(),
  minLength: z.number().nonnegative().optional(),
  maxLength: z.number().nonnegative().optional(),
  minArea: z.number().nonnegative().optional(),
  maxArea: z.number().nonnegative().optional(),
  apply: z.boolean().optional(),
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
          textContains: args.textContains,
          minLength: args.minLength,
          maxLength: args.maxLength,
          minArea: args.minArea,
          maxArea: args.maxArea,
          apply: args.apply,
          limit: args.limit,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_selection",
      displayName: "Civil 3D Selection",
      description: "Selects model-space entities by window bounds, type/layer, text content, length or area, and can highlight the result in the editor.",
      inputShape: {
        action: z.enum(["select"]),
        windowX1: z.number().optional(),
        windowY1: z.number().optional(),
        windowX2: z.number().optional(),
        windowY2: z.number().optional(),
        crossing: z.boolean().optional(),
        filterType: z.string().optional(),
        filterLayer: z.string().optional(),
        textContains: z.string().optional(),
        minLength: z.number().nonnegative().optional(),
        maxLength: z.number().nonnegative().optional(),
        minArea: z.number().nonnegative().optional(),
        maxArea: z.number().nonnegative().optional(),
        apply: z.boolean().optional(),
        limit: z.number().int().positive().max(5000).optional(),
      },
      supportedActions: ["select"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
