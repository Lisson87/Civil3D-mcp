using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class AnnotationCommands
{
  public static Task<object?> ListDimensionStylesAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<DimStyleTable>(transaction, database.DimStyleTableId, OpenMode.ForRead);
      var styles = new List<Dictionary<string, object?>>();
      foreach (ObjectId id in table)
      {
        var record = CivilObjectUtils.GetRequiredObject<DimStyleTableRecord>(transaction, id, OpenMode.ForRead);
        styles.Add(new Dictionary<string, object?>
        {
          ["name"] = record.Name,
          ["handle"] = record.Handle.ToString(),
          ["textHeight"] = record.Dimtxt,
          ["arrowSize"] = record.Dimasz,
          ["scale"] = record.Dimscale,
          ["decimals"] = record.Dimdec,
          ["linearFactor"] = record.Dimlfac,
          ["textAboveDimLine"] = record.Dimtad,
          ["isCurrent"] = id == database.Dimstyle,
        });
      }

      return new Dictionary<string, object?>
      {
        ["styleCount"] = styles.Count,
        ["currentStyleHandle"] = database.Dimstyle != ObjectId.Null
          ? ((DimStyleTableRecord)transaction.GetObject(database.Dimstyle, OpenMode.ForRead)).Name
          : null,
        ["styles"] = styles,
      };
    });
  }

  public static Task<object?> CreateDimensionStyleAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<DimStyleTable>(transaction, database.DimStyleTableId, OpenMode.ForWrite);
      if (table.Has(name))
      {
        if (!overwrite)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Dimension style '{name}' already exists. Pass overwrite:true to update it.");
        }

        var existing = CivilObjectUtils.GetRequiredObject<DimStyleTableRecord>(transaction, table[name], OpenMode.ForWrite);
        ApplyStyle(existing, parameters);
        return DescribeStyle(existing, database);
      }

      using var record = new DimStyleTableRecord { Name = name };
      ApplyStyle(record, parameters);
      table.Add(record);
      transaction.AddNewlyCreatedDBObject(record, true);
      return DescribeStyle(record, database);
    });
  }

  public static Task<object?> UpdateDimensionStyleAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<DimStyleTable>(transaction, database.DimStyleTableId, OpenMode.ForRead);
      if (!table.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Dimension style '{name}' was not found. Use create_dimension_style first.");
      }

      var record = CivilObjectUtils.GetRequiredObject<DimStyleTableRecord>(transaction, table[name], OpenMode.ForWrite);
      ApplyStyle(record, parameters);
      return DescribeStyle(record, database);
    });
  }

  public static Task<object?> SetCurrentDimensionStyleAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<DimStyleTable>(transaction, database.DimStyleTableId, OpenMode.ForRead);
      if (!table.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Dimension style '{name}' was not found.");
      }

      database.Dimstyle = table[name];
      return new Dictionary<string, object?> { ["currentStyle"] = name, ["handle"] = table[name].Handle.ToString() };
    });
  }

  public static Task<object?> CreateLinearDimensionAsync(JsonObject? parameters)
  {
    var x1 = PluginRuntime.GetRequiredDouble(parameters, "p1X");
    var y1 = PluginRuntime.GetRequiredDouble(parameters, "p1Y");
    var x2 = PluginRuntime.GetRequiredDouble(parameters, "p2X");
    var y2 = PluginRuntime.GetRequiredDouble(parameters, "p2Y");
    var dimX = PluginRuntime.GetRequiredDouble(parameters, "dimX");
    var dimY = PluginRuntime.GetRequiredDouble(parameters, "dimY");
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg");
    var text = PluginRuntime.GetOptionalString(parameters, "text");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var p1 = new Point3d(x1, y1, 0d);
      var p2 = new Point3d(x2, y2, 0d);
      var rotation = rotationDeg.HasValue
        ? rotationDeg.Value * Math.PI / 180.0
        : Math.Atan2(y2 - y1, x2 - x1);

      using var dimension = new RotatedDimension(rotation, p1, p2, new Point3d(dimX, dimY, 0d), text ?? "<>", ResolveStyleId(database, transaction, styleName));
      ApplyLayer(dimension, database, transaction, layerName);
      return Append(dimension, database, transaction, "LinearDimension");
    });
  }

  public static Task<object?> CreateAngularDimensionAsync(JsonObject? parameters)
  {
    var mode = (PluginRuntime.GetOptionalString(parameters, "mode") ?? "point3").Trim().ToLowerInvariant();
    var arcX = PluginRuntime.GetRequiredDouble(parameters, "arcX");
    var arcY = PluginRuntime.GetRequiredDouble(parameters, "arcY");
    var text = PluginRuntime.GetOptionalString(parameters, "text");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var arcPoint = new Point3d(arcX, arcY, 0d);

    if (mode == "point3")
    {
      var centerX = PluginRuntime.GetRequiredDouble(parameters, "centerX");
      var centerY = PluginRuntime.GetRequiredDouble(parameters, "centerY");
      var p1X = PluginRuntime.GetRequiredDouble(parameters, "p1X");
      var p1Y = PluginRuntime.GetRequiredDouble(parameters, "p1Y");
      var p2X = PluginRuntime.GetRequiredDouble(parameters, "p2X");
      var p2Y = PluginRuntime.GetRequiredDouble(parameters, "p2Y");

      return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
      {
        using var dimension = new Point3AngularDimension(
          new Point3d(centerX, centerY, 0d),
          new Point3d(p1X, p1Y, 0d),
          new Point3d(p2X, p2Y, 0d),
          arcPoint,
          text ?? "<>",
          ResolveStyleId(database, transaction, styleName));
        ApplyLayer(dimension, database, transaction, layerName);
        return Append(dimension, database, transaction, "AngularDimension");
      });
    }

    if (mode == "lines")
    {
      var l1x1 = PluginRuntime.GetRequiredDouble(parameters, "l1x1");
      var l1y1 = PluginRuntime.GetRequiredDouble(parameters, "l1y1");
      var l1x2 = PluginRuntime.GetRequiredDouble(parameters, "l1x2");
      var l1y2 = PluginRuntime.GetRequiredDouble(parameters, "l1y2");
      var l2x1 = PluginRuntime.GetRequiredDouble(parameters, "l2x1");
      var l2y1 = PluginRuntime.GetRequiredDouble(parameters, "l2y1");
      var l2x2 = PluginRuntime.GetRequiredDouble(parameters, "l2x2");
      var l2y2 = PluginRuntime.GetRequiredDouble(parameters, "l2y2");

      return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
      {
        using var dimension = new LineAngularDimension2(
          new Point3d(l1x1, l1y1, 0d),
          new Point3d(l1x2, l1y2, 0d),
          new Point3d(l2x1, l2y1, 0d),
          new Point3d(l2x2, l2y2, 0d),
          arcPoint,
          text ?? "<>",
          ResolveStyleId(database, transaction, styleName));
        ApplyLayer(dimension, database, transaction, layerName);
        return Append(dimension, database, transaction, "AngularDimension");
      });
    }

    throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Unknown angular mode '{mode}'. Use point3 or lines.");
  }

  public static Task<object?> CreateDiameterDimensionAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var chordAngleDeg = PluginRuntime.GetOptionalDouble(parameters, "chordAngleDeg") ?? 45d;
    var leaderLength = PluginRuntime.GetOptionalDouble(parameters, "leaderLength") ?? 0d;
    var text = PluginRuntime.GetOptionalString(parameters, "text");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var entity = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForRead, false) as Entity;
      Point3d center;
      double radius;
      switch (entity)
      {
        case Circle circle:
          center = circle.Center;
          radius = circle.Radius;
          break;
        case Arc arc:
          center = arc.Center;
          radius = arc.Radius;
          break;
        default:
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' must reference a CIRCLE or ARC.");
      }

      var angle = chordAngleDeg * Math.PI / 180.0;
      var direction = new Vector3d(Math.Cos(angle), Math.Sin(angle), 0d);
      var chordPoint = center + direction * radius;
      var farPoint = center - direction * radius;

      using var dimension = new DiametricDimension(chordPoint, farPoint, leaderLength, text ?? "<>", ResolveStyleId(database, transaction, styleName));
      ApplyLayer(dimension, database, transaction, layerName);
      return Append(dimension, database, transaction, "DiameterDimension");
    });
  }

  public static Task<object?> CreateMLeaderAsync(JsonObject? parameters)
  {
    var content = PluginRuntime.GetRequiredString(parameters, "text");
    var arrowX = PluginRuntime.GetRequiredDouble(parameters, "arrowX");
    var arrowY = PluginRuntime.GetRequiredDouble(parameters, "arrowY");
    var textX = PluginRuntime.GetRequiredDouble(parameters, "textX");
    var textY = PluginRuntime.GetRequiredDouble(parameters, "textY");
    var height = PluginRuntime.GetOptionalDouble(parameters, "textHeight") ?? 2.5d;
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      using var leader = new MLeader();
      leader.ContentType = ContentType.MTextContent;
      leader.TextHeight = height;

      var mtext = new MText { Contents = content, TextHeight = height };
      leader.MText = mtext;
      leader.AddLeader();
      leader.AddLeaderLine(new Point3d(arrowX, arrowY, 0d));
      leader.TextLocation = new Point3d(textX, textY, 0d);

      var styleId = ResolveMLeaderStyleId(database, transaction, styleName);
      if (!styleId.IsNull)
      {
        leader.MLeaderStyle = styleId;
      }

      ApplyLayer(leader, database, transaction, layerName);
      modelSpace.AppendEntity(leader);
      transaction.AddNewlyCreatedDBObject(leader, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = leader.Handle.ToString(),
        ["kind"] = "MLeader",
        ["layer"] = leader.Layer,
        ["text"] = content,
        ["leaderCount"] = leader.LeaderCount,
      };
    });
  }

  public static Task<object?> ContinueDimensionAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var text = PluginRuntime.GetOptionalString(parameters, "text");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var source = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForRead, false) as RotatedDimension
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' must reference a linear (rotated) dimension.");

      var styleId = string.IsNullOrWhiteSpace(styleName) ? source.DimensionStyle : ResolveStyleId(database, transaction, styleName);
      using var dimension = new RotatedDimension(source.Rotation, source.XLine2Point, new Point3d(x, y, 0d), source.DimLinePoint, text ?? "<>", styleId);
      ApplyLayer(dimension, database, transaction, layerName);
      return Append(dimension, database, transaction, "ContinueDimension");
    });
  }

  public static Task<object?> BaselineDimensionAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var offset = PluginRuntime.GetOptionalDouble(parameters, "offset") ?? 0d;
    var text = PluginRuntime.GetOptionalString(parameters, "text");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    if (offset <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'offset' must be positive (distance between dimension lines).");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var source = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForRead, false) as RotatedDimension
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' must reference a linear (rotated) dimension.");

      var normal = new Vector3d(-Math.Sin(source.Rotation), Math.Cos(source.Rotation), 0d);
      var dimLinePoint = source.DimLinePoint + normal * offset;
      var styleId = string.IsNullOrWhiteSpace(styleName) ? source.DimensionStyle : ResolveStyleId(database, transaction, styleName);
      using var dimension = new RotatedDimension(source.Rotation, source.XLine1Point, new Point3d(x, y, 0d), dimLinePoint, text ?? "<>", styleId);
      ApplyLayer(dimension, database, transaction, layerName);
      return Append(dimension, database, transaction, "BaselineDimension");
    });
  }

  public static Task<object?> OrdinateDimensionAsync(JsonObject? parameters)
  {
    var useXAxis = PluginRuntime.GetOptionalBool(parameters, "useXAxis") ?? true;
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var leaderX = PluginRuntime.GetRequiredDouble(parameters, "leaderX");
    var leaderY = PluginRuntime.GetRequiredDouble(parameters, "leaderY");
    var text = PluginRuntime.GetOptionalString(parameters, "text");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      using var dimension = new OrdinateDimension(
        useXAxis,
        new Point3d(x, y, 0d),
        new Point3d(leaderX, leaderY, 0d),
        text ?? "<>",
        ResolveStyleId(database, transaction, styleName));
      ApplyLayer(dimension, database, transaction, layerName);
      return Append(dimension, database, transaction, "OrdinateDimension");
    });
  }

  private static void ApplyStyle(DimStyleTableRecord record, JsonObject? parameters)
  {
    if (PluginRuntime.GetOptionalDouble(parameters, "textHeight") is double textHeight && textHeight > 0)
    {
      record.Dimtxt = textHeight;
    }

    if (PluginRuntime.GetOptionalDouble(parameters, "arrowSize") is double arrowSize && arrowSize > 0)
    {
      record.Dimasz = arrowSize;
    }

    if (PluginRuntime.GetOptionalDouble(parameters, "scale") is double scale && scale > 0)
    {
      record.Dimscale = scale;
    }

    if (PluginRuntime.GetOptionalInt(parameters, "decimals") is int decimals && decimals >= 0)
    {
      record.Dimdec = decimals;
    }

    if (PluginRuntime.GetOptionalDouble(parameters, "linearFactor") is double linearFactor && linearFactor > 0)
    {
      record.Dimlfac = linearFactor;
    }

    if (PluginRuntime.GetOptionalBool(parameters, "textAboveDimLine") is bool above)
    {
      record.Dimtad = above ? 1 : 0;
    }

    if (PluginRuntime.GetOptionalBool(parameters, "suppressTrailingZeros") is bool suppress)
    {
      record.Dimzin = suppress ? 8 : 0;
    }
  }

  private static Dictionary<string, object?> DescribeStyle(DimStyleTableRecord record, Database database)
    => new()
    {
      ["name"] = record.Name,
      ["handle"] = record.Handle.ToString(),
      ["textHeight"] = record.Dimtxt,
      ["arrowSize"] = record.Dimasz,
      ["scale"] = record.Dimscale,
      ["decimals"] = record.Dimdec,
      ["linearFactor"] = record.Dimlfac,
      ["textAboveDimLine"] = record.Dimtad,
      ["isCurrent"] = record.ObjectId == database.Dimstyle,
    };

  private static ObjectId ResolveStyleId(Database database, Transaction transaction, string? styleName)
  {
    if (string.IsNullOrWhiteSpace(styleName))
    {
      return database.Dimstyle;
    }

    var table = CivilObjectUtils.GetRequiredObject<DimStyleTable>(transaction, database.DimStyleTableId, OpenMode.ForRead);
    if (!table.Has(styleName))
    {
      throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Dimension style '{styleName}' was not found.");
    }

    return table[styleName];
  }

  private static ObjectId ResolveMLeaderStyleId(Database database, Transaction transaction, string? styleName)
  {
    var dictionary = transaction.GetObject(database.MLeaderStyleDictionaryId, OpenMode.ForRead, false) as DBDictionary;
    if (dictionary == null)
    {
      return ObjectId.Null;
    }

    if (!string.IsNullOrWhiteSpace(styleName))
    {
      return dictionary.Contains(styleName) ? dictionary.GetAt(styleName) : ObjectId.Null;
    }

    return dictionary.Contains("Standard") ? dictionary.GetAt("Standard") : ObjectId.Null;
  }

  private static void ApplyLayer(Entity entity, Database database, Transaction transaction, string? layerName)
  {
    if (!string.IsNullOrWhiteSpace(layerName))
    {
      entity.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
    }
  }

  private static Dictionary<string, object?> Append(Entity entity, Database database, Transaction transaction, string kind)
  {
    var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
    modelSpace.AppendEntity(entity);
    transaction.AddNewlyCreatedDBObject(entity, true);
    return new Dictionary<string, object?>
    {
      ["handle"] = entity.Handle.ToString(),
      ["kind"] = kind,
      ["layer"] = entity.Layer,
    };
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
