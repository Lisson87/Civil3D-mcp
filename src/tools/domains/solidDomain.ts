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
    create_cylinder: {
      action: "create_cylinder",
      inputSchema: CreateCylinderArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSolidCylinder"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createSolidCylinder", {
          x: args.x,
          y: args.y,
          z: args.z,
          radius: args.radius,
          height: args.height,
          topRadius: args.topRadius,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
        })),
    },
    create_sphere: {
      action: "create_sphere",
      inputSchema: CreateSphereArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSolidSphere"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createSolidSphere", {
          x: args.x,
          y: args.y,
          z: args.z,
          radius: args.radius,
          layer: args.layer,
        })),
    },
    create_torus: {
      action: "create_torus",
      inputSchema: CreateTorusArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSolidTorus"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createSolidTorus", {
          x: args.x,
          y: args.y,
          z: args.z,
          majorRadius: args.majorRadius,
          minorRadius: args.minorRadius,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
        })),
    },
    create_wedge: {
      action: "create_wedge",
      inputSchema: CreateWedgeArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSolidWedge"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createSolidWedge", {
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
    create_pyramid: {
      action: "create_pyramid",
      inputSchema: CreatePyramidArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createSolidPyramid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createSolidPyramid", {
          x: args.x,
          y: args.y,
          z: args.z,
          height: args.height,
          radius: args.radius,
          sides: args.sides,
          topRadius: args.topRadius,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
        })),
    },
    extrude: {
      action: "extrude",
      inputSchema: ExtrudeArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["extrudeSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("extrudeSolid", {
          profilePoints: args.profilePoints,
          profileHandle: args.profileHandle,
          z: args.z,
          height: args.height,
          taperAngleDeg: args.taperAngleDeg,
          layer: args.layer,
        })),
    },
    revolve: {
      action: "revolve",
      inputSchema: RevolveArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["revolveSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("revolveSolid", {
          profilePoints: args.profilePoints,
          profileHandle: args.profileHandle,
          z: args.z,
          axisX: args.axisX,
          axisY: args.axisY,
          axisZ: args.axisZ,
          axisDirX: args.axisDirX,
          axisDirY: args.axisDirY,
          axisDirZ: args.axisDirZ,
          angleDeg: args.angleDeg,
          layer: args.layer,
        })),
    },
    sweep: {
      action: "sweep",
      inputSchema: SweepArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["sweepSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("sweepSolid", {
          profilePoints: args.profilePoints,
          profileHandle: args.profileHandle,
          z: args.z,
          pathPoints: args.pathPoints,
          pathHandle: args.pathHandle,
          taperAngleDeg: args.taperAngleDeg,
          layer: args.layer,
        })),
    },
    loft: {
      action: "loft",
      inputSchema: LoftArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["loftSolid"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("loftSolid", {
          profiles: args.profiles,
          layer: args.layer,
        })),
    },
    boolean: {
      action: "boolean",
      inputSchema: BooleanArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["booleanSolids"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("booleanSolids", {
          operation: args.operation,
          targetHandle: args.targetHandle,
          toolHandles: args.toolHandles,
          eraseTools: args.eraseTools,
        })),
    },
    mass_properties: {
      action: "mass_properties",
      inputSchema: MassPropertiesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getSolidMassProperties"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("getSolidMassProperties", { handle: args.handle })),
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
      ],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
