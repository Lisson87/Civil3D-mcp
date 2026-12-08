using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class BomCommands
{
  public static Task<object?> BomAsync(JsonObject? parameters)
  {
    var tagsNode = PluginRuntime.GetParameter(parameters, "tags") as JsonArray;
    var requestedTags = tagsNode?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    var quantityTag = PluginRuntime.GetOptionalString(parameters, "quantityTag");
    var rawPath = PluginRuntime.GetOptionalString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var insertTable = PluginRuntime.GetOptionalBool(parameters, "insertTable") ?? false;
    var x = PluginRuntime.GetOptionalDouble(parameters, "x");
    var y = PluginRuntime.GetOptionalDouble(parameters, "y");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style") ?? "Standard";
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var tableLayer = PluginRuntime.GetOptionalString(parameters, "tableLayer");
    var blockFilter = PluginRuntime.GetOptionalString(parameters, "blockName");

    string? path = null;
    if (!string.IsNullOrWhiteSpace(rawPath))
    {
      path = FileBoundary.ResolveExportPath(rawPath!, overwrite, ".csv", ".xlsx");
    }

    if (insertTable && (!x.HasValue || !y.HasValue))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "insertTable requires 'x' and 'y'.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForRead);

      var tags = requestedTags.Count > 0 ? requestedTags : CollectTags(modelSpace, transaction);
      var groups = new Dictionary<string, (string Block, List<string> Values, int Count, double Sum)>(StringComparer.Ordinal);
      var instanceCount = 0;

      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not BlockReference reference || reference.IsErased)
        {
          continue;
        }

        var record = transaction.GetObject(reference.BlockTableRecord, OpenMode.ForRead, false) as BlockTableRecord;
        var blockName = record?.Name ?? reference.Name;
        if (!string.IsNullOrWhiteSpace(blockFilter) &&
            !string.Equals(blockName, blockFilter, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        if (!string.IsNullOrWhiteSpace(layerName) &&
            !string.Equals(reference.Layer, layerName, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (ObjectId attributeId in reference.AttributeCollection)
        {
          if (transaction.GetObject(attributeId, OpenMode.ForRead, false) is AttributeReference attribute)
          {
            attributes[attribute.Tag] = attribute.TextString;
          }
        }

        var values = tags
          .Select(tag => attributes.TryGetValue(tag, out var value) ? value : string.Empty)
          .ToList();
        var key = blockName + "\u0001" + string.Join("\u0001", values);

        var quantity = 0d;
        if (!string.IsNullOrWhiteSpace(quantityTag) &&
            attributes.TryGetValue(quantityTag!, out var quantityText) &&
            double.TryParse(quantityText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
          quantity = parsed;
        }

        if (groups.TryGetValue(key, out var existing))
        {
          groups[key] = (existing.Block, existing.Values, existing.Count + 1, existing.Sum + quantity);
        }
        else
        {
          groups[key] = (blockName, values, 1, quantity);
        }

        instanceCount++;
      }

      var header = new List<string> { "block" };
      header.AddRange(tags);
      header.Add("count");
      if (!string.IsNullOrWhiteSpace(quantityTag))
      {
        header.Add("sum");
      }

      var rows = new List<IReadOnlyList<string>>();
      foreach (var group in groups.Values
        .OrderBy(item => item.Block, StringComparer.OrdinalIgnoreCase)
        .ThenBy(item => string.Join("|", item.Values), StringComparer.OrdinalIgnoreCase))
      {
        var row = new List<string> { group.Block };
        row.AddRange(group.Values);
        row.Add(group.Count.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(quantityTag))
        {
          row.Add(group.Sum.ToString("R", CultureInfo.InvariantCulture));
        }

        rows.Add(row);
      }

      if (path != null)
      {
        if (string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
          XlsxWriter.Write(path, header, rows, overwrite);
        }
        else
        {
          FileBoundary.WriteAllTextAtomic(path, BuildCsv(header, rows), new UTF8Encoding(true), overwrite, ".csv");
        }
      }

      string? tableHandle = null;
      if (insertTable)
      {
        var styleDictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.TableStyleDictionaryId, OpenMode.ForRead);
        if (!styleDictionary.Contains(styleName))
        {
          throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Table style '{styleName}' was not found.");
        }

        var writeSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
        using var table = new Table { TableStyle = styleDictionary.GetAt(styleName) };
        table.SetSize(rows.Count + 1, header.Count);
        table.Position = new Point3d(x!.Value, y!.Value, 0d);
        for (var column = 0; column < header.Count; column++)
        {
          table.Cells[0, column].TextString = header[column];
        }

        for (var row = 0; row < rows.Count; row++)
        {
          for (var column = 0; column < header.Count; column++)
          {
            table.Cells[row + 1, column].TextString = rows[row][column];
          }
        }

        if (!string.IsNullOrWhiteSpace(tableLayer))
        {
          table.LayerId = LookupUtils.GetLayerId(database, transaction, tableLayer);
        }

        writeSpace.AppendEntity(table);
        transaction.AddNewlyCreatedDBObject(table, true);
        tableHandle = table.Handle.ToString();
      }

      return new Dictionary<string, object?>
      {
        ["groupCount"] = rows.Count,
        ["instanceCount"] = instanceCount,
        ["path"] = path,
        ["tableHandle"] = tableHandle,
        ["tags"] = tags,
        ["layer"] = layerName,
        ["blockName"] = blockFilter,
      };
    });
  }

  public static Task<object?> ExportSummaryXlsxAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var layerFilter = PluginRuntime.GetOptionalString(parameters, "layer");
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".xlsx");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForRead);
      var header = new List<string> { "handle", "type", "layer", "minX", "minY", "maxX", "maxY", "length", "area" };
      var rows = new List<IReadOnlyList<string>>();

      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not Entity entity || entity.IsErased)
        {
          continue;
        }

        if (!string.IsNullOrWhiteSpace(layerFilter) &&
            !string.Equals(entity.Layer, layerFilter, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        double minX = 0, minY = 0, maxX = 0, maxY = 0;
        try
        {
          var extents = entity.GeometricExtents;
          minX = extents.MinPoint.X;
          minY = extents.MinPoint.Y;
          maxX = extents.MaxPoint.X;
          maxY = extents.MaxPoint.Y;
        }
        catch
        {
          // Entities without extents keep zeroes.
        }

        double? length = entity switch
        {
          Line line => line.Length,
          Polyline polyline => polyline.Length,
          Arc arc => arc.Length,
          Circle circle => circle.Circumference,
          _ => null,
        };

        double? area = entity switch
        {
          Polyline polyline when polyline.Closed => polyline.Area,
          Circle circle => circle.Area,
          Hatch hatch => hatch.Area,
          Region region => region.Area,
          _ => null,
        };

        rows.Add(new List<string>
        {
          entity.Handle.ToString(),
          entity.GetType().Name,
          entity.Layer,
          Format(minX),
          Format(minY),
          Format(maxX),
          Format(maxY),
          length.HasValue ? Format(length.Value) : string.Empty,
          area.HasValue ? Format(area.Value) : string.Empty,
        });
      }

      XlsxWriter.Write(path, header, rows, overwrite);
      return new Dictionary<string, object?>
      {
        ["path"] = path,
        ["entityCount"] = rows.Count,
      };
    });
  }

  private static List<string> CollectTags(BlockTableRecord modelSpace, Transaction transaction)
  {
    var tags = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (ObjectId id in modelSpace)
    {
      if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not BlockReference reference || reference.IsErased)
      {
        continue;
      }

      foreach (ObjectId attributeId in reference.AttributeCollection)
      {
        if (transaction.GetObject(attributeId, OpenMode.ForRead, false) is AttributeReference attribute)
        {
          tags.Add(attribute.Tag);
        }
      }
    }

    return tags.ToList();
  }

  private static string BuildCsv(IReadOnlyList<string> header, IReadOnlyList<IReadOnlyList<string>> rows)
  {
    var builder = new StringBuilder();
    builder.AppendLine(string.Join(",", header.Select(Escape)));
    foreach (var row in rows)
    {
      builder.AppendLine(string.Join(",", row.Select(Escape)));
    }

    return builder.ToString();
  }

  private static string Escape(string value)
    => value.Contains(',') || value.Contains('"') || value.Contains('\n')
      ? "\"" + value.Replace("\"", "\"\"") + "\""
      : value;

  private static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
