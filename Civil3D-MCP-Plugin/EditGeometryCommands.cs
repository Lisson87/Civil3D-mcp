using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class EditGeometryCommands
{
  private const double Eps = 1e-9;
  private const double ExtendLength = 1e6;

  public static Task<object?> TrimAsync(JsonObject? parameters)
  {
    var handles = ReadHandles(parameters, "handles", true);
    var boundaryHandles = ReadHandles(parameters, "boundaryHandles", false);
    var pickX = PluginRuntime.GetOptionalDouble(parameters, "pickX");
    var pickY = PluginRuntime.GetOptionalDouble(parameters, "pickY");
    if (!pickX.HasValue || !pickY.HasValue)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "trim requires 'pickX' and 'pickY' to choose the side to remove.");
    }

    var pick = new Point3d(pickX.Value, pickY.Value, 0d);

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var boundaries = boundaryHandles
        .Select(handle => transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity)
        .Where(entity => entity != null)
        .Cast<Entity>()
        .ToList();

      var trimmed = new List<Dictionary<string, object?>>();
      var failed = new List<Dictionary<string, object?>>();
      foreach (var handle in handles)
      {
        try
        {
          var entity = transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForWrite, false) as Entity;
          trimmed.Add(entity switch
          {
            Line line => TrimLine(line, boundaries, pick, transaction, database),
            Polyline polyline => TrimPolyline(polyline, boundaries, pick, transaction, database),
            _ => throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "trim supports LINE and lightweight POLYLINE entities."),
          });
        }
        catch (Exception exception)
        {
          failed.Add(new Dictionary<string, object?> { ["handle"] = handle, ["reason"] = exception.Message });
        }
      }

      return new Dictionary<string, object?>
      {
        ["trimmedCount"] = trimmed.Count,
        ["trimmed"] = trimmed,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> ExtendAsync(JsonObject? parameters)
  {
    var handles = ReadHandles(parameters, "handles", true);
    var boundaryHandles = ReadHandles(parameters, "boundaryHandles", false);
    var pickX = PluginRuntime.GetRequiredDouble(parameters, "pickX");
    var pickY = PluginRuntime.GetRequiredDouble(parameters, "pickY");
    var pick = new Point3d(pickX, pickY, 0d);

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var boundaries = boundaryHandles
        .Select(handle => transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity)
        .Where(entity => entity != null)
        .Cast<Entity>()
        .ToList();

      var extended = new List<Dictionary<string, object?>>();
      var failed = new List<Dictionary<string, object?>>();
      foreach (var handle in handles)
      {
        try
        {
          var entity = transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForWrite, false) as Entity;
          extended.Add(entity switch
          {
            Line line => ExtendLine(line, boundaries, pick),
            Polyline polyline => ExtendPolyline(polyline, boundaries, pick),
            _ => throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "extend supports LINE and lightweight POLYLINE entities."),
          });
        }
        catch (Exception exception)
        {
          failed.Add(new Dictionary<string, object?> { ["handle"] = handle, ["reason"] = exception.Message });
        }
      }

      return new Dictionary<string, object?>
      {
        ["extendedCount"] = extended.Count,
        ["extended"] = extended,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> FilletAsync(JsonObject? parameters)
  {
    var handle1 = PluginRuntime.GetRequiredString(parameters, "handle1");
    var handle2 = PluginRuntime.GetRequiredString(parameters, "handle2");
    var radius = PluginRuntime.GetRequiredDouble(parameters, "radius");
    var pick1X = PluginRuntime.GetRequiredDouble(parameters, "pick1X");
    var pick1Y = PluginRuntime.GetRequiredDouble(parameters, "pick1Y");
    var pick2X = PluginRuntime.GetRequiredDouble(parameters, "pick2X");
    var pick2Y = PluginRuntime.GetRequiredDouble(parameters, "pick2Y");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    if (radius <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'radius' must be positive.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var entity1 = transaction.GetObject(EntityCommands.ResolveHandle(database, handle1), OpenMode.ForWrite, false) as Entity
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handle1}' does not reference an entity.");
      var entity2 = transaction.GetObject(EntityCommands.ResolveHandle(database, handle2), OpenMode.ForWrite, false) as Entity
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handle2}' does not reference an entity.");

      var pick1 = new Point3d(pick1X, pick1Y, 0d);
      var pick2 = new Point3d(pick2X, pick2Y, 0d);
      var segment1 = ResolveTerminalSegment(entity1, pick1);
      var segment2 = ResolveTerminalSegment(entity2, pick2);

      var corner = IntersectInfinite(segment1.Inner, segment1.Outer, segment2.Inner, segment2.Outer);
      var u1 = DirectionTowards(segment1.Inner, segment1.Outer, corner, pick1);
      var u2 = DirectionTowards(segment2.Inner, segment2.Outer, corner, pick2);
      var theta = AngleBetween(u1, u2);
      if (theta < 1e-6 || Math.Abs(theta - Math.PI) < 1e-6)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Selected segments are parallel or collinear; fillet is not possible.");
      }

      var tangentDistance = radius / Math.Tan(theta / 2.0);
      var tangent1 = corner + u1 * tangentDistance;
      var tangent2 = corner + u2 * tangentDistance;
      EnsureWithinSegment(segment1, corner, tangent1, "radius");
      EnsureWithinSegment(segment2, corner, tangent2, "radius");
      ApplyTerminalPoint(entity1, segment1, tangent1);
      ApplyTerminalPoint(entity2, segment2, tangent2);

      var bisector = (u1 + u2).GetNormal();
      var center = corner + bisector * (radius / Math.Sin(theta / 2.0));
      var startAngle = Math.Atan2(tangent1.Y - center.Y, tangent1.X - center.X);
      var endAngle = Math.Atan2(tangent2.Y - center.Y, tangent2.X - center.X);
      var sweep = NormalizeAngle(endAngle - startAngle);
      if (sweep > Math.PI)
      {
        (startAngle, endAngle) = (endAngle, startAngle);
      }

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      using var arc = new Arc(center, radius, startAngle, endAngle);
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        arc.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      modelSpace.AppendEntity(arc);
      transaction.AddNewlyCreatedDBObject(arc, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = arc.Handle.ToString(),
        ["kind"] = "Fillet",
        ["radius"] = radius,
        ["center"] = new Dictionary<string, object?> { ["x"] = center.X, ["y"] = center.Y, ["z"] = center.Z },
        ["tangent1"] = new Dictionary<string, object?> { ["x"] = tangent1.X, ["y"] = tangent1.Y },
        ["tangent2"] = new Dictionary<string, object?> { ["x"] = tangent2.X, ["y"] = tangent2.Y },
        ["layer"] = arc.Layer,
      };
    });
  }

  public static Task<object?> ChamferAsync(JsonObject? parameters)
  {
    var handle1 = PluginRuntime.GetRequiredString(parameters, "handle1");
    var handle2 = PluginRuntime.GetRequiredString(parameters, "handle2");
    var distance1 = PluginRuntime.GetRequiredDouble(parameters, "distance1");
    var distance2 = PluginRuntime.GetOptionalDouble(parameters, "distance2") ?? distance1;
    var pick1X = PluginRuntime.GetRequiredDouble(parameters, "pick1X");
    var pick1Y = PluginRuntime.GetRequiredDouble(parameters, "pick1Y");
    var pick2X = PluginRuntime.GetRequiredDouble(parameters, "pick2X");
    var pick2Y = PluginRuntime.GetRequiredDouble(parameters, "pick2Y");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    if (distance1 <= 0 || distance2 <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Chamfer distances must be positive.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var entity1 = transaction.GetObject(EntityCommands.ResolveHandle(database, handle1), OpenMode.ForWrite, false) as Entity
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handle1}' does not reference an entity.");
      var entity2 = transaction.GetObject(EntityCommands.ResolveHandle(database, handle2), OpenMode.ForWrite, false) as Entity
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handle2}' does not reference an entity.");

      var pick1 = new Point3d(pick1X, pick1Y, 0d);
      var pick2 = new Point3d(pick2X, pick2Y, 0d);
      var segment1 = ResolveTerminalSegment(entity1, pick1);
      var segment2 = ResolveTerminalSegment(entity2, pick2);

      var corner = IntersectInfinite(segment1.Inner, segment1.Outer, segment2.Inner, segment2.Outer);
      var u1 = DirectionTowards(segment1.Inner, segment1.Outer, corner, pick1);
      var u2 = DirectionTowards(segment2.Inner, segment2.Outer, corner, pick2);
      var theta = AngleBetween(u1, u2);
      if (theta < 1e-6 || Math.Abs(theta - Math.PI) < 1e-6)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Selected segments are parallel or collinear; chamfer is not possible.");
      }

      var point1 = corner + u1 * distance1;
      var point2 = corner + u2 * distance2;
      EnsureWithinSegment(segment1, corner, point1, "distance1");
      EnsureWithinSegment(segment2, corner, point2, "distance2");
      ApplyTerminalPoint(entity1, segment1, point1);
      ApplyTerminalPoint(entity2, segment2, point2);

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      using var chamfer = new Line(point1, point2);
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        chamfer.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      modelSpace.AppendEntity(chamfer);
      transaction.AddNewlyCreatedDBObject(chamfer, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = chamfer.Handle.ToString(),
        ["kind"] = "Chamfer",
        ["start"] = new Dictionary<string, object?> { ["x"] = point1.X, ["y"] = point1.Y },
        ["end"] = new Dictionary<string, object?> { ["x"] = point2.X, ["y"] = point2.Y },
        ["length"] = chamfer.Length,
        ["layer"] = chamfer.Layer,
      };
    });
  }

  public static Task<object?> JoinAsync(JsonObject? parameters)
  {
    var handles = ReadHandles(parameters, "handles", true);
    var tolerance = PluginRuntime.GetOptionalDouble(parameters, "tolerance") ?? 0.001;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var segments = new List<Segment>();
      var originals = new List<Entity>();
      foreach (var handle in handles)
      {
        var entity = transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity;
        switch (entity)
        {
          case Line line:
            segments.Add(new Segment(new Point2d(line.StartPoint.X, line.StartPoint.Y), new Point2d(line.EndPoint.X, line.EndPoint.Y), 0d));
            originals.Add(line);
            break;
          case Arc arc:
            var sweep = NormalizeAngle(arc.EndAngle - arc.StartAngle);
            var bulge = Math.Tan(sweep / 4.0);
            segments.Add(new Segment(new Point2d(arc.StartPoint.X, arc.StartPoint.Y), new Point2d(arc.EndPoint.X, arc.EndPoint.Y), bulge));
            originals.Add(arc);
            break;
          default:
            throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handle}' is not a LINE or ARC. Join supports lines and arcs in this version.");
        }
      }

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var chains = BuildChains(segments, tolerance);
      var created = new List<string>();
      foreach (var chain in chains)
      {
        using var polyline = new Polyline();
        for (var i = 0; i < chain.Count; i++)
        {
          polyline.AddVertexAt(i, chain[i].Start, chain[i].Bulge, 0d, 0d);
        }

        polyline.Closed = chain.Count > 2 && Distance(chain[0].Start, chain[chain.Count - 1].End) <= tolerance;
        if (!string.IsNullOrWhiteSpace(layerName))
        {
          polyline.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
        }

        modelSpace.AppendEntity(polyline);
        transaction.AddNewlyCreatedDBObject(polyline, true);
        created.Add(polyline.Handle.ToString());
      }

      foreach (var original in originals)
      {
        var writable = transaction.GetObject(original.ObjectId, OpenMode.ForWrite, false) as Entity;
        writable?.Erase();
      }

      return new Dictionary<string, object?>
      {
        ["joinedCount"] = created.Count,
        ["handles"] = created,
        ["removedCount"] = originals.Count,
        ["chainCount"] = chains.Count,
      };
    });
  }

  public static Task<object?> ArrayAsync(JsonObject? parameters)
  {
    var handles = ReadHandles(parameters, "handles", true);
    var mode = (PluginRuntime.GetOptionalString(parameters, "mode") ?? "rectangular").Trim().ToLowerInvariant();
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var sources = handles
        .Select(handle => transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity)
        .Where(entity => entity != null)
        .Cast<Entity>()
        .ToList();

      var created = new List<string>();
      if (mode == "rectangular")
      {
        var rows = PluginRuntime.GetOptionalInt(parameters, "rows") ?? 1;
        var columns = PluginRuntime.GetOptionalInt(parameters, "columns") ?? 1;
        var rowSpacing = PluginRuntime.GetOptionalDouble(parameters, "rowSpacing") ?? 0d;
        var columnSpacing = PluginRuntime.GetOptionalDouble(parameters, "columnSpacing") ?? 0d;
        if (rows < 1 || columns < 1 || (rows == 1 && columns == 1))
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Rectangular array needs rows*columns > 1.");
        }

        foreach (var source in sources)
        {
          for (var row = 0; row < rows; row++)
          {
            for (var column = 0; column < columns; column++)
            {
              if (row == 0 && column == 0)
              {
                continue;
              }

              using var clone = (Entity)source.Clone();
              clone.TransformBy(Matrix3d.Displacement(new Vector3d(column * columnSpacing, row * rowSpacing, 0d)));
              AppendClone(clone, modelSpace, transaction, database, layerName, source.Layer);
              created.Add(clone.Handle.ToString());
            }
          }
        }
      }
      else if (mode == "polar")
      {
        var count = PluginRuntime.GetOptionalInt(parameters, "count") ?? 1;
        var centerX = PluginRuntime.GetOptionalDouble(parameters, "centerX")
          ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polar array requires 'centerX' and 'centerY'.");
        var centerY = PluginRuntime.GetOptionalDouble(parameters, "centerY")
          ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polar array requires 'centerX' and 'centerY'.");
        var totalAngle = PluginRuntime.GetOptionalDouble(parameters, "totalAngleDeg") ?? 360d;
        if (count < 2)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polar array requires 'count' of at least 2.");
        }

        var center = new Point3d(centerX, centerY, 0d);
        var step = totalAngle * Math.PI / 180.0 / count;
        foreach (var source in sources)
        {
          for (var index = 1; index < count; index++)
          {
            using var clone = (Entity)source.Clone();
            clone.TransformBy(Matrix3d.Rotation(step * index, Vector3d.ZAxis, center));
            AppendClone(clone, modelSpace, transaction, database, layerName, source.Layer);
            created.Add(clone.Handle.ToString());
          }
        }
      }
      else
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Unknown array mode '{mode}'. Use rectangular or polar.");
      }

      return new Dictionary<string, object?>
      {
        ["createdCount"] = created.Count,
        ["handles"] = created.Take(20).ToList(),
        ["truncated"] = created.Count > 20,
      };
    });
  }

  private static Dictionary<string, object?> TrimLine(Line line, IReadOnlyList<Entity> boundaries, Point3d pick, Transaction transaction, Database database)
  {
    var start = line.StartPoint;
    var direction = line.EndPoint - start;
    var length = direction.Length;
    if (length < Eps)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Line has zero length.");
    }

    var unit = direction.GetNormal();
    var parameters = CollectParameters(line, boundaries, start, unit, length);
    if (parameters.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Line does not intersect any boundary.");
    }

    var pickParameter = (pick - start).DotProduct(unit) / length;
    var lower = parameters.Where(value => value <= pickParameter).DefaultIfEmpty(0d).Max();
    var upper = parameters.Where(value => value >= pickParameter).DefaultIfEmpty(1d).Min();

    if (lower <= Eps && upper >= 1d - Eps)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Pick point lies outside the trimmed intervals.");
    }

    Point3d PointAt(double parameter) => start + unit * (parameter * length);

    if (lower <= Eps)
    {
      line.StartPoint = PointAt(upper);
      return new Dictionary<string, object?> { ["handle"] = line.Handle.ToString(), ["action"] = "trimmed-start", ["at"] = upper * length };
    }

    if (upper >= 1d - Eps)
    {
      line.EndPoint = PointAt(lower);
      return new Dictionary<string, object?> { ["handle"] = line.Handle.ToString(), ["action"] = "trimmed-end", ["at"] = lower * length };
    }

    var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
    using var tail = new Line(PointAt(upper), line.EndPoint) { LayerId = line.LayerId };
    modelSpace.AppendEntity(tail);
    transaction.AddNewlyCreatedDBObject(tail, true);
    line.EndPoint = PointAt(lower);
    return new Dictionary<string, object?>
    {
      ["handle"] = line.Handle.ToString(),
      ["action"] = "split",
      ["createdHandle"] = tail.Handle.ToString(),
      ["from"] = lower * length,
      ["to"] = upper * length,
    };
  }

  private static Dictionary<string, object?> ExtendLine(Line line, IReadOnlyList<Entity> boundaries, Point3d pick)
  {
    var start = line.StartPoint;
    var end = line.EndPoint;
    var direction = end - start;
    var length = direction.Length;
    if (length < Eps)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Line has zero length.");
    }

    var unit = direction.GetNormal();
    var pickParameter = (pick - start).DotProduct(unit) / length;

    if (pickParameter >= 0 && pickParameter <= 1)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Pick point must be outside the line, next to the end to extend.");
    }

    var extendEnd = pickParameter > 1;
    var origin = extendEnd ? end : start;
    var rayDirection = extendEnd ? unit : -unit;
    var candidates = new List<Point3d>();
    using var probe = new Line(origin, origin + rayDirection * ExtendLength);
    foreach (var boundary in boundaries)
    {
      var points = new Point3dCollection();
      probe.IntersectWith(boundary, Intersect.OnBothOperands, points, IntPtr.Zero, IntPtr.Zero);
      foreach (Point3d point in points)
      {
        if ((point - origin).DotProduct(rayDirection) > Eps)
        {
          candidates.Add(point);
        }
      }
    }

    if (candidates.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "No boundary found in the extension direction.");
    }

    var nearest = candidates.OrderBy(point => (point - origin).Length).First();
    if (extendEnd)
    {
      line.EndPoint = nearest;
    }
    else
    {
      line.StartPoint = nearest;
    }

    return new Dictionary<string, object?>
    {
      ["handle"] = line.Handle.ToString(),
      ["action"] = extendEnd ? "extended-end" : "extended-start",
      ["length"] = line.Length,
    };
  }

  private static List<double> CollectParameters(Line line, IReadOnlyList<Entity> boundaries, Point3d start, Vector3d unit, double length)
  {
    var result = new List<double>();
    foreach (var boundary in boundaries)
    {
      var points = new Point3dCollection();
      line.IntersectWith(boundary, Intersect.OnBothOperands, points, IntPtr.Zero, IntPtr.Zero);
      foreach (Point3d point in points)
      {
        var parameter = (point - start).DotProduct(unit) / length;
        if (parameter > Eps && parameter < 1d - Eps)
        {
          result.Add(parameter);
        }
      }
    }

    result.Sort();
    return result;
  }

  private readonly record struct TerminalSegment(Entity Owner, int VertexIndex, Point3d Inner, Point3d Outer);

  private static TerminalSegment ResolveTerminalSegment(Entity entity, Point3d pick)
  {
    switch (entity)
    {
      case Line line:
        var start = line.StartPoint;
        var end = line.EndPoint;
        return (pick - start).Length <= (pick - end).Length
          ? new TerminalSegment(line, -1, end, start)
          : new TerminalSegment(line, -1, start, end);
      case Polyline polyline:
        var count = polyline.NumberOfVertices;
        if (count < 2)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polyline must have at least two vertices.");
        }

        var first = ToPoint3d(polyline.GetPoint2dAt(0));
        var last = ToPoint3d(polyline.GetPoint2dAt(count - 1));
        if ((pick - first).Length <= (pick - last).Length)
        {
          RequireStraightSegment(polyline, 0);
          return new TerminalSegment(polyline, 0, ToPoint3d(polyline.GetPoint2dAt(1)), first);
        }

        RequireStraightSegment(polyline, count - 2);
        return new TerminalSegment(polyline, count - 1, ToPoint3d(polyline.GetPoint2dAt(count - 2)), last);
      default:
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "fillet/chamfer supports LINE and lightweight POLYLINE entities.");
    }
  }

  private static void RequireStraightSegment(Polyline polyline, int segmentIndex)
  {
    if (Math.Abs(polyline.GetBulgeAt(segmentIndex)) > Eps)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "The terminal segment of the polyline is an arc; fillet/chamfer requires straight segments.");
    }
  }

  private static void ApplyTerminalPoint(Entity entity, TerminalSegment segment, Point3d point)
  {
    switch (entity)
    {
      case Line line:
        if ((line.StartPoint - segment.Outer).Length < Eps)
        {
          line.StartPoint = point;
        }
        else
        {
          line.EndPoint = point;
        }

        break;
      case Polyline polyline:
        polyline.SetPointAt(segment.VertexIndex, new Point2d(point.X, point.Y));
        break;
    }
  }

  private static void EnsureWithinSegment(TerminalSegment segment, Point3d corner, Point3d target, string parameterName)
  {
    var available = (segment.Outer - corner).Length;
    var required = (target - corner).Length;
    if (required > available + 1e-6)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'{parameterName}' is too large for the selected segment.");
    }
  }

  private static Point3d ToPoint3d(Point2d point) => new Point3d(point.X, point.Y, 0d);

  private static Point3d IntersectInfinite(Point3d firstStart, Point3d firstEnd, Point3d secondStart, Point3d secondEnd)
  {
    var d1 = firstEnd - firstStart;
    var d2 = secondEnd - secondStart;
    var denominator = d1.X * d2.Y - d1.Y * d2.X;
    if (Math.Abs(denominator) < Eps)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Selected segments are parallel.");
    }

    var delta = secondStart - firstStart;
    var s = (delta.X * d2.Y - delta.Y * d2.X) / denominator;
    return firstStart + d1 * s;
  }

  private static Vector3d DirectionTowards(Point3d inner, Point3d outer, Point3d corner, Point3d pick)
  {
    var direction = (outer - inner).GetNormal();
    var toPick = pick - corner;
    return toPick.DotProduct(direction) >= 0 ? direction : direction.Negate();
  }

  private static double AngleBetween(Vector3d a, Vector3d b)
  {
    var dot = Math.Max(-1d, Math.Min(1d, a.DotProduct(b)));
    return Math.Acos(dot);
  }

  private static Dictionary<string, object?> TrimPolyline(Polyline polyline, IReadOnlyList<Entity> boundaries, Point3d pick, Transaction transaction, Database database)
  {
    if (polyline.Closed)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Closed polylines are not supported by trim; use an open polyline or explode it first.");
    }

    var count = polyline.NumberOfVertices;
    if (count < 2)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polyline must have at least two vertices.");
    }

    var originalHandle = polyline.Handle.ToString();
    var points = new List<Point2d>(count);
    for (var index = 0; index < count; index++)
    {
      if (Math.Abs(polyline.GetBulgeAt(index)) > Eps)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polylines with arc segments are not supported by trim in this version.");
      }

      points.Add(polyline.GetPoint2dAt(index));
    }

    var pickSegment = 0;
    var pickParameter = 0d;
    var bestDistance = double.MaxValue;
    for (var index = 0; index < count - 1; index++)
    {
      var (parameter, distanceSquared) = ProjectOnSegment(points[index], points[index + 1], pick);
      if (distanceSquared < bestDistance)
      {
        bestDistance = distanceSquared;
        pickSegment = index;
        pickParameter = parameter;
      }
    }

    var pickPosition = pickSegment + pickParameter;
    var cuts = new List<double>();
    for (var index = 0; index < count - 1; index++)
    {
      using var segment = new Line(ToPoint3d(points[index]), ToPoint3d(points[index + 1]));
      foreach (var boundary in boundaries)
      {
        var intersections = new Point3dCollection();
        segment.IntersectWith(boundary, Intersect.OnBothOperands, intersections, IntPtr.Zero, IntPtr.Zero);
        foreach (Point3d point in intersections)
        {
          var (parameter, _) = ProjectOnSegment(points[index], points[index + 1], point);
          if (parameter > Eps && parameter < 1d - Eps)
          {
            cuts.Add(index + parameter);
          }
        }
      }
    }

    cuts.Sort();
    var lastPosition = (double)(count - 1);
    var lower = cuts.Where(value => value < pickPosition - Eps).DefaultIfEmpty(0d).Max();
    var upper = cuts.Where(value => value > pickPosition + Eps).DefaultIfEmpty(lastPosition).Min();
    if (lower <= Eps && upper >= lastPosition - Eps)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polyline does not cross any boundary around the pick point.");
    }

    var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
    var created = new List<string>();
    var ranges = new List<(double From, double To)>();
    if (lower > Eps)
    {
      ranges.Add((0d, lower));
    }

    if (upper < lastPosition - Eps)
    {
      ranges.Add((upper, lastPosition));
    }

    foreach (var range in ranges)
    {
      var rangePoints = CollectRange(points, range.From, range.To);
      if (rangePoints.Count < 2)
      {
        continue;
      }

      using var result = new Polyline();
      for (var index = 0; index < rangePoints.Count; index++)
      {
        result.AddVertexAt(index, rangePoints[index], 0d, 0d, 0d);
      }

      result.LayerId = polyline.LayerId;
      result.ColorIndex = polyline.ColorIndex;
      modelSpace.AppendEntity(result);
      transaction.AddNewlyCreatedDBObject(result, true);
      created.Add(result.Handle.ToString());
    }

    polyline.Erase();

    return new Dictionary<string, object?>
    {
      ["handle"] = created.FirstOrDefault(),
      ["action"] = "polyline-trimmed",
      ["createdHandles"] = created,
      ["removedHandle"] = originalHandle,
    };
  }

  private static Dictionary<string, object?> ExtendPolyline(Polyline polyline, IReadOnlyList<Entity> boundaries, Point3d pick)
  {
    if (polyline.Closed)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Closed polylines are not supported by extend.");
    }

    var count = polyline.NumberOfVertices;
    if (count < 2)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polyline must have at least two vertices.");
    }

    var first = ToPoint3d(polyline.GetPoint2dAt(0));
    var last = ToPoint3d(polyline.GetPoint2dAt(count - 1));
    var extendEnd = (pick - last).Length <= (pick - first).Length;
    var vertexIndex = extendEnd ? count - 1 : 0;
    var outer = extendEnd ? last : first;
    var inner = extendEnd ? ToPoint3d(polyline.GetPoint2dAt(count - 2)) : ToPoint3d(polyline.GetPoint2dAt(1));
    RequireStraightSegment(polyline, extendEnd ? count - 2 : 0);

    var direction = (outer - inner).GetNormal();
    var candidates = new List<Point3d>();
    using var probe = new Line(outer, outer + direction * ExtendLength);
    foreach (var boundary in boundaries)
    {
      var intersections = new Point3dCollection();
      probe.IntersectWith(boundary, Intersect.OnBothOperands, intersections, IntPtr.Zero, IntPtr.Zero);
      foreach (Point3d point in intersections)
      {
        if ((point - outer).DotProduct(direction) > Eps)
        {
          candidates.Add(point);
        }
      }
    }

    if (candidates.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "No boundary found in the extension direction.");
    }

    var nearest = candidates.OrderBy(point => (point - outer).Length).First();
    polyline.SetPointAt(vertexIndex, new Point2d(nearest.X, nearest.Y));

    return new Dictionary<string, object?>
    {
      ["handle"] = polyline.Handle.ToString(),
      ["action"] = extendEnd ? "polyline-extended-end" : "polyline-extended-start",
      ["vertices"] = polyline.NumberOfVertices,
    };
  }

  private static List<Point2d> CollectRange(List<Point2d> points, double fromPosition, double toPosition)
  {
    var result = new List<Point2d> { PointAtPosition(points, fromPosition) };
    for (var index = (int)Math.Floor(fromPosition) + 1; index <= (int)Math.Ceiling(toPosition) - 1; index++)
    {
      if (index > 0 && index < points.Count)
      {
        result.Add(points[index]);
      }
    }

    result.Add(PointAtPosition(points, toPosition));

    var cleaned = new List<Point2d> { result[0] };
    for (var index = 1; index < result.Count; index++)
    {
      if ((result[index] - cleaned[cleaned.Count - 1]).Length > Eps)
      {
        cleaned.Add(result[index]);
      }
    }

    return cleaned;
  }

  private static Point2d PointAtPosition(List<Point2d> points, double position)
  {
    var index = (int)Math.Floor(position + 1e-9);
    if (index >= points.Count - 1)
    {
      return points[points.Count - 1];
    }

    var fraction = position - index;
    var start = points[index];
    var end = points[index + 1];
    return new Point2d(start.X + (end.X - start.X) * fraction, start.Y + (end.Y - start.Y) * fraction);
  }

  private static (double Parameter, double DistanceSquared) ProjectOnSegment(Point2d start, Point2d end, Point3d pick)
  {
    var dx = end.X - start.X;
    var dy = end.Y - start.Y;
    var lengthSquared = dx * dx + dy * dy;
    if (lengthSquared < Eps)
    {
      return (0d, (pick.X - start.X) * (pick.X - start.X) + (pick.Y - start.Y) * (pick.Y - start.Y));
    }

    var parameter = ((pick.X - start.X) * dx + (pick.Y - start.Y) * dy) / lengthSquared;
    var clamped = Math.Max(0d, Math.Min(1d, parameter));
    var projectedX = start.X + dx * clamped;
    var projectedY = start.Y + dy * clamped;
    return (clamped, (pick.X - projectedX) * (pick.X - projectedX) + (pick.Y - projectedY) * (pick.Y - projectedY));
  }

  private static double NormalizeAngle(double angle)
  {
    while (angle < 0)
    {
      angle += 2 * Math.PI;
    }

    while (angle >= 2 * Math.PI)
    {
      angle -= 2 * Math.PI;
    }

    return angle;
  }

  private static double Distance(Point2d a, Point2d b)
    => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

  private static List<List<Segment>> BuildChains(List<Segment> segments, double tolerance)
  {
    var remaining = new List<Segment>(segments);
    var chains = new List<List<Segment>>();
    while (remaining.Count > 0)
    {
      var chain = new List<Segment> { remaining[0] };
      remaining.RemoveAt(0);
      var extended = true;
      while (extended)
      {
        extended = false;
        var tailPoint = chain[chain.Count - 1].End;
        for (var i = 0; i < remaining.Count; i++)
        {
          var candidate = remaining[i];
          if (Distance(tailPoint, candidate.Start) <= tolerance)
          {
            chain.Add(candidate);
            remaining.RemoveAt(i);
            extended = true;
            break;
          }

          if (Distance(tailPoint, candidate.End) <= tolerance)
          {
            chain.Add(candidate.Reverse());
            remaining.RemoveAt(i);
            extended = true;
            break;
          }
        }
      }

      chains.Add(chain);
    }

    return chains;
  }

  private static void AppendClone(Entity clone, BlockTableRecord modelSpace, Transaction transaction, Database database, string? layerName, string sourceLayer)
  {
    clone.LayerId = string.IsNullOrWhiteSpace(layerName)
      ? LookupUtils.GetLayerId(database, transaction, sourceLayer)
      : LookupUtils.GetLayerId(database, transaction, layerName);
    modelSpace.AppendEntity(clone);
    transaction.AddNewlyCreatedDBObject(clone, true);
  }

  private static List<string> ReadHandles(JsonObject? parameters, string name, bool required)
  {
    var node = PluginRuntime.GetParameter(parameters, name) as JsonArray;
    var handles = node?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();

    if (required && handles.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'{name}' must contain at least one handle.");
    }

    return handles;
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }

  private readonly record struct Segment(Point2d Start, Point2d End, double Bulge)
  {
    public Segment Reverse() => new(End, Start, -Bulge);
  }
}
