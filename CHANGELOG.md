# Changelog

## Fork build 3 - 2026-12-10

### Volume surfaces

- `civil3d_surface`: `volume_surface_create` creates and keeps a TIN volume
  surface (base/comparison, name, style, description, `overwrite`), returning
  cut/fill/net right away.
- `volume_surface_list` reports every volume surface with its volumes, style
  and description - the same data the Volume Dashboard shows.
- `volume_surface_delete` removes a volume surface by name (`force` allows a
  plain surface).
- `volume_report_table` inserts a volume summary table at `x`/`y`, either from
  existing volume surfaces or from an ad-hoc base/comparison pair that is not
  persisted.
- Limitation: `VolumeSurfaceProperties` exposes volumes but no 2D area, so the
  summary has no area column; the dashboard palette itself is UI-only.

## Fork build 2 - 2026-12-08

### New actions

- `civil3d_sheet`: `sheets_from_frames` turns closed polyline frames in model
  space into layouts with scaled viewports; `validate_sheet` reports missing or
  unlocked viewports, empty paper-space text and text below a minimum height.
- `civil3d_block`: `dyn_properties` and `dyn_set` read and write dynamic block
  properties (values are converted to the parameter's own type).
- `civil3d_selection select`: added `textContains`, `minLength`/`maxLength`,
  `minArea`/`maxArea` filters and `apply` to highlight the result in the editor.
- `save_as` accepts `version` (current, 2018, 2013, 2010, 2007, 2000).

## Fork build - 2026-12-08

### New actions

- `civil3d_sheet`: `preview_png` publishes a layout or model to a raster file
  through `PublishToWeb PNG.pc3` / `JPG.pc3`, with a clear error listing
  available raster devices when no such plotter is installed.
- `civil3d_drawing`: `run_script` executes up to 200 `{ method, params }` steps
  in a single MCP call. `simulate: true` runs the script inside a batch
  transaction and rolls it back; `diff: true` returns added/removed/modified
  entities by handle before and after.
- `civil3d_build` (new domain): `wall`, `opening`, `room`, `axes_grid`,
  `dimension_chain`, `stair` and `frame` draw building-plan primitives in one
  call instead of dozens of line calls.
- `civil3d_performance` (new tool): `performance_stats` reports per-method call
  counts, total/average/maximum duration and can reset the counters.
- `civil3d_utility`: `bom_from_attributes` (grouped block specification with
  CSV/XLSX output and optional table insertion), `export_summary_xlsx`.
- `civil3d_annotation`: `text_replace` (TEXT/MTEXT/attributes), `table_read`,
  `table_set_cell`, `table_fill`, `table_add_rows`.
- `civil3d_sheet`: the print actions advertised by the domain
  (`page_setup`, `plot_to_pdf`, `publish_pdf`, `plot_style_set`,
  `plot_style_list`) are now actually routed to the plugin.
- `civil3d_entity get` accepts `fields` to return only the requested fields.

### Fixes

- `export_attributes_csv` now honours the `layer` filter instead of ignoring it.
- XLSX output is written through `FileBoundary` (atomic replace, export roots),
  as required by the security boundary test.

### Tooling

- `scripts/build-and-stage.ps1` builds the plugin and the MCP server, runs the
  test suite and reports whether Civil 3D still holds the previous DLL.

## v1.2.1 — 2026-07-14

### Production readiness

- Added a self-contained Claude Desktop MCPB package, a byte-identical legacy
  DXT compatibility artifact, installer configuration, checksum generation, and
  official manifest validation through `npm run package:claude`.
- Added a compact 33-tool default MCP surface while keeping 216 manifest-backed
  canonical and alias routes available internally; set
  `CIVIL3D_ENABLE_TOOL_ALIASES=true` to expose the full 218-tool MCP surface.
- Added first-class MCP output schemas, structured content, annotations,
  resources, progress notifications, and report-resource retrieval.
- Added parameter-bound, drawing-bound approval receipts, bounded serialized
  host execution, disconnect cancellation, idempotency, and stable errors.
- Added bounded background jobs for publishing, imports, corridor rebuilds, and
  bulk QC, with terminal retention and cancellation telemetry.
- Added liveness, readiness, plugin, queue, and version endpoints on the local
  HTTP bridge at port 3000.
- Added rotating native plugin logs with file-health and last-error telemetry.
- Added CI, generated tool documentation, manifest/dispatcher parity, package
  inspection, startup smoke, and opt-in live Civil 3D host validation.
- Removed tracked Autodesk assemblies; Release builds resolve licensed Civil 3D
  2026 references through `Civil3DReferencesPath`.

### Live validation

- Validated plugin 1.2.1.0 against Civil 3D 2026 on port 8080.
- Validated the spawned stdio MCP client, HTTP registration and routing,
  approvals, concurrency, document switching, create/undo/delete, temporary
  TIN-volume rollback, job cancellation/completion, and response limits.

## v1.1.0 — 2026-03-17

### Summary

Adds 12 new tools across 3 categories (parcel editing, survey processing, data shortcut management) to bring the total MCP tool count to 162.

---

### MCP Server (TypeScript)

**New tools (+12):**

| Category | New Tools | Actions |
|---|---|---|
| Parcel Editing | 4 | create, edit, lot-line-adjust, report |
| Survey Processing | 4 | observation-list, network-adjust, figure-create, landxml-import |
| Data Shortcut Management | 4 | create, promote, reference, sync |

**New files:**
- `src/tools/civil3d_parcel_editing.ts` — parcel CRUD and lot-line adjustment
- `src/tools/civil3d_survey_processing.ts` — survey observation, network adjustment, LandXML import
- `src/tools/civil3d_data_shortcut_mgmt.ts` — data shortcut lifecycle management
- `tests/parcel_survey_shortcuts.test.ts` — 34 schema-level tests

**Deferred:** gravity pipe HGL solver and APS 3D viewer (high complexity, no operational demand).

---

## v1.0.0 — 2026-03-17

### Summary

First stable release of the Civil3D MCP Ecosystem: a 150-tool MCP server for Autodesk Civil 3D paired with an AI CoPilot WPF plugin and a full hydrology analysis engine.

---

### MCP Server (TypeScript)

**150 tools across 16 categories:**

| Category | Tools | Highlights |
|---|---|---|
| Alignment | 22 | Create, edit, stationing, offsets, superelevation, widening |
| Surface | 18 | TIN create/edit, breaklines, contours, volume analysis, sampling |
| Corridor | 12 | Create, rebuild, extract solids, edit frequency, targets |
| Profile | 14 | Surface profiles, layout profiles, PVI edit, design speeds |
| Pipe Networks | 10 | Pipes, structures, network analysis, interference |
| Grading | 8 | Feature lines, grading objects, volume balance |
| COGO / Points | 10 | Import/export, groups, inverse, traverse, intersection |
| Plan Production | 12 | Sheet sets, view frames, match lines, north arrows |
| QC | 18 | Design standard checks, clearance, slope, cross-fall |
| Quantity Takeoff | 10 | Cut/fill volumes, earthwork reports, material summary |
| Hydrology | 5 | Flow paths, low point, watershed delineation, catchment, rational method |
| Sample Lines | 4 | Group creation, section views, material table |
| Data Shortcuts | 4 | Create, reference, synchronize, export |
| Labels / Styles | 4 | Apply label sets, import/export styles |
| Utilities | 9 | Drawing context, layer management, export formats |

**Architecture:**
- MCP protocol over HTTP POST `/execute`
- Tool registry with per-tool Zod validation
- `civil3d_hydrology` tool handles 5 hydrological analysis actions

---

### AI CoPilot Plugin (C#)

**Command routing (all 150 categories):**
- `IsMcpDirectCommand()` — routes `civil3d_*` and `create_cogo_point` to MCP async handler
- `IsHydrologyCommand()` — routes hydrology commands to async MCP → CAD draw pipeline
- `CommandRouter.Execute()` — synchronous CAD transaction handler for 14 draw command types
- `HandleMcpDirectCommandAsync()` — async MCP caller with formatted JObject result display

**Hydrology integration:**
- `HydrologyDrawer.cs` — draws flow paths (cyan), watershed boundaries (yellow), outlet markers (red)
- `McpClient.cs` — typed async methods for all 5 hydrology tools with result model classes
- Sequential workflow support: `lastHydroOutlet` chains `FindLowPoint` → `DelineateWatershed`

**AI providers supported:** Gemini, OpenAI, Anthropic

---

### Integration Tests

- 13 test files, **372 tests**, all passing
- End-to-end workflow tests covering alignment → surface → corridor → profile pipeline
- Hydrology workflow tests covering flow path → low point → watershed → catchment → runoff

---

### Bug Fixes

- **JFS-15**: Fixed structural C# compile error — hydrology methods were accidentally placed outside the `McpClient` class body
- **JFS-15**: Made `ExecuteMcpToolAsync` public (was private) to enable direct MCP command routing

---

### Known Limitations

- Civil 3D API calls require an active drawing session — no headless mode
- Hydrology delineation uses grid sampling (not DEM-optimized); large surfaces may be slow
- C# plugin targets .NET Framework 4.8 (AutoCAD/Civil 3D requirement)
