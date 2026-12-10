using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class EditCommands
{
  public static Task<object?> SelectEntitiesAsync(JsonObject? parameters)
  {
    var windowX1 = PluginRuntime.GetOptionalDouble(parameters, "windowX1");
    var windowY1 = PluginRuntime.GetOptionalDouble(parameters, "windowY1");
    var windowX2 = PluginRuntime.GetOptionalDouble(parameters, "windowX2");
    var windowY2 = PluginRuntime.GetOptionalDouble(parameters, "windowY2");
    var crossing = PluginRuntime.GetOptionalBool(parameters, "crossing") ?? false;
    var filterType = PluginRuntime.GetOptionalString(parameters, "filterType");
    var filterLayer = PluginRuntime.GetOptionalString(parameters, "filterLayer");
    var textContains = PluginRuntime.GetOptionalString(parameters, "textContains");
    var minLength = PluginRuntime.GetOptionalDouble(parameters, "minLength");
    var maxLength = PluginRuntime.GetOptionalDouble(parameters, "maxLength");
    var minArea = PluginRuntime.GetOptionalDouble(parameters, "minArea");
    var maxArea = PluginRuntime.GetOptionalDouble(parameters, "maxArea");
    var apply = PluginRuntime.GetOptionalBool(parameters, "apply") ?? false;
    var limit = PluginRuntime.GetOptionalInt(parameters, "limit") ?? 1000;
    if (limit < 1) limit = 1;
    if (limit > 5000) limit = 5000;

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

      var hasWindow = windowX1.HasValue && windowY1.HasValue && windowX2.HasValue && windowY2.HasValue;
      var minX = hasWindow ? Math.Min(windowX1!.Value, windowX2!.Value) : 0;
      var maxX = hasWindow ? Math.Max(windowX1!.Value, windowX2!.Value) : 0;
      var minY = hasWindow ? Math.Min(windowY1!.Value, windowY2!.Value) : 0;
      var maxY = hasWindow ? Math.Max(windowY1!.Value, windowY2!.Value) : 0;

      var selected = new List<Dictionary<string, object?>>();
      var matchedIds = new List<ObjectId>();
      var total = 0;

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
        if (!EntityCommands.MatchesType(entity, filterType))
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

          var intersects = extents.MaxPoint.X >= minX && extents.MinPoint.X <= maxX &&
                           extents.MaxPoint.Y >= minY && extents.MinPoint.Y <= maxY;
          var inside = extents.MinPoint.X >= minX && extents.MaxPoint.X <= maxX &&
                       extents.MinPoint.Y >= minY && extents.MaxPoint.Y <= maxY;
          if (crossing ? !intersects : !inside)
          {
            continue;
          }
        }

        if (!string.IsNullOrWhiteSpace(textContains))
        {
          var content = entity switch
          {
            DBText text => text.TextString,
            MText mtext => mtext.Contents,
            _ => null,
          };

          if (content == null || content.IndexOf(textContains!, StringComparison.OrdinalIgnoreCase) < 0)
          {
            continue;
          }
        }

        if (minLength.HasValue || maxLength.HasValue)
        {
          var length = EntityLength(entity);
          if (!length.HasValue)
          {
            continue;
          }

          if (minLength.HasValue && length.Value < minLength.Value)
          {
            continue;
          }

          if (maxLength.HasValue && length.Value > maxLength.Value)
          {
            continue;
          }
        }

        if (minArea.HasValue || maxArea.HasValue)
        {
          var area = EntityArea(entity);
          if (!area.HasValue)
          {
            continue;
          }

          if (minArea.HasValue && area.Value < minArea.Value)
          {
            continue;
          }

          if (maxArea.HasValue && area.Value > maxArea.Value)
          {
            continue;
          }
        }

        total++;
        if (matchedIds.Count < limit)
        {
          matchedIds.Add(objectId);
        }

        if (selected.Count < limit)
        {
          selected.Add(new Dictionary<string, object?>
          {
            ["handle"] = entity.Handle.ToString(),
            ["type"] = entity.GetType().Name,
            ["layer"] = entity.Layer,
          });
        }
      }

      if (apply && matchedIds.Count > 0)
      {
        doc.Editor.SetImpliedSelection(matchedIds.ToArray());
      }

      return new Dictionary<string, object?>
      {
        ["totalCount"] = total,
        ["returnedCount"] = selected.Count,
        ["limited"] = total > selected.Count,
        ["applied"] = apply && matchedIds.Count > 0,
        ["entities"] = selected,
      };
    });
  }

  private static double? EntityLength(Entity entity) => entity switch
  {
    Line line => line.Length,
    Arc arc => arc.Length,
    Circle circle => circle.Circumference,
    Polyline polyline => polyline.Length,
    _ => null,
  };

  private static double? EntityArea(Entity entity) => entity switch
  {
    Circle circle => circle.Area,
    Hatch hatch => hatch.Area,
    Region region => region.Area,
    Polyline polyline when polyline.Closed => polyline.Area,
    _ => null,
  };

  public static Task<object?> MoveEntitiesAsync(JsonObject? parameters)
  {
    var dx = PluginRuntime.GetRequiredDouble(parameters, "dx");
    var dy = PluginRuntime.GetRequiredDouble(parameters, "dy");
    var dz = PluginRuntime.GetOptionalDouble(parameters, "dz") ?? 0d;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = OpenModelSpace(database, transaction);
      var targets = CollectTargets(database, transaction, modelSpace, parameters);
      var matrix = Matrix3d.Displacement(new Vector3d(dx, dy, dz));
      var moved = 0;
      var failed = new List<Dictionary<string, object?>>();
      foreach (var entity in targets)
      {
        try
        {
          entity.TransformBy(matrix);
          moved++;
        }
        catch (Exception exception)
        {
          failed.Add(Failure(entity, exception));
        }
      }

      return new Dictionary<string, object?> { ["movedCount"] = moved, ["failed"] = failed };
    });
  }

  public static Task<object?> CopyEntitiesAsync(JsonObject? parameters)
  {
    var dx = PluginRuntime.GetRequiredDouble(parameters, "dx");
    var dy = PluginRuntime.GetRequiredDouble(parameters, "dy");
    var dz = PluginRuntime.GetOptionalDouble(parameters, "dz") ?? 0d;
    var count = PluginRuntime.GetOptionalInt(parameters, "count") ?? 1;
    if (count < 1) count = 1;
    if (count > 100) count = 100;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = OpenModelSpace(database, transaction);
      var targets = CollectTargets(database, transaction, modelSpace, parameters);
      var handles = new List<string>();
      var failed = new List<Dictionary<string, object?>>();
      foreach (var entity in targets)
      {
        for (var index = 1; index <= count; index++)
        {
          try
          {
            var clone = (Entity)entity.Clone();
            clone.TransformBy(Matrix3d.Displacement(new Vector3d(dx * index, dy * index, dz * index)));
            modelSpace.AppendEntity(clone);
            transaction.AddNewlyCreatedDBObject(clone, true);
            handles.Add(clone.Handle.ToString());
          }
          catch (Exception exception)
          {
            failed.Add(Failure(entity, exception));
            break;
          }
        }
      }

      return new Dictionary<string, object?>
      {
        ["createdCount"] = handles.Count,
        ["handles"] = handles,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> RotateEntitiesAsync(JsonObject? parameters)
  {
    var baseX = PluginRuntime.GetRequiredDouble(parameters, "baseX");
    var baseY = PluginRuntime.GetRequiredDouble(parameters, "baseY");
    var angleDeg = PluginRuntime.GetRequiredDouble(parameters, "angleDeg");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = OpenModelSpace(database, transaction);
      var targets = CollectTargets(database, transaction, modelSpace, parameters);
      var matrix = Matrix3d.Rotation(angleDeg * Math.PI / 180.0, Vector3d.ZAxis, new Point3d(baseX, baseY, 0));
      var rotated = 0;
      var failed = new List<Dictionary<string, object?>>();
      foreach (var entity in targets)
      {
        try
        {
          entity.TransformBy(matrix);
          rotated++;
        }
        catch (Exception exception)
        {
          failed.Add(Failure(entity, exception));
        }
      }

      return new Dictionary<string, object?> { ["rotatedCount"] = rotated, ["failed"] = failed };
    });
  }

  public static Task<object?> ScaleEntitiesAsync(JsonObject? parameters)
  {
    var baseX = PluginRuntime.GetRequiredDouble(parameters, "baseX");
    var baseY = PluginRuntime.GetRequiredDouble(parameters, "baseY");
    var scaleFactor = PluginRuntime.GetRequiredDouble(parameters, "scaleFactor");
    if (scaleFactor <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "scaleEntities requires 'scaleFactor' greater than zero.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = OpenModelSpace(database, transaction);
      var targets = CollectTargets(database, transaction, modelSpace, parameters);
      var matrix = Matrix3d.Scaling(scaleFactor, new Point3d(baseX, baseY, 0));
      var scaled = 0;
      var failed = new List<Dictionary<string, object?>>();
      foreach (var entity in targets)
      {
        try
        {
          entity.TransformBy(matrix);
          scaled++;
        }
        catch (Exception exception)
        {
          failed.Add(Failure(entity, exception));
        }
      }

      return new Dictionary<string, object?> { ["scaledCount"] = scaled, ["failed"] = failed };
    });
  }

  public static Task<object?> MirrorEntitiesAsync(JsonObject? parameters)
  {
    var x1 = PluginRuntime.GetRequiredDouble(parameters, "x1");
    var y1 = PluginRuntime.GetRequiredDouble(parameters, "y1");
    var x2 = PluginRuntime.GetRequiredDouble(parameters, "x2");
    var y2 = PluginRuntime.GetRequiredDouble(parameters, "y2");
    var eraseSource = PluginRuntime.GetOptionalBool(parameters, "eraseSource") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = OpenModelSpace(database, transaction);
      var targets = CollectTargets(database, transaction, modelSpace, parameters);
      var matrix = Matrix3d.Mirroring(new Line3d(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)));
      var created = new List<string>();
      var modified = 0;
      var failed = new List<Dictionary<string, object?>>();

      foreach (var entity in targets)
      {
        try
        {
          if (eraseSource)
          {
            entity.TransformBy(matrix);
            modified++;
          }
          else
          {
            var clone = (Entity)entity.Clone();
            clone.TransformBy(matrix);
            modelSpace.AppendEntity(clone);
            transaction.AddNewlyCreatedDBObject(clone, true);
            created.Add(clone.Handle.ToString());
          }
        }
        catch (Exception exception)
        {
          failed.Add(Failure(entity, exception));
        }
      }

      return new Dictionary<string, object?>
      {
        ["mirroredInPlace"] = eraseSource,
        ["createdCount"] = created.Count,
        ["modifiedCount"] = modified,
        ["handles"] = created,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> OffsetEntitiesAsync(JsonObject? parameters)
  {
    var distance = PluginRuntime.GetRequiredDouble(parameters, "distance");
    if (distance <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "offsetEntities requires 'distance' greater than zero.");
    }
    var sideX = PluginRuntime.GetRequiredDouble(parameters, "sideX");
    var sideY = PluginRuntime.GetRequiredDouble(parameters, "sideY");
    var sidePoint = new Point3d(sideX, sideY, 0);

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = OpenModelSpace(database, transaction);
      var targets = CollectTargets(database, transaction, modelSpace, parameters);
      var created = new List<string>();
      var failed = new List<Dictionary<string, object?>>();

      foreach (var entity in targets)
      {
        if (entity is not Curve curve)
        {
          failed.Add(new Dictionary<string, object?>
          {
            ["handle"] = entity.Handle.ToString(),
            ["reason"] = $"Offset is not supported for {entity.GetType().Name}.",
          });
          continue;
        }

        DBObjectCollection? curves = null;
        DBObject? selected = null;
        try
        {
          curves = curve.GetOffsetCurves(distance);
          var bestDistance = double.MaxValue;
          foreach (DBObject candidate in curves)
          {
            if (candidate is not Curve candidateCurve)
            {
              continue;
            }

            try
            {
              var closest = candidateCurve.GetClosestPointTo(sidePoint, false);
              var candidateDistance = closest.DistanceTo(sidePoint);
              if (candidateDistance < bestDistance)
              {
                bestDistance = candidateDistance;
                selected = candidate;
              }
            }
            catch
            {
              // Ignore curves that cannot be measured; another candidate may win.
            }
          }

          if (selected is Entity offsetEntity)
          {
            modelSpace.AppendEntity(offsetEntity);
            transaction.AddNewlyCreatedDBObject(offsetEntity, true);
            created.Add(offsetEntity.Handle.ToString());
          }
          else
          {
            failed.Add(new Dictionary<string, object?>
            {
              ["handle"] = entity.Handle.ToString(),
              ["reason"] = "No offset curve was produced for the requested distance.",
            });
          }
        }
        catch (Exception exception)
        {
          failed.Add(Failure(entity, exception));
        }
        finally
        {
          if (curves != null)
          {
            foreach (DBObject candidate in curves)
            {
              if (!ReferenceEquals(candidate, selected))
              {
                candidate.Dispose();
              }
            }
          }
        }
      }

      return new Dictionary<string, object?>
      {
        ["createdCount"] = created.Count,
        ["handles"] = created,
        ["failed"] = failed,
      };
    });
  }

  private static BlockTableRecord OpenModelSpace(Database database, Transaction transaction)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
  }

  private static List<Entity> CollectTargets(
    Database database,
    Transaction transaction,
    BlockTableRecord modelSpace,
    JsonObject? parameters)
  {
    var handlesNode = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var filterType = PluginRuntime.GetOptionalString(parameters, "filterType");
    var filterLayer = PluginRuntime.GetOptionalString(parameters, "filterLayer");

    var handles = handlesNode?
      .Select(node => node?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList();

    var targets = new List<Entity>();
    if (handles is { Count: > 0 })
    {
      foreach (var handleText in handles)
      {
        var objectId = EntityCommands.ResolveHandle(database, handleText);
        var entity = transaction.GetObject(objectId, OpenMode.ForWrite, false) as Entity
          ?? throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Handle '{handleText}' does not reference an entity.");
        targets.Add(entity);
      }

      return targets;
    }

    if (string.IsNullOrWhiteSpace(filterType) && string.IsNullOrWhiteSpace(filterLayer))
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "Provide 'handles' or a 'filterType'/'filterLayer' filter.");
    }

    foreach (ObjectId objectId in modelSpace)
    {
      if (objectId.IsErased)
      {
        continue;
      }

      var entity = transaction.GetObject(objectId, OpenMode.ForWrite, false) as Entity;
      if (entity == null || entity.IsErased)
      {
        continue;
      }
      if (!EntityCommands.MatchesType(entity, filterType))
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

    return targets;
  }

  private static Dictionary<string, object?> Failure(Entity entity, Exception exception)
  {
    return new Dictionary<string, object?>
    {
      ["handle"] = entity.Handle.ToString(),
      ["reason"] = exception.Message,
    };
  }
}
