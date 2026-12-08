using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class UtilityCommands
{
  public static Task<object?> MatchPropertiesAsync(JsonObject? parameters)
  {
    var sourceHandle = PluginRuntime.GetRequiredString(parameters, "sourceHandle");
    var handles = ReadHandles(parameters);
    var copyLayer = PluginRuntime.GetOptionalBool(parameters, "copyLayer") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var source = transaction.GetObject(EntityCommands.ResolveHandle(database, sourceHandle), OpenMode.ForRead, false) as Entity
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{sourceHandle}' does not reference an entity.");

      var updated = new List<string>();
      var failed = new List<Dictionary<string, object?>>();
      foreach (var handle in handles)
      {
        try
        {
          var target = transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForWrite, false) as Entity;
          if (target == null || target.IsErased)
          {
            failed.Add(new Dictionary<string, object?> { ["handle"] = handle, ["reason"] = "not an editable entity" });
            continue;
          }

          target.ColorIndex = source.ColorIndex;
          target.LinetypeId = source.LinetypeId;
          target.LineWeight = source.LineWeight;
          target.LinetypeScale = source.LinetypeScale;
          if (copyLayer)
          {
            target.LayerId = source.LayerId;
          }

          updated.Add(handle);
        }
        catch (Exception exception)
        {
          failed.Add(new Dictionary<string, object?> { ["handle"] = handle, ["reason"] = exception.Message });
        }
      }

      return new Dictionary<string, object?>
      {
        ["sourceHandle"] = sourceHandle,
        ["updatedCount"] = updated.Count,
        ["handles"] = updated,
        ["failed"] = failed,
      };
    });
  }

  public static Task<object?> ListLinetypesAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<LinetypeTable>(transaction, database.LinetypeTableId, OpenMode.ForRead);
      var linetypes = new List<Dictionary<string, object?>>();
      foreach (ObjectId id in table)
      {
        var record = CivilObjectUtils.GetRequiredObject<LinetypeTableRecord>(transaction, id, OpenMode.ForRead);
        linetypes.Add(new Dictionary<string, object?>
        {
          ["name"] = record.Name,
          ["description"] = record.Comments,
          ["dashes"] = record.NumDashes,
          ["patternLength"] = record.PatternLength,
        });
      }

      return new Dictionary<string, object?>
      {
        ["linetypeCount"] = linetypes.Count,
        ["linetypes"] = linetypes,
      };
    });
  }

  public static Task<object?> LoadLinetypeAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var path = FileBoundary.ResolveImportPath(rawPath, ".lin");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      database.LoadLineTypeFile(name, path);
      var table = CivilObjectUtils.GetRequiredObject<LinetypeTable>(transaction, database.LinetypeTableId, OpenMode.ForRead);
      if (!table.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Linetype '{name}' was not found in '{path}'.");
      }

      return new Dictionary<string, object?>
      {
        ["name"] = name,
        ["handle"] = table[name].Handle.ToString(),
        ["path"] = path,
      };
    });
  }

  public static Task<object?> CreateLinetypeAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var description = PluginRuntime.GetOptionalString(parameters, "description") ?? name;
    var dashesNode = PluginRuntime.GetParameter(parameters, "dashes") as JsonArray;
    var dashes = dashesNode?
      .Select(item => item!.GetValue<double>())
      .ToList() ?? new List<double>();
    if (dashes.Count == 0 || dashes.Count > 12)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'dashes' must contain 1 to 12 lengths. Negative values are gaps.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<LinetypeTable>(transaction, database.LinetypeTableId, OpenMode.ForWrite);
      if (table.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Linetype '{name}' already exists.");
      }

      using var record = new LinetypeTableRecord
      {
        Name = name,
        Comments = description,
        NumDashes = dashes.Count,
        PatternLength = dashes.Sum(value => Math.Abs(value)),
      };

      for (var index = 0; index < dashes.Count; index++)
      {
        record.SetDashLengthAt(index, dashes[index]);
      }

      table.Add(record);
      transaction.AddNewlyCreatedDBObject(record, true);

      return new Dictionary<string, object?>
      {
        ["name"] = name,
        ["handle"] = record.Handle.ToString(),
        ["dashes"] = dashes,
        ["patternLength"] = record.PatternLength,
      };
    });
  }

  public static Task<object?> IsolateLayersAsync(JsonObject? parameters)
  {
    var namesNode = PluginRuntime.GetParameter(parameters, "names") as JsonArray;
    var names = namesNode?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if (names.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'names' must contain at least one layer.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      var current = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, database.Clayer, OpenMode.ForRead);
      var frozen = new List<string>();
      foreach (ObjectId id in table)
      {
        var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, id, OpenMode.ForWrite);
        if (names.Contains(record.Name) || id == database.Clayer || record.Name == "0")
        {
          record.IsFrozen = false;
          continue;
        }

        if (!record.IsFrozen)
        {
          record.IsFrozen = true;
          frozen.Add(record.Name);
        }
      }

      return new Dictionary<string, object?>
      {
        ["currentLayer"] = current.Name,
        ["visibleLayers"] = names,
        ["frozenCount"] = frozen.Count,
      };
    });
  }

  public static Task<object?> ShowAllLayersAsync(JsonObject? parameters)
  {
    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      var thawed = new List<string>();
      foreach (ObjectId id in table)
      {
        var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, id, OpenMode.ForWrite);
        if (record.IsFrozen)
        {
          record.IsFrozen = false;
          thawed.Add(record.Name);
        }

        if (record.IsOff)
        {
          record.IsOff = false;
        }
      }

      return new Dictionary<string, object?>
      {
        ["thawedCount"] = thawed.Count,
        ["thawed"] = thawed,
      };
    });
  }

  public static Task<object?> MeasureAsync(JsonObject? parameters)
  {
    var handles = ReadHandles(parameters);

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var results = new List<Dictionary<string, object?>>();
      foreach (var handle in handles)
      {
        var entity = transaction.GetObject(EntityCommands.ResolveHandle(database, handle), OpenMode.ForRead, false) as Entity;
        if (entity == null)
        {
          results.Add(new Dictionary<string, object?> { ["handle"] = handle, ["error"] = "not an entity" });
          continue;
        }

        var item = new Dictionary<string, object?>
        {
          ["handle"] = handle,
          ["type"] = entity.GetType().Name,
          ["layer"] = entity.Layer,
        };

        switch (entity)
        {
          case Line line:
            item["length"] = line.Length;
            break;
          case Polyline polyline:
            item["length"] = polyline.Length;
            item["area"] = polyline.Closed ? polyline.Area : null;
            item["closed"] = polyline.Closed;
            break;
          case Circle circle:
            item["radius"] = circle.Radius;
            item["circumference"] = circle.Circumference;
            item["area"] = circle.Area;
            break;
          case Arc arc:
            item["radius"] = arc.Radius;
            item["length"] = arc.Length;
            break;
          case Hatch hatch:
            item["area"] = hatch.Area;
            item["pattern"] = hatch.PatternName;
            break;
        }

        results.Add(item);
      }

      return new Dictionary<string, object?>
      {
        ["count"] = results.Count,
        ["entities"] = results,
      };
    });
  }

  public static Task<object?> OverkillAsync(JsonObject? parameters)
  {
    var tolerance = PluginRuntime.GetOptionalDouble(parameters, "tolerance") ?? 0.001;
    var limit = PluginRuntime.GetOptionalInt(parameters, "limit") ?? 5000;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

      var lineKeys = new Dictionary<string, ObjectId>();
      var circleKeys = new Dictionary<string, ObjectId>();
      var duplicates = new List<ObjectId>();
      var scanned = 0;
      foreach (ObjectId id in modelSpace)
      {
        if (scanned++ > limit)
        {
          break;
        }

        var entity = transaction.GetObject(id, OpenMode.ForRead, false) as Entity;
        string? key = null;
        switch (entity)
        {
          case Line line:
            var a = Round(line.StartPoint, tolerance);
            var b = Round(line.EndPoint, tolerance);
            key = "L:" + (string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a);
            if (!lineKeys.TryAdd(key, id))
            {
              duplicates.Add(id);
            }

            continue;
          case Circle circle:
            key = $"C:{Round(circle.Center, tolerance)}|{Math.Round(circle.Radius / tolerance)}";
            if (!circleKeys.TryAdd(key, id))
            {
              duplicates.Add(id);
            }

            continue;
        }
      }

      foreach (var id in duplicates)
      {
        var entity = transaction.GetObject(id, OpenMode.ForWrite, false) as Entity;
        entity?.Erase();
      }

      return new Dictionary<string, object?>
      {
        ["scanned"] = Math.Min(scanned, limit),
        ["duplicatesRemoved"] = duplicates.Count,
        ["tolerance"] = tolerance,
      };
    });
  }

  public static Task<object?> PurgeUnusedAsync(JsonObject? parameters)
  {
    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var candidates = new List<ObjectId>();
      var layers = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      foreach (ObjectId id in layers)
      {
        var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, id, OpenMode.ForRead);
        if (id != database.Clayer && record.Name != "0" && record.Name != "Defpoints")
        {
          candidates.Add(id);
        }
      }

      var linetypes = CivilObjectUtils.GetRequiredObject<LinetypeTable>(transaction, database.LinetypeTableId, OpenMode.ForRead);
      foreach (ObjectId id in linetypes)
      {
        var record = CivilObjectUtils.GetRequiredObject<LinetypeTableRecord>(transaction, id, OpenMode.ForRead);
        if (record.Name is not ("ByLayer" or "ByBlock" or "Continuous"))
        {
          candidates.Add(id);
        }
      }

      var textStyles = CivilObjectUtils.GetRequiredObject<TextStyleTable>(transaction, database.TextStyleTableId, OpenMode.ForRead);
      foreach (ObjectId id in textStyles)
      {
        var record = CivilObjectUtils.GetRequiredObject<TextStyleTableRecord>(transaction, id, OpenMode.ForRead);
        if (record.Name != "Standard")
        {
          candidates.Add(id);
        }
      }

      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      foreach (ObjectId id in blockTable)
      {
        var record = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, id, OpenMode.ForRead);
        if (!record.IsLayout && record.XrefStatus == XrefStatus.NotAnXref && !record.IsAnonymous)
        {
          candidates.Add(id);
        }
      }

      var namesById = new Dictionary<ObjectId, string>();
      foreach (var id in candidates)
      {
        try
        {
          if (transaction.GetObject(id, OpenMode.ForRead, false) is SymbolTableRecord record)
          {
            namesById[id] = record.Name;
          }
        }
        catch
        {
          // Records that cannot be read are reported by handle only.
        }
      }

      var collection = new ObjectIdCollection(candidates.ToArray());
      database.Purge(collection);

      var removedNames = candidates
        .Where(id => id.IsErased)
        .Select(id => namesById.TryGetValue(id, out var name) ? name : $"<{id.Handle}>")
        .ToList();

      return new Dictionary<string, object?>
      {
        ["candidates"] = candidates.Count,
        ["purged"] = removedNames.Count,
        ["removed"] = removedNames,
      };
    });
  }

  public static Task<object?> DxfOutAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".dxf");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      if (File.Exists(path) && overwrite)
      {
        File.Delete(path);
      }

      database.DxfOut(path, 16, DwgVersion.Current);
      return new Dictionary<string, object?>
      {
        ["path"] = path,
        ["scope"] = "entire drawing",
      };
    });
  }

  private static string Round(Point3d point, double tolerance)
  {
    var step = Math.Max(tolerance, 1e-9);
    return $"{Math.Round(point.X / step)},{Math.Round(point.Y / step)},{Math.Round(point.Z / step)}";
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
}
