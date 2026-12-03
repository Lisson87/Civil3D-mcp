using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class HatchCommands
{
  public static Task<object?> CreateHatchAsync(JsonObject? parameters)
  {
    var pattern = PluginRuntime.GetOptionalString(parameters, "pattern") ?? "ANSI31";
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale") ?? 1.0;
    var angleDeg = PluginRuntime.GetOptionalDouble(parameters, "angleDeg") ?? 0.0;
    var colorIndex = PluginRuntime.GetOptionalInt(parameters, "colorIndex");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var associative = PluginRuntime.GetOptionalBool(parameters, "associative") ?? true;
    var polylineHandle = PluginRuntime.GetOptionalString(parameters, "polylineHandle");
    var pointsNode = PluginRuntime.GetParameter(parameters, "points") as JsonArray;

    if (string.IsNullOrWhiteSpace(polylineHandle) && (pointsNode == null || pointsNode.Count < 3))
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "createHatch requires 'polylineHandle' (closed polyline) or at least 3 'points'.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      ObjectIdCollection? boundaryIds = null;
      var loop = new Point2dCollection();
      var bulges = new DoubleCollection();

      if (!string.IsNullOrWhiteSpace(polylineHandle))
      {
        var objectId = EntityCommands.ResolveHandle(database, polylineHandle);
        var polyline = transaction.GetObject(objectId, OpenMode.ForRead, false) as Polyline
          ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{polylineHandle}' does not reference a 2D polyline.");
        if (!polyline.Closed)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Polyline '{polylineHandle}' is not closed. Close it before hatching.");
        }

        for (var index = 0; index < polyline.NumberOfVertices; index++)
        {
          loop.Add(polyline.GetPoint2dAt(index));
          bulges.Add(0.0);
        }

        boundaryIds = new ObjectIdCollection { objectId };
      }
      else
      {
        foreach (var node in pointsNode!)
        {
          if (node is not JsonObject point)
          {
            continue;
          }

          var x = point["x"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Point is missing x.");
          var y = point["y"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Point is missing y.");
          loop.Add(new Point2d(x, y));
          bulges.Add(0.0);
        }
      }

      if (loop.Count < 3)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Hatch boundary needs at least 3 points.");
      }

      using var hatch = new Hatch();
      var hatchId = modelSpace.AppendEntity(hatch);
      transaction.AddNewlyCreatedDBObject(hatch, true);

      hatch.SetHatchPattern(HatchPatternType.PreDefined, pattern);
      hatch.PatternScale = scale;
      hatch.PatternAngle = angleDeg * Math.PI / 180.0;
      hatch.Associative = associative;
      if (colorIndex.HasValue)
      {
        hatch.ColorIndex = colorIndex.Value;
      }
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        hatch.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      if (boundaryIds != null)
      {
        hatch.AppendLoop(HatchLoopTypes.External, boundaryIds);
      }
      else
      {
        hatch.AppendLoop(HatchLoopTypes.External, loop, bulges);
      }

      hatch.EvaluateHatch(true);

      return new Dictionary<string, object?>
      {
        ["handle"] = hatch.Handle.ToString(),
        ["pattern"] = hatch.PatternName,
        ["scale"] = hatch.PatternScale,
        ["angleDeg"] = hatch.PatternAngle * 180.0 / Math.PI,
        ["associative"] = hatch.Associative,
        ["area"] = hatch.Area,
        ["layer"] = hatch.Layer,
      };
    });
  }

  public static Task<object?> UpdateHatchAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var pattern = PluginRuntime.GetOptionalString(parameters, "pattern");
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale");
    var angleDeg = PluginRuntime.GetOptionalDouble(parameters, "angleDeg");
    var colorIndex = PluginRuntime.GetOptionalInt(parameters, "colorIndex");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var objectId = EntityCommands.ResolveHandle(database, handleText);
      var hatch = transaction.GetObject(objectId, OpenMode.ForWrite, false) as Hatch
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a hatch.");

      if (!string.IsNullOrWhiteSpace(pattern))
      {
        hatch.SetHatchPattern(HatchPatternType.PreDefined, pattern);
      }
      if (scale.HasValue)
      {
        hatch.PatternScale = scale.Value;
      }
      if (angleDeg.HasValue)
      {
        hatch.PatternAngle = angleDeg.Value * Math.PI / 180.0;
      }
      if (colorIndex.HasValue)
      {
        hatch.ColorIndex = colorIndex.Value;
      }
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        hatch.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      hatch.EvaluateHatch(true);

      return new Dictionary<string, object?>
      {
        ["handle"] = hatch.Handle.ToString(),
        ["pattern"] = hatch.PatternName,
        ["scale"] = hatch.PatternScale,
        ["angleDeg"] = hatch.PatternAngle * 180.0 / Math.PI,
        ["associative"] = hatch.Associative,
        ["area"] = hatch.Area,
        ["layer"] = hatch.Layer,
      };
    });
  }
}
