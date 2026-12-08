using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class BlockDefinitionCommands
{
  public static Task<object?> CreateBlockAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var handles = ReadHandles(parameters);
    var baseX = PluginRuntime.GetRequiredDouble(parameters, "baseX");
    var baseY = PluginRuntime.GetRequiredDouble(parameters, "baseY");
    var eraseSource = PluginRuntime.GetOptionalBool(parameters, "eraseSource") ?? true;
    var insertReference = PluginRuntime.GetOptionalBool(parameters, "insertReference") ?? true;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForWrite);
      if (blockTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Block '{name}' already exists. Use block redefine to change it.");
      }

      var basePoint = new Point3d(baseX, baseY, 0d);
      var sources = handles
        .Select(handle => transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity)
        .Where(entity => entity != null)
        .Cast<Entity>()
        .ToList();
      if (sources.Count == 0)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "No valid entities were found for the block definition.");
      }

      using var record = new BlockTableRecord { Name = name };
      blockTable.Add(record);
      transaction.AddNewlyCreatedDBObject(record, true);

      foreach (var source in sources)
      {
        var clone = (Entity)source.Clone();
        clone.TransformBy(Matrix3d.Displacement(basePoint.GetAsVector().Negate()));
        record.AppendEntity(clone);
        transaction.AddNewlyCreatedDBObject(clone, true);
      }

      if (eraseSource)
      {
        foreach (var source in sources)
        {
          var writable = transaction.GetObject(source.ObjectId, OpenMode.ForWrite, false) as Entity;
          writable?.Erase();
        }
      }

      string? referenceHandle = null;
      if (insertReference)
      {
        var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
        using var reference = new BlockReference(basePoint, record.ObjectId);
        if (!string.IsNullOrWhiteSpace(layerName))
        {
          reference.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
        }

        modelSpace.AppendEntity(reference);
        transaction.AddNewlyCreatedDBObject(reference, true);
        referenceHandle = reference.Handle.ToString();
      }

      return new Dictionary<string, object?>
      {
        ["blockName"] = name,
        ["entityCount"] = sources.Count,
        ["baseX"] = baseX,
        ["baseY"] = baseY,
        ["erasedSource"] = eraseSource,
        ["referenceHandle"] = referenceHandle,
      };
    });
  }

  public static Task<object?> RedefineBlockAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var handles = ReadHandles(parameters);
    var baseX = PluginRuntime.GetRequiredDouble(parameters, "baseX");
    var baseY = PluginRuntime.GetRequiredDouble(parameters, "baseY");
    var eraseSource = PluginRuntime.GetOptionalBool(parameters, "eraseSource") ?? true;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      if (!blockTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Block '{name}' was not found. Use block create first.");
      }

      var record = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[name], OpenMode.ForWrite);
      if (record.IsLayout)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Layout blocks cannot be redefined.");
      }

      if (record.XrefStatus != XrefStatus.NotAnXref)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Xref definitions cannot be redefined.");
      }

      var existing = new List<ObjectId>();
      foreach (ObjectId id in record)
      {
        existing.Add(id);
      }

      foreach (var id in existing)
      {
        var entity = transaction.GetObject(id, OpenMode.ForWrite, false) as Entity;
        entity?.Erase();
      }

      var basePoint = new Point3d(baseX, baseY, 0d);
      var sources = handles
        .Select(handle => transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity)
        .Where(entity => entity != null)
        .Cast<Entity>()
        .ToList();
      if (sources.Count == 0)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "No valid entities were found for the block redefinition.");
      }

      foreach (var source in sources)
      {
        var clone = (Entity)source.Clone();
        clone.TransformBy(Matrix3d.Displacement(basePoint.GetAsVector().Negate()));
        record.AppendEntity(clone);
        transaction.AddNewlyCreatedDBObject(clone, true);
      }

      if (eraseSource)
      {
        foreach (var source in sources)
        {
          var writable = transaction.GetObject(source.ObjectId, OpenMode.ForWrite, false) as Entity;
          writable?.Erase();
        }
      }

      return new Dictionary<string, object?>
      {
        ["blockName"] = name,
        ["removedEntities"] = existing.Count,
        ["addedEntities"] = sources.Count,
        ["erasedSource"] = eraseSource,
      };
    });
  }

  public static Task<object?> WriteBlockAsync(JsonObject? parameters)
  {
    var handles = ReadHandles(parameters);
    var baseX = PluginRuntime.GetRequiredDouble(parameters, "baseX");
    var baseY = PluginRuntime.GetRequiredDouble(parameters, "baseY");
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".dwg");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var ids = new ObjectIdCollection();
      foreach (var handle in handles)
      {
        ids.Add(EntityCommands.ResolveHandle(database, handle));
      }

      using var output = database.Wblock(ids, new Point3d(baseX, baseY, 0d));
      if (File.Exists(path) && overwrite)
      {
        File.Delete(path);
      }

      output.SaveAs(path, DwgVersion.Current);

      return new Dictionary<string, object?>
      {
        ["path"] = path,
        ["entityCount"] = ids.Count,
        ["baseX"] = baseX,
        ["baseY"] = baseY,
      };
    });
  }

  private static List<string> ReadHandles(JsonObject? parameters)
  {
    var node = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var handles = node?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    if (handles.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'handles' must contain at least one handle.");
    }

    return handles;
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
