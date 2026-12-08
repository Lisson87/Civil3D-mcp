import { z } from "zod";
import { withApplicationConnection } from "../../utils/ConnectionManager.js";
import type { DomainToolDefinition } from "../domainRuntime.js";

const GenericResponseSchema = z.object({}).passthrough();

const ListStylesArgs = z.object({ action: z.literal("list_styles") });

const CreateStyleArgs = z.object({
  action: z.literal("create_dimension_style"),
  name: z.string().min(1),
  textHeight: z.number().positive().optional(),
  arrowSize: z.number().positive().optional(),
  scale: z.number().positive().optional(),
  decimals: z.number().int().min(0).max(8).optional(),
  linearFactor: z.number().positive().optional(),
  textAboveDimLine: z.boolean().optional(),
  suppressTrailingZeros: z.boolean().optional(),
  overwrite: z.boolean().optional(),
});

const UpdateStyleArgs = z.object({
  action: z.literal("update_dimension_style"),
  name: z.string().min(1),
  textHeight: z.number().positive().optional(),
  arrowSize: z.number().positive().optional(),
  scale: z.number().positive().optional(),
  decimals: z.number().int().min(0).max(8).optional(),
  linearFactor: z.number().positive().optional(),
  textAboveDimLine: z.boolean().optional(),
  suppressTrailingZeros: z.boolean().optional(),
});

const SetCurrentStyleArgs = z.object({
  action: z.literal("set_current_dimension_style"),
  name: z.string().min(1),
});

const LinearArgs = z.object({
  action: z.literal("dimension_linear"),
  p1X: z.number(),
  p1Y: z.number(),
  p2X: z.number(),
  p2Y: z.number(),
  dimX: z.number(),
  dimY: z.number(),
  rotationDeg: z.number().optional(),
  text: z.string().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
});

const AngularArgs = z.object({
  action: z.literal("dimension_angular"),
  mode: z.enum(["point3", "lines"]).optional(),
  arcX: z.number(),
  arcY: z.number(),
  centerX: z.number().optional(),
  centerY: z.number().optional(),
  p1X: z.number().optional(),
  p1Y: z.number().optional(),
  p2X: z.number().optional(),
  p2Y: z.number().optional(),
  l1x1: z.number().optional(),
  l1y1: z.number().optional(),
  l1x2: z.number().optional(),
  l1y2: z.number().optional(),
  l2x1: z.number().optional(),
  l2y1: z.number().optional(),
  l2x2: z.number().optional(),
  l2y2: z.number().optional(),
  text: z.string().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
});

const DiameterArgs = z.object({
  action: z.literal("dimension_diameter"),
  handle: z.string().min(1),
  chordAngleDeg: z.number().optional(),
  leaderLength: z.number().nonnegative().optional(),
  text: z.string().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
});

const MLeaderArgs = z.object({
  action: z.literal("mleader"),
  text: z.string().min(1),
  arrowX: z.number(),
  arrowY: z.number(),
  textX: z.number(),
  textY: z.number(),
  textHeight: z.number().positive().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
});

const TextStyleListArgs = z.object({ action: z.literal("text_style_list") });

const TextStyleCreateArgs = z.object({
  action: z.literal("text_style_create"),
  name: z.string().min(1),
  textSize: z.number().nonnegative().optional(),
  xScale: z.number().positive().optional(),
  fileName: z.string().optional(),
  bigFontFileName: z.string().optional(),
  isVertical: z.boolean().optional(),
  overwrite: z.boolean().optional(),
});

const TextStyleUpdateArgs = z.object({
  action: z.literal("text_style_update"),
  name: z.string().min(1),
  textSize: z.number().nonnegative().optional(),
  xScale: z.number().positive().optional(),
  fileName: z.string().optional(),
  bigFontFileName: z.string().optional(),
  isVertical: z.boolean().optional(),
});

const TextStyleSetCurrentArgs = z.object({
  action: z.literal("text_style_set_current"),
  name: z.string().min(1),
});

const MTextEditArgs = z.object({
  action: z.literal("mtext_edit"),
  handle: z.string().min(1),
  contents: z.string().optional(),
  width: z.number().nonnegative().optional(),
  textHeight: z.number().positive().optional(),
  rotationDeg: z.number().optional(),
  attachment: z.number().int().min(1).max(9).optional(),
  style: z.string().optional(),
});

const TableCreateArgs = z.object({
  action: z.literal("table_create"),
  rows: z.number().int().min(1).max(500).optional(),
  columns: z.number().int().min(1).max(50).optional(),
  x: z.number(),
  y: z.number(),
  z: z.number().optional(),
  rowHeight: z.number().positive().optional(),
  columnWidth: z.number().positive().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
  data: z.array(z.array(z.union([z.string(), z.number(), z.null()]))).optional(),
});

const TableReadArgs = z.object({
  action: z.literal("table_read"),
  handle: z.string().min(1).optional(),
  format: z.enum(["json", "csv"]).optional(),
  path: z.string().min(1).optional(),
  overwrite: z.boolean().optional(),
  maxRows: z.number().int().min(1).max(500).optional(),
  maxColumns: z.number().int().min(1).max(100).optional(),
});

const TableSetCellArgs = z.object({
  action: z.literal("table_set_cell"),
  handle: z.string().min(1),
  row: z.number().int().min(0),
  column: z.number().int().min(0),
  text: z.string(),
});

const TableFillArgs = z.object({
  action: z.literal("table_fill"),
  handle: z.string().min(1),
  cells: z
    .array(
      z.object({
        row: z.number().int().min(0),
        column: z.number().int().min(0),
        text: z.string(),
      }),
    )
    .min(1)
    .max(5000),
});

const TableAddRowsArgs = z.object({
  action: z.literal("table_add_rows"),
  handle: z.string().min(1),
  count: z.number().int().min(1).max(200).optional(),
  index: z.number().int().min(0).optional(),
  rowHeight: z.number().positive().optional(),
});

const TextReplaceArgs = z.object({
  action: z.literal("text_replace"),
  find: z.string().min(1),
  replace: z.string().optional(),
  caseSensitive: z.boolean().optional(),
  layer: z.string().optional(),
  blockName: z.string().optional(),
  includeText: z.boolean().optional(),
  includeMText: z.boolean().optional(),
  includeAttributes: z.boolean().optional(),
  handles: z.array(z.string().min(1)).min(1).optional(),
});

const DimContinueArgs = z.object({
  action: z.literal("dimension_continue"),
  handle: z.string().min(1),
  x: z.number(),
  y: z.number(),
  text: z.string().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
});

const DimBaselineArgs = z.object({
  action: z.literal("dimension_baseline"),
  handle: z.string().min(1),
  x: z.number(),
  y: z.number(),
  offset: z.number().positive(),
  text: z.string().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
});

const DimOrdinateArgs = z.object({
  action: z.literal("dimension_ordinate"),
  useXAxis: z.boolean().optional(),
  x: z.number(),
  y: z.number(),
  leaderX: z.number(),
  leaderY: z.number(),
  text: z.string().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
});

const AnnotationScaleArgs = z.object({
  action: z.literal("annotation_scale"),
  name: z.string().min(1),
});

const annotationActionEnum = [
  "list_styles",
  "create_dimension_style",
  "update_dimension_style",
  "set_current_dimension_style",
  "dimension_linear",
  "dimension_angular",
  "dimension_diameter",
  "dimension_continue",
  "dimension_baseline",
  "dimension_ordinate",
  "mleader",
  "text_style_list",
  "text_style_create",
  "text_style_update",
  "text_style_set_current",
  "mtext_edit",
  "table_create",
  "table_read",
  "table_set_cell",
  "table_fill",
  "table_add_rows",
  "text_replace",
  "annotation_scale",
] as const;

const annotationInputShape = {
  action: z.enum(annotationActionEnum),
  name: z.string().optional(),
  textHeight: z.number().positive().optional(),
  arrowSize: z.number().positive().optional(),
  scale: z.number().positive().optional(),
  decimals: z.number().int().min(0).max(8).optional(),
  linearFactor: z.number().positive().optional(),
  textAboveDimLine: z.boolean().optional(),
  suppressTrailingZeros: z.boolean().optional(),
  overwrite: z.boolean().optional(),
  p1X: z.number().optional(),
  p1Y: z.number().optional(),
  p2X: z.number().optional(),
  p2Y: z.number().optional(),
  dimX: z.number().optional(),
  dimY: z.number().optional(),
  rotationDeg: z.number().optional(),
  text: z.string().optional(),
  style: z.string().optional(),
  layer: z.string().optional(),
  mode: z.enum(["point3", "lines"]).optional(),
  arcX: z.number().optional(),
  arcY: z.number().optional(),
  centerX: z.number().optional(),
  centerY: z.number().optional(),
  l1x1: z.number().optional(),
  l1y1: z.number().optional(),
  l1x2: z.number().optional(),
  l1y2: z.number().optional(),
  l2x1: z.number().optional(),
  l2y1: z.number().optional(),
  l2x2: z.number().optional(),
  l2y2: z.number().optional(),
  handle: z.string().optional(),
  chordAngleDeg: z.number().optional(),
  leaderLength: z.number().nonnegative().optional(),
  arrowX: z.number().optional(),
  arrowY: z.number().optional(),
  textX: z.number().optional(),
  textY: z.number().optional(),
  textSize: z.number().optional(),
  xScale: z.number().optional(),
  fileName: z.string().optional(),
  bigFontFileName: z.string().optional(),
  isVertical: z.boolean().optional(),
  contents: z.string().optional(),
  attachment: z.number().int().min(1).max(9).optional(),
  rows: z.number().int().min(1).max(500).optional(),
  columns: z.number().int().min(1).max(50).optional(),
  rowHeight: z.number().positive().optional(),
  columnWidth: z.number().positive().optional(),
  data: z.array(z.array(z.union([z.string(), z.number(), z.null()]))).optional(),
  useXAxis: z.boolean().optional(),
  offset: z.number().positive().optional(),
  leaderX: z.number().optional(),
  leaderY: z.number().optional(),
  find: z.string().optional(),
  replace: z.string().optional(),
  caseSensitive: z.boolean().optional(),
  includeText: z.boolean().optional(),
  includeMText: z.boolean().optional(),
  includeAttributes: z.boolean().optional(),
  handles: z.array(z.string()).optional(),
  blockName: z.string().optional(),
  format: z.enum(["json", "csv"]).optional(),
  path: z.string().optional(),
  maxRows: z.number().int().min(1).max(500).optional(),
  maxColumns: z.number().int().min(1).max(100).optional(),
  row: z.number().int().min(0).optional(),
  column: z.number().int().min(0).optional(),
  cells: z
    .array(
      z.object({
        row: z.number().int().min(0),
        column: z.number().int().min(0),
        text: z.string(),
      }),
    )
    .optional(),
  count: z.number().int().min(1).max(200).optional(),
  index: z.number().int().min(0).optional(),
};

export const ANNOTATION_DOMAIN_DEFINITION: DomainToolDefinition = {
  domain: "annotation",
  actions: {
    list_styles: {
      action: "list_styles",
      inputSchema: ListStylesArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listDimensionStyles"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listDimensionStyles", {})),
    },
    create_dimension_style: {
      action: "create_dimension_style",
      inputSchema: CreateStyleArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createDimensionStyle"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createDimensionStyle", {
          name: args.name,
          textHeight: args.textHeight,
          arrowSize: args.arrowSize,
          scale: args.scale,
          decimals: args.decimals,
          linearFactor: args.linearFactor,
          textAboveDimLine: args.textAboveDimLine,
          suppressTrailingZeros: args.suppressTrailingZeros,
          overwrite: args.overwrite,
        })),
    },
    update_dimension_style: {
      action: "update_dimension_style",
      inputSchema: UpdateStyleArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["updateDimensionStyle"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("updateDimensionStyle", {
          name: args.name,
          textHeight: args.textHeight,
          arrowSize: args.arrowSize,
          scale: args.scale,
          decimals: args.decimals,
          linearFactor: args.linearFactor,
          textAboveDimLine: args.textAboveDimLine,
          suppressTrailingZeros: args.suppressTrailingZeros,
        })),
    },
    set_current_dimension_style: {
      action: "set_current_dimension_style",
      inputSchema: SetCurrentStyleArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setCurrentDimensionStyle"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setCurrentDimensionStyle", { name: args.name })),
    },
    dimension_linear: {
      action: "dimension_linear",
      inputSchema: LinearArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createLinearDimension"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createLinearDimension", {
          p1X: args.p1X,
          p1Y: args.p1Y,
          p2X: args.p2X,
          p2Y: args.p2Y,
          dimX: args.dimX,
          dimY: args.dimY,
          rotationDeg: args.rotationDeg,
          text: args.text,
          style: args.style,
          layer: args.layer,
        })),
    },
    dimension_angular: {
      action: "dimension_angular",
      inputSchema: AngularArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createAngularDimension"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createAngularDimension", {
          mode: args.mode,
          arcX: args.arcX,
          arcY: args.arcY,
          centerX: args.centerX,
          centerY: args.centerY,
          p1X: args.p1X,
          p1Y: args.p1Y,
          p2X: args.p2X,
          p2Y: args.p2Y,
          l1x1: args.l1x1,
          l1y1: args.l1y1,
          l1x2: args.l1x2,
          l1y2: args.l1y2,
          l2x1: args.l2x1,
          l2y1: args.l2y1,
          l2x2: args.l2x2,
          l2y2: args.l2y2,
          text: args.text,
          style: args.style,
          layer: args.layer,
        })),
    },
    dimension_diameter: {
      action: "dimension_diameter",
      inputSchema: DiameterArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createDiameterDimension"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createDiameterDimension", {
          handle: args.handle,
          chordAngleDeg: args.chordAngleDeg,
          leaderLength: args.leaderLength,
          text: args.text,
          style: args.style,
          layer: args.layer,
        })),
    },
    mleader: {
      action: "mleader",
      inputSchema: MLeaderArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createMLeader"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createMLeader", {
          text: args.text,
          arrowX: args.arrowX,
          arrowY: args.arrowY,
          textX: args.textX,
          textY: args.textY,
          textHeight: args.textHeight,
          style: args.style,
          layer: args.layer,
        })),
    },
    text_style_list: {
      action: "text_style_list",
      inputSchema: TextStyleListArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["listTextStyles"],
      execute: async () => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("listTextStyles", {})),
    },
    text_style_create: {
      action: "text_style_create",
      inputSchema: TextStyleCreateArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createTextStyle"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createTextStyle", {
          name: args.name,
          textSize: args.textSize,
          xScale: args.xScale,
          fileName: args.fileName,
          bigFontFileName: args.bigFontFileName,
          isVertical: args.isVertical,
          overwrite: args.overwrite,
        })),
    },
    text_style_update: {
      action: "text_style_update",
      inputSchema: TextStyleUpdateArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["updateTextStyle"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("updateTextStyle", {
          name: args.name,
          textSize: args.textSize,
          xScale: args.xScale,
          fileName: args.fileName,
          bigFontFileName: args.bigFontFileName,
          isVertical: args.isVertical,
        })),
    },
    text_style_set_current: {
      action: "text_style_set_current",
      inputSchema: TextStyleSetCurrentArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit", "manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setCurrentTextStyle"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setCurrentTextStyle", { name: args.name })),
    },
    mtext_edit: {
      action: "mtext_edit",
      inputSchema: MTextEditArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["editMText"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("editMText", {
          handle: args.handle,
          contents: args.contents,
          width: args.width,
          textHeight: args.textHeight,
          rotationDeg: args.rotationDeg,
          attachment: args.attachment,
          style: args.style,
        })),
    },
    dimension_continue: {
      action: "dimension_continue",
      inputSchema: DimContinueArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["continueDimension"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("continueDimension", {
          handle: args.handle,
          x: args.x,
          y: args.y,
          text: args.text,
          style: args.style,
          layer: args.layer,
        })),
    },
    dimension_baseline: {
      action: "dimension_baseline",
      inputSchema: DimBaselineArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["baselineDimension"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("baselineDimension", {
          handle: args.handle,
          x: args.x,
          y: args.y,
          offset: args.offset,
          text: args.text,
          style: args.style,
          layer: args.layer,
        })),
    },
    dimension_ordinate: {
      action: "dimension_ordinate",
      inputSchema: DimOrdinateArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["ordinateDimension"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("ordinateDimension", {
          useXAxis: args.useXAxis,
          x: args.x,
          y: args.y,
          leaderX: args.leaderX,
          leaderY: args.leaderY,
          text: args.text,
          style: args.style,
          layer: args.layer,
        })),
    },
    table_create: {
      action: "table_create",
      inputSchema: TableCreateArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["create"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["createTable"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("createTable", {
          rows: args.rows,
          columns: args.columns,
          x: args.x,
          y: args.y,
          z: args.z,
          rowHeight: args.rowHeight,
          columnWidth: args.columnWidth,
          style: args.style,
          layer: args.layer,
          data: args.data,
        })),
    },
    table_read: {
      action: "table_read",
      inputSchema: TableReadArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["query", "inspect"],
      requiresActiveDrawing: true,
      safeForRetry: true,
      pluginMethods: ["readTable"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("readTable", {
          handle: args.handle,
          format: args.format,
          path: args.path,
          overwrite: args.overwrite,
          maxRows: args.maxRows,
          maxColumns: args.maxColumns,
        })),
    },
    table_set_cell: {
      action: "table_set_cell",
      inputSchema: TableSetCellArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setTableCell"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setTableCell", {
          handle: args.handle,
          row: args.row,
          column: args.column,
          text: args.text,
        })),
    },
    table_fill: {
      action: "table_fill",
      inputSchema: TableFillArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["fillTable"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("fillTable", {
          handle: args.handle,
          cells: args.cells,
        })),
    },
    table_add_rows: {
      action: "table_add_rows",
      inputSchema: TableAddRowsArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["addTableRows"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("addTableRows", {
          handle: args.handle,
          count: args.count,
          index: args.index,
          rowHeight: args.rowHeight,
        })),
    },
    text_replace: {
      action: "text_replace",
      inputSchema: TextReplaceArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["edit"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["findReplaceText"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("findReplaceText", {
          find: args.find,
          replace: args.replace,
          caseSensitive: args.caseSensitive,
          layer: args.layer,
          blockName: args.blockName,
          includeText: args.includeText,
          includeMText: args.includeMText,
          includeAttributes: args.includeAttributes,
          handles: args.handles,
        })),
    },
    annotation_scale: {
      action: "annotation_scale",
      inputSchema: AnnotationScaleArgs,
      responseSchema: GenericResponseSchema,
      capabilities: ["manage"],
      requiresActiveDrawing: true,
      safeForRetry: false,
      pluginMethods: ["setAnnotationScale"],
      execute: async (args) => await withApplicationConnection(async (appClient) =>
        await appClient.sendCommand("setAnnotationScale", { name: args.name })),
    },
  },
  exposures: [
    {
      toolName: "civil3d_annotation",
      displayName: "Civil 3D Annotation",
      description: "Manages dimension and text styles, creates linear, angular and diameter dimensions, multileader notes, edits MTEXT, replaces text across the drawing, and creates or edits AutoCAD tables.",
      inputShape: annotationInputShape,
      supportedActions: [...annotationActionEnum],
      resolveAction: (rawArgs) => ({ action: String(rawArgs.action ?? ""), args: rawArgs }),
    },
  ],
};
