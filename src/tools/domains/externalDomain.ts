import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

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

const externalActionEnum = ["xref_attach", "list_xrefs", "image_attach"] as const;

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
