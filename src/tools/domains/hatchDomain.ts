import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();
const Point2DSchema = z.object({ x: z.number(), y: z.number() });

const CreateHatchArgs = z.object({
  action: z.literal("create"),
  pattern: z.string().optional(),
  scale: z.number().positive().optional(),
  angleDeg: z.number().optional(),
  colorIndex: z.number().int().min(0).max(255).optional(),
  layer: z.string().optional(),
  associative: z.boolean().optional(),
  polylineHandle: z.string().optional(),
  points: z.array(Point2DSchema).min(3).optional(),
});

const UpdateHatchArgs = z.object({
  action: z.literal("update"),
  handle: z.string().min(1),
  pattern: z.string().optional(),
  scale: z.number().positive().optional(),
  angleDeg: z.number().optional(),
  colorIndex: z.number().int().min(0).max(255).optional(),
  layer: z.string().optional(),
});

const hatchActionEnum = ["create", "update"] as const;

const hatchInputShape = {
  action: z.enum(hatchActionEnum),
  pattern: z.string().optional(),
  scale: z.number().positive().optional(),
  angleDeg: z.number().optional(),
  colorIndex: z.number().int().min(0).max(255).optional(),
  layer: z.string().optional(),
  associative: z.boolean().optional(),
  polylineHandle: z.string().optional(),
  points: z.array(Point2DSchema).optional(),
  handle: z.string().optional(),
};

export const HATCH_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "hatch",
  actions: {
    create: {
      action: "create",
      inputSchema: CreateHatchArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createHatch"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createHatch", {
          pattern: args.pattern,
          scale: args.scale,
          angleDeg: args.angleDeg,
          colorIndex: args.colorIndex,
          layer: args.layer,
          associative: args.associative,
          polylineHandle: args.polylineHandle,
          points: args.points,
        })),
    },
    update: {
      action: "update",
      inputSchema: UpdateHatchArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["updateHatch"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("updateHatch", {
          handle: args.handle,
          pattern: args.pattern,
          scale: args.scale,
          angleDeg: args.angleDeg,
          colorIndex: args.colorIndex,
          layer: args.layer,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_hatch",
      displayName: "Civil 3D Hatch",
      description: "Creates and updates hatch fills from a closed polyline or an explicit boundary.",
      inputShape: hatchInputShape,
      supportedActions: [...hatchActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
