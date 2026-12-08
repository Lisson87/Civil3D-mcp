using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class GeometryExtrasCommands
{
  public static Task<object?> CreateEllipseAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var major = PluginRuntime.GetRequiredDouble(parameters, "majorRadius");
    var minor = PluginRuntime.GetRequiredDouble(parameters, "minorRadius");
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    if (major <= 0 || minor <= 0 || minor > major)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Require 0 < minorRadius <= majorRadius.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var angle = rotationDeg * Math.PI / 180.0;
      var majorAxis = new Vector3d(Math.Cos(angle) * major, Math.Sin(angle) * major, 0d);
      using var ellipse = new Ellipse(new Point3d(x, y, z), Vector3d.ZAxis, majorAxis, minor / major, 0d, 2 * Math.PI);
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        ellipse.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      return Append(ellipse, database, transaction, "Ellipse");
    });
  }

  public static Task<object?> CreateSplineAsync(JsonObject? parameters)
  {
    var closed = PluginRuntime.GetOptionalBool(parameters, "closed") ?? false;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var pointsNode = PluginRuntime.GetParameter(parameters, "points") as JsonArray;
    if (pointsNode == null || pointsNode.Count < 2)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'points' must contain at least two points.");
    }

    if (closed)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Closed splines are not supported yet; pass closed=false.");
    }

    var points = new Point3dCollection();
    foreach (var node in pointsNode)
    {
      if (node is not JsonObject obj)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each spline point must be an object with x and y.");
      }

      points.Add(new Point3d(NodeDouble(obj["x"]), NodeDouble(obj["y"]), obj["z"] is JsonNode zNode ? NodeDouble(zNode) : 0d));
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      using var spline = new Spline(points, 3, 0d);
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        spline.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      return Append(spline, database, transaction, "Spline");
    });
  }

  public static Task<object?> CreatePolygonAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var radius = PluginRuntime.GetRequiredDouble(parameters, "radius");
    var sides = PluginRuntime.GetOptionalInt(parameters, "sides") ?? 6;
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var inscribed = PluginRuntime.GetOptionalBool(parameters, "inscribed") ?? true;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    if (radius <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'radius' must be positive.");
    }

    if (sides < 3 || sides > 128)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'sides' must be between 3 and 128.");
    }

    var vertexRadius = inscribed ? radius : radius / Math.Cos(Math.PI / sides);
    var start = rotationDeg * Math.PI / 180.0;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      using var polyline = new Polyline();
      for (var index = 0; index < sides; index++)
      {
        var angle = start + index * 2 * Math.PI / sides;
        polyline.AddVertexAt(index, new Point2d(x + vertexRadius * Math.Cos(angle), y + vertexRadius * Math.Sin(angle)), 0d, 0d, 0d);
      }

      polyline.Closed = true;
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        polyline.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      return Append(polyline, database, transaction, "Polygon");
    });
  }

  public static Task<object?> CreateRectangleAsync(JsonObject? parameters)
  {
    var x1 = PluginRuntime.GetRequiredDouble(parameters, "x1");
    var y1 = PluginRuntime.GetRequiredDouble(parameters, "y1");
    var x2 = PluginRuntime.GetRequiredDouble(parameters, "x2");
    var y2 = PluginRuntime.GetRequiredDouble(parameters, "y2");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    if (Math.Abs(x2 - x1) < 1e-9 || Math.Abs(y2 - y1) < 1e-9)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Rectangle corners must not share an X or Y coordinate.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      using var polyline = new Polyline();
      polyline.AddVertexAt(0, new Point2d(x1, y1), 0d, 0d, 0d);
      polyline.AddVertexAt(1, new Point2d(x2, y1), 0d, 0d, 0d);
      polyline.AddVertexAt(2, new Point2d(x2, y2), 0d, 0d, 0d);
      polyline.AddVertexAt(3, new Point2d(x1, y2), 0d, 0d, 0d);
      polyline.Closed = true;
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        polyline.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      return Append(polyline, database, transaction, "Rectangle");
    });
  }

  public static Task<object?> CreatePointAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      using var point = new DBPoint(new Point3d(x, y, z));
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        point.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      return Append(point, database, transaction, "Point");
    });
  }

  public static Task<object?> CreateRegionAsync(JsonObject? parameters)
  {
    var handlesNode = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var handles = handlesNode?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    if (handles.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'handles' must contain at least one closed curve.");
    }

    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var curves = new DBObjectCollection();
      foreach (var handle in handles)
      {
        var curve = transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Curve;
        if (curve == null)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handle}' is not a curve.");
        }

        curves.Add(curve);
      }

      DBObjectCollection regions;
      try
      {
        regions = Region.CreateFromCurves(curves);
      }
      catch (Exception exception)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Curves do not form a closed area: {exception.Message}");
      }

      if (regions.Count == 0)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Curves do not enclose an area.");
      }

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var created = new List<string>();
      var totalArea = 0d;
      foreach (DBObject item in regions)
      {
        if (item is not Region region)
        {
          item.Dispose();
          continue;
        }

        if (!string.IsNullOrWhiteSpace(layerName))
        {
          region.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
        }

        modelSpace.AppendEntity(region);
        transaction.AddNewlyCreatedDBObject(region, true);
        created.Add(region.Handle.ToString());
        totalArea += region.Area;
      }

      return new Dictionary<string, object?>
      {
        ["regionCount"] = created.Count,
        ["handles"] = created,
        ["area"] = totalArea,
      };
    });
  }

  private static object Append(Entity entity, Database database, Transaction transaction, string kind)
  {
    var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
    modelSpace.AppendEntity(entity);
    transaction.AddNewlyCreatedDBObject(entity, true);
    var extents = entity.GeometricExtents;
    return new Dictionary<string, object?>
    {
      ["handle"] = entity.Handle.ToString(),
      ["kind"] = kind,
      ["layer"] = entity.Layer,
      ["extents"] = new Dictionary<string, object?>
      {
        ["minX"] = extents.MinPoint.X,
        ["minY"] = extents.MinPoint.Y,
        ["maxX"] = extents.MaxPoint.X,
        ["maxY"] = extents.MaxPoint.Y,
      },
    };
  }

  private static double NodeDouble(JsonNode? node)
  {
    if (node == null)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Missing numeric coordinate.");
    }

    try
    {
      return node.GetValue<double>();
    }
    catch
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Coordinate must be a number.");
    }
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
