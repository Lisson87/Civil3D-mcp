using Autodesk.AutoCAD.DatabaseServices;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class DynamicBlockCommands
{
  public static Task<object?> PropertiesAsync(JsonObject? parameters)
  {
    var handlesNode = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var handles = handlesNode?
      .Select(node => node?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    var limit = Math.Clamp(PluginRuntime.GetOptionalInt(parameters, "limit") ?? 50, 1, 500);
    var includeValues = PluginRuntime.GetOptionalBool(parameters, "allowedValues") ?? true;

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);
      var handleSet = handles.Count > 0 ? new HashSet<string>(handles, StringComparer.OrdinalIgnoreCase) : null;

      var blocks = new List<Dictionary<string, object?>>();
      var dynamicCount = 0;

      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not BlockReference reference || reference.IsErased)
        {
          continue;
        }

        var handle = reference.Handle.ToString();
        if (handleSet != null && !handleSet.Contains(handle))
        {
          continue;
        }

        if (!reference.IsDynamicBlock)
        {
          continue;
        }

        dynamicCount++;
        if (blocks.Count >= limit)
        {
          continue;
        }

        var record = transaction.GetObject(reference.BlockTableRecord, OpenMode.ForRead, false) as BlockTableRecord;
        var properties = new List<Dictionary<string, object?>>();
        foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
        {
          var entry = new Dictionary<string, object?>
          {
            ["name"] = property.PropertyName,
            ["value"] = FormatValue(property.Value),
            ["readOnly"] = property.ReadOnly,
            ["visible"] = property.Show,
          };

          if (includeValues)
          {
            var allowed = property.GetAllowedValues()?
              .Cast<object>()
              .Take(50)
              .Select(FormatValue)
              .ToList();
            if (allowed is { Count: > 0 })
            {
              entry["allowedValues"] = allowed;
            }
          }

          properties.Add(entry);
        }

        blocks.Add(new Dictionary<string, object?>
        {
          ["handle"] = handle,
          ["blockName"] = record?.Name ?? reference.Name,
          ["layer"] = reference.Layer,
          ["x"] = reference.Position.X,
          ["y"] = reference.Position.Y,
          ["properties"] = properties,
        });
      }

      return new Dictionary<string, object?>
      {
        ["dynamicBlockCount"] = dynamicCount,
        ["returnedCount"] = blocks.Count,
        ["limited"] = dynamicCount > blocks.Count,
        ["blocks"] = blocks,
      };
    });
  }

  public static Task<object?> SetPropertyAsync(JsonObject? parameters)
  {
    var handle = PluginRuntime.GetRequiredString(parameters, "handle");
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var valueNode = PluginRuntime.GetParameter(parameters, "value") as JsonNode
      ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'value' is required.");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var objectId = EntityCommands.ResolveHandle(database, handle);
      var reference = transaction.GetObject(objectId, OpenMode.ForRead, false) as BlockReference
        ?? throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Handle '{handle}' does not reference a block reference.");

      if (!reference.IsDynamicBlock)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Block '{handle}' is not a dynamic block.");
      }

      DynamicBlockReferenceProperty? target = null;
      foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
      {
        if (string.Equals(property.PropertyName, name, StringComparison.OrdinalIgnoreCase))
        {
          target = property;
          break;
        }
      }

      if (target == null)
      {
        var available = reference.DynamicBlockReferencePropertyCollection
          .Cast<DynamicBlockReferenceProperty>()
          .Select(property => property.PropertyName)
          .ToList();
        throw new JsonRpcDispatchException(
          "CIVIL3D.OBJECT_NOT_FOUND",
          $"Property '{name}' was not found. Available: {string.Join(", ", available)}.");
      }

      if (target.ReadOnly)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Property '{name}' is read-only.");
      }

      var previous = FormatValue(target.Value);
      var converted = ConvertValue(target, valueNode);
      reference.UpgradeOpen();
      target.Value = converted;

      return new Dictionary<string, object?>
      {
        ["handle"] = handle,
        ["name"] = target.PropertyName,
        ["previous"] = previous,
        ["value"] = FormatValue(target.Value),
      };
    });
  }

  private static object ConvertValue(DynamicBlockReferenceProperty property, JsonNode node)
  {
    if (node is JsonValue value)
    {
      var current = property.Value;

      if (current is bool)
      {
        if (value.TryGetValue<bool>(out var boolean))
        {
          return boolean;
        }

        if (value.TryGetValue<string>(out var booleanText) && bool.TryParse(booleanText, out var parsedBoolean))
        {
          return parsedBoolean;
        }
      }

      if (current is string)
      {
        if (value.TryGetValue<string>(out var text))
        {
          return MatchAllowedValue(property, text) ?? text;
        }

        return node.ToJsonString().Trim('"');
      }

      var numberText = value.TryGetValue<string>(out var stringValue)
        ? stringValue
        : Convert.ToString(node is JsonValue jsonValue ? jsonValue.GetValue<object>() : node, CultureInfo.InvariantCulture) ?? string.Empty;

      if (current is double && double.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue))
      {
        return doubleValue;
      }

      if (current is float && float.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out var floatValue))
      {
        return floatValue;
      }

      if (current is short && short.TryParse(numberText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var shortValue))
      {
        return shortValue;
      }

      if (current is int && int.TryParse(numberText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
      {
        return intValue;
      }

      if (current is long && long.TryParse(numberText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var longValue))
      {
        return longValue;
      }

      return MatchAllowedValue(property, numberText) ?? numberText;
    }

    return node.ToJsonString().Trim('"');
  }

  private static object? MatchAllowedValue(DynamicBlockReferenceProperty property, string candidate)
  {
    var allowedValues = property.GetAllowedValues();
    if (allowedValues == null)
    {
      return null;
    }

    foreach (var allowed in allowedValues)
    {
      if (string.Equals(FormatValue(allowed), candidate, StringComparison.OrdinalIgnoreCase))
      {
        return allowed;
      }
    }

    return null;
  }

  private static string FormatValue(object? value)
    => value switch
    {
      null => string.Empty,
      double number => number.ToString("R", CultureInfo.InvariantCulture),
      float number => number.ToString("R", CultureInfo.InvariantCulture),
      IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
      _ => value.ToString() ?? string.Empty,
    };
}
