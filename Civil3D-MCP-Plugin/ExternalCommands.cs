using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class ExternalCommands
{
  public static Task<object?> AttachXrefAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale") ?? 1d;
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var blockName = PluginRuntime.GetOptionalString(parameters, "blockName");
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var path = FileBoundary.ResolveImportPath(rawPath, ".dwg");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var name = string.IsNullOrWhiteSpace(blockName)
        ? Path.GetFileNameWithoutExtension(path)
        : blockName!;
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      if (blockTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Block or xref '{name}' already exists in the drawing.");
      }

      var xrefId = database.AttachXref(path, name);
      var xrefRecord = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, xrefId, OpenMode.ForRead);
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);

      using var reference = new BlockReference(new Point3d(x, y, z), xrefId);
      reference.ScaleFactors = new Scale3d(scale, scale, scale);
      reference.Rotation = rotationDeg * Math.PI / 180.0;
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        reference.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      modelSpace.AppendEntity(reference);
      transaction.AddNewlyCreatedDBObject(reference, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = reference.Handle.ToString(),
        ["blockName"] = name,
        ["xrefStatus"] = xrefRecord.XrefStatus.ToString(),
        ["path"] = path,
        ["scale"] = scale,
        ["rotationDeg"] = rotationDeg,
      };
    });
  }

  public static Task<object?> ListXrefsAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var xrefs = new List<Dictionary<string, object?>>();
      foreach (ObjectId id in blockTable)
      {
        var record = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, id, OpenMode.ForRead);
        if (record.IsLayout || record.XrefStatus == XrefStatus.NotAnXref)
        {
          continue;
        }

        string? path = null;
        try
        {
          var xrefDatabase = record.GetXrefDatabase(false);
          path = xrefDatabase?.Filename;
        }
        catch
        {
          // Unresolved or detached xrefs cannot expose their database.
        }

        xrefs.Add(new Dictionary<string, object?>
        {
          ["blockName"] = record.Name,
          ["status"] = record.XrefStatus.ToString(),
          ["path"] = path,
        });
      }

      return new Dictionary<string, object?>
      {
        ["xrefCount"] = xrefs.Count,
        ["xrefs"] = xrefs,
      };
    });
  }

  public static Task<object?> AttachImageAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale") ?? 1d;
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var path = FileBoundary.ResolveImportPath(rawPath, ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var key = Path.GetFileNameWithoutExtension(path);
      using var imageDefinition = new RasterImageDef { SourceFileName = path };
      imageDefinition.Load();

      var dictionaryId = RasterImageDef.CreateImageDictionary(database);
      var dictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, dictionaryId, OpenMode.ForWrite);
      if (dictionary.Contains(key))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Raster image definition '{key}' already exists.");
      }

      var definitionId = dictionary.SetAt(key, imageDefinition);
      transaction.AddNewlyCreatedDBObject(imageDefinition, true);

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      using var image = new RasterImage { ImageDefId = definitionId, ShowImage = true };
      if (Math.Abs(scale - 1d) > 1e-9)
      {
        image.TransformBy(Matrix3d.Scaling(scale, Point3d.Origin));
      }

      if (Math.Abs(rotationDeg) > 1e-9)
      {
        image.TransformBy(Matrix3d.Rotation(rotationDeg * Math.PI / 180.0, Vector3d.ZAxis, Point3d.Origin));
      }

      image.TransformBy(Matrix3d.Displacement(new Vector3d(x, y, z)));
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        image.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      modelSpace.AppendEntity(image);
      transaction.AddNewlyCreatedDBObject(image, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = image.Handle.ToString(),
        ["definitionName"] = key,
        ["path"] = path,
        ["scale"] = scale,
        ["rotationDeg"] = rotationDeg,
        ["imageWidth"] = image.ImageWidth,
        ["imageHeight"] = image.ImageHeight,
      };
    });
  }

  public static Task<object?> BindXrefsAsync(JsonObject? parameters)
  {
    var names = ReadNames(parameters);
    var insertBind = PluginRuntime.GetOptionalBool(parameters, "insertBind") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var ids = new ObjectIdCollection();
      var failed = new List<string>();
      foreach (var name in names)
      {
        if (!blockTable.Has(name))
        {
          failed.Add(name);
          continue;
        }

        var record = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[name], OpenMode.ForRead);
        if (record.XrefStatus == XrefStatus.NotAnXref)
        {
          failed.Add(name);
          continue;
        }

        ids.Add(blockTable[name]);
      }

      if (ids.Count == 0)
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", "No xrefs matched the given names.");
      }

      database.BindXrefs(ids, insertBind);
      return new Dictionary<string, object?>
      {
        ["boundCount"] = ids.Count,
        ["insertBind"] = insertBind,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> ReloadXrefsAsync(JsonObject? parameters)
  {
    var names = ReadNames(parameters);

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var ids = new ObjectIdCollection();
      var failed = new List<string>();
      foreach (var name in names)
      {
        if (!blockTable.Has(name))
        {
          failed.Add(name);
          continue;
        }

        var record = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[name], OpenMode.ForRead);
        if (record.XrefStatus == XrefStatus.NotAnXref)
        {
          failed.Add(name);
          continue;
        }

        ids.Add(blockTable[name]);
      }

      if (ids.Count == 0)
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", "No xrefs matched the given names.");
      }

      database.ReloadXrefs(ids);
      return new Dictionary<string, object?>
      {
        ["reloadedCount"] = ids.Count,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> DetachXrefsAsync(JsonObject? parameters)
  {
    var names = ReadNames(parameters);

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var detached = new List<string>();
      var failed = new List<string>();
      foreach (var name in names)
      {
        if (!blockTable.Has(name))
        {
          failed.Add(name);
          continue;
        }

        var record = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[name], OpenMode.ForRead);
        if (record.XrefStatus == XrefStatus.NotAnXref)
        {
          failed.Add(name);
          continue;
        }

        database.DetachXref(blockTable[name]);
        detached.Add(name);
      }

      return new Dictionary<string, object?>
      {
        ["detachedCount"] = detached.Count,
        ["detached"] = detached,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> SetImagePropertiesAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var brightness = PluginRuntime.GetOptionalDouble(parameters, "brightness");
    var contrast = PluginRuntime.GetOptionalDouble(parameters, "contrast");
    var fade = PluginRuntime.GetOptionalDouble(parameters, "fade");
    var transparency = PluginRuntime.GetOptionalBool(parameters, "transparency");
    var show = PluginRuntime.GetOptionalBool(parameters, "show");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var image = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForWrite, false) as RasterImage
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a raster image.");

      if (brightness.HasValue) image.Brightness = ToByte(brightness.Value);
      if (contrast.HasValue) image.Contrast = ToByte(contrast.Value);
      if (fade.HasValue) image.Fade = ToByte(fade.Value);
      if (transparency.HasValue) image.ImageTransparency = transparency.Value;
      if (show.HasValue) image.ShowImage = show.Value;

      return new Dictionary<string, object?>
      {
        ["handle"] = handleText,
        ["brightness"] = image.Brightness,
        ["contrast"] = image.Contrast,
        ["fade"] = image.Fade,
        ["transparency"] = image.ImageTransparency,
        ["showImage"] = image.ShowImage,
      };
    });
  }

  public static Task<object?> ClipImageAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var mode = (PluginRuntime.GetOptionalString(parameters, "boundary") ?? "rectangle").Trim().ToLowerInvariant();
    var pointsNode = PluginRuntime.GetParameter(parameters, "points") as JsonArray;
    if (pointsNode == null || pointsNode.Count < 2)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'points' must contain at least two points.");
    }

    var points = new List<Point2d>();
    foreach (var node in pointsNode)
    {
      if (node is not JsonObject obj || obj["x"] == null || obj["y"] == null)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each clip point must be an object with x and y.");
      }

      points.Add(new Point2d(obj["x"]!.GetValue<double>(), obj["y"]!.GetValue<double>()));
    }

    if (mode == "poly" && points.Count < 3)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Polygonal clip requires at least three points.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var image = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForWrite, false) as RasterImage
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a raster image.");

      var collection = new Point2dCollection();
      foreach (var point in points)
      {
        collection.Add(point);
      }

      var boundaryType = mode == "poly" ? ClipBoundaryType.Poly : ClipBoundaryType.Rectangle;
      image.SetClipBoundary(boundaryType, collection);

      return new Dictionary<string, object?>
      {
        ["handle"] = handleText,
        ["boundary"] = mode,
        ["pointCount"] = points.Count,
      };
    });
  }

  public static Task<object?> AttachPdfAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var x = PluginRuntime.GetOptionalDouble(parameters, "x") ?? 0d;
    var y = PluginRuntime.GetOptionalDouble(parameters, "y") ?? 0d;
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale") ?? 1d;
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var requestedName = PluginRuntime.GetOptionalString(parameters, "name");
    var path = FileBoundary.ResolveImportPath(rawPath, ".pdf");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var definition = new PdfDefinition { SourceFileName = path };
      try
      {
        definition.Load(null);
      }
      catch (Exception exception)
      {
        definition.Dispose();
        throw new JsonRpcDispatchException("CIVIL3D.FILE_IO_ERROR", $"Unable to load PDF underlay '{path}': {exception.Message}");
      }

      var key = UnderlayDefinition.GetDictionaryKey(typeof(PdfDefinition));
      var namedObjects = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.NamedObjectsDictionaryId, OpenMode.ForWrite);
      ObjectId dictionaryId;
      if (namedObjects.Contains(key))
      {
        dictionaryId = namedObjects.GetAt(key);
      }
      else
      {
        var created = new DBDictionary();
        dictionaryId = namedObjects.SetAt(key, created);
        transaction.AddNewlyCreatedDBObject(created, true);
      }

      var definitions = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, dictionaryId, OpenMode.ForWrite);
      var baseName = string.IsNullOrWhiteSpace(requestedName) ? Path.GetFileNameWithoutExtension(path) : requestedName!;
      var definitionName = baseName;
      var suffix = 1;
      while (definitions.Contains(definitionName))
      {
        definitionName = $"{baseName}_{suffix++}";
      }

      var definitionId = definitions.SetAt(definitionName, definition);
      transaction.AddNewlyCreatedDBObject(definition, true);

      var reference = new PdfReference { DefinitionId = definitionId };
      if (Math.Abs(scale - 1d) > 1e-9 || Math.Abs(rotationDeg) > 1e-9 || Math.Abs(x) > 1e-9 || Math.Abs(y) > 1e-9 || Math.Abs(z) > 1e-9)
      {
        reference.Transform = Matrix3d.Scaling(scale, Point3d.Origin)
          .PostMultiplyBy(Matrix3d.Rotation(rotationDeg * Math.PI / 180.0, Vector3d.ZAxis, Point3d.Origin))
          .PostMultiplyBy(Matrix3d.Displacement(new Vector3d(x, y, z)));
      }

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        reference.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      modelSpace.AppendEntity(reference);
      transaction.AddNewlyCreatedDBObject(reference, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = reference.Handle.ToString(),
        ["definitionName"] = definitionName,
        ["path"] = path,
        ["width"] = reference.Width,
        ["height"] = reference.Height,
      };
    });
  }

  public static Task<object?> ClipPdfAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var pointsNode = PluginRuntime.GetParameter(parameters, "points") as JsonArray;
    if (pointsNode == null || pointsNode.Count < 3)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'points' must contain at least three points.");
    }

    var points = new List<Point2d>();
    foreach (var node in pointsNode)
    {
      if (node is not JsonObject obj || obj["x"] == null || obj["y"] == null)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each clip point must be an object with x and y.");
      }

      points.Add(new Point2d(obj["x"]!.GetValue<double>(), obj["y"]!.GetValue<double>()));
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var reference = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForWrite, false) as PdfReference
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a PDF underlay.");

      reference.SetClipBoundary(points.ToArray());
      return new Dictionary<string, object?>
      {
        ["handle"] = handleText,
        ["pointCount"] = points.Count,
        ["isClipped"] = reference.IsClipped,
      };
    });
  }

  private static byte ToByte(double value)
    => (byte)Math.Max(0d, Math.Min(255d, Math.Round(value)));

  private static List<string> ReadNames(JsonObject? parameters)
  {
    var node = PluginRuntime.GetParameter(parameters, "names") as JsonArray;
    var names = node?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    if (names.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'names' must contain at least one xref block name.");
    }

    return names;
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
