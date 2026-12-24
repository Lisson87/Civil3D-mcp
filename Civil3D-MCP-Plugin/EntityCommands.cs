using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class EntityCommands
{
  public static Task<object?> ListEntitiesAsync(JsonObject? parameters)
  {
    // "filterType"/"filterLayer" are the advertised MCP parameter names; keep the
    // older "type"/"layer" spellings working as aliases.
    var typeFilter = PluginRuntime.GetOptionalString(parameters, "type")
      ?? PluginRuntime.GetOptionalString(parameters, "filterType");
    var layerFilter = PluginRuntime.GetOptionalString(parameters, "layer")
      ?? PluginRuntime.GetOptionalString(parameters, "filterLayer");
    var windowX1 = PluginRuntime.GetOptionalDouble(parameters, "windowX1");
    var windowY1 = PluginRuntime.GetOptionalDouble(parameters, "windowY1");
    var windowX2 = PluginRuntime.GetOptionalDouble(parameters, "windowX2");
    var windowY2 = PluginRuntime.GetOptionalDouble(parameters, "windowY2");
    var hasWindow = windowX1.HasValue || windowY1.HasValue || windowX2.HasValue || windowY2.HasValue;
    if (hasWindow && !(windowX1.HasValue && windowY1.HasValue && windowX2.HasValue && windowY2.HasValue))
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "listEntities window filters require windowX1, windowY1, windowX2 and windowY2 together.");
    }

    var winMinX = 0.0;
    var winMaxX = 0.0;
    var winMinY = 0.0;
    var winMaxY = 0.0;
    if (hasWindow)
    {
      winMinX = Math.Min(windowX1!.Value, windowX2!.Value);
      winMaxX = Math.Max(windowX1.Value, windowX2.Value);
      winMinY = Math.Min(windowY1!.Value, windowY2!.Value);
      winMaxY = Math.Max(windowY1.Value, windowY2.Value);
    }

    var limit = PluginRuntime.GetOptionalInt(parameters, "limit") ?? 200;
    if (limit < 1) limit = 1;
    if (limit > 1000) limit = 1000;

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

      var entities = new List<Dictionary<string, object?>>();
      var total = 0;
      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased)
        {
          continue;
        }

        Entity? entity;
        try
        {
          entity = transaction.GetObject(id, OpenMode.ForRead, false) as Entity;
        }
        catch
        {
          continue;
        }

        if (entity == null || entity.IsErased)
        {
          continue;
        }

        if (!MatchesType(entity, typeFilter))
        {
          continue;
        }

        if (!string.IsNullOrWhiteSpace(layerFilter) &&
            !string.Equals(entity.Layer, layerFilter, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        if (hasWindow)
        {
          Extents3d extents;
          try
          {
            extents = entity.GeometricExtents;
          }
          catch
          {
            continue;
          }

          var overlapsWindow =
            extents.MaxPoint.X >= winMinX && extents.MinPoint.X <= winMaxX &&
            extents.MaxPoint.Y >= winMinY && extents.MinPoint.Y <= winMaxY;
          if (!overlapsWindow)
          {
            continue;
          }
        }

        total++;
        if (entities.Count < limit)
        {
          entities.Add(DescribeEntity(entity));
        }
      }

      return new Dictionary<string, object?>
      {
        ["totalCount"] = total,
        ["returnedCount"] = entities.Count,
        ["limited"] = total > entities.Count,
        ["entities"] = entities,
      };
    });
  }

  public static Task<object?> GetEntityAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var fieldsNode = PluginRuntime.GetParameter(parameters, "fields") as JsonArray;
    var fields = fieldsNode?
      .Select(node => node?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var objectId = ResolveHandle(database, handleText);
      var entity = transaction.GetObject(objectId, OpenMode.ForRead, false) as Entity
        ?? throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Handle '{handleText}' does not reference an AutoCAD entity.");
      var description = DescribeEntity(entity);
      if (fields.Count == 0)
      {
        return description;
      }

      var filtered = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
      foreach (var field in fields)
      {
        if (description.TryGetValue(field, out var value))
        {
          filtered[field] = value;
        }
      }

      if (filtered.Count == 0)
      {
        throw new JsonRpcDispatchException(
          "CIVIL3D.INVALID_INPUT",
          $"None of the requested fields exist. Available: {string.Join(", ", description.Keys)}.");
      }

      return filtered;
    });
  }

  public static Task<object?> EraseEntitiesAsync(JsonObject? parameters)
  {
    var handlesNode = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var handles = handlesNode?
      .Select(node => node?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();

    var filterType = PluginRuntime.GetOptionalString(parameters, "filterType");
    var filterLayer = PluginRuntime.GetOptionalString(parameters, "filterLayer");
    var crossing = PluginRuntime.GetOptionalBool(parameters, "crossing") ?? false;
    var verbose = PluginRuntime.GetOptionalBool(parameters, "verbose") ?? false;
    var windowX1 = PluginRuntime.GetOptionalDouble(parameters, "windowX1");
    var windowY1 = PluginRuntime.GetOptionalDouble(parameters, "windowY1");
    var windowX2 = PluginRuntime.GetOptionalDouble(parameters, "windowX2");
    var windowY2 = PluginRuntime.GetOptionalDouble(parameters, "windowY2");
    var hasAnyWindowValue = windowX1.HasValue || windowY1.HasValue || windowX2.HasValue || windowY2.HasValue;
    if (hasAnyWindowValue && !(windowX1.HasValue && windowY1.HasValue && windowX2.HasValue && windowY2.HasValue))
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "eraseEntities window filters require windowX1, windowY1, windowX2 and windowY2 together.");
    }

    var hasWindow = hasAnyWindowValue;
    var hasFilters = !string.IsNullOrWhiteSpace(filterType) || !string.IsNullOrWhiteSpace(filterLayer) || hasWindow;
    if (handles.Count == 0 && !hasFilters)
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "eraseEntities requires a non-empty 'handles' array or at least one filter: 'filterType', 'filterLayer' or windowX1/windowY1/windowX2/windowY2.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var targets = new List<(string Handle, ObjectId Id)>();
      var failed = new List<Dictionary<string, object?>>();

      foreach (var handleText in handles)
      {
        try
        {
          targets.Add((handleText, ResolveHandle(database, handleText)));
        }
        catch (Exception exception)
        {
          failed.Add(new Dictionary<string, object?> { ["handle"] = handleText, ["reason"] = exception.Message });
        }
      }

      if (hasFilters)
      {
        var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
        var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);
        var seen = new HashSet<ObjectId>(targets.Select(target => target.Id));

        foreach (ObjectId id in modelSpace)
        {
          if (id.IsErased || seen.Contains(id))
          {
            continue;
          }

          Entity? entity;
          try
          {
            entity = transaction.GetObject(id, OpenMode.ForRead, false) as Entity;
          }
          catch
          {
            continue;
          }

          if (entity == null || entity.IsErased || !MatchesType(entity, filterType))
          {
            continue;
          }

          if (!string.IsNullOrWhiteSpace(filterLayer) &&
              !string.Equals(entity.Layer, filterLayer, StringComparison.OrdinalIgnoreCase))
          {
            continue;
          }

          if (hasWindow)
          {
            Extents3d extents;
            try
            {
              extents = entity.GeometricExtents;
            }
            catch
            {
              continue;
            }

            var inside = extents.MinPoint.X >= windowX1!.Value && extents.MaxPoint.X <= windowX2!.Value
              && extents.MinPoint.Y >= windowY1!.Value && extents.MaxPoint.Y <= windowY2!.Value;
            var overlaps = extents.MinPoint.X <= windowX2!.Value && extents.MaxPoint.X >= windowX1!.Value
              && extents.MinPoint.Y <= windowY2!.Value && extents.MaxPoint.Y >= windowY1!.Value;

            if (crossing ? !overlaps : !inside)
            {
              continue;
            }
          }

          seen.Add(id);
          targets.Add((entity.Handle.ToString(), id));
        }
      }

      var erased = new List<string>();
      foreach (var target in targets)
      {
        try
        {
          var entity = transaction.GetObject(target.Id, OpenMode.ForWrite, false) as Entity;
          if (entity == null || entity.IsErased)
          {
            failed.Add(new Dictionary<string, object?> { ["handle"] = target.Handle, ["reason"] = "not an editable AutoCAD entity" });
            continue;
          }

          entity.Erase();
          erased.Add(target.Handle);
        }
        catch (Exception exception)
        {
          failed.Add(new Dictionary<string, object?> { ["handle"] = target.Handle, ["reason"] = exception.Message });
        }
      }

      const int sampleSize = 10;
      return new Dictionary<string, object?>
      {
        ["erasedCount"] = erased.Count,
        ["handles"] = verbose ? erased : erased.Take(sampleSize).ToList(),
        ["truncated"] = !verbose && erased.Count > sampleSize,
        ["failed"] = failed.Take(20).ToList(),
        ["failedCount"] = failed.Count,
      };
    });
  }

  internal static ObjectId ResolveHandle(Database database, string handleText)
  {
    var trimmed = handleText.Trim();
    if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
    {
      trimmed = trimmed.Substring(2);
    }

    if (!long.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Invalid handle '{handleText}'. Expected a hexadecimal handle string.");
    }

    var handle = new Handle(value);
    if (!database.TryGetObjectId(handle, out var objectId) || objectId.IsNull)
    {
      throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"No object with handle '{handleText}'.");
    }

    return objectId;
  }

  internal static bool MatchesType(Entity entity, string? typeFilter)
  {
    if (string.IsNullOrWhiteSpace(typeFilter))
    {
      return true;
    }

    var actual = entity.GetType().Name;
    return string.Equals(actual, typeFilter, StringComparison.OrdinalIgnoreCase)
      || actual.StartsWith(typeFilter, StringComparison.OrdinalIgnoreCase);
  }

  private static Dictionary<string, object?> DescribeEntity(Entity entity)
  {
    var info = new Dictionary<string, object?>
    {
      ["handle"] = entity.Handle.ToString(),
      ["type"] = entity.GetType().Name,
      ["layer"] = entity.Layer,
      ["colorIndex"] = entity.ColorIndex,
    };

    try
    {
      var extents = entity.GeometricExtents;
      info["extents"] = new Dictionary<string, object?>
      {
        ["minX"] = extents.MinPoint.X,
        ["minY"] = extents.MinPoint.Y,
        ["maxX"] = extents.MaxPoint.X,
        ["maxY"] = extents.MaxPoint.Y,
      };
    }
    catch
    {
      // Entities without reliable extents (some annotation objects) omit the block.
    }

    switch (entity)
    {
      case Line line:
        info["startX"] = line.StartPoint.X;
        info["startY"] = line.StartPoint.Y;
        info["startZ"] = line.StartPoint.Z;
        info["endX"] = line.EndPoint.X;
        info["endY"] = line.EndPoint.Y;
        info["endZ"] = line.EndPoint.Z;
        info["length"] = line.Length;
        break;

      case Circle circle:
        info["centerX"] = circle.Center.X;
        info["centerY"] = circle.Center.Y;
        info["centerZ"] = circle.Center.Z;
        info["radius"] = circle.Radius;
        info["area"] = circle.Area;
        break;

      case Arc arc:
        info["centerX"] = arc.Center.X;
        info["centerY"] = arc.Center.Y;
        info["radius"] = arc.Radius;
        info["startAngleDeg"] = arc.StartAngle * 180.0 / Math.PI;
        info["endAngleDeg"] = arc.EndAngle * 180.0 / Math.PI;
        break;

      case Polyline polyline:
        info["vertexCount"] = polyline.NumberOfVertices;
        info["closed"] = polyline.Closed;
        var vertices = new List<Dictionary<string, object?>>();
        var vertexLimit = Math.Min(polyline.NumberOfVertices, 100);
        for (var index = 0; index < vertexLimit; index++)
        {
          var vertex = polyline.GetPoint2dAt(index);
          vertices.Add(new Dictionary<string, object?>
          {
            ["x"] = vertex.X,
            ["y"] = vertex.Y,
          });
        }
        info["vertices"] = vertices;
        info["verticesTruncated"] = polyline.NumberOfVertices > vertexLimit;
        break;

      case Polyline3d polyline3d:
        info["closed"] = polyline3d.Closed;
        break;

      case DBText text:
        info["text"] = text.TextString;
        info["x"] = text.Position.X;
        info["y"] = text.Position.Y;
        info["height"] = text.Height;
        break;

      case MText mtext:
        info["text"] = mtext.Contents;
        info["x"] = mtext.Location.X;
        info["y"] = mtext.Location.Y;
        info["textHeight"] = mtext.TextHeight;
        break;

      case Dimension dimension:
        info["measurement"] = dimension.Measurement;
        info["dimensionText"] = dimension.DimensionText;
        break;

      case Hatch hatch:
        info["pattern"] = hatch.PatternName;
        info["patternType"] = hatch.PatternType.ToString();
        info["scale"] = hatch.PatternScale;
        info["angleDeg"] = hatch.PatternAngle * 180.0 / Math.PI;
        info["associative"] = hatch.Associative;
        info["area"] = hatch.Area;
        break;

      case BlockReference blockReference:
        info["blockName"] = blockReference.Name;
        info["x"] = blockReference.Position.X;
        info["y"] = blockReference.Position.Y;
        info["z"] = blockReference.Position.Z;
        info["rotationDeg"] = blockReference.Rotation * 180.0 / Math.PI;
        info["scaleX"] = blockReference.ScaleFactors.X;
        info["scaleY"] = blockReference.ScaleFactors.Y;
        info["scaleZ"] = blockReference.ScaleFactors.Z;
        break;

      case Ellipse ellipse:
        info["centerX"] = ellipse.Center.X;
        info["centerY"] = ellipse.Center.Y;
        info["majorRadius"] = ellipse.MajorRadius;
        info["minorRadius"] = ellipse.MinorRadius;
        info["startAngleDeg"] = ellipse.StartAngle * 180.0 / Math.PI;
        info["endAngleDeg"] = ellipse.EndAngle * 180.0 / Math.PI;
        break;
    }

    return info;
  }

  public static Task<object?> SetEntityPropertiesAsync(JsonObject? parameters)
  {
    var handlesNode = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var filterType = PluginRuntime.GetOptionalString(parameters, "filterType");
    var filterLayer = PluginRuntime.GetOptionalString(parameters, "filterLayer");
    var targetLayer = PluginRuntime.GetOptionalString(parameters, "targetLayer");
    var colorText = PluginRuntime.GetOptionalString(parameters, "color");
    var linetype = PluginRuntime.GetOptionalString(parameters, "linetype");
    var lineweightText = PluginRuntime.GetOptionalString(parameters, "lineweight");
    var transparency = PluginRuntime.GetOptionalInt(parameters, "transparency");
    var linetypeScale = PluginRuntime.GetOptionalDouble(parameters, "linetypeScale");
    var textHeight = PluginRuntime.GetOptionalDouble(parameters, "height");
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg");
    var textContent = PluginRuntime.GetOptionalString(parameters, "text");

    var handles = handlesNode?
      .Select(node => node?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList();

    if ((handles == null || handles.Count == 0) &&
        string.IsNullOrWhiteSpace(filterType) &&
        string.IsNullOrWhiteSpace(filterLayer))
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "setEntityProperties requires 'handles' or a 'filterType'/'filterLayer' filter.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var targets = new List<Entity>();
      if (handles is { Count: > 0 })
      {
        foreach (var handleText in handles)
        {
          var objectId = ResolveHandle(database, handleText);
          var entity = transaction.GetObject(objectId, OpenMode.ForWrite, false) as Entity
            ?? throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Handle '{handleText}' does not reference an AutoCAD entity.");
          targets.Add(entity);
        }
      }
      else
      {
        var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
        var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);
        foreach (ObjectId id in modelSpace)
        {
          if (id.IsErased)
          {
            continue;
          }

          var entity = transaction.GetObject(id, OpenMode.ForWrite, false) as Entity;
          if (entity == null || entity.IsErased)
          {
            continue;
          }

          if (!MatchesType(entity, filterType))
          {
            continue;
          }

          if (!string.IsNullOrWhiteSpace(filterLayer) &&
              !string.Equals(entity.Layer, filterLayer, StringComparison.OrdinalIgnoreCase))
          {
            continue;
          }

          targets.Add(entity);
        }
      }

      var modified = 0;
      var failed = new List<Dictionary<string, object?>>();
      foreach (var entity in targets)
      {
        try
        {
          if (!string.IsNullOrWhiteSpace(targetLayer))
          {
            entity.LayerId = LookupUtils.GetLayerId(database, transaction, targetLayer);
          }
          if (!string.IsNullOrWhiteSpace(colorText))
          {
            ApplyEntityColor(entity, colorText);
          }
          if (!string.IsNullOrWhiteSpace(linetype))
          {
            entity.Linetype = linetype;
          }
          if (!string.IsNullOrWhiteSpace(lineweightText))
          {
            entity.LineWeight = ParseLineWeight(lineweightText);
          }
          if (transparency.HasValue)
          {
            entity.Transparency = new Transparency((byte)Math.Clamp(transparency.Value, 0, 255));
          }
          if (linetypeScale.HasValue)
          {
            entity.LinetypeScale = linetypeScale.Value;
          }
          if (textHeight.HasValue)
          {
            if (entity is DBText dbTextHeight)
            {
              dbTextHeight.Height = textHeight.Value;
            }
            else if (entity is MText mtextHeight)
            {
              mtextHeight.TextHeight = textHeight.Value;
            }
          }
          if (rotationDeg.HasValue)
          {
            var radians = rotationDeg.Value * Math.PI / 180.0;
            if (entity is DBText dbTextRotation)
            {
              dbTextRotation.Rotation = radians;
            }
            else if (entity is MText mtextRotation)
            {
              mtextRotation.Rotation = radians;
            }
          }
          if (textContent != null)
          {
            if (entity is DBText dbTextContent)
            {
              dbTextContent.TextString = textContent;
            }
            else if (entity is MText mtextContent)
            {
              mtextContent.Contents = textContent;
            }
          }

          modified++;
        }
        catch (Exception exception)
        {
          failed.Add(new Dictionary<string, object?>
          {
            ["handle"] = entity.Handle.ToString(),
            ["reason"] = exception.Message,
          });
        }
      }

      return new Dictionary<string, object?>
      {
        ["matchedCount"] = targets.Count,
        ["modifiedCount"] = modified,
        ["failed"] = failed,
      };
    });
  }

  private static void ApplyEntityColor(Entity entity, string colorText)
  {
    var text = colorText.Trim();
    if (text.Equals("ByLayer", StringComparison.OrdinalIgnoreCase))
    {
      entity.ColorIndex = 256;
      return;
    }
    if (text.Equals("ByBlock", StringComparison.OrdinalIgnoreCase))
    {
      entity.ColorIndex = 0;
      return;
    }
    if (text.StartsWith("#") && text.Length == 7)
    {
      var red = Convert.ToByte(text.Substring(1, 2), 16);
      var green = Convert.ToByte(text.Substring(3, 2), 16);
      var blue = Convert.ToByte(text.Substring(5, 2), 16);
      entity.Color = Color.FromRgb(red, green, blue);
      return;
    }
    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) && index is >= 0 and <= 256)
    {
      entity.ColorIndex = index;
      return;
    }

    throw new JsonRpcDispatchException(
      "CIVIL3D.INVALID_INPUT",
      $"Invalid color '{colorText}'. Use 'ByLayer', 'ByBlock', an ACI index 0-256, or '#RRGGBB'.");
  }

  internal static LineWeight ParseLineWeight(string text)
  {
    var trimmed = text.Trim();
    if (trimmed.Equals("ByLayer", StringComparison.OrdinalIgnoreCase)) return LineWeight.ByLayer;
    if (trimmed.Equals("ByBlock", StringComparison.OrdinalIgnoreCase)) return LineWeight.ByBlock;
    if (trimmed.Equals("Default", StringComparison.OrdinalIgnoreCase)) return LineWeight.ByLineWeightDefault;
    if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var millimeters))
    {
      var hundredths = (int)Math.Round(millimeters * 100.0);
      var enumName = $"LineWeight{hundredths:000}";
      if (Enum.TryParse<LineWeight>(enumName, ignoreCase: true, out var parsed))
      {
        return parsed;
      }
    }

    throw new JsonRpcDispatchException(
      "CIVIL3D.INVALID_INPUT",
      $"Invalid lineweight '{text}'. Use mm (0.25, 0.35, ...), 'ByLayer', 'ByBlock' or 'Default'.");
  }
}
