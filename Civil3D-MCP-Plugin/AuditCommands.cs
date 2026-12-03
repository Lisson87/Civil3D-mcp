using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class AuditCommands
{
  private const int MaxHandlesPerFinding = 100;

  public static Task<object?> AuditDrawingAsync(JsonObject? parameters)
  {
    var zeroLengthTolerance = PluginRuntime.GetOptionalDouble(parameters, "zeroLengthTolerance") ?? 1.0e-6;
    if (zeroLengthTolerance < 0)
    {
      zeroLengthTolerance = 0;
    }
    var minTextHeight = PluginRuntime.GetOptionalDouble(parameters, "minTextHeight") ?? 0.0;

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

      var byType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
      var byLayer = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
      var zeroLength = new List<string>();
      var duplicateLines = new List<Dictionary<string, object?>>();
      var unclosedContours = new List<string>();
      var onLayerZero = new List<string>();
      var textOutliers = new List<string>();
      var badHatches = new List<string>();
      var seenLines = new Dictionary<string, string>(StringComparer.Ordinal);

      double? minX = null;
      double? minY = null;
      double? maxX = null;
      double? maxY = null;
      var entityCount = 0;

      foreach (ObjectId objectId in modelSpace)
      {
        if (objectId.IsErased)
        {
          continue;
        }

        var entity = transaction.GetObject(objectId, OpenMode.ForRead, false) as Entity;
        if (entity == null || entity.IsErased)
        {
          continue;
        }

        entityCount++;
        var typeName = entity.GetType().Name;
        byType[typeName] = byType.TryGetValue(typeName, out var typeCount) ? typeCount + 1 : 1;
        byLayer[entity.Layer] = byLayer.TryGetValue(entity.Layer, out var layerCount) ? layerCount + 1 : 1;
        var handle = entity.Handle.ToString();

        try
        {
          var extents = entity.GeometricExtents;
          minX = minX.HasValue ? Math.Min(minX.Value, extents.MinPoint.X) : extents.MinPoint.X;
          minY = minY.HasValue ? Math.Min(minY.Value, extents.MinPoint.Y) : extents.MinPoint.Y;
          maxX = maxX.HasValue ? Math.Max(maxX.Value, extents.MaxPoint.X) : extents.MaxPoint.X;
          maxY = maxY.HasValue ? Math.Max(maxY.Value, extents.MaxPoint.Y) : extents.MaxPoint.Y;
        }
        catch
        {
          // Entities without extents (some annotation objects) are skipped for the bounding box.
        }

        if (string.Equals(entity.Layer, "0", StringComparison.OrdinalIgnoreCase))
        {
          onLayerZero.Add(handle);
        }

        switch (entity)
        {
          case Line line:
            if (line.Length <= zeroLengthTolerance)
            {
              zeroLength.Add(handle);
            }
            else
            {
              var key = NormalizeLine(line);
              if (seenLines.TryGetValue(key, out var firstHandle))
              {
                duplicateLines.Add(new Dictionary<string, object?>
                {
                  ["handle"] = handle,
                  ["duplicateOf"] = firstHandle,
                });
              }
              else
              {
                seenLines[key] = handle;
              }
            }
            break;

          case Polyline polyline when !polyline.Closed && polyline.NumberOfVertices > 2:
            var firstPoint = polyline.GetPoint2dAt(0);
            var lastPoint = polyline.GetPoint2dAt(polyline.NumberOfVertices - 1);
            if (firstPoint.GetDistanceTo(lastPoint) <= Math.Max(zeroLengthTolerance, 1.0e-9))
            {
              unclosedContours.Add(handle);
            }
            break;

          case DBText text when text.Height <= minTextHeight:
            textOutliers.Add(handle);
            break;

          case MText mtext when mtext.TextHeight <= minTextHeight:
            textOutliers.Add(handle);
            break;

          case Hatch hatch when hatch.Area <= 0:
            badHatches.Add(handle);
            break;
        }
      }

      var findings = new List<Dictionary<string, object?>>();
      AddFinding(findings, "zero_length_lines", zeroLength);
      AddFinding(findings, "unclosed_contours", unclosedContours);
      AddFinding(findings, "entities_on_layer_0", onLayerZero);
      AddFinding(findings, "text_height_outliers", textOutliers);
      AddFinding(findings, "invalid_hatches", badHatches);
      if (duplicateLines.Count > 0)
      {
        findings.Add(new Dictionary<string, object?>
        {
          ["check"] = "duplicate_lines",
          ["count"] = duplicateLines.Count,
          ["truncated"] = duplicateLines.Count > MaxHandlesPerFinding,
          ["items"] = duplicateLines.Take(MaxHandlesPerFinding).ToList(),
        });
      }

      return new Dictionary<string, object?>
      {
        ["entityCount"] = entityCount,
        ["extents"] = minX == null
          ? null
          : new Dictionary<string, object?>
          {
            ["minX"] = minX,
            ["minY"] = minY,
            ["maxX"] = maxX,
            ["maxY"] = maxY,
          },
        ["byType"] = byType,
        ["byLayer"] = byLayer,
        ["findingCount"] = findings.Count,
        ["findings"] = findings,
      };
    });
  }

  private static void AddFinding(List<Dictionary<string, object?>> findings, string check, List<string> handles)
  {
    if (handles.Count == 0)
    {
      return;
    }

    findings.Add(new Dictionary<string, object?>
    {
      ["check"] = check,
      ["count"] = handles.Count,
      ["truncated"] = handles.Count > MaxHandlesPerFinding,
      ["handles"] = handles.Take(MaxHandlesPerFinding).ToList(),
    });
  }

  private static string NormalizeLine(Line line)
  {
    var start = RoundPoint(line.StartPoint);
    var end = RoundPoint(line.EndPoint);
    return string.CompareOrdinal(start, end) <= 0 ? $"{start}|{end}" : $"{end}|{start}";
  }

  private static string RoundPoint(Point3d point)
  {
    return string.Format(
      CultureInfo.InvariantCulture,
      "{0:F4},{1:F4},{2:F4}",
      point.X,
      point.Y,
      point.Z);
  }
}
