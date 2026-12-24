import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const ListEntitiesArgs = z.object({
  action: z.literal("list"),
  type: z.string().optional(),
  layer: z.string().optional(),
  limit: z.number().int().positive().max(1000).optional(),
});

const GetEntityArgs = z.object({
  action: z.literal("get"),
  handle: z.string().min(1),
  fields: z.array(z.string().min(1)).min(1).optional(),
});

const EraseEntitiesArgs = z.object({
  action: z.literal("erase"),
  handles: z.array(z.string().min(1)).min(1).optional(),
  filterType: z.string().optional(),
  filterLayer: z.string().optional(),
  windowX1: z.number().optional(),
  windowY1: z.number().optional(),
  windowX2: z.number().optional(),
  windowY2: z.number().optional(),
  crossing: z.boolean().optional(),
  verbose: z.boolean().optional(),
});

const SetEntityPropertiesArgs = z.object({
  action: z.literal("set_properties"),
  handles: z.array(z.string().min(1)).optional(),
  filterType: z.string().optional(),
  filterLayer: z.string().optional(),
  targetLayer: z.string().optional(),
  color: z.string().optional(),
  linetype: z.string().optional(),
  lineweight: z.string().optional(),
  transparency: z.number().int().min(0).max(255).optional(),
  linetypeScale: z.number().nonnegative().optional(),
  height: z.number().positive().optional(),
  rotationDeg: z.number().optional(),
  text: z.string().optional(),
});

export const ENTITY_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "entity",
  actions: {
    list: {
      action: "list",
      inputSchema: ListEntitiesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listEntities", {
          type: args.type,
          layer: args.layer,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          windowX1: args.windowX1,
          windowY1: args.windowY1,
          windowX2: args.windowX2,
          windowY2: args.windowY2,
          limit: args.limit,
        })),
    },
    get: {
      action: "get",
      inputSchema: GetEntityArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["getEntity"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("getEntity", { handle: args.handle, fields: args.fields })),
    },
    erase: {
      action: "erase",
      inputSchema: EraseEntitiesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["delete"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["eraseEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("eraseEntities", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          windowX1: args.windowX1,
          windowY1: args.windowY1,
          windowX2: args.windowX2,
          windowY2: args.windowY2,
          crossing: args.crossing,
          verbose: args.verbose,
        })),
    },
    set_properties: {
      action: "set_properties",
      inputSchema: SetEntityPropertiesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setEntityProperties"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setEntityProperties", {
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
          targetLayer: args.targetLayer,
          color: args.color,
          linetype: args.linetype,
          lineweight: args.lineweight,
          transparency: args.transparency,
          linetypeScale: args.linetypeScale,
          height: args.height,
          rotationDeg: args.rotationDeg,
          text: args.text,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_entity",
      displayName: "Civil 3D Entity",
      description: "Lists, inspects, and erases AutoCAD entities in model space by handle, type, or layer.",
      inputShape: {
        action: z.enum(["list", "get", "erase", "set_properties"]),
        type: z.string().optional(),
        layer: z.string().optional(),
        limit: z.number().int().positive().max(1000).optional(),
        handle: z.string().optional(),
        handles: z.array(z.string()).optional(),
        filterType: z.string().optional(),
        filterLayer: z.string().optional(),
        windowX1: z.number().optional(),
        windowY1: z.number().optional(),
        windowX2: z.number().optional(),
        windowY2: z.number().optional(),
        crossing: z.boolean().optional(),
        verbose: z.boolean().optional(),
        targetLayer: z.string().optional(),
        color: z.string().optional(),
        linetype: z.string().optional(),
        lineweight: z.string().optional(),
        transparency: z.number().int().min(0).max(255).optional(),
        linetypeScale: z.number().nonnegative().optional(),
        height: z.number().positive().optional(),
        rotationDeg: z.number().optional(),
        text: z.string().optional(),
      },
      supportedActions: ["list", "get", "erase", "set_properties"],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
