using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using System.Globalization;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class LayerCommands
{
  public static Task<object?> ListLayersAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var layerTable = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      var counts = CountEntitiesByLayer(transaction, database);

      var layers = new List<Dictionary<string, object?>>();
      foreach (ObjectId objectId in layerTable)
      {
        var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, objectId, OpenMode.ForRead);
        string? linetypeName = null;
        if (!record.LinetypeObjectId.IsNull)
        {
          var linetypeRecord = transaction.GetObject(record.LinetypeObjectId, OpenMode.ForRead, false) as LinetypeTableRecord;
          linetypeName = linetypeRecord?.Name;
        }

        layers.Add(new Dictionary<string, object?>
        {
          ["name"] = record.Name,
          ["colorIndex"] = record.Color.ColorIndex,
          ["linetype"] = linetypeName,
          ["lineweight"] = record.LineWeight.ToString(),
          ["isOn"] = !record.IsOff,
          ["isLocked"] = record.IsLocked,
          ["isFrozen"] = record.IsFrozen,
          ["isPlottable"] = record.IsPlottable,
          ["description"] = record.Description,
          ["objectCount"] = counts.TryGetValue(record.Name, out var count) ? count : 0,
        });
      }

      var current = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, database.Clayer, OpenMode.ForRead);
      return new Dictionary<string, object?>
      {
        ["currentLayer"] = current.Name,
        ["layerCount"] = layers.Count,
        ["layers"] = layers,
      };
    });
  }

  public static Task<object?> CreateLayerAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var colorIndex = PluginRuntime.GetOptionalInt(parameters, "colorIndex");
    var colorHex = PluginRuntime.GetOptionalString(parameters, "color");
    var linetype = PluginRuntime.GetOptionalString(parameters, "linetype");
    var lineweightText = PluginRuntime.GetOptionalString(parameters, "lineweight");
    var description = PluginRuntime.GetOptionalString(parameters, "description");
    var plottable = PluginRuntime.GetOptionalBool(parameters, "plottable");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var layerTable = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForWrite);
      if (layerTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Layer '{name}' already exists.");
      }

      var record = new LayerTableRecord { Name = name };
      if (colorIndex.HasValue)
      {
        record.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)colorIndex.Value);
      }
      else if (!string.IsNullOrWhiteSpace(colorHex))
      {
        record.Color = ParseColorHex(colorHex);
      }

      if (!string.IsNullOrWhiteSpace(linetype))
      {
        record.LinetypeObjectId = ResolveLinetypeId(database, transaction, linetype);
      }
      if (!string.IsNullOrWhiteSpace(lineweightText))
      {
        record.LineWeight = EntityCommands.ParseLineWeight(lineweightText);
      }
      if (!string.IsNullOrWhiteSpace(description))
      {
        record.Description = description;
      }
      if (plottable.HasValue)
      {
        record.IsPlottable = plottable.Value;
      }

      layerTable.Add(record);
      transaction.AddNewlyCreatedDBObject(record, true);

      return new Dictionary<string, object?>
      {
        ["name"] = record.Name,
        ["colorIndex"] = record.Color.ColorIndex,
        ["created"] = true,
      };
    });
  }

  public static Task<object?> SetCurrentLayerAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var layerTable = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      if (!layerTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layer '{name}' was not found.");
      }

      database.Clayer = layerTable[name];
      return new Dictionary<string, object?>
      {
        ["currentLayer"] = name,
        ["applied"] = true,
      };
    });
  }

  public static Task<object?> SetLayerPropertiesAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var colorIndex = PluginRuntime.GetOptionalInt(parameters, "colorIndex");
    var colorHex = PluginRuntime.GetOptionalString(parameters, "color");
    var linetype = PluginRuntime.GetOptionalString(parameters, "linetype");
    var lineweightText = PluginRuntime.GetOptionalString(parameters, "lineweight");
    var isOn = PluginRuntime.GetOptionalBool(parameters, "isOn");
    var isLocked = PluginRuntime.GetOptionalBool(parameters, "isLocked");
    var isFrozen = PluginRuntime.GetOptionalBool(parameters, "isFrozen");
    var isPlottable = PluginRuntime.GetOptionalBool(parameters, "isPlottable");
    var description = PluginRuntime.GetOptionalString(parameters, "description");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var record = FindLayerForWrite(database, transaction, name);

      if (colorIndex.HasValue)
      {
        record.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)colorIndex.Value);
      }
      else if (!string.IsNullOrWhiteSpace(colorHex))
      {
        record.Color = ParseColorHex(colorHex);
      }

      if (!string.IsNullOrWhiteSpace(linetype))
      {
        record.LinetypeObjectId = ResolveLinetypeId(database, transaction, linetype);
      }
      if (!string.IsNullOrWhiteSpace(lineweightText))
      {
        record.LineWeight = EntityCommands.ParseLineWeight(lineweightText);
      }
      if (isOn.HasValue)
      {
        record.IsOff = !isOn.Value;
      }
      if (isLocked.HasValue)
      {
        record.IsLocked = isLocked.Value;
      }
      if (isFrozen.HasValue)
      {
        record.IsFrozen = isFrozen.Value;
      }
      if (isPlottable.HasValue)
      {
        record.IsPlottable = isPlottable.Value;
      }
      if (description != null)
      {
        record.Description = description;
      }

      return new Dictionary<string, object?>
      {
        ["name"] = record.Name,
        ["applied"] = true,
      };
    });
  }

  public static Task<object?> RenameLayerAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var newName = PluginRuntime.GetRequiredString(parameters, "newName");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var layerTable = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      if (!layerTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layer '{name}' was not found.");
      }
      if (layerTable.Has(newName))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Layer '{newName}' already exists.");
      }

      var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, layerTable[name], OpenMode.ForWrite);
      record.Name = newName;

      return new Dictionary<string, object?>
      {
        ["name"] = newName,
        ["renamed"] = true,
      };
    });
  }

  public static Task<object?> DeleteLayerAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var layerTable = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      if (!layerTable.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layer '{name}' was not found.");
      }

      if (string.Equals(name, "0", StringComparison.OrdinalIgnoreCase))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", "Layer '0' cannot be deleted.");
      }

      var layerId = layerTable[name];
      if (layerId == database.Clayer)
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Layer '{name}' is the current layer and cannot be deleted.");
      }

      var counts = CountEntitiesByLayer(transaction, database);
      if (counts.TryGetValue(name, out var objectCount) && objectCount > 0)
      {
        throw new JsonRpcDispatchException(
          "CIVIL3D.CONFLICT",
          $"Layer '{name}' contains {objectCount} object(s). Move them to another layer first.");
      }

      var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, layerId, OpenMode.ForWrite);
      record.Erase();

      return new Dictionary<string, object?>
      {
        ["name"] = name,
        ["deleted"] = true,
      };
    });
  }

  public static Task<object?> MoveEntitiesToLayerAsync(JsonObject? parameters)
  {
    var targetLayer = PluginRuntime.GetRequiredString(parameters, "targetLayer");
    var handlesNode = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var filterType = PluginRuntime.GetOptionalString(parameters, "filterType");
    var filterLayer = PluginRuntime.GetOptionalString(parameters, "filterLayer");

    var handles = handlesNode?
      .Select(node => node?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList();

    if ((handles == null || handles.Count == 0) &&
        string.IsNullOrWhiteSpace(filterType) &&
        string.IsNullOrWhiteSpace(filterLayer))
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "moveEntitiesToLayer requires 'handles' or a 'filterType'/'filterLayer' filter.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var targetLayerId = LookupUtils.GetLayerId(database, transaction, targetLayer);
      var moved = 0;
      var failed = new List<Dictionary<string, object?>>();

      if (handles is { Count: > 0 })
      {
        foreach (var handleText in handles)
        {
          try
          {
            var objectId = EntityCommands.ResolveHandle(database, handleText);
            var entity = transaction.GetObject(objectId, OpenMode.ForWrite, false) as Entity
              ?? throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Handle '{handleText}' does not reference an entity.");
            entity.LayerId = targetLayerId;
            moved++;
          }
          catch (Exception exception)
          {
            failed.Add(new Dictionary<string, object?> { ["handle"] = handleText, ["reason"] = exception.Message });
          }
        }
      }
      else
      {
        var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
        var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);
        foreach (ObjectId id in modelSpace)
        {
          if (id.IsErased)
          {
            continue;
          }

          var entity = transaction.GetObject(id, OpenMode.ForWrite, false) as Entity;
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

          entity.LayerId = targetLayerId;
          moved++;
        }
      }

      return new Dictionary<string, object?>
      {
        ["targetLayer"] = targetLayer,
        ["movedCount"] = moved,
        ["failed"] = failed,
      };
    });
  }

  private static LayerTableRecord FindLayerForWrite(Database database, Transaction transaction, string name)
  {
    var layerTable = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
    if (!layerTable.Has(name))
    {
      throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layer '{name}' was not found.");
    }

    return CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, layerTable[name], OpenMode.ForWrite);
  }

  private static Dictionary<string, int> CountEntitiesByLayer(Transaction transaction, Database database)
  {
    var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);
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

      counts[entity.Layer] = counts.TryGetValue(entity.Layer, out var current) ? current + 1 : 1;
    }

    return counts;
  }

  private static ObjectId ResolveLinetypeId(Database database, Transaction transaction, string name)
  {
    var linetypeTable = CivilObjectUtils.GetRequiredObject<LinetypeTable>(transaction, database.LinetypeTableId, OpenMode.ForRead);
    if (linetypeTable.Has(name))
    {
      return linetypeTable[name];
    }

    throw new JsonRpcDispatchException(
      "CIVIL3D.OBJECT_NOT_FOUND",
      $"Linetype '{name}' is not loaded in the drawing. Only already-loaded linetypes can be assigned.");
  }

  private static Color ParseColorHex(string hex)
  {
    var text = hex.Trim();
    if (!text.StartsWith("#") || text.Length != 7)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Invalid color '{hex}'. Use '#RRGGBB'.");
    }

    return Color.FromRgb(
      Convert.ToByte(text.Substring(1, 2), 16),
      Convert.ToByte(text.Substring(3, 2), 16),
      Convert.ToByte(text.Substring(5, 2), 16));
  }
}
