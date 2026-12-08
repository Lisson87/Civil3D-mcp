using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class SolidCommands
{
  public static Task<object?> CreateBoxAsync(JsonObject? parameters)
    => CreatePrimitiveAsync(parameters, solid =>
    {
      var length = PluginRuntime.GetRequiredDouble(parameters, "length");
      var width = PluginRuntime.GetRequiredDouble(parameters, "width");
      var height = PluginRuntime.GetRequiredDouble(parameters, "height");
      RequirePositive(length, "length");
      RequirePositive(width, "width");
      RequirePositive(height, "height");
      solid.CreateBox(length, width, height);
      return "Box";
    });

  public static Task<object?> CreateCylinderAsync(JsonObject? parameters)
    => CreatePrimitiveAsync(parameters, solid =>
    {
      var radius = PluginRuntime.GetRequiredDouble(parameters, "radius");
      var height = PluginRuntime.GetRequiredDouble(parameters, "height");
      var topRadius = PluginRuntime.GetOptionalDouble(parameters, "topRadius") ?? radius;
      RequirePositive(radius, "radius");
      RequirePositive(height, "height");
      if (topRadius < 0 || topRadius > radius)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'topRadius' must be between 0 and 'radius'.");
      }

      solid.CreateFrustum(height, radius, radius, topRadius);
      return topRadius <= 0 ? "Cone" : "Cylinder";
    });

  public static Task<object?> CreateSphereAsync(JsonObject? parameters)
    => CreatePrimitiveAsync(parameters, solid =>
    {
      var radius = PluginRuntime.GetRequiredDouble(parameters, "radius");
      RequirePositive(radius, "radius");
      solid.CreateSphere(radius);
      return "Sphere";
    });

  public static Task<object?> CreateTorusAsync(JsonObject? parameters)
    => CreatePrimitiveAsync(parameters, solid =>
    {
      var major = PluginRuntime.GetRequiredDouble(parameters, "majorRadius");
      var minor = PluginRuntime.GetRequiredDouble(parameters, "minorRadius");
      RequirePositive(major, "majorRadius");
      RequirePositive(minor, "minorRadius");
      if (minor >= major)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'minorRadius' must be smaller than 'majorRadius'.");
      }

      solid.CreateTorus(major, minor);
      return "Torus";
    });

  public static Task<object?> CreateWedgeAsync(JsonObject? parameters)
    => CreatePrimitiveAsync(parameters, solid =>
    {
      var length = PluginRuntime.GetRequiredDouble(parameters, "length");
      var width = PluginRuntime.GetRequiredDouble(parameters, "width");
      var height = PluginRuntime.GetRequiredDouble(parameters, "height");
      RequirePositive(length, "length");
      RequirePositive(width, "width");
      RequirePositive(height, "height");
      solid.CreateWedge(length, width, height);
      return "Wedge";
    });

  public static Task<object?> CreatePyramidAsync(JsonObject? parameters)
    => CreatePrimitiveAsync(parameters, solid =>
    {
      var height = PluginRuntime.GetRequiredDouble(parameters, "height");
      var radius = PluginRuntime.GetRequiredDouble(parameters, "radius");
      var sides = PluginRuntime.GetOptionalInt(parameters, "sides") ?? 4;
      var topRadius = PluginRuntime.GetOptionalDouble(parameters, "topRadius") ?? 0d;
      RequirePositive(height, "height");
      RequirePositive(radius, "radius");
      if (sides < 3 || sides > 64)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'sides' must be between 3 and 64.");
      }

      if (topRadius < 0 || topRadius > radius)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'topRadius' must be between 0 and 'radius'.");
      }

      solid.CreatePyramid(height, sides, radius, topRadius);
      return topRadius <= 0 ? "Pyramid" : "Frustum";
    });

  public static Task<object?> ExtrudeAsync(JsonObject? parameters)
  {
    var height = PluginRuntime.GetRequiredDouble(parameters, "height");
    if (Math.Abs(height) < 1e-9)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'height' must not be zero.");
    }

    var taperDeg = PluginRuntime.GetOptionalDouble(parameters, "taperAngleDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      Region? ownedRegion = null;
      try
      {
        using var solid = new Solid3d();
        var profile = ResolveProfile(parameters, database, transaction, out ownedRegion);
        solid.Extrude(profile, height, taperDeg * Math.PI / 180.0);
        return AppendSolid(solid, modelSpace, transaction, database, layerName, "Extrusion");
      }
      finally
      {
        ownedRegion?.Dispose();
      }
    });
  }

  public static Task<object?> RevolveAsync(JsonObject? parameters)
  {
    var axisX = PluginRuntime.GetRequiredDouble(parameters, "axisX");
    var axisY = PluginRuntime.GetRequiredDouble(parameters, "axisY");
    var axisZ = PluginRuntime.GetOptionalDouble(parameters, "axisZ") ?? 0d;
    var dirX = PluginRuntime.GetOptionalDouble(parameters, "axisDirX") ?? 0d;
    var dirY = PluginRuntime.GetOptionalDouble(parameters, "axisDirY") ?? 0d;
    var dirZ = PluginRuntime.GetOptionalDouble(parameters, "axisDirZ") ?? 1d;
    var angleDeg = PluginRuntime.GetOptionalDouble(parameters, "angleDeg") ?? 360d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    var direction = new Vector3d(dirX, dirY, dirZ);
    if (direction.Length < 1e-9)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Axis direction must not be zero.");
    }

    if (angleDeg <= 0 || angleDeg > 360)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'angleDeg' must be between 0 and 360.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      Region? ownedRegion = null;
      try
      {
        using var solid = new Solid3d();
        var profile = ResolveProfile(parameters, database, transaction, out ownedRegion);
        solid.Revolve(profile, new Point3d(axisX, axisY, axisZ), direction, angleDeg * Math.PI / 180.0);
        return AppendSolid(solid, modelSpace, transaction, database, layerName, "Revolution");
      }
      finally
      {
        ownedRegion?.Dispose();
      }
    });
  }

  public static Task<object?> SweepAsync(JsonObject? parameters)
  {
    var taperDeg = PluginRuntime.GetOptionalDouble(parameters, "taperAngleDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      Region? ownedRegion = null;
      Curve? ownedPath = null;
      try
      {
        using var solid = new Solid3d();
        var profile = ResolveProfile(parameters, database, transaction, out ownedRegion);
        var path = ResolvePath(parameters, database, transaction, out ownedPath);
        solid.ExtrudeAlongPath(profile, path, taperDeg * Math.PI / 180.0);
        return AppendSolid(solid, modelSpace, transaction, database, layerName, "Sweep");
      }
      finally
      {
        ownedRegion?.Dispose();
        ownedPath?.Dispose();
      }
    });
  }

  public static Task<object?> LoftAsync(JsonObject? parameters)
  {
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var profilesNode = PluginRuntime.GetParameter(parameters, "profiles") as JsonArray;
    if (profilesNode == null || profilesNode.Count < 2)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'profiles' must contain at least two closed profiles.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var curves = new List<Entity>();
      try
      {
        foreach (var node in profilesNode)
        {
          if (node is not JsonArray points || points.Count < 3)
          {
            throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each loft profile must contain at least three points.");
          }

          curves.Add(BuildClosedPolyline(points));
        }

        using var solid = new Solid3d();
        solid.CreateLoftedSolid(curves.ToArray(), Array.Empty<Entity>(), null, new LoftOptions());
        return AppendSolid(solid, modelSpace, transaction, database, layerName, "Loft");
      }
      finally
      {
        foreach (var curve in curves)
        {
          curve.Dispose();
        }
      }
    });
  }

  public static Task<object?> BooleanAsync(JsonObject? parameters)
  {
    var operationText = PluginRuntime.GetRequiredString(parameters, "operation");
    var targetHandle = PluginRuntime.GetRequiredString(parameters, "targetHandle");
    var eraseTools = PluginRuntime.GetOptionalBool(parameters, "eraseTools") ?? true;
    var handlesNode = PluginRuntime.GetParameter(parameters, "toolHandles") as JsonArray;
    var toolHandles = handlesNode?
      .Select(node => node?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();

    if (toolHandles.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'toolHandles' must contain at least one solid handle.");
    }

    var operation = operationText.Trim().ToLowerInvariant() switch
    {
      "union" or "unite" => BooleanOperationType.BoolUnite,
      "subtract" or "difference" => BooleanOperationType.BoolSubtract,
      "intersect" or "intersection" => BooleanOperationType.BoolIntersect,
      _ => throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Unknown boolean operation '{operationText}'. Use union, subtract or intersect."),
    };

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var target = transaction.GetObject(EntityCommands.ResolveHandle(database, targetHandle), OpenMode.ForWrite, false) as Solid3d
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{targetHandle}' does not reference a 3D solid.");

      var applied = new List<string>();
      var failed = new List<Dictionary<string, object?>>();
      foreach (var toolHandle in toolHandles)
      {
        try
        {
          var tool = transaction.GetObject(EntityCommands.ResolveHandle(database, toolHandle), OpenMode.ForWrite, false) as Solid3d;
          if (tool == null || tool.IsErased)
          {
            failed.Add(new Dictionary<string, object?> { ["handle"] = toolHandle, ["reason"] = "not an editable 3D solid" });
            continue;
          }

          target.BooleanOperation(operation, tool);
          if (eraseTools && !tool.IsErased)
          {
            tool.Erase();
          }

          applied.Add(toolHandle);
        }
        catch (Exception exception)
        {
          failed.Add(new Dictionary<string, object?> { ["handle"] = toolHandle, ["reason"] = exception.Message });
        }
      }

      return new Dictionary<string, object?>
      {
        ["targetHandle"] = targetHandle,
        ["operation"] = operationText,
        ["applied"] = applied,
        ["appliedCount"] = applied.Count,
        ["failed"] = failed,
        ["targetErased"] = target.IsErased,
        ["volume"] = target.IsErased ? null : SafeVolume(target),
        ["layer"] = target.IsErased ? null : target.Layer,
      };
    });
  }

  public static Task<object?> MassPropertiesAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var solid = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForRead, false) as Solid3d
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a 3D solid.");

      var mass = solid.MassProperties;
      var extents = solid.GeometricExtents;
      return new Dictionary<string, object?>
      {
        ["handle"] = handleText,
        ["layer"] = solid.Layer,
        ["volume"] = mass.Volume,
        ["centroid"] = new Dictionary<string, object?>
        {
          ["x"] = mass.Centroid.X,
          ["y"] = mass.Centroid.Y,
          ["z"] = mass.Centroid.Z,
        },
        ["extents"] = new Dictionary<string, object?>
        {
          ["minX"] = extents.MinPoint.X,
          ["minY"] = extents.MinPoint.Y,
          ["minZ"] = extents.MinPoint.Z,
          ["maxX"] = extents.MaxPoint.X,
          ["maxY"] = extents.MaxPoint.Y,
          ["maxZ"] = extents.MaxPoint.Z,
        },
      };
    });
  }

  private static Task<object?> CreatePrimitiveAsync(JsonObject? parameters, Func<Solid3d, string> build)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      using var solid = new Solid3d();
      var kind = build(solid);
      if (Math.Abs(rotationDeg) > 1e-9)
      {
        solid.TransformBy(Matrix3d.Rotation(rotationDeg * Math.PI / 180.0, Vector3d.ZAxis, Point3d.Origin));
      }

      solid.TransformBy(Matrix3d.Displacement(new Vector3d(x, y, z)));
      return AppendSolid(solid, modelSpace, transaction, database, layerName, kind);
    });
  }

  private static object AppendSolid(
    Solid3d solid,
    BlockTableRecord modelSpace,
    Transaction transaction,
    Database database,
    string? layerName,
    string kind)
  {
    if (!string.IsNullOrWhiteSpace(layerName))
    {
      solid.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
    }

    modelSpace.AppendEntity(solid);
    transaction.AddNewlyCreatedDBObject(solid, true);

    var extents = solid.GeometricExtents;
    return new Dictionary<string, object?>
    {
      ["handle"] = solid.Handle.ToString(),
      ["kind"] = kind,
      ["layer"] = solid.Layer,
      ["volume"] = SafeVolume(solid),
      ["extents"] = new Dictionary<string, object?>
      {
        ["minX"] = extents.MinPoint.X,
        ["minY"] = extents.MinPoint.Y,
        ["minZ"] = extents.MinPoint.Z,
        ["maxX"] = extents.MaxPoint.X,
        ["maxY"] = extents.MaxPoint.Y,
        ["maxZ"] = extents.MaxPoint.Z,
      },
    };
  }

  private static double? SafeVolume(Solid3d solid)
  {
    try
    {
      return solid.MassProperties.Volume;
    }
    catch
    {
      return null;
    }
  }

  private static Region ResolveProfile(JsonObject? parameters, Database database, Transaction transaction, out Region? ownedRegion)
  {
    ownedRegion = null;
    var handle = PluginRuntime.GetOptionalString(parameters, "profileHandle");

    var pointsNode = PluginRuntime.GetParameter(parameters, "profilePoints") as JsonArray;
    if (pointsNode != null && pointsNode.Count >= 3)
    {
      var region = BuildRegion(pointsNode);
      var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
      if (Math.Abs(z) > 1e-9)
      {
        region.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, z)));
      }

      ownedRegion = region;
      return region;
    }

    if (!string.IsNullOrWhiteSpace(handle))
    {
      var entity = transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Profile handle '{handle}' does not reference an entity.");
      if (entity is Region region)
      {
        return region;
      }

      if (entity is Curve curve && curve.Closed)
      {
        var curves = new DBObjectCollection { curve };
        var regions = Region.CreateFromCurves(curves);
        if (regions.Count == 0)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Profile curve does not enclose an area.");
        }

        ownedRegion = (Region)regions[0];
        for (var i = 1; i < regions.Count; i++)
        {
          regions[i].Dispose();
        }

        return ownedRegion;
      }

      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Profile must be a closed curve or a region.");
    }

    throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Provide 'profilePoints' (three or more points) or 'profileHandle'.");
  }

  private static Curve ResolvePath(JsonObject? parameters, Database database, Transaction transaction, out Curve? ownedPath)
  {
    ownedPath = null;
    var pointsNode = PluginRuntime.GetParameter(parameters, "pathPoints") as JsonArray;
    if (pointsNode != null && pointsNode.Count >= 2)
    {
      var points = new Point3dCollection();
      foreach (var node in pointsNode)
      {
        if (node is not JsonObject obj)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each path point must be an object with x and y.");
        }

        points.Add(new Point3d(NodeDouble(obj["x"]), NodeDouble(obj["y"]), obj["z"] is JsonNode zNode ? NodeDouble(zNode) : 0d));
      }

      var polyline = new Polyline3d(Poly3dType.SimplePoly, points, false);
      ownedPath = polyline;
      return polyline;
    }

    var handle = PluginRuntime.GetOptionalString(parameters, "pathHandle");
    if (!string.IsNullOrWhiteSpace(handle))
    {
      return transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Curve
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Path handle '{handle}' does not reference a curve.");
    }

    throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Provide 'pathPoints' or 'pathHandle'.");
  }

  private static Region BuildRegion(JsonArray pointsNode)
  {
    using var polyline = new Polyline();
    for (var i = 0; i < pointsNode.Count; i++)
    {
      if (pointsNode[i] is not JsonObject obj)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each profile point must be an object with x and y.");
      }

      polyline.AddVertexAt(i, new Point2d(NodeDouble(obj["x"]), NodeDouble(obj["y"])), 0d, 0d, 0d);
    }

    polyline.Closed = true;

    DBObjectCollection regions;
    try
    {
      var curves = new DBObjectCollection { polyline };
      regions = Region.CreateFromCurves(curves);
    }
    catch (Exception exception)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Profile points do not form a closed planar area: {exception.Message}");
    }

    if (regions.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Profile points do not form a closed area.");
    }

    var region = (Region)regions[0];
    for (var i = 1; i < regions.Count; i++)
    {
      regions[i].Dispose();
    }

    return region;
  }

  private static Entity BuildClosedPolyline(JsonArray pointsNode)
  {
    var polyline = new Polyline();
    var z = 0d;
    for (var i = 0; i < pointsNode.Count; i++)
    {
      if (pointsNode[i] is not JsonObject obj)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each loft profile point must be an object with x and y.");
      }

      if (obj["z"] is JsonNode zNode)
      {
        z = NodeDouble(zNode);
      }

      polyline.AddVertexAt(i, new Point2d(NodeDouble(obj["x"]), NodeDouble(obj["y"])), 0d, 0d, 0d);
    }

    polyline.Closed = true;
    if (Math.Abs(z) > 1e-9)
    {
      polyline.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, z)));
    }

    return polyline;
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
      if (double.TryParse(node.ToJsonString().Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
      {
        return value;
      }

      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Coordinate must be a number.");
    }
  }

  private static void RequirePositive(double value, string name)
  {
    if (value <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'{name}' must be positive.");
    }
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
