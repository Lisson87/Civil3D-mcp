import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const MatchPropsArgs = z.object({
  action: z.literal("match_properties"),
  sourceHandle: z.string().min(1),
  handles: z.array(z.string().min(1)).min(1),
  copyLayer: z.boolean().optional(),
});

const ListLinetypesArgs = z.object({ action: z.literal("linetype_list") });

const LoadLinetypeArgs = z.object({
  action: z.literal("linetype_load"),
  name: z.string().min(1),
  path: z.string().min(1),
});

const CreateLinetypeArgs = z.object({
  action: z.literal("linetype_create"),
  name: z.string().min(1),
  description: z.string().optional(),
  dashes: z.array(z.number()).min(1).max(12),
});

const IsolateArgs = z.object({
  action: z.literal("layer_isolate"),
  names: z.array(z.string().min(1)).min(1),
});

const ShowAllArgs = z.object({ action: z.literal("layer_show_all") });

const MeasureArgs = z.object({
  action: z.literal("measure"),
  handles: z.array(z.string().min(1)).min(1),
});

const OverkillArgs = z.object({
  action: z.literal("overkill"),
  tolerance: z.number().positive().optional(),
  limit: z.number().int().positive().max(20000).optional(),
});

const PurgeArgs = z.object({ action: z.literal("purge") });

const DxfOutArgs = z.object({
  action: z.literal("dxf_out"),
  path: z.string().min(1),
  overwrite: z.boolean().optional(),
});

const utilityActionEnum = [
  "match_properties",
  "linetype_list",
  "linetype_load",
  "linetype_create",
  "layer_isolate",
  "layer_show_all",
  "measure",
  "overkill",
  "purge",
  "dxf_out",
] as const;

const utilityInputShape = {
  action: z.enum(utilityActionEnum),
  sourceHandle: z.string().optional(),
  handles: z.array(z.string()).optional(),
  copyLayer: z.boolean().optional(),
  name: z.string().optional(),
  path: z.string().optional(),
  description: z.string().optional(),
  dashes: z.array(z.number()).optional(),
  names: z.array(z.string()).optional(),
  tolerance: z.number().optional(),
  limit: z.number().int().positive().max(20000).optional(),
  overwrite: z.boolean().optional(),
};

export const UTILITY_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "utility",
  actions: {
    match_properties: {
      action: "match_properties",
      inputSchema: MatchPropsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["matchProperties"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("matchProperties", {
          sourceHandle: args.sourceHandle,
          handles: args.handles,
          copyLayer: args.copyLayer,
        })),
    },
    linetype_list: {
      action: "linetype_list",
      inputSchema: ListLinetypesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listLinetypes"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listLinetypes", {})),
    },
    linetype_load: {
      action: "linetype_load",
      inputSchema: LoadLinetypeArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "import"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["loadLinetype"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("loadLinetype", { name: args.name, path: args.path })),
    },
    linetype_create: {
      action: "linetype_create",
      inputSchema: CreateLinetypeArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createLinetype"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createLinetype", {
          name: args.name,
          description: args.description,
          dashes: args.dashes,
        })),
    },
    layer_isolate: {
      action: "layer_isolate",
      inputSchema: IsolateArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["isolateLayers"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("isolateLayers", { names: args.names })),
    },
    layer_show_all: {
      action: "layer_show_all",
      inputSchema: ShowAllArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["showAllLayers"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("showAllLayers", {})),
    },
    measure: {
      action: "measure",
      inputSchema: MeasureArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["measureEntities"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("measureEntities", { handles: args.handles })),
    },
    overkill: {
      action: "overkill",
      inputSchema: OverkillArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "delete"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["overkillDuplicates"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("overkillDuplicates", {
          tolerance: args.tolerance,
          limit: args.limit,
        })),
    },
    purge: {
      action: "purge",
      inputSchema: PurgeArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["delete", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["purgeUnused"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("purgeUnused", {})),
    },
    dxf_out: {
      action: "dxf_out",
      inputSchema: DxfOutArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["exportDxf"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("exportDxf", {
          path: args.path,
          overwrite: args.overwrite,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_utility",
      displayName: "Civil 3D Utility",
      description: "Match properties, linetypes, layer isolate/show, measurements, duplicate cleanup, purge and DXF export.",
      inputShape: utilityInputShape,
      supportedActions: [...utilityActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
