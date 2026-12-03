using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil.ApplicationServices;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class AcadCommands
{
  public static Task<object?> CreatePolylineAsync(JsonObject? parameters)
  {
    var pointsNode = PluginRuntime.GetParameter(parameters, "points") as JsonArray;
    if (pointsNode == null || pointsNode.Count < 2)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "createPolyline requires at least two points.");
    }

    var closed = PluginRuntime.GetOptionalInt(parameters, "closed") == 1;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      using var polyline = new Polyline();
      for (var index = 0; index < pointsNode.Count; index++)
      {
        if (pointsNode[index] is not JsonObject point)
        {
          continue;
        }

        var x = point["x"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Point is missing x.");
        var y = point["y"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Point is missing y.");
        polyline.AddVertexAt(index, new Point2d(x, y), 0, 0, 0);
      }

      polyline.Closed = closed;

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        var layerId = LookupUtils.GetLayerId(database, transaction, layerName);
        polyline.LayerId = layerId;
      }

      var polylineId = modelSpace.AppendEntity(polyline);
      transaction.AddNewlyCreatedDBObject(polyline, true);

      var created = CivilObjectUtils.GetRequiredObject<Polyline>(transaction, polylineId, OpenMode.ForRead);

      return new Dictionary<string, object?>
      {
        ["handle"] = CivilObjectUtils.GetHandle(created),
        ["vertexCount"] = created.NumberOfVertices,
        ["closed"] = created.Closed,
        ["layer"] = created.Layer,
      };
    });
  }

  public static Task<object?> CreateTextAsync(JsonObject? parameters)
  {
    var text = PluginRuntime.GetRequiredString(parameters, "text");
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var height = PluginRuntime.GetOptionalDouble(parameters, "height") ?? 2.5d;
    var rotation = PluginRuntime.GetOptionalDouble(parameters, "rotation") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      using var dbText = new DBText
      {
        TextString = text,
        Position = new Point3d(x, y, z),
        Height = height,
        Rotation = rotation,
      };

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        var layerId = LookupUtils.GetLayerId(database, transaction, layerName);
        dbText.LayerId = layerId;
      }

      var textId = modelSpace.AppendEntity(dbText);
      transaction.AddNewlyCreatedDBObject(dbText, true);

      var created = CivilObjectUtils.GetRequiredObject<DBText>(transaction, textId, OpenMode.ForRead);

      return new Dictionary<string, object?>
      {
        ["handle"] = CivilObjectUtils.GetHandle(created),
        ["text"] = created.TextString,
        ["x"] = created.Position.X,
        ["y"] = created.Position.Y,
        ["z"] = created.Position.Z,
        ["height"] = created.Height,
        ["rotation"] = created.Rotation,
        ["layer"] = created.Layer,
      };
    });
  }

  public static Task<object?> Create3dPolylineAsync(JsonObject? parameters)
  {
    var pointsNode = PluginRuntime.GetParameter(parameters, "points") as JsonArray;
    if (pointsNode == null || pointsNode.Count < 2)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "create3dPolyline requires at least two points.");
    }

    var closed = PluginRuntime.GetOptionalInt(parameters, "closed") == 1;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      var pointCollection = new Point3dCollection();
      for (var index = 0; index < pointsNode.Count; index++)
      {
        if (pointsNode[index] is not JsonObject point)
        {
          continue;
        }

        var x = point["x"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Point is missing x.");
        var y = point["y"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Point is missing y.");
        var z = point["z"]?.GetValue<double>() ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Point is missing z.");
        pointCollection.Add(new Point3d(x, y, z));
      }

      if (pointCollection.Count < 2)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "create3dPolyline requires at least two valid points.");
      }

      using var polyline3d = new Polyline3d(Poly3dType.SimplePoly, pointCollection, closed);

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        var layerId = LookupUtils.GetLayerId(database, transaction, layerName);
        polyline3d.LayerId = layerId;
      }

      var polylineId = modelSpace.AppendEntity(polyline3d);
      transaction.AddNewlyCreatedDBObject(polyline3d, true);

      var created = CivilObjectUtils.GetRequiredObject<Polyline3d>(transaction, polylineId, OpenMode.ForRead);
      var vertexCount = 0;
      foreach (ObjectId vertexId in created)
      {
        _ = vertexId;
        vertexCount++;
      }

      return new Dictionary<string, object?>
      {
        ["handle"] = CivilObjectUtils.GetHandle(created),
        ["vertexCount"] = vertexCount,
        ["closed"] = created.Closed,
        ["layer"] = created.Layer,
      };
    });
  }

  public static Task<object?> CreateLineSegmentAsync(JsonObject? parameters)
  {
    var startX = PluginRuntime.GetRequiredDouble(parameters, "startX");
    var startY = PluginRuntime.GetRequiredDouble(parameters, "startY");
    var startZ = PluginRuntime.GetOptionalDouble(parameters, "startZ") ?? 0d;
    var endX = PluginRuntime.GetRequiredDouble(parameters, "endX");
    var endY = PluginRuntime.GetRequiredDouble(parameters, "endY");
    var endZ = PluginRuntime.GetOptionalDouble(parameters, "endZ") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      using var line = new Line(new Point3d(startX, startY, startZ), new Point3d(endX, endY, endZ));

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        var layerId = LookupUtils.GetLayerId(database, transaction, layerName);
        line.LayerId = layerId;
      }

      var lineId = modelSpace.AppendEntity(line);
      transaction.AddNewlyCreatedDBObject(line, true);

      var created = CivilObjectUtils.GetRequiredObject<Line>(transaction, lineId, OpenMode.ForRead);

      return new Dictionary<string, object?>
      {
        ["lineId"] = CivilObjectUtils.GetHandle(created),
        ["startX"] = created.StartPoint.X,
        ["startY"] = created.StartPoint.Y,
        ["startZ"] = created.StartPoint.Z,
        ["endX"] = created.EndPoint.X,
        ["endY"] = created.EndPoint.Y,
        ["endZ"] = created.EndPoint.Z,
        ["length"] = created.Length,
        ["layer"] = created.Layer,
      };
    });
  }

  public static Task<object?> CreateMTextAsync(JsonObject? parameters)
  {
    var text = PluginRuntime.GetRequiredString(parameters, "text");
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var width = PluginRuntime.GetOptionalDouble(parameters, "width") ?? 0d;
    var textHeight = PluginRuntime.GetOptionalDouble(parameters, "textHeight") ?? 2.5d;
    var rotation = PluginRuntime.GetOptionalDouble(parameters, "rotation") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      using var mtext = new MText
      {
        Contents = text,
        Location = new Point3d(x, y, z),
        TextHeight = textHeight,
        Rotation = rotation,
      };

      if (width > 0)
      {
        mtext.Width = width;
      }

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        var layerId = LookupUtils.GetLayerId(database, transaction, layerName);
        mtext.LayerId = layerId;
      }

      var mtextId = modelSpace.AppendEntity(mtext);
      transaction.AddNewlyCreatedDBObject(mtext, true);

      var created = CivilObjectUtils.GetRequiredObject<MText>(transaction, mtextId, OpenMode.ForRead);

      return new Dictionary<string, object?>
      {
        ["handle"] = CivilObjectUtils.GetHandle(created),
        ["text"] = created.Contents,
        ["x"] = created.Location.X,
        ["y"] = created.Location.Y,
        ["z"] = created.Location.Z,
        ["textHeight"] = created.TextHeight,
        ["rotation"] = created.Rotation,
        ["width"] = created.Width,
        ["layer"] = created.Layer,
      };
    });
  }

  public static Task<object?> CreateCircleAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var radius = PluginRuntime.GetRequiredDouble(parameters, "radius");
    if (radius <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "createCircle requires 'radius' greater than zero.");
    }
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      using var circle = new Circle(new Point3d(x, y, z), new Vector3d(0, 0, 1), radius);
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        circle.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      var circleId = modelSpace.AppendEntity(circle);
      transaction.AddNewlyCreatedDBObject(circle, true);
      var created = CivilObjectUtils.GetRequiredObject<Circle>(transaction, circleId, OpenMode.ForRead);

      return new Dictionary<string, object?>
      {
        ["handle"] = CivilObjectUtils.GetHandle(created),
        ["centerX"] = created.Center.X,
        ["centerY"] = created.Center.Y,
        ["centerZ"] = created.Center.Z,
        ["radius"] = created.Radius,
        ["area"] = created.Area,
        ["layer"] = created.Layer,
      };
    });
  }

  public static Task<object?> CreateArcAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var radius = PluginRuntime.GetRequiredDouble(parameters, "radius");
    if (radius <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "createArc requires 'radius' greater than zero.");
    }
    var startAngleDeg = PluginRuntime.GetRequiredDouble(parameters, "startAngleDeg");
    var endAngleDeg = PluginRuntime.GetRequiredDouble(parameters, "endAngleDeg");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      using var arc = new Arc(
        new Point3d(x, y, z),
        radius,
        startAngleDeg * Math.PI / 180.0,
        endAngleDeg * Math.PI / 180.0);
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        arc.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      var arcId = modelSpace.AppendEntity(arc);
      transaction.AddNewlyCreatedDBObject(arc, true);
      var created = CivilObjectUtils.GetRequiredObject<Arc>(transaction, arcId, OpenMode.ForRead);

      return new Dictionary<string, object?>
      {
        ["handle"] = CivilObjectUtils.GetHandle(created),
        ["centerX"] = created.Center.X,
        ["centerY"] = created.Center.Y,
        ["radius"] = created.Radius,
        ["startAngleDeg"] = created.StartAngle * 180.0 / Math.PI,
        ["endAngleDeg"] = created.EndAngle * 180.0 / Math.PI,
        ["layer"] = created.Layer,
      };
    });
  }

  public static Task<object?> CreateDimensionAsync(JsonObject? parameters)
  {
    var dimensionType = (PluginRuntime.GetOptionalString(parameters, "dimensionType") ?? "aligned").Trim().ToLowerInvariant();
    var textOverride = PluginRuntime.GetOptionalString(parameters, "textOverride") ?? "<>";
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    if (dimensionType is not ("aligned" or "rotated" or "radial"))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Unsupported dimensionType '{dimensionType}'. Use 'aligned', 'rotated' or 'radial'.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

      Dimension dimension;
      if (dimensionType == "radial")
      {
        var centerX = PluginRuntime.GetRequiredDouble(parameters, "centerX");
        var centerY = PluginRuntime.GetRequiredDouble(parameters, "centerY");
        var chordX = PluginRuntime.GetRequiredDouble(parameters, "chordX");
        var chordY = PluginRuntime.GetRequiredDouble(parameters, "chordY");
        var leaderLength = PluginRuntime.GetOptionalDouble(parameters, "leaderLength") ?? 0d;
        dimension = new RadialDimension(
          new Point3d(centerX, centerY, 0),
          new Point3d(chordX, chordY, 0),
          leaderLength,
          textOverride,
          database.Dimstyle);
      }
      else
      {
        var x1 = PluginRuntime.GetRequiredDouble(parameters, "x1");
        var y1 = PluginRuntime.GetRequiredDouble(parameters, "y1");
        var x2 = PluginRuntime.GetRequiredDouble(parameters, "x2");
        var y2 = PluginRuntime.GetRequiredDouble(parameters, "y2");
        var dimLineX = PluginRuntime.GetRequiredDouble(parameters, "dimLineX");
        var dimLineY = PluginRuntime.GetRequiredDouble(parameters, "dimLineY");

        if (dimensionType == "rotated")
        {
          var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
          dimension = new RotatedDimension(
            rotationDeg * Math.PI / 180.0,
            new Point3d(x1, y1, 0),
            new Point3d(x2, y2, 0),
            new Point3d(dimLineX, dimLineY, 0),
            textOverride,
            database.Dimstyle);
        }
        else
        {
          dimension = new AlignedDimension(
            new Point3d(x1, y1, 0),
            new Point3d(x2, y2, 0),
            new Point3d(dimLineX, dimLineY, 0),
            textOverride,
            database.Dimstyle);
        }
      }

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        dimension.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      var dimensionId = modelSpace.AppendEntity(dimension);
      transaction.AddNewlyCreatedDBObject(dimension, true);
      var created = CivilObjectUtils.GetRequiredObject<Dimension>(transaction, dimensionId, OpenMode.ForRead);

      return new Dictionary<string, object?>
      {
        ["handle"] = CivilObjectUtils.GetHandle(created),
        ["dimensionType"] = dimensionType,
        ["measurement"] = created.Measurement,
        ["text"] = created.DimensionText,
        ["layer"] = created.Layer,
      };
    });
  }
}
