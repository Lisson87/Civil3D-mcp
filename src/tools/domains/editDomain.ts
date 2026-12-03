import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const TargetShape = {
  handles: z.array(z.string().min(1)).optional(),
  filterType: z.string().optional(),
  filterLayer: z.string().optional(),
};

const MoveArgs = z.object({
  action: z.literal("move"),
  ...TargetShape,
  dx: z.number(),
  dy: z.number(),
  dz: z.number().optional(),
});

const CopyArgs = z.object({
  action: z.literal("copy"),
  ...TargetShape,
  dx: z.number(),
  dy: z.number(),
  dz: z.number().optional(),
  count: z.number().int().min(1).max(100).optional(),
});

const RotateArgs = z.object({
  action: z.literal("rotate"),
  ...TargetShape,
  baseX: z.number(),
  baseY: z.number(),
  angleDeg: z.number(),
});

const ScaleArgs = z.object({
  action: z.literal("scale"),
  ...TargetShape,
  baseX: z.number(),
  baseY: z.number(),
  scaleFactor: z.number().positive(),
});

const MirrorArgs = z.object({
  action: z.literal("mirror"),
  ...TargetShape,
  x1: z.number(),
  y1: z.number(),
  x2: z.number(),
  y2: z.number(),
  eraseSource: z.boolean().optional(),
});

const OffsetArgs = z.object({
  action: z.literal("offset"),
  ...TargetShape,
  distance: z.number().positive(),
  sideX: z.number(),
  sideY: z.number(),
});

const editActionEnum = ["move", "copy", "rotate", "scale", "mirror", "offset"] as const;

const editInputShape = {
  action: z.enum(editActionEnum),
  handles: z.array(z.string()).optional(),
  filterType: z.string().optional(),
  filterLayer: z.string().optional(),
  dx: z.number().optional(),
  dy: z.number().optional(),
  dz: z.number().optional(),
  count: z.number().int().min(1).max(100).optional(),
  baseX: z.number().optional(),
  baseY: z.number().optional(),
  angleDeg: z.number().optional(),
  scaleFactor: z.number().optional(),
  x1: z.number().optional(),
  y1: z.number().optional(),
  x2: z.number().optional(),
  y2: z.number().optional(),
  eraseSource: z.boolean().optional(),
  distance: z.number().optional(),
  sideX: z.number().optional(),
  sideY: z.number().optional(),
};

export const EDIT_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "edit",
  actions: {
    move: {
      action: "move",
      inputSchema: MoveArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["moveEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("moveEntities", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          dx: args.dx,
          dy: args.dy,
          dz: args.dz,
        })),
    },
    copy: {
      action: "copy",
      inputSchema: CopyArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["copyEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("copyEntities", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          dx: args.dx,
          dy: args.dy,
          dz: args.dz,
          count: args.count,
        })),
    },
    rotate: {
      action: "rotate",
      inputSchema: RotateArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["rotateEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("rotateEntities", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          baseX: args.baseX,
          baseY: args.baseY,
          angleDeg: args.angleDeg,
        })),
    },
    scale: {
      action: "scale",
      inputSchema: ScaleArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["scaleEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("scaleEntities", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          baseX: args.baseX,
          baseY: args.baseY,
          scaleFactor: args.scaleFactor,
        })),
    },
    mirror: {
      action: "mirror",
      inputSchema: MirrorArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["mirrorEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("mirrorEntities", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          x1: args.x1,
          y1: args.y1,
          x2: args.x2,
          y2: args.y2,
          eraseSource: args.eraseSource ?? false,
        })),
    },
    offset: {
      action: "offset",
      inputSchema: OffsetArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["offsetEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("offsetEntities", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          distance: args.distance,
          sideX: args.sideX,
          sideY: args.sideY,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_edit",
      displayName: "Civil 3D Edit",
      description: "Transforms model-space entities: move, copy, rotate, scale, mirror and offset.",
      inputShape: editInputShape,
      supportedActions: [...editActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
