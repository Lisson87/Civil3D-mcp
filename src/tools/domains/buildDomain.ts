import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const PointPair = z.array(z.number()).length(2);

const WallArgs = z.object({
  action: z.literal("wall"),
  points: z.array(PointPair).min(2),
  thickness: z.number().positive(),
  closed: z.boolean().optional(),
  outline: z.boolean().optional(),
  layer: z.string().optional(),
});

const OpeningArgs = z.object({
  action: z.literal("opening"),
  x: z.number(),
  y: z.number(),
  angleDeg: z.number().optional(),
  width: z.number().positive(),
  thickness: z.number().positive(),
  type: z.enum(["window", "door", "gap"]).optional(),
  layer: z.string().optional(),
});

const RoomArgs = z.object({
  action: z.literal("room"),
  x1: z.number(),
  y1: z.number(),
  x2: z.number(),
  y2: z.number(),
  name: z.string().optional(),
  label: z.boolean().optional(),
  textHeight: z.number().positive().optional(),
  layer: z.string().optional(),
});

const AxesGridArgs = z.object({
  action: z.literal("axes_grid"),
  x: z.number(),
  y: z.number(),
  width: z.number().positive(),
  height: z.number().positive(),
  xCount: z.number().int().min(1).max(50).optional(),
  xSpacing: z.number().positive(),
  yCount: z.number().int().min(1).max(50).optional(),
  ySpacing: z.number().positive(),
  markRadius: z.number().positive().optional(),
  textHeight: z.number().positive().optional(),
  layer: z.string().optional(),
});

const DimensionChainArgs = z.object({
  action: z.literal("dimension_chain"),
  points: z.array(PointPair).min(2),
  offset: z.number(),
  layer: z.string().optional(),
});

const StairArgs = z.object({
  action: z.literal("stair"),
  x: z.number(),
  y: z.number(),
  angleDeg: z.number().optional(),
  steps: z.number().int().min(2).max(100),
  tread: z.number().positive(),
  width: z.number().positive(),
  layer: z.string().optional(),
});

const FrameArgs = z.object({
  action: z.literal("frame"),
  x: z.number(),
  y: z.number(),
  format: z.enum(["A4", "A3", "A2", "A1"]).optional(),
  orientation: z.enum(["landscape", "portrait"]).optional(),
  unit: z.enum(["mm", "drawing"]).optional(),
  project: z.string().optional(),
  title: z.string().optional(),
  sheetNumber: z.string().optional(),
  scale: z.string().optional(),
  layer: z.string().optional(),
});

const buildActionEnum = ["wall", "opening", "room", "axes_grid", "dimension_chain", "stair", "frame"] as const;

const buildInputShape = {
  action: z.enum(buildActionEnum),
  format: z.enum(["A4", "A3", "A2", "A1"]).optional(),
  orientation: z.enum(["landscape", "portrait"]).optional(),
  unit: z.enum(["mm", "drawing"]).optional(),
  project: z.string().optional(),
  title: z.string().optional(),
  sheetNumber: z.string().optional(),
  scale: z.string().optional(),
  points: z.array(PointPair).optional(),
  thickness: z.number().optional(),
  closed: z.boolean().optional(),
  outline: z.boolean().optional(),
  layer: z.string().optional(),
  x: z.number().optional(),
  y: z.number().optional(),
  angleDeg: z.number().optional(),
  width: z.number().optional(),
  type: z.enum(["window", "door", "gap"]).optional(),
  x1: z.number().optional(),
  y1: z.number().optional(),
  x2: z.number().optional(),
  y2: z.number().optional(),
  name: z.string().optional(),
  label: z.boolean().optional(),
  textHeight: z.number().optional(),
  height: z.number().optional(),
  xCount: z.number().int().optional(),
  xSpacing: z.number().optional(),
  yCount: z.number().int().optional(),
  ySpacing: z.number().optional(),
  markRadius: z.number().optional(),
  offset: z.number().optional(),
  steps: z.number().int().optional(),
  tread: z.number().optional(),
};

export const BUILD_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "build",
  actions: {
    wall: {
      action: "wall",
      inputSchema: WallArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["buildWall"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("buildWall", {
          points: args.points,
          thickness: args.thickness,
          closed: args.closed,
          outline: args.outline,
          layer: args.layer,
        })),
    },
    opening: {
      action: "opening",
      inputSchema: OpeningArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["buildOpening"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("buildOpening", {
          x: args.x,
          y: args.y,
          angleDeg: args.angleDeg,
          width: args.width,
          thickness: args.thickness,
          type: args.type,
          layer: args.layer,
        })),
    },
    room: {
      action: "room",
      inputSchema: RoomArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["buildRoom"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("buildRoom", {
          x1: args.x1,
          y1: args.y1,
          x2: args.x2,
          y2: args.y2,
          name: args.name,
          label: args.label,
          textHeight: args.textHeight,
          layer: args.layer,
        })),
    },
    axes_grid: {
      action: "axes_grid",
      inputSchema: AxesGridArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["buildAxesGrid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("buildAxesGrid", {
          x: args.x,
          y: args.y,
          width: args.width,
          height: args.height,
          xCount: args.xCount,
          xSpacing: args.xSpacing,
          yCount: args.yCount,
          ySpacing: args.ySpacing,
          markRadius: args.markRadius,
          textHeight: args.textHeight,
          layer: args.layer,
        })),
    },
    dimension_chain: {
      action: "dimension_chain",
      inputSchema: DimensionChainArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["buildDimensionChain"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("buildDimensionChain", {
          points: args.points,
          offset: args.offset,
          layer: args.layer,
        })),
    },
    stair: {
      action: "stair",
      inputSchema: StairArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["buildStair"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("buildStair", {
          x: args.x,
          y: args.y,
          angleDeg: args.angleDeg,
          steps: args.steps,
          tread: args.tread,
          width: args.width,
          layer: args.layer,
        })),
    },
    frame: {
      action: "frame",
      inputSchema: FrameArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["buildFrame"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("buildFrame", {
          x: args.x,
          y: args.y,
          format: args.format,
          orientation: args.orientation,
          unit: args.unit,
          project: args.project,
          title: args.title,
          sheetNumber: args.sheetNumber,
          scale: args.scale,
          layer: args.layer,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_build",
      displayName: "Civil 3D Build",
      description: "Draws building-plan primitives in one call: walls with thickness, window/door openings, rooms with area labels, axis grids with marks, dimension chains and stairs.",
      inputShape: buildInputShape,
      supportedActions: [...buildActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
