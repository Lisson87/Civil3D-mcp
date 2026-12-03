import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const ListLayersArgs = z.object({
  action: z.literal("list"),
});

const CreateLayerArgs = z.object({
  action: z.literal("create"),
  name: z.string().min(1),
  colorIndex: z.number().int().min(0).max(255).optional(),
  color: z.string().optional(),
  linetype: z.string().optional(),
  lineweight: z.string().optional(),
  description: z.string().optional(),
  plottable: z.boolean().optional(),
});

const SetCurrentLayerArgs = z.object({
  action: z.literal("set_current"),
  name: z.string().min(1),
});

const SetLayerPropertiesArgs = z.object({
  action: z.literal("set_properties"),
  name: z.string().min(1),
  colorIndex: z.number().int().min(0).max(255).optional(),
  color: z.string().optional(),
  linetype: z.string().optional(),
  lineweight: z.string().optional(),
  isOn: z.boolean().optional(),
  isLocked: z.boolean().optional(),
  isFrozen: z.boolean().optional(),
  isPlottable: z.boolean().optional(),
  description: z.string().optional(),
});

const RenameLayerArgs = z.object({
  action: z.literal("rename"),
  name: z.string().min(1),
  newName: z.string().min(1),
});

const DeleteLayerArgs = z.object({
  action: z.literal("delete"),
  name: z.string().min(1),
});

const MoveEntitiesToLayerArgs = z.object({
  action: z.literal("move_entities"),
  targetLayer: z.string().min(1),
  handles: z.array(z.string().min(1)).optional(),
  filterType: z.string().optional(),
  filterLayer: z.string().optional(),
});

const layerActionEnum = [
  "list",
  "create",
  "set_current",
  "set_properties",
  "rename",
  "delete",
  "move_entities",
] as const;

const layerInputShape = {
  action: z.enum(layerActionEnum),
  name: z.string().optional(),
  newName: z.string().optional(),
  targetLayer: z.string().optional(),
  colorIndex: z.number().int().min(0).max(255).optional(),
  color: z.string().optional(),
  linetype: z.string().optional(),
  lineweight: z.string().optional(),
  description: z.string().optional(),
  plottable: z.boolean().optional(),
  isOn: z.boolean().optional(),
  isLocked: z.boolean().optional(),
  isFrozen: z.boolean().optional(),
  isPlottable: z.boolean().optional(),
  handles: z.array(z.string()).optional(),
  filterType: z.string().optional(),
  filterLayer: z.string().optional(),
};

export const LAYER_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "layer",
  actions: {
    list: {
      action: "list",
      inputSchema: ListLayersArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listLayers"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listLayers", {})),
    },
    create: {
      action: "create",
      inputSchema: CreateLayerArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createLayer"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createLayer", {
          name: args.name,
          colorIndex: args.colorIndex,
          color: args.color,
          linetype: args.linetype,
          lineweight: args.lineweight,
          description: args.description,
          plottable: args.plottable,
        })),
    },
    set_current: {
      action: "set_current",
      inputSchema: SetCurrentLayerArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setCurrentLayer"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setCurrentLayer", { name: args.name })),
    },
    set_properties: {
      action: "set_properties",
      inputSchema: SetLayerPropertiesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setLayerProperties"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setLayerProperties", {
          name: args.name,
          colorIndex: args.colorIndex,
          color: args.color,
          linetype: args.linetype,
          lineweight: args.lineweight,
          isOn: args.isOn,
          isLocked: args.isLocked,
          isFrozen: args.isFrozen,
          isPlottable: args.isPlottable,
          description: args.description,
        })),
    },
    rename: {
      action: "rename",
      inputSchema: RenameLayerArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["renameLayer"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("renameLayer", { name: args.name, newName: args.newName })),
    },
    delete: {
      action: "delete",
      inputSchema: DeleteLayerArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["delete"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["deleteLayer"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("deleteLayer", { name: args.name })),
    },
    move_entities: {
      action: "move_entities",
      inputSchema: MoveEntitiesToLayerArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["moveEntitiesToLayer"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("moveEntitiesToLayer", {
          targetLayer: args.targetLayer,
          handles: args.handles,
          filterType: args.filterType,
          filterLayer: args.filterLayer,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_layer",
      displayName: "Civil 3D Layer",
      description: "Lists, creates, configures, renames, deletes layers and moves entities between layers.",
      inputShape: layerInputShape,
      supportedActions: [...layerActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
