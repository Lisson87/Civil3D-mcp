import { describe, expect, it } from "vitest";
import { z } from "zod";
import { zodToJsonSchema } from "zod-to-json-schema";
import { MIGRATED_DOMAIN_DEFINITIONS } from "../src/tools/toolManifest.js";

// A single invalid tool schema makes MCP clients reject the entire tool list
// (e.g. "Tool N function has invalid 'parameters' schema"). The most common
// cause is z.tuple(...), which serializes to a Draft-4 style tuple
// (`items: [{...}, {...}]`) that is invalid JSON Schema 2020-12.
function findArrayValuedItems(node: unknown, path: string, hits: string[]): void {
  if (node === null || typeof node !== "object") return;
  if (Array.isArray(node)) {
    node.forEach((item, index) => findArrayValuedItems(item, `${path}[${index}]`, hits));
    return;
  }
  for (const [key, value] of Object.entries(node as Record<string, unknown>)) {
    if (key === "items" && Array.isArray(value)) {
      hits.push(`${path}.items`);
      continue;
    }
    findArrayValuedItems(value, `${path}.${key}`, hits);
  }
}

describe("tool input schemas", () => {
  const tools = MIGRATED_DOMAIN_DEFINITIONS.flatMap((definition) =>
    definition.exposures.map((exposure) => ({ definition, exposure })),
  );

  it("converts every exposed tool input shape to JSON Schema without throwing", () => {
    const failures: string[] = [];
    for (const { exposure } of tools) {
      try {
        zodToJsonSchema(z.object(exposure.inputShape), {
          target: "jsonSchema2020",
          $refStrategy: "none",
        });
      } catch (error) {
        failures.push(`${exposure.toolName}: ${String(error)}`);
      }
    }
    expect(failures).toEqual([]);
  });

  it("never emits tuple-style arrays (items: [..]) that break JSON Schema 2020-12", () => {
    const hits: string[] = [];
    for (const { exposure } of tools) {
      const schema = zodToJsonSchema(z.object(exposure.inputShape), {
        target: "jsonSchema2020",
        $refStrategy: "none",
      });
      findArrayValuedItems(schema, exposure.toolName, hits);
    }
    expect(hits).toEqual([]);
  });

  it("defines an input schema for every action", () => {
    const missing: string[] = [];
    for (const definition of MIGRATED_DOMAIN_DEFINITIONS) {
      for (const [actionName, action] of Object.entries(definition.actions)) {
        if (!action?.inputSchema) {
          missing.push(`${definition.domain}.${actionName}`);
        }
      }
    }
    expect(missing).toEqual([]);
  });

  it("accepts sampling methods for surface sample_elevations", () => {
    const surface = MIGRATED_DOMAIN_DEFINITIONS
      .flatMap((definition) => definition.exposures)
      .find((exposure) => exposure.toolName === "civil3d_surface");
    expect(surface).toBeDefined();
    const parsed = z.object(surface!.inputShape).safeParse({
      action: "sample_elevations",
      name: "Surface1",
      method: "grid",
      gridSpacing: 10,
    });
    expect(parsed.success).toBe(true);
  });
});
