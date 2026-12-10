import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const ListBlockDefinitionsArgs = z.object({
  action: z.literal("list"),
});

const InsertBlockArgs = z.object({
  action: z.literal("insert"),
  name: z.string().min(1),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  scale: z.number().positive().optional(),
  scaleX: z.number().positive().optional(),
  scaleY: z.number().positive().optional(),
  scaleZ: z.number().positive().optional(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const ExplodeBlockArgs = z.object({
  action: z.literal("explode"),
  handle: z.string().min(1),
  eraseSource: z.boolean().optional(),
  verbose: z.boolean().optional(),
});

const GetBlockAttributesArgs = z.object({
  action: z.literal("attributes"),
  handle: z.string().min(1),
});

const SetBlockAttributeArgs = z.object({
  action: z.literal("set_attribute"),
  handle: z.string().min(1),
  tag: z.string().min(1),
  value: z.string(),
});

const CreateFromObjectsArgs = z.object({
  action: z.literal("create_from_objects"),
  name: z.string().min(1),
  handles: z.array(z.string().min(1)).min(1),
  baseX: z.number(),
  baseY: z.number(),
  eraseSource: z.boolean().optional(),
  insertReference: z.boolean().optional(),
  layer: z.string().optional(),
});

const RedefineBlockArgs = z.object({
  action: z.literal("redefine"),
  name: z.string().min(1),
  handles: z.array(z.string().min(1)).min(1),
  baseX: z.number(),
  baseY: z.number(),
  eraseSource: z.boolean().optional(),
});

const WblockArgs = z.object({
  action: z.literal("wblock"),
  handles: z.array(z.string().min(1)).min(1),
  baseX: z.number(),
  baseY: z.number(),
  path: z.string().min(1),
  overwrite: z.boolean().optional(),
});

const DynPropertiesArgs = z.object({
  action: z.literal("dyn_properties"),
  handles: z.array(z.string().min(1)).min(1).optional(),
  limit: z.number().int().min(1).max(500).optional(),
  allowedValues: z.boolean().optional(),
});

const DynSetArgs = z.object({
  action: z.literal("dyn_set"),
  handle: z.string().min(1),
  name: z.string().min(1),
  value: z.union([z.string(), z.number(), z.boolean()]),
});

export const BLOCK_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "block",
  actions: {
    list: {
      action: "list",
      inputSchema: ListBlockDefinitionsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listBlockDefinitions"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listBlockDefinitions", {})),
    },
    insert: {
      action: "insert",
      inputSchema: InsertBlockArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["insertBlock"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("insertBlock", {
          name: args.name,
          x: args.x,
          y: args.y,
          z: args.z,
          scale: args.scale,
          scaleX: args.scaleX,
          scaleY: args.scaleY,
          scaleZ: args.scaleZ,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
        })),
    },
    explode: {
      action: "explode",
      inputSchema: ExplodeBlockArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["explodeBlock"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("explodeBlock", {
          handle: args.handle,
          eraseSource: args.eraseSource,
          verbose: args.verbose,
        })),
    },
    attributes: {
      action: "attributes",
      inputSchema: GetBlockAttributesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getBlockAttributes"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("getBlockAttributes", { handle: args.handle })),
    },
    set_attribute: {
      action: "set_attribute",
      inputSchema: SetBlockAttributeArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setBlockAttribute"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setBlockAttribute", {
          handle: args.handle,
          tag: args.tag,
          value: args.value,
        })),
    },
    create_from_objects: {
      action: "create_from_objects",
      inputSchema: CreateFromObjectsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createBlockFromObjects"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createBlockFromObjects", {
          name: args.name,
          handles: args.handles,
          baseX: args.baseX,
          baseY: args.baseY,
          eraseSource: args.eraseSource,
          insertReference: args.insertReference,
          layer: args.layer,
        })),
    },
    redefine: {
      action: "redefine",
      inputSchema: RedefineBlockArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["redefineBlock"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("redefineBlock", {
          name: args.name,
          handles: args.handles,
          baseX: args.baseX,
          baseY: args.baseY,
          eraseSource: args.eraseSource,
        })),
    },
    wblock: {
      action: "wblock",
      inputSchema: WblockArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export", "create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["writeBlockFile"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("writeBlockFile", {
          handles: args.handles,
          baseX: args.baseX,
          baseY: args.baseY,
          path: args.path,
          overwrite: args.overwrite,
        })),
    },
    dyn_properties: {
      action: "dyn_properties",
      inputSchema: DynPropertiesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["dynamicBlockProperties"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("dynamicBlockProperties", {
          handles: args.handles,
          limit: args.limit,
          allowedValues: args.allowedValues,
        })),
    },
    dyn_set: {
      action: "dyn_set",
      inputSchema: DynSetArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setDynamicBlockProperty"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setDynamicBlockProperty", {
          handle: args.handle,
          name: args.name,
          value: args.value,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_block",
      displayName: "Civil 3D Block",
      description: "Lists block definitions, inserts block references, explodes them and reads or edits their attributes.",
      inputShape: {
        action: z.enum(["list", "insert", "explode", "attributes", "set_attribute", "create_from_objects", "redefine", "wblock", "dyn_properties", "dyn_set"]),
        name: z.string().optional(),
        handles: z.array(z.string()).optional(),
        baseX: z.number().optional(),
        baseY: z.number().optional(),
        insertReference: z.boolean().optional(),
        path: z.string().optional(),
        overwrite: z.boolean().optional(),
        x: z.number().optional(),
        y: z.number().optional(),
        z: z.number().optional(),
        scale: z.number().positive().optional(),
        scaleX: z.number().positive().optional(),
        scaleY: z.number().positive().optional(),
        scaleZ: z.number().positive().optional(),
        rotationDeg: z.number().optional(),
        layer: z.string().optional(),
        handle: z.string().optional(),
        eraseSource: z.boolean().optional(),
        verbose: z.boolean().optional(),
        tag: z.string().optional(),
        limit: z.number().int().min(1).max(500).optional(),
        allowedValues: z.boolean().optional(),
        value: z.union([z.string(), z.number(), z.boolean()]).optional(),
      },
      supportedActions: ["list", "insert", "explode", "attributes", "set_attribute", "create_from_objects", "redefine", "wblock", "dyn_properties", "dyn_set"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
