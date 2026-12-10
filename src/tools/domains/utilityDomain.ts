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

const ExportAttributesArgs = z.object({
  action: z.literal("export_attributes_csv"),
  path: z.string().min(1),
  overwrite: z.boolean().optional(),
  blockName: z.string().optional(),
  layer: z.string().optional(),
});

const LayerStateSaveArgs = z.object({ action: z.literal("layer_state_save"), name: z.string().min(1) });
const LayerStateListArgs = z.object({ action: z.literal("layer_state_list") });
const LayerStateRestoreArgs = z.object({ action: z.literal("layer_state_restore"), name: z.string().min(1) });

const ImportDxfArgs = z.object({
  action: z.literal("import_dxf"),
  path: z.string().min(1),
  x: z.number().optional(),
  y: z.number().optional(),
  z: z.number().optional(),
  scale: z.number().positive().optional(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const SaveAsArgs = z.object({
  action: z.literal("save_as"),
  path: z.string().min(1),
  overwrite: z.boolean().optional(),
  version: z.enum(["current", "2018", "2013", "2010", "2007", "2000"]).optional(),
});

const ExportSummaryArgs = z.object({
  action: z.literal("export_summary_csv"),
  path: z.string().min(1),
  overwrite: z.boolean().optional(),
  layer: z.string().optional(),
});

const ExportSummaryXlsxArgs = z.object({
  action: z.literal("export_summary_xlsx"),
  path: z.string().min(1),
  overwrite: z.boolean().optional(),
  layer: z.string().optional(),
});

const BomArgs = z.object({
  action: z.literal("bom_from_attributes"),
  tags: z.array(z.string().min(1)).min(1).optional(),
  quantityTag: z.string().min(1).optional(),
  blockName: z.string().optional(),
  layer: z.string().optional(),
  path: z.string().min(1).optional(),
  overwrite: z.boolean().optional(),
  insertTable: z.boolean().optional(),
  x: z.number().optional(),
  y: z.number().optional(),
  tableLayer: z.string().optional(),
  style: z.string().optional(),
});

const AuditFixArgs = z.object({
  action: z.literal("audit_fix"),
  tolerance: z.number().positive().optional(),
  limit: z.number().int().positive().max(20000).optional(),
});

const ViewSaveArgs = z.object({ action: z.literal("view_save"), name: z.string().min(1) });
const ViewListArgs = z.object({ action: z.literal("view_list") });
const ViewRestoreArgs = z.object({ action: z.literal("view_restore"), name: z.string().min(1) });
const View3DArgs = z.object({
  action: z.literal("view_3d"),
  directionX: z.number().optional(),
  directionY: z.number().optional(),
  directionZ: z.number().optional(),
});

const ZoomExtentsArgs = z.object({ action: z.literal("zoom_extents") });

const ZoomWindowArgs = z.object({
  action: z.literal("zoom_window"),
  x1: z.number(),
  y1: z.number(),
  x2: z.number(),
  y2: z.number(),
});

const ZoomObjectsArgs = z.object({
  action: z.literal("zoom_objects"),
  handles: z.array(z.string().min(1)).min(1),
});

const utilityActionEnum = [
  "match_properties",
  "linetype_list",
  "linetype_load",
  "linetype_create",
  "layer_isolate",
  "layer_show_all",
  "layer_state_save",
  "layer_state_list",
  "layer_state_restore",
  "measure",
  "overkill",
  "purge",
  "dxf_out",
  "import_dxf",
  "save_as",
  "export_summary_csv",
  "export_summary_xlsx",
  "bom_from_attributes",
  "audit_fix",
  "view_save",
  "view_list",
  "view_restore",
  "view_3d",
  "zoom_extents",
  "zoom_window",
  "zoom_objects",
  "export_attributes_csv",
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
  blockName: z.string().optional(),
  version: z.enum(["current", "2018", "2013", "2010", "2007", "2000"]).optional(),
  x: z.number().optional(),
  y: z.number().optional(),
  z: z.number().optional(),
  scale: z.number().optional(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
  directionX: z.number().optional(),
  directionY: z.number().optional(),
  directionZ: z.number().optional(),
  x1: z.number().optional(),
  y1: z.number().optional(),
  x2: z.number().optional(),
  y2: z.number().optional(),
  tags: z.array(z.string()).optional(),
  quantityTag: z.string().optional(),
  insertTable: z.boolean().optional(),
  tableLayer: z.string().optional(),
  style: z.string().optional(),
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
    layer_state_save: {
      action: "layer_state_save",
      inputSchema: LayerStateSaveArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["saveLayerState"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("saveLayerState", { name: args.name })),
    },
    layer_state_list: {
      action: "layer_state_list",
      inputSchema: LayerStateListArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listLayerStates"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listLayerStates", {})),
    },
    layer_state_restore: {
      action: "layer_state_restore",
      inputSchema: LayerStateRestoreArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["restoreLayerState"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("restoreLayerState", { name: args.name })),
    },
    export_attributes_csv: {
      action: "export_attributes_csv",
      inputSchema: ExportAttributesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["exportBlockAttributes"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("exportBlockAttributes", {
          path: args.path,
          overwrite: args.overwrite,
          blockName: args.blockName,
          layer: args.layer,
        })),
    },
    import_dxf: {
      action: "import_dxf",
      inputSchema: ImportDxfArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["import", "create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["importDxf"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("importDxf", {
          path: args.path,
          x: args.x,
          y: args.y,
          z: args.z,
          scale: args.scale,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
        })),
    },
    save_as: {
      action: "save_as",
      inputSchema: SaveAsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["saveAsDrawing"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("saveAsDrawing", {
          path: args.path,
          overwrite: args.overwrite,
          version: args.version,
        })),
    },
    export_summary_csv: {
      action: "export_summary_csv",
      inputSchema: ExportSummaryArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["exportSummaryCsv"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("exportSummaryCsv", {
          path: args.path,
          overwrite: args.overwrite,
          layer: args.layer,
        })),
    },
    export_summary_xlsx: {
      action: "export_summary_xlsx",
      inputSchema: ExportSummaryXlsxArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["exportSummaryXlsx"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("exportSummaryXlsx", {
          path: args.path,
          overwrite: args.overwrite,
          layer: args.layer,
        })),
    },
    bom_from_attributes: {
      action: "bom_from_attributes",
      inputSchema: BomArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "export"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["bomFromAttributes"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("bomFromAttributes", {
          tags: args.tags,
          quantityTag: args.quantityTag,
          blockName: args.blockName,
          layer: args.layer,
          path: args.path,
          overwrite: args.overwrite,
          insertTable: args.insertTable,
          x: args.x,
          y: args.y,
          tableLayer: args.tableLayer,
          style: args.style,
        })),
    },
    audit_fix: {
      action: "audit_fix",
      inputSchema: AuditFixArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "delete"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["auditFix"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("auditFix", {
          tolerance: args.tolerance,
          limit: args.limit,
        })),
    },
    view_save: {
      action: "view_save",
      inputSchema: ViewSaveArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["saveView"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("saveView", { name: args.name })),
    },
    view_list: {
      action: "view_list",
      inputSchema: ViewListArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listViews"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listViews", {})),
    },
    view_restore: {
      action: "view_restore",
      inputSchema: ViewRestoreArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["restoreView"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("restoreView", { name: args.name })),
    },
    view_3d: {
      action: "view_3d",
      inputSchema: View3DArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setViewDirection"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setViewDirection", {
          directionX: args.directionX,
          directionY: args.directionY,
          directionZ: args.directionZ,
        })),
    },
    zoom_extents: {
      action: "zoom_extents",
      inputSchema: ZoomExtentsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["zoomExtents"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("zoomExtents", {})),
    },
    zoom_window: {
      action: "zoom_window",
      inputSchema: ZoomWindowArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["zoomWindow"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("zoomWindow", {
          x1: args.x1,
          y1: args.y1,
          x2: args.x2,
          y2: args.y2,
        })),
    },
    zoom_objects: {
      action: "zoom_objects",
      inputSchema: ZoomObjectsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["zoomObjects"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("zoomObjects", { handles: args.handles })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_utility",
      displayName: "Civil 3D Utility",
      description: "Match properties, linetypes, layer isolate/show and states, measurements, duplicate cleanup, purge, DXF export, block attribute export, bill of materials and summary exports, views and zoom.",
      inputShape: utilityInputShape,
      supportedActions: [...utilityActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
