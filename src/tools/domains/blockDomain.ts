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
  },
  exposures: [
    {
      toolName: "civil3d_block",
      displayName: "Civil 3D Block",
      description: "Lists block definitions, inserts block references, explodes them and reads or edits their attributes.",
      inputShape: {
        action: z.enum(["list", "insert", "explode", "attributes", "set_attribute"]),
        name: z.string().optional(),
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
        value: z.string().optional(),
      },
      supportedActions: ["list", "insert", "explode", "attributes", "set_attribute"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
