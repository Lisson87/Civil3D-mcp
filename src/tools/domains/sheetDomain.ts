import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const ListLayoutsArgs = z.object({ action: z.literal("layout_list") });

const CreateLayoutArgs = z.object({
  action: z.literal("layout_create"),
  name: z.string().min(1),
});

const CopyLayoutArgs = z.object({
  action: z.literal("layout_copy"),
  source: z.string().min(1),
  name: z.string().min(1),
});

const CreateViewportArgs = z.object({
  action: z.literal("viewport_create"),
  layout: z.string().optional(),
  centerX: z.number(),
  centerY: z.number(),
  width: z.number().positive(),
  height: z.number().positive(),
  viewCenterX: z.number().optional(),
  viewCenterY: z.number().optional(),
  viewHeight: z.number().positive().optional(),
  scale: z.number().positive().optional(),
  locked: z.boolean().optional(),
});

const PublishSingleArgs = z.object({
  action: z.literal("publish_single_pdf"),
  layouts: z.array(z.string().min(1)).min(1),
  path: z.string().min(1),
  device: z.string().optional(),
  overwrite: z.boolean().optional(),
  dryRun: z.boolean().optional(),
});

const PlotStyleSetArgs = z.object({
  action: z.literal("plot_style_set"),
  layout: z.string().min(1),
  styleSheet: z.string().min(1),
});

const PlotStyleListArgs = z.object({ action: z.literal("plot_style_list") });

const sheetActionEnum = ["layout_list", "layout_create", "layout_copy", "viewport_create", "page_setup", "plot_to_pdf", "preview_png", "publish_pdf", "sheets_from_frames", "validate_sheet", "publish_single_pdf", "plot_style_set", "plot_style_list"] as const;

const PageSetupArgs = z.object({
  action: z.literal("page_setup"),
  layout: z.string().min(1),
  device: z.string().optional(),
  media: z.string().optional(),
  units: z.enum(["mm", "inches", "pixels"]).optional(),
  rotationDeg: z.number().optional(),
  plotType: z.enum(["layout", "extents", "limits", "display", "view", "window"]).optional(),
});

const PlotToPdfArgs = z.object({
  action: z.literal("plot_to_pdf"),
  layout: z.string().min(1),
  path: z.string().min(1),
  device: z.string().optional(),
  media: z.string().optional(),
  units: z.enum(["mm", "inches", "pixels"]).optional(),
  rotationDeg: z.number().optional(),
  overwrite: z.boolean().optional(),
  dryRun: z.boolean().optional(),
});

const SheetsFromFramesArgs = z.object({
  action: z.literal("sheets_from_frames"),
  frameLayer: z.string().min(1).optional(),
  namePrefix: z.string().min(1).optional(),
  scale: z.number().positive().optional(),
  locked: z.boolean().optional(),
  maxFrames: z.number().int().min(1).max(100).optional(),
  minArea: z.number().nonnegative().optional(),
  onExisting: z.enum(["skip", "error"]).optional(),
});

const ValidateSheetArgs = z.object({
  action: z.literal("validate_sheet"),
  layouts: z.array(z.string().min(1)).min(1).optional(),
  minTextHeight: z.number().nonnegative().optional(),
  requireViewport: z.boolean().optional(),
});

const PreviewPngArgs = z.object({
  action: z.literal("preview_png"),
  path: z.string().min(1),
  layout: z.string().min(1).optional(),
  device: z.string().min(1).optional(),
  media: z.string().min(1).optional(),
  overwrite: z.boolean().optional(),
});

const PublishPdfArgs = z.object({
  action: z.literal("publish_pdf"),
  layouts: z.array(z.string().min(1)).min(1),
  directory: z.string().min(1),
  prefix: z.string().optional(),
  device: z.string().optional(),
  media: z.string().optional(),
  units: z.enum(["mm", "inches", "pixels"]).optional(),
  rotationDeg: z.number().optional(),
  overwrite: z.boolean().optional(),
  dryRun: z.boolean().optional(),
});

const sheetInputShape = {
  action: z.enum(sheetActionEnum),
  name: z.string().optional(),
  source: z.string().optional(),
  layout: z.string().optional(),
  centerX: z.number().optional(),
  centerY: z.number().optional(),
  width: z.number().optional(),
  height: z.number().optional(),
  viewCenterX: z.number().optional(),
  viewCenterY: z.number().optional(),
  viewHeight: z.number().optional(),
  scale: z.number().optional(),
  locked: z.boolean().optional(),
  device: z.string().optional(),
  media: z.string().optional(),
  units: z.enum(["mm", "inches", "pixels"]).optional(),
  rotationDeg: z.number().optional(),
  plotType: z.enum(["layout", "extents", "limits", "display", "view", "window"]).optional(),
  path: z.string().optional(),
  layouts: z.array(z.string()).optional(),
  directory: z.string().optional(),
  prefix: z.string().optional(),
  overwrite: z.boolean().optional(),
  dryRun: z.boolean().optional(),
  styleSheet: z.string().optional(),
  frameLayer: z.string().optional(),
  namePrefix: z.string().optional(),
  maxFrames: z.number().int().min(1).max(100).optional(),
  minArea: z.number().nonnegative().optional(),
  onExisting: z.enum(["skip", "error"]).optional(),
  requireViewport: z.boolean().optional(),
};

export const SHEET_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "sheet",
  actions: {
    layout_list: {
      action: "layout_list",
      inputSchema: ListLayoutsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listLayouts"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listLayouts", {})),
    },
    layout_create: {
      action: "layout_create",
      inputSchema: CreateLayoutArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createLayout"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createLayout", { name: args.name })),
    },
    layout_copy: {
      action: "layout_copy",
      inputSchema: CopyLayoutArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["copyLayout"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("copyLayout", { source: args.source, name: args.name })),
    },
    viewport_create: {
      action: "viewport_create",
      inputSchema: CreateViewportArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createViewport"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createViewport", {
          layout: args.layout,
          centerX: args.centerX,
          centerY: args.centerY,
          width: args.width,
          height: args.height,
          viewCenterX: args.viewCenterX,
          viewCenterY: args.viewCenterY,
          viewHeight: args.viewHeight,
          scale: args.scale,
          locked: args.locked,
        })),
    },
    publish_single_pdf: {
      action: "publish_single_pdf",
      inputSchema: PublishSingleArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["publishSinglePdf"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("publishSinglePdf", {
          layouts: args.layouts,
          path: args.path,
          device: args.device,
          overwrite: args.overwrite,
          dryRun: args.dryRun,
        })),
    },
    page_setup: {
      action: "page_setup",
      inputSchema: PageSetupArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["pageSetup"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("pageSetup", {
          layout: args.layout,
          device: args.device,
          media: args.media,
          units: args.units,
          rotationDeg: args.rotationDeg,
          plotType: args.plotType,
        })),
    },
    plot_to_pdf: {
      action: "plot_to_pdf",
      inputSchema: PlotToPdfArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["plotToPdf"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("plotToPdf", {
          layout: args.layout,
          path: args.path,
          device: args.device,
          media: args.media,
          units: args.units,
          rotationDeg: args.rotationDeg,
          overwrite: args.overwrite,
          dryRun: args.dryRun,
        })),
    },
    preview_png: {
      action: "preview_png",
      inputSchema: PreviewPngArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["previewPng"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("previewPng", {
          path: args.path,
          layout: args.layout,
          device: args.device,
          media: args.media,
          overwrite: args.overwrite,
        })),
    },
    publish_pdf: {
      action: "publish_pdf",
      inputSchema: PublishPdfArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["export"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["publishPdf"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("publishPdf", {
          layouts: args.layouts,
          directory: args.directory,
          prefix: args.prefix,
          device: args.device,
          media: args.media,
          units: args.units,
          rotationDeg: args.rotationDeg,
          overwrite: args.overwrite,
          dryRun: args.dryRun,
        })),
    },
    plot_style_set: {
      action: "plot_style_set",
      inputSchema: PlotStyleSetArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setPlotStyle"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setPlotStyle", {
          layout: args.layout,
          styleSheet: args.styleSheet,
        })),
    },
    plot_style_list: {
      action: "plot_style_list",
      inputSchema: PlotStyleListArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listPlotStyles"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listPlotStyles", {})),
    },
    sheets_from_frames: {
      action: "sheets_from_frames",
      inputSchema: SheetsFromFramesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["sheetsFromFrames"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("sheetsFromFrames", {
          frameLayer: args.frameLayer,
          namePrefix: args.namePrefix,
          scale: args.scale,
          locked: args.locked,
          maxFrames: args.maxFrames,
          minArea: args.minArea,
          onExisting: args.onExisting,
        })),
    },
    validate_sheet: {
      action: "validate_sheet",
      inputSchema: ValidateSheetArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect", "analyze"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["validateSheet"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("validateSheet", {
          layouts: args.layouts,
          minTextHeight: args.minTextHeight,
          requireViewport: args.requireViewport,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_sheet",
      displayName: "Civil 3D Sheet",
      description: "Manages layouts and paper-space viewports (create, copy, scale, lock).",
      inputShape: sheetInputShape,
      supportedActions: [...sheetActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
