import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const Point2 = z.object({ x: z.number(), y: z.number(), z: z.number().optional() });
const PointList = z.array(Point2).min(3);

const CreateBoxArgs = z.object({
  action: z.literal("create_box"),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  length: z.number().positive(),
  width: z.number().positive(),
  height: z.number().positive(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const CreateCylinderArgs = z.object({
  action: z.literal("create_cylinder"),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  radius: z.number().positive(),
  height: z.number().positive(),
  topRadius: z.number().nonnegative().optional(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const CreateSphereArgs = z.object({
  action: z.literal("create_sphere"),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  radius: z.number().positive(),
  layer: z.string().optional(),
});

const CreateTorusArgs = z.object({
  action: z.literal("create_torus"),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  majorRadius: z.number().positive(),
  minorRadius: z.number().positive(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const CreateWedgeArgs = z.object({
  action: z.literal("create_wedge"),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  length: z.number().positive(),
  width: z.number().positive(),
  height: z.number().positive(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const CreatePyramidArgs = z.object({
  action: z.literal("create_pyramid"),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  height: z.number().positive(),
  radius: z.number().positive(),
  sides: z.number().int().min(3).max(64).optional(),
  topRadius: z.number().nonnegative().optional(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const ExtrudeArgs = z.object({
  action: z.literal("extrude"),
  profilePoints: PointList.optional(),
  profileHandle: z.string().optional(),
  z: z.number().optional(),
  height: z.number(),
  taperAngleDeg: z.number().optional(),
  layer: z.string().optional(),
});

const RevolveArgs = z.object({
  action: z.literal("revolve"),
  profilePoints: PointList.optional(),
  profileHandle: z.string().optional(),
  z: z.number().optional(),
  axisX: z.number(),
  axisY: z.number(),
  axisZ: z.number().optional(),
  axisDirX: z.number().optional(),
  axisDirY: z.number().optional(),
  axisDirZ: z.number().optional(),
  angleDeg: z.number().gt(0).max(360).optional(),
  layer: z.string().optional(),
});

const SweepArgs = z.object({
  action: z.literal("sweep"),
  profilePoints: PointList.optional(),
  profileHandle: z.string().optional(),
  z: z.number().optional(),
  pathPoints: z.array(Point2).min(2).optional(),
  pathHandle: z.string().optional(),
  taperAngleDeg: z.number().optional(),
  layer: z.string().optional(),
});

const LoftArgs = z.object({
  action: z.literal("loft"),
  profiles: z.array(PointList).min(2),
  layer: z.string().optional(),
});

const BooleanArgs = z.object({
  action: z.literal("boolean"),
  operation: z.enum(["union", "subtract", "intersect"]),
  targetHandle: z.string().min(1),
  toolHandles: z.array(z.string().min(1)).min(1),
  eraseTools: z.boolean().optional(),
});

const MassPropertiesArgs = z.object({
  action: z.literal("mass_properties"),
  handle: z.string().min(1),
});

const FilletSolidArgs = z.object({
  action: z.literal("solid_fillet"),
  handle: z.string().min(1),
  radius: z.number().positive(),
  edgeIndices: z.array(z.number().int().nonnegative()).optional(),
  allEdges: z.boolean().optional(),
});

const ChamferSolidArgs = z.object({
  action: z.literal("solid_chamfer"),
  handle: z.string().min(1),
  distance1: z.number().positive(),
  distance2: z.number().positive().optional(),
  edgeIndices: z.array(z.number().int().nonnegative()).optional(),
  allEdges: z.boolean().optional(),
});

const ShellSolidArgs = z.object({
  action: z.literal("solid_shell"),
  handle: z.string().min(1),
  offset: z.number().positive(),
  faceIndices: z.array(z.number().int().nonnegative()).optional(),
  allFaces: z.boolean().optional(),
});

const SectionArgs = z.object({
  action: z.literal("section"),
  handle: z.string().min(1),
  originX: z.number(),
  originY: z.number(),
  originZ: z.number().optional(),
  normalX: z.number().optional(),
  normalY: z.number().optional(),
  normalZ: z.number().optional(),
});

const SliceArgs = z.object({
  action: z.literal("slice"),
  handle: z.string().min(1),
  originX: z.number(),
  originY: z.number(),
  originZ: z.number().optional(),
  normalX: z.number().optional(),
  normalY: z.number().optional(),
  normalZ: z.number().optional(),
  keepBoth: z.boolean().optional(),
});

const InterferenceArgs = z.object({
  action: z.literal("interference"),
  handleA: z.string().min(1),
  handleB: z.string().min(1),
});

const pointArgs = {
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  layer: z.string().optional(),
};

export const SOLID_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "solid",
  actions: {
    create_box: {
      action: "create_box",
      inputSchema: CreateBoxArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSolidBox"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createSolidBox", {
          x: args.x,
          y: args.y,
          z: args.z,
          length: args.length,
          width: args.width,
          height: args.height,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
        })),
    },
    section: {
      action: "section",
      inputSchema: SectionArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["sectionSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("sectionSolid", {
          handle: args.handle,
          originX: args.originX,
          originY: args.originY,
          originZ: args.originZ,
          normalX: args.normalX,
          normalY: args.normalY,
          normalZ: args.normalZ,
        })),
    },
    slice: {
      action: "slice",
      inputSchema: SliceArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["sliceSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("sliceSolid", {
          handle: args.handle,
          originX: args.originX,
          originY: args.originY,
          originZ: args.originZ,
          normalX: args.normalX,
          normalY: args.normalY,
          normalZ: args.normalZ,
          keepBoth: args.keepBoth,
        })),
    },
    interference: {
      action: "interference",
      inputSchema: InterferenceArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["checkSolidInterference"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("checkSolidInterference", {
          handleA: args.handleA,
          handleB: args.handleB,
        })),
    },
    solid_fillet: {
      action: "solid_fillet",
      inputSchema: FilletSolidArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["filletSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("filletSolid", {
          handle: args.handle,
          radius: args.radius,
          edgeIndices: args.edgeIndices,
          allEdges: args.allEdges,
        })),
    },
    solid_chamfer: {
      action: "solid_chamfer",
      inputSchema: ChamferSolidArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["chamferSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("chamferSolid", {
          handle: args.handle,
          distance1: args.distance1,
          distance2: args.distance2,
          edgeIndices: args.edgeIndices,
          allEdges: args.allEdges,
        })),
    },
    solid_shell: {
      action: "solid_shell",
      inputSchema: ShellSolidArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["shellSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("shellSolid", {
          handle: args.handle,
          offset: args.offset,
          faceIndices: args.faceIndices,
          allFaces: args.allFaces,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_solid",
      displayName: "Civil 3D Solid",
      description: "Creates and edits 3D solids: box, cylinder/cone, sphere, torus, wedge, pyramid, extrusion, revolution, sweep, loft, booleans, mass properties.",
      inputShape: {
        action: z.enum([
          "create_box",
          "create_cylinder",
          "create_sphere",
          "create_torus",
          "create_wedge",
          "create_pyramid",
          "extrude",
          "revolve",
          "sweep",
          "loft",
          "boolean",
          "mass_properties",
          "section",
          "slice",
          "interference",
          "solid_fillet",
          "solid_chamfer",
          "solid_shell",
        ]),
        ...pointArgs,
        length: z.number().positive().optional(),
        width: z.number().positive().optional(),
        height: z.number().optional(),
        radius: z.number().positive().optional(),
        topRadius: z.number().nonnegative().optional(),
        majorRadius: z.number().positive().optional(),
        minorRadius: z.number().positive().optional(),
        sides: z.number().int().min(3).max(64).optional(),
        rotationDeg: z.number().optional(),
        profilePoints: z.array(Point2).optional(),
        profileHandle: z.string().optional(),
        pathPoints: z.array(Point2).optional(),
        pathHandle: z.string().optional(),
        taperAngleDeg: z.number().optional(),
        axisX: z.number().optional(),
        axisY: z.number().optional(),
        axisZ: z.number().optional(),
        axisDirX: z.number().optional(),
        axisDirY: z.number().optional(),
        axisDirZ: z.number().optional(),
        angleDeg: z.number().optional(),
        profiles: z.array(z.array(Point2)).optional(),
        operation: z.enum(["union", "subtract", "intersect"]).optional(),
        targetHandle: z.string().optional(),
        toolHandles: z.array(z.string()).optional(),
        eraseTools: z.boolean().optional(),
        handle: z.string().optional(),
        originX: z.number().optional(),
        originY: z.number().optional(),
        originZ: z.number().optional(),
        normalX: z.number().optional(),
        normalY: z.number().optional(),
        normalZ: z.number().optional(),
        keepBoth: z.boolean().optional(),
        handleA: z.string().optional(),
        handleB: z.string().optional(),
        edgeIndices: z.array(z.number().int().nonnegative()).optional(),
        allEdges: z.boolean().optional(),
        distance1: z.number().positive().optional(),
        distance2: z.number().positive().optional(),
        faceIndices: z.array(z.number().int().nonnegative()).optional(),
        allFaces: z.boolean().optional(),
      },
      supportedActions: [
        "create_box",
        "create_cylinder",
        "create_sphere",
        "create_torus",
        "create_wedge",
        "create_pyramid",
        "extrude",
        "revolve",
        "sweep",
        "loft",
        "boolean",
        "mass_properties",
        "section",
        "slice",
        "interference",
        "solid_fillet",
        "solid_chamfer",
        "solid_shell",
      ],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
