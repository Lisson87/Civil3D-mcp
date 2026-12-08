import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();
const Point2 = z.object({ x: z.number(), y: z.number(), z: z.number().optional() });

const XrefAttachArgs = z.object({
  action: z.literal("xref_attach"),
  path: z.string().min(1),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  scale: z.number().positive().optional(),
  rotationDeg: z.number().optional(),
  blockName: z.string().optional(),
  layer: z.string().optional(),
});

const ListXrefsArgs = z.object({ action: z.literal("list_xrefs") });

const ImageAttachArgs = z.object({
  action: z.literal("image_attach"),
  path: z.string().min(1),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  scale: z.number().positive().optional(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
});

const XrefNamesArgs = z.object({
  action: z.literal("xref_reload"),
  names: z.array(z.string().min(1)).min(1),
});

const XrefDetachArgs = z.object({
  action: z.literal("xref_detach"),
  names: z.array(z.string().min(1)).min(1),
});

const ImagePropertiesArgs = z.object({
  action: z.literal("image_properties"),
  handle: z.string().min(1),
  brightness: z.number().min(0).max(255).optional(),
  contrast: z.number().min(0).max(255).optional(),
  fade: z.number().min(0).max(255).optional(),
  transparency: z.boolean().optional(),
  show: z.boolean().optional(),
});

const ImageClipArgs = z.object({
  action: z.literal("image_clip"),
  handle: z.string().min(1),
  boundary: z.enum(["rectangle", "poly"]).optional(),
  points: z.array(Point2).min(2),
});

const XrefBindArgs = z.object({
  action: z.literal("xref_bind"),
  names: z.array(z.string().min(1)).min(1),
  insertBind: z.boolean().optional(),
});

const PdfAttachArgs = z.object({
  action: z.literal("pdf_attach"),
  path: z.string().min(1),
  x: z.number().optional(),
  y: z.number().optional(),
  z: z.number().optional(),
  scale: z.number().positive().optional(),
  rotationDeg: z.number().optional(),
  layer: z.string().optional(),
  name: z.string().optional(),
});

const PdfClipArgs = z.object({
  action: z.literal("pdf_clip"),
  handle: z.string().min(1),
  points: z.array(Point2).min(3),
});

const externalActionEnum = ["xref_attach", "list_xrefs", "xref_reload", "xref_detach", "xref_bind", "image_attach", "image_properties", "image_clip", "pdf_attach", "pdf_clip"] as const;

const externalInputShape = {
  action: z.enum(externalActionEnum),
  path: z.string().optional(),
  x: z.number().optional(),
  y: z.number().optional(),
  z: z.number().optional(),
  scale: z.number().optional(),
  rotationDeg: z.number().optional(),
  blockName: z.string().optional(),
  layer: z.string().optional(),
  names: z.array(z.string()).optional(),
  handle: z.string().optional(),
  brightness: z.number().optional(),
  contrast: z.number().optional(),
  fade: z.number().optional(),
  transparency: z.boolean().optional(),
  show: z.boolean().optional(),
  boundary: z.enum(["rectangle", "poly"]).optional(),
  points: z.array(Point2).optional(),
  insertBind: z.boolean().optional(),
  name: z.string().optional(),
};

export const EXTERNAL_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "external",
  actions: {
    xref_attach: {
      action: "xref_attach",
      inputSchema: XrefAttachArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "import"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["attachXref"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("attachXref", {
          path: args.path,
          x: args.x,
          y: args.y,
          z: args.z,
          scale: args.scale,
          rotationDeg: args.rotationDeg,
          blockName: args.blockName,
          layer: args.layer,
        })),
    },
    list_xrefs: {
      action: "list_xrefs",
      inputSchema: ListXrefsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listXrefs"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listXrefs", {})),
    },
    image_attach: {
      action: "image_attach",
      inputSchema: ImageAttachArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "import"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["attachRasterImage"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("attachRasterImage", {
          path: args.path,
          x: args.x,
          y: args.y,
          z: args.z,
          scale: args.scale,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
        })),
    },
    xref_reload: {
      action: "xref_reload",
      inputSchema: XrefNamesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "import"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["reloadXrefs"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("reloadXrefs", { names: args.names })),
    },
    xref_detach: {
      action: "xref_detach",
      inputSchema: XrefDetachArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["delete", "edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["detachXrefs"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("detachXrefs", { names: args.names })),
    },
    image_properties: {
      action: "image_properties",
      inputSchema: ImagePropertiesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setRasterImageProperties"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setRasterImageProperties", {
          handle: args.handle,
          brightness: args.brightness,
          contrast: args.contrast,
          fade: args.fade,
          transparency: args.transparency,
          show: args.show,
        })),
    },
    image_clip: {
      action: "image_clip",
      inputSchema: ImageClipArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["clipRasterImage"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("clipRasterImage", {
          handle: args.handle,
          boundary: args.boundary,
          points: args.points,
        })),
    },
    xref_bind: {
      action: "xref_bind",
      inputSchema: XrefBindArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "import"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["bindXrefs"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("bindXrefs", {
          names: args.names,
          insertBind: args.insertBind,
        })),
    },
    pdf_attach: {
      action: "pdf_attach",
      inputSchema: PdfAttachArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create", "import"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["attachPdf"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("attachPdf", {
          path: args.path,
          x: args.x,
          y: args.y,
          z: args.z,
          scale: args.scale,
          rotationDeg: args.rotationDeg,
          layer: args.layer,
          name: args.name,
        })),
    },
    pdf_clip: {
      action: "pdf_clip",
      inputSchema: PdfClipArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["clipPdf"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("clipPdf", {
          handle: args.handle,
          points: args.points,
        })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_external",
      displayName: "Civil 3D External Data",
      description: "Attaches DWG xrefs and raster images, and lists xrefs with their status.",
      inputShape: externalInputShape,
      supportedActions: [...externalActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
