using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class BuildCommands
{
  public static Task<object?> WallAsync(JsonObject? parameters)
  {
    var points = ReadPoints(parameters, "points", 2);
    var thickness = PluginRuntime.GetRequiredDouble(parameters, "thickness");
    var closed = PluginRuntime.GetOptionalBool(parameters, "closed") ?? false;
    var outline = PluginRuntime.GetOptionalBool(parameters, "outline") ?? false;
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");

    if (thickness <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'thickness' must be positive.");
    }

    if (closed && points.Count < 3)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "A closed wall needs at least three points.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var layerId = LookupUtils.GetLayerId(database, transaction, layer);

      using var wall = new Polyline { Closed = closed, ConstantWidth = thickness, LayerId = layerId };
      for (var index = 0; index < points.Count; index++)
      {
        wall.AddVertexAt(index, points[index], 0d, 0d, 0d);
      }

      modelSpace.AppendEntity(wall);
      transaction.AddNewlyCreatedDBObject(wall, true);
      var handles = new List<string> { wall.Handle.ToString() };

      if (outline)
      {
        var half = thickness / 2d;
        var outer = BuildOffset(points, closed, half);
        var inner = BuildOffset(points, closed, -half);
        foreach (var side in new[] { outer, inner })
        {
          using var edge = new Polyline { Closed = closed, LayerId = layerId };
          for (var index = 0; index < side.Count; index++)
          {
            edge.AddVertexAt(index, side[index], 0d, 0d, 0d);
          }

          modelSpace.AppendEntity(edge);
          transaction.AddNewlyCreatedDBObject(edge, true);
          handles.Add(edge.Handle.ToString());
        }
      }

      return new Dictionary<string, object?>
      {
        ["handles"] = handles,
        ["thickness"] = thickness,
        ["closed"] = closed,
        ["outline"] = outline,
      };
    });
  }

  public static Task<object?> OpeningAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var angleDeg = PluginRuntime.GetOptionalDouble(parameters, "angleDeg") ?? 0d;
    var width = PluginRuntime.GetRequiredDouble(parameters, "width");
    var thickness = PluginRuntime.GetRequiredDouble(parameters, "thickness");
    var kind = (PluginRuntime.GetOptionalString(parameters, "type") ?? "window").Trim().ToLowerInvariant();
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");

    if (width <= 0 || thickness <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'width' and 'thickness' must be positive.");
    }

    if (kind is not ("window" or "door" or "gap"))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'type' must be window, door or gap.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var layerId = LookupUtils.GetLayerId(database, transaction, layer);

      var radians = angleDeg * Math.PI / 180d;
      var direction = new Vector2d(Math.Cos(radians), Math.Sin(radians));
      var normal = new Vector2d(-direction.Y, direction.X);
      var center = new Point2d(x, y);
      var halfWidth = width / 2d;
      var halfThickness = thickness / 2d;

      var handles = new List<string>();
      void AddLine(Point2d start, Point2d end)
      {
        using var line = new Line(new Point3d(start.X, start.Y, 0d), new Point3d(end.X, end.Y, 0d)) { LayerId = layerId };
        modelSpace.AppendEntity(line);
        transaction.AddNewlyCreatedDBObject(line, true);
        handles.Add(line.Handle.ToString());
      }

      AddLine(center - direction * halfWidth + normal * halfThickness, center - direction * halfWidth - normal * halfThickness);
      AddLine(center + direction * halfWidth + normal * halfThickness, center + direction * halfWidth - normal * halfThickness);

      if (kind == "window")
      {
        AddLine(center - direction * halfWidth + normal * halfThickness, center + direction * halfWidth + normal * halfThickness);
        AddLine(center - direction * halfWidth - normal * halfThickness, center + direction * halfWidth - normal * halfThickness);
        AddLine(center - direction * halfWidth, center + direction * halfWidth);
      }
      else if (kind == "door")
      {
        var hinge = center - direction * halfWidth + normal * halfThickness;
        var leafEnd = hinge + normal * width;
        AddLine(hinge, leafEnd);
        using var arc = new Arc(new Point3d(hinge.X, hinge.Y, 0d), width, radians, radians + Math.PI / 2d) { LayerId = layerId };
        modelSpace.AppendEntity(arc);
        transaction.AddNewlyCreatedDBObject(arc, true);
        handles.Add(arc.Handle.ToString());
      }

      return new Dictionary<string, object?>
      {
        ["handles"] = handles,
        ["type"] = kind,
        ["width"] = width,
        ["thickness"] = thickness,
      };
    });
  }

  public static Task<object?> RoomAsync(JsonObject? parameters)
  {
    var x1 = PluginRuntime.GetRequiredDouble(parameters, "x1");
    var y1 = PluginRuntime.GetRequiredDouble(parameters, "y1");
    var x2 = PluginRuntime.GetRequiredDouble(parameters, "x2");
    var y2 = PluginRuntime.GetRequiredDouble(parameters, "y2");
    var name = PluginRuntime.GetOptionalString(parameters, "name");
    var label = PluginRuntime.GetOptionalBool(parameters, "label") ?? true;
    var textHeight = PluginRuntime.GetOptionalDouble(parameters, "textHeight") ?? 0.2;
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");

    if (Math.Abs(x2 - x1) < 1e-9 || Math.Abs(y2 - y1) < 1e-9)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Room corners must not be degenerate.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var layerId = LookupUtils.GetLayerId(database, transaction, layer);

      using var outline = new Polyline { Closed = true, LayerId = layerId };
      outline.AddVertexAt(0, new Point2d(x1, y1), 0d, 0d, 0d);
      outline.AddVertexAt(1, new Point2d(x2, y1), 0d, 0d, 0d);
      outline.AddVertexAt(2, new Point2d(x2, y2), 0d, 0d, 0d);
      outline.AddVertexAt(3, new Point2d(x1, y2), 0d, 0d, 0d);
      modelSpace.AppendEntity(outline);
      transaction.AddNewlyCreatedDBObject(outline, true);
      var handles = new List<string> { outline.Handle.ToString() };

      var area = Math.Abs((x2 - x1) * (y2 - y1));
      if (label)
      {
        var text = string.IsNullOrWhiteSpace(name)
          ? $"{area.ToString("0.00", CultureInfo.InvariantCulture)} m2"
          : $"{name}  {area.ToString("0.00", CultureInfo.InvariantCulture)} m2";
        using var labelText = CreateText(
          modelSpace,
          transaction,
          new Point2d((x1 + x2) / 2d, (y1 + y2) / 2d),
          text,
          textHeight,
          layerId);
        handles.Add(labelText.Handle.ToString());
      }

      return new Dictionary<string, object?>
      {
        ["handles"] = handles,
        ["area"] = area,
        ["width"] = Math.Abs(x2 - x1),
        ["height"] = Math.Abs(y2 - y1),
      };
    });
  }

  public static Task<object?> AxesGridAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var width = PluginRuntime.GetRequiredDouble(parameters, "width");
    var height = PluginRuntime.GetRequiredDouble(parameters, "height");
    var xCount = PluginRuntime.GetOptionalInt(parameters, "xCount") ?? 3;
    var xSpacing = PluginRuntime.GetRequiredDouble(parameters, "xSpacing");
    var yCount = PluginRuntime.GetOptionalInt(parameters, "yCount") ?? 3;
    var ySpacing = PluginRuntime.GetRequiredDouble(parameters, "ySpacing");
    var markRadius = PluginRuntime.GetOptionalDouble(parameters, "markRadius") ?? 0.5;
    var textHeight = PluginRuntime.GetOptionalDouble(parameters, "textHeight") ?? 0.35;
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");

    if (xCount < 1 || yCount < 1 || xCount > 50 || yCount > 50)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'xCount' and 'yCount' must be 1..50.");
    }

    if (width <= 0 || height <= 0 || xSpacing <= 0 || ySpacing <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'width', 'height', 'xSpacing' and 'ySpacing' must be positive.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var layerId = LookupUtils.GetLayerId(database, transaction, layer);
      var handles = new List<string>();

      void AddLine(Point2d start, Point2d end)
      {
        using var line = new Line(new Point3d(start.X, start.Y, 0d), new Point3d(end.X, end.Y, 0d)) { LayerId = layerId };
        modelSpace.AppendEntity(line);
        transaction.AddNewlyCreatedDBObject(line, true);
        handles.Add(line.Handle.ToString());
      }

      void AddCircle(Point2d center, string mark)
      {
        using var circle = new Circle(new Point3d(center.X, center.Y, 0d), Vector3d.ZAxis, markRadius) { LayerId = layerId };
        modelSpace.AppendEntity(circle);
        transaction.AddNewlyCreatedDBObject(circle, true);
        handles.Add(circle.Handle.ToString());

        using var text = CreateText(modelSpace, transaction, center, mark, textHeight, layerId);
        handles.Add(text.Handle.ToString());
      }

      for (var index = 0; index < xCount; index++)
      {
        var axisX = x + index * xSpacing;
        AddLine(new Point2d(axisX, y), new Point2d(axisX, y + height));
        AddCircle(new Point2d(axisX, y + height + markRadius * 2d), AxisLetter(index));
      }

      for (var index = 0; index < yCount; index++)
      {
        var axisY = y + index * ySpacing;
        AddLine(new Point2d(x, axisY), new Point2d(x + width, axisY));
        AddCircle(new Point2d(x - markRadius * 2d, axisY), (index + 1).ToString(CultureInfo.InvariantCulture));
      }

      return new Dictionary<string, object?>
      {
        ["handles"] = handles,
        ["xCount"] = xCount,
        ["yCount"] = yCount,
      };
    });
  }

  public static Task<object?> DimensionChainAsync(JsonObject? parameters)
  {
    var points = ReadPoints(parameters, "points", 2);
    var offset = PluginRuntime.GetRequiredDouble(parameters, "offset");
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var layerId = LookupUtils.GetLayerId(database, transaction, layer);
      var styleId = database.Dimstyle;
      var handles = new List<string>();

      for (var index = 0; index < points.Count - 1; index++)
      {
        var start = points[index];
        var end = points[index + 1];
        var delta = end - start;
        var length = delta.Length;
        if (length < 1e-9)
        {
          continue;
        }

        var normal = new Vector2d(-delta.Y / length, delta.X / length);
        var midpoint = new Point2d((start.X + end.X) / 2d, (start.Y + end.Y) / 2d);
        var dimensionPoint = midpoint + normal * offset;

        using var dimension = new AlignedDimension(
          new Point3d(start.X, start.Y, 0d),
          new Point3d(end.X, end.Y, 0d),
          new Point3d(dimensionPoint.X, dimensionPoint.Y, 0d),
          string.Empty,
          styleId)
        {
          LayerId = layerId,
        };

        modelSpace.AppendEntity(dimension);
        transaction.AddNewlyCreatedDBObject(dimension, true);
        handles.Add(dimension.Handle.ToString());
      }

      return new Dictionary<string, object?>
      {
        ["handles"] = handles,
        ["count"] = handles.Count,
        ["totalLength"] = TotalLength(points),
      };
    });
  }

  public static Task<object?> StairAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var angleDeg = PluginRuntime.GetOptionalDouble(parameters, "angleDeg") ?? 0d;
    var steps = PluginRuntime.GetRequiredInt(parameters, "steps");
    var tread = PluginRuntime.GetRequiredDouble(parameters, "tread");
    var width = PluginRuntime.GetRequiredDouble(parameters, "width");
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");

    if (steps < 2 || steps > 100 || tread <= 0 || width <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'steps' must be 2..100 and 'tread'/'width' positive.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var layerId = LookupUtils.GetLayerId(database, transaction, layer);
      var handles = new List<string>();

      var radians = angleDeg * Math.PI / 180d;
      var run = new Vector2d(Math.Cos(radians), Math.Sin(radians));
      var side = new Vector2d(-run.Y, run.X);
      var origin = new Point2d(x, y);

      void AddLine(Point2d start, Point2d end)
      {
        using var line = new Line(new Point3d(start.X, start.Y, 0d), new Point3d(end.X, end.Y, 0d)) { LayerId = layerId };
        modelSpace.AppendEntity(line);
        transaction.AddNewlyCreatedDBObject(line, true);
        handles.Add(line.Handle.ToString());
      }

      var length = steps * tread;
      AddLine(origin, origin + run * length);
      AddLine(origin + side * width, origin + side * width + run * length);

      for (var index = 1; index < steps; index++)
      {
        var start = origin + run * (index * tread);
        AddLine(start, start + side * width);
      }

      var arrowStart = origin + side * (width / 2d) + run * (tread * 0.5);
      var arrowEnd = origin + side * (width / 2d) + run * (length - tread * 0.5);
      AddLine(arrowStart, arrowEnd);
      var head = tread * 0.6;
      AddLine(arrowEnd, arrowEnd - run * head + side * (head / 2d));
      AddLine(arrowEnd, arrowEnd - run * head - side * (head / 2d));

      return new Dictionary<string, object?>
      {
        ["handles"] = handles,
        ["steps"] = steps,
        ["runLength"] = length,
        ["width"] = width,
      };
    });
  }

  public static Task<object?> FrameAsync(JsonObject? parameters)
  {
    var format = (PluginRuntime.GetOptionalString(parameters, "format") ?? "A3").Trim().ToUpperInvariant();
    var orientation = (PluginRuntime.GetOptionalString(parameters, "orientation") ?? "landscape").Trim().ToLowerInvariant();
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var unit = (PluginRuntime.GetOptionalString(parameters, "unit") ?? "mm").Trim().ToLowerInvariant();
    var project = PluginRuntime.GetOptionalString(parameters, "project");
    var title = PluginRuntime.GetOptionalString(parameters, "title");
    var sheetNumber = PluginRuntime.GetOptionalString(parameters, "sheetNumber") ?? "1";
    var scale = PluginRuntime.GetOptionalString(parameters, "scale") ?? "1:100";
    var layer = PluginRuntime.GetOptionalString(parameters, "layer");

    var sizes = new Dictionary<string, (double Short, double Long)>(StringComparer.OrdinalIgnoreCase)
    {
      ["A4"] = (210d, 297d),
      ["A3"] = (297d, 420d),
      ["A2"] = (420d, 594d),
      ["A1"] = (594d, 841d),
    };

    if (!sizes.TryGetValue(format, out var size))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'format' must be A4, A3, A2 or A1.");
    }

    if (orientation is not ("landscape" or "portrait"))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'orientation' must be landscape or portrait.");
    }

    if (unit is not ("mm" or "drawing"))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'unit' must be mm or drawing.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var factor = unit == "drawing" ? 1d : MmFactor(database);
      double M(double millimeters) => millimeters * factor;

      var width = M(orientation == "landscape" ? size.Long : size.Short);
      var height = M(orientation == "landscape" ? size.Short : size.Long);

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var layerId = LookupUtils.GetLayerId(database, transaction, layer);
      var handles = new List<string>();

      void AddLine(double x1, double y1, double x2, double y2)
      {
        using var line = new Line(new Point3d(x1, y1, 0d), new Point3d(x2, y2, 0d)) { LayerId = layerId };
        modelSpace.AppendEntity(line);
        transaction.AddNewlyCreatedDBObject(line, true);
        handles.Add(line.Handle.ToString());
      }

      void AddRect(double left, double bottom, double right, double top)
      {
        AddLine(left, bottom, right, bottom);
        AddLine(right, bottom, right, top);
        AddLine(right, top, left, top);
        AddLine(left, top, left, bottom);
      }

      AddRect(x, y, x + width, y + height);
      AddRect(x + M(20), y + M(5), x + width - M(5), y + height - M(5));

      var stampLeft = x + width - M(5) - M(185);
      var stampBottom = y + M(5);
      var stampRight = x + width - M(5);
      var stampTop = stampBottom + M(55);
      AddRect(stampLeft, stampBottom, stampRight, stampTop);
      AddLine(stampLeft, stampBottom + M(20), stampRight, stampBottom + M(20));
      AddLine(stampLeft, stampBottom + M(35), stampRight, stampBottom + M(35));
      AddLine(stampLeft + M(65), stampBottom, stampLeft + M(65), stampBottom + M(20));

      void AddText(double centerX, double centerY, string? value, double heightMm)
      {
        if (string.IsNullOrWhiteSpace(value))
        {
          return;
        }

        using var text = CreateText(modelSpace, transaction, new Point2d(centerX, centerY), value!, M(heightMm), layerId);
        handles.Add(text.Handle.ToString());
      }

      var stampCenter = (stampLeft + stampRight) / 2d;
      AddText(stampCenter, stampTop - M(10), project, 4d);
      AddText(stampCenter, stampTop - M(27), title, 3.5d);
      AddText((stampLeft + stampLeft + M(65)) / 2d, stampBottom + M(10), $"Лист {sheetNumber}", 3d);
      AddText((stampLeft + M(65) + stampRight) / 2d, stampBottom + M(10), $"Масштаб {scale}", 3d);

      return new Dictionary<string, object?>
      {
        ["handles"] = handles,
        ["format"] = format,
        ["orientation"] = orientation,
        ["width"] = width,
        ["height"] = height,
        ["unitFactor"] = factor,
      };
    });
  }

  private static double MmFactor(Database database)
  {
    var units = CivilObjectUtils.LinearUnits(database);
    return units switch
    {
      "meters" => 0.001d,
      "feet" => 1d / 304.8d,
      _ => 1d,
    };
  }

  private static List<Point2d> ReadPoints(JsonObject? parameters, string name, int minimum)
  {
    var node = PluginRuntime.GetParameter(parameters, name) as JsonArray
      ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'{name}' must be an array of [x, y] pairs.");
    var points = new List<Point2d>();
    foreach (var item in node)
    {
      if (item is not JsonArray pair || pair.Count < 2)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Each '{name}' entry must be [x, y].");
      }

      points.Add(new Point2d(pair[0]!.GetValue<double>(), pair[1]!.GetValue<double>()));
    }

    if (points.Count < minimum)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'{name}' needs at least {minimum} points.");
    }

    return points;
  }

  private static List<Point2d> BuildOffset(List<Point2d> points, bool closed, double distance)
  {
    var result = new List<Point2d>();
    var count = points.Count;
    var segments = new List<(Vector2d Direction, Vector2d Normal)>();
    var segmentCount = closed ? count : count - 1;

    for (var index = 0; index < segmentCount; index++)
    {
      var start = points[index];
      var end = points[(index + 1) % count];
      var delta = end - start;
      var length = delta.Length;
      if (length < 1e-9)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Wall points must not repeat.");
      }

      var direction = delta / length;
      segments.Add((direction, new Vector2d(-direction.Y, direction.X)));
    }

    for (var index = 0; index < count; index++)
    {
      var previous = closed ? segments[(index - 1 + segments.Count) % segments.Count] : (index > 0 ? segments[index - 1] : segments[0]);
      var next = closed ? segments[index % segments.Count] : segments[Math.Min(index, segments.Count - 1)];
      var hasPrevious = closed || index > 0;
      var hasNext = closed || index < segments.Count;

      if (!hasPrevious)
      {
        result.Add(points[index] + next.Normal * distance);
        continue;
      }

      if (!hasNext)
      {
        result.Add(points[index] + previous.Normal * distance);
        continue;
      }

      var bisector = previous.Normal + next.Normal;
      var bisectorLength = bisector.Length;
      if (bisectorLength < 1e-6)
      {
        result.Add(points[index] + next.Normal * distance);
        continue;
      }

      bisector /= bisectorLength;
      var projection = bisector.DotProduct(next.Normal);
      var scale = Math.Abs(projection) < 0.2 ? distance : distance / projection;
      result.Add(points[index] + bisector * scale);
    }

    return result;
  }

  private static DBText CreateText(
    BlockTableRecord modelSpace,
    Transaction transaction,
    Point2d position,
    string value,
    double height,
    ObjectId layerId)
  {
    var text = new DBText
    {
      Position = new Point3d(position.X, position.Y, 0d),
      AlignmentPoint = new Point3d(position.X, position.Y, 0d),
      Height = height,
      TextString = value,
      HorizontalMode = TextHorizontalMode.TextCenter,
      VerticalMode = TextVerticalMode.TextVerticalMid,
      LayerId = layerId,
    };

    modelSpace.AppendEntity(text);
    transaction.AddNewlyCreatedDBObject(text, true);
    return text;
  }

  private static string AxisLetter(int index)
  {
    var letter = (char)('A' + index % 26);
    var suffix = index >= 26 ? (index / 26).ToString(CultureInfo.InvariantCulture) : string.Empty;
    return suffix + letter;
  }

  private static double TotalLength(List<Point2d> points)
  {
    var total = 0d;
    for (var index = 0; index < points.Count - 1; index++)
    {
      total += (points[index + 1] - points[index]).Length;
    }

    return total;
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
