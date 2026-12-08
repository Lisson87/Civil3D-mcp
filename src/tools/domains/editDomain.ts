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

const TrimArgs = z.object({
  action: z.literal("trim"),
  handles: z.array(z.string().min(1)).min(1),
  boundaryHandles: z.array(z.string().min(1)).optional(),
  pickX: z.number(),
  pickY: z.number(),
});

const ExtendArgs = z.object({
  action: z.literal("extend"),
  handles: z.array(z.string().min(1)).min(1),
  boundaryHandles: z.array(z.string().min(1)).optional(),
  pickX: z.number(),
  pickY: z.number(),
});

const FilletArgs = z.object({
  action: z.literal("fillet"),
  handle1: z.string().min(1),
  handle2: z.string().min(1),
  radius: z.number().positive(),
  pick1X: z.number(),
  pick1Y: z.number(),
  pick2X: z.number(),
  pick2Y: z.number(),
  layer: z.string().optional(),
});

const ChamferArgs = z.object({
  action: z.literal("chamfer"),
  handle1: z.string().min(1),
  handle2: z.string().min(1),
  distance1: z.number().positive(),
  distance2: z.number().positive().optional(),
  pick1X: z.number(),
  pick1Y: z.number(),
  pick2X: z.number(),
  pick2Y: z.number(),
  layer: z.string().optional(),
});

const JoinArgs = z.object({
  action: z.literal("join"),
  handles: z.array(z.string().min(1)).min(1),
  tolerance: z.number().positive().optional(),
  layer: z.string().optional(),
});

const ArrayArgs = z.object({
  action: z.literal("array"),
  handles: z.array(z.string().min(1)).min(1),
  mode: z.enum(["rectangular", "polar"]).optional(),
  rows: z.number().int().min(1).optional(),
  columns: z.number().int().min(1).optional(),
  rowSpacing: z.number().optional(),
  columnSpacing: z.number().optional(),
  centerX: z.number().optional(),
  centerY: z.number().optional(),
  totalAngleDeg: z.number().optional(),
  count: z.number().int().min(2).optional(),
  layer: z.string().optional(),
});

const PolylineEditArgs = z.object({
  action: z.literal("polyline"),
  handle: z.string().min(1),
  operation: z.enum(["list_vertices", "set_vertex", "add_vertex", "delete_vertex", "set_bulge", "set_width", "set_closed"]),
  index: z.number().int().min(0).optional(),
  x: z.number().optional(),
  y: z.number().optional(),
  bulge: z.number().optional(),
  startWidth: z.number().nonnegative().optional(),
  endWidth: z.number().nonnegative().optional(),
  closed: z.boolean().optional(),
});

const editActionEnum = ["move", "copy", "rotate", "scale", "mirror", "offset", "trim", "extend", "fillet", "chamfer", "join", "array", "polyline"] as const;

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
  boundaryHandles: z.array(z.string()).optional(),
  pickX: z.number().optional(),
  pickY: z.number().optional(),
  handle1: z.string().optional(),
  handle2: z.string().optional(),
  radius: z.number().optional(),
  pick1X: z.number().optional(),
  pick1Y: z.number().optional(),
  pick2X: z.number().optional(),
  pick2Y: z.number().optional(),
  distance1: z.number().optional(),
  distance2: z.number().optional(),
  tolerance: z.number().optional(),
  mode: z.enum(["rectangular", "polar"]).optional(),
  rows: z.number().int().min(1).optional(),
  columns: z.number().int().min(1).optional(),
  rowSpacing: z.number().optional(),
  columnSpacing: z.number().optional(),
  centerX: z.number().optional(),
  centerY: z.number().optional(),
  totalAngleDeg: z.number().optional(),
  handle: z.string().optional(),
  operation: z.enum(["list_vertices", "set_vertex", "add_vertex", "delete_vertex", "set_bulge", "set_width", "set_closed"]).optional(),
  index: z.number().int().min(0).optional(),
  bulge: z.number().optional(),
  startWidth: z.number().nonnegative().optional(),
  endWidth: z.number().nonnegative().optional(),
  layer: z.string().optional(),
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
    trim: {
      action: "trim",
      inputSchema: TrimArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["trimEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("trimEntities", {
          handles: args.handles,
          boundaryHandles: args.boundaryHandles,
          pickX: args.pickX,
          pickY: args.pickY,
        })),
    },
    extend: {
      action: "extend",
      inputSchema: ExtendArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["extendEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("extendEntities", {
          handles: args.handles,
          boundaryHandles: args.boundaryHandles,
          pickX: args.pickX,
          pickY: args.pickY,
        })),
    },
    fillet: {
      action: "fillet",
      inputSchema: FilletArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["filletEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("filletEntities", {
          handle1: args.handle1,
          handle2: args.handle2,
          radius: args.radius,
          pick1X: args.pick1X,
          pick1Y: args.pick1Y,
          pick2X: args.pick2X,
          pick2Y: args.pick2Y,
          layer: args.layer,
        })),
    },
    chamfer: {
      action: "chamfer",
      inputSchema: ChamferArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["chamferEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("chamferEntities", {
          handle1: args.handle1,
          handle2: args.handle2,
          distance1: args.distance1,
          distance2: args.distance2,
          pick1X: args.pick1X,
          pick1Y: args.pick1Y,
          pick2X: args.pick2X,
          pick2Y: args.pick2Y,
          layer: args.layer,
        })),
    },
    join: {
      action: "join",
      inputSchema: JoinArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["joinEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("joinEntities", {
          handles: args.handles,
          tolerance: args.tolerance,
          layer: args.layer,
        })),
    },
    array: {
      action: "array",
      inputSchema: ArrayArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["arrayEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("arrayEntities", {
          handles: args.handles,
          mode: args.mode,
          rows: args.rows,
          columns: args.columns,
          rowSpacing: args.rowSpacing,
          columnSpacing: args.columnSpacing,
          centerX: args.centerX,
          centerY: args.centerY,
          totalAngleDeg: args.totalAngleDeg,
          count: args.count,
          layer: args.layer,
        })),
    },
    polyline: {
      action: "polyline",
      inputSchema: PolylineEditArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["editPolyline"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("editPolyline", {
          handle: args.handle,
          operation: args.operation,
          index: args.index,
          x: args.x,
          y: args.y,
          bulge: args.bulge,
          startWidth: args.startWidth,
          endWidth: args.endWidth,
          closed: args.closed,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_edit",
      displayName: "Civil 3D Edit",
      description: "Transforms model-space entities: move, copy, rotate, scale, mirror, offset, trim, extend, fillet, chamfer, join, array and polyline vertex editing.",
      inputShape: editInputShape,
      supportedActions: [...editActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
