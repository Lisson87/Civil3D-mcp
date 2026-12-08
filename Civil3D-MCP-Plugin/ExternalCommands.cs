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

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
