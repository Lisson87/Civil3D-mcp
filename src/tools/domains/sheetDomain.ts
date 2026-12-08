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

const sheetActionEnum = ["layout_list", "layout_create", "layout_copy", "viewport_create", "page_setup", "plot_to_pdf", "publish_pdf"] as const;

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
    page_setup: {
      action: "page_setup",
      inputSchema: PageSetupArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "manage"],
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
