using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class BlockCommands
{
  public static Task<object?> ListBlockDefinitionsAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var blocks = new List<Dictionary<string, object?>>();
      foreach (ObjectId objectId in blockTable)
      {
        var record = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, objectId, OpenMode.ForRead);
        if (record.IsLayout || record.IsAnonymous)
        {
          continue;
        }

        blocks.Add(new Dictionary<string, object?>
        {
          ["name"] = record.Name,
          ["handle"] = record.Handle.ToString(),
          ["hasAttributes"] = record.HasAttributeDefinitions,
        });
      }

      return new Dictionary<string, object?>
      {
        ["blockCount"] = blocks.Count,
        ["blocks"] = blocks,
      };
    });
  }

  public static Task<object?> InsertBlockAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale") ?? 1d;
    var scaleX = PluginRuntime.GetOptionalDouble(parameters, "scaleX") ?? scale;
    var scaleY = PluginRuntime.GetOptionalDouble(parameters, "scaleY") ?? scale;
    var scaleZ = PluginRuntime.GetOptionalDouble(parameters, "scaleZ") ?? scale;
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      if (!blockTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Block definition '{name}' was not found in the drawing.");
      }

      var blockTableRecordId = blockTable[name];
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, GetModelSpaceId(database, transaction), OpenMode.ForWrite);

      using var blockReference = new BlockReference(new Point3d(x, y, z), blockTableRecordId);
      blockReference.ScaleFactors = new Scale3d(scaleX, scaleY, scaleZ);
      blockReference.Rotation = rotationDeg * Math.PI / 180.0;
      if (!string.IsNullOrWhiteSpace(layerName))
      {
        blockReference.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      modelSpace.AppendEntity(blockReference);
      transaction.AddNewlyCreatedDBObject(blockReference, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = blockReference.Handle.ToString(),
        ["blockName"] = blockReference.Name,
        ["x"] = blockReference.Position.X,
        ["y"] = blockReference.Position.Y,
        ["z"] = blockReference.Position.Z,
        ["rotationDeg"] = blockReference.Rotation * 180.0 / Math.PI,
        ["scaleX"] = blockReference.ScaleFactors.X,
        ["scaleY"] = blockReference.ScaleFactors.Y,
        ["scaleZ"] = blockReference.ScaleFactors.Z,
        ["layer"] = blockReference.Layer,
      };
    });
  }

  public static Task<object?> ExplodeBlockAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var eraseSource = PluginRuntime.GetOptionalBool(parameters, "eraseSource") ?? true;
    var verbose = PluginRuntime.GetOptionalBool(parameters, "verbose") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var objectId = EntityCommands.ResolveHandle(database, handleText);
      var blockReference = transaction.GetObject(objectId, OpenMode.ForWrite, false) as BlockReference
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a block reference.");
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, GetModelSpaceId(database, transaction), OpenMode.ForWrite);

      var exploded = new DBObjectCollection();
      blockReference.Explode(exploded);

      var created = new List<string>();
      foreach (DBObject dbObject in exploded)
      {
        if (dbObject is Entity entity)
        {
          modelSpace.AppendEntity(entity);
          transaction.AddNewlyCreatedDBObject(entity, true);
          created.Add(entity.Handle.ToString());
        }
        else
        {
          dbObject.Dispose();
        }
      }

      if (eraseSource)
      {
        blockReference.Erase();
      }

      const int sampleSize = 10;
      return new Dictionary<string, object?>
      {
        ["explodedCount"] = created.Count,
        ["handles"] = verbose ? created : created.Take(sampleSize).ToList(),
        ["truncated"] = !verbose && created.Count > sampleSize,
        ["firstHandle"] = created.Count > 0 ? created[0] : null,
        ["lastHandle"] = created.Count > 0 ? created[created.Count - 1] : null,
        ["erasedSource"] = eraseSource,
      };
    });
  }

  public static Task<object?> GetBlockAttributesAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var objectId = EntityCommands.ResolveHandle(database, handleText);
      var blockReference = transaction.GetObject(objectId, OpenMode.ForRead, false) as BlockReference
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a block reference.");

      var attributes = new List<Dictionary<string, object?>>();
      foreach (ObjectId attributeId in blockReference.AttributeCollection)
      {
        var attribute = transaction.GetObject(attributeId, OpenMode.ForRead, false) as AttributeReference;
        if (attribute == null)
        {
          continue;
        }

        attributes.Add(new Dictionary<string, object?>
        {
          ["tag"] = attribute.Tag,
          ["value"] = attribute.TextString,
        });
      }

      return new Dictionary<string, object?>
      {
        ["handle"] = handleText,
        ["blockName"] = blockReference.Name,
        ["attributeCount"] = attributes.Count,
        ["attributes"] = attributes,
      };
    });
  }

  public static Task<object?> SetBlockAttributeAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var tag = PluginRuntime.GetRequiredString(parameters, "tag");
    var value = PluginRuntime.GetRequiredString(parameters, "value");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var objectId = EntityCommands.ResolveHandle(database, handleText);
      var blockReference = transaction.GetObject(objectId, OpenMode.ForRead, false) as BlockReference
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a block reference.");

      foreach (ObjectId attributeId in blockReference.AttributeCollection)
      {
        var attribute = transaction.GetObject(attributeId, OpenMode.ForWrite, false) as AttributeReference;
        if (attribute == null || !string.Equals(attribute.Tag, tag, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        attribute.TextString = value;
        return new Dictionary<string, object?>
        {
          ["handle"] = handleText,
          ["tag"] = attribute.Tag,
          ["value"] = attribute.TextString,
          ["applied"] = true,
        };
      }

      throw new JsonRpcDispatchException(
        "CIVIL3D.OBJECT_NOT_FOUND",
        $"Attribute '{tag}' was not found on block reference '{handleText}'.");
    });
  }

  private static ObjectId GetModelSpaceId(Database database, Transaction transaction)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return blockTable[BlockTableRecord.ModelSpace];
  }
}
