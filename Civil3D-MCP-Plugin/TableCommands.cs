using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class TableCommands
{
  public static Task<object?> CreateTableAsync(JsonObject? parameters)
  {
    var rows = PluginRuntime.GetOptionalInt(parameters, "rows") ?? 3;
    var columns = PluginRuntime.GetOptionalInt(parameters, "columns") ?? 3;
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var rowHeight = PluginRuntime.GetOptionalDouble(parameters, "rowHeight");
    var columnWidth = PluginRuntime.GetOptionalDouble(parameters, "columnWidth");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style") ?? "Standard";
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var data = PluginRuntime.GetParameter(parameters, "data") as JsonArray;

    if (rows < 1 || rows > 500 || columns < 1 || columns > 50)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'rows' must be 1..500 and 'columns' 1..50.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var styleDictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.TableStyleDictionaryId, OpenMode.ForRead);
      if (!styleDictionary.Contains(styleName))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Table style '{styleName}' was not found.");
      }

      using var table = new Table { TableStyle = styleDictionary.GetAt(styleName) };
      table.SetSize(rows, columns);
      table.Position = new Point3d(x, y, z);
      if (rowHeight.HasValue && rowHeight.Value > 0)
      {
        table.SetRowHeight(rowHeight.Value);
      }

      if (columnWidth.HasValue && columnWidth.Value > 0)
      {
        table.SetColumnWidth(columnWidth.Value);
      }

      if (data != null)
      {
        for (var row = 0; row < rows && row < data.Count; row++)
        {
          if (data[row] is not JsonArray cells)
          {
            continue;
          }

          for (var column = 0; column < columns && column < cells.Count; column++)
          {
            var cell = cells[column];
            if (cell == null)
            {
              continue;
            }

            var text = cell is JsonValue value && value.TryGetValue<string>(out var textValue)
              ? textValue
              : cell.ToJsonString().Trim('"');
            table.Cells[row, column].TextString = text;
          }
        }
      }

      if (!string.IsNullOrWhiteSpace(layerName))
      {
        table.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
      }

      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      modelSpace.AppendEntity(table);
      transaction.AddNewlyCreatedDBObject(table, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = table.Handle.ToString(),
        ["rows"] = rows,
        ["columns"] = columns,
        ["layer"] = table.Layer,
        ["style"] = styleName,
      };
    });
  }

  public static Task<object?> ReadTableAsync(JsonObject? parameters)
  {
    var handle = PluginRuntime.GetOptionalString(parameters, "handle");
    var format = PluginRuntime.GetOptionalString(parameters, "format") ?? "json";
    var rawPath = PluginRuntime.GetOptionalString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var maxRows = PluginRuntime.GetOptionalInt(parameters, "maxRows") ?? 200;
    var maxColumns = PluginRuntime.GetOptionalInt(parameters, "maxColumns") ?? 50;

    if (format is not ("json" or "csv"))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'format' must be 'json' or 'csv'.");
    }

    if (format == "csv" && string.IsNullOrWhiteSpace(rawPath))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "CSV output requires 'path'.");
    }

    string? path = string.IsNullOrWhiteSpace(rawPath)
      ? null
      : FileBoundary.ResolveExportPath(rawPath!, overwrite, ".csv");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = ResolveTable(database, transaction, handle);
      var rowCount = table.Rows.Count;
      var columnCount = table.Columns.Count;
      var rowLimit = Math.Min(rowCount, Math.Clamp(maxRows, 1, 500));
      var columnLimit = Math.Min(columnCount, Math.Clamp(maxColumns, 1, 100));

      var data = new List<List<string>>();
      for (var row = 0; row < rowLimit; row++)
      {
        var line = new List<string>();
        for (var column = 0; column < columnLimit; column++)
        {
          line.Add(table.Cells[row, column].TextString ?? string.Empty);
        }

        data.Add(line);
      }

      if (path != null)
      {
        var builder = new StringBuilder();
        foreach (var line in data)
        {
          builder.AppendLine(string.Join(",", line.Select(Escape)));
        }

        FileBoundary.WriteAllTextAtomic(path, builder.ToString(), new UTF8Encoding(true), overwrite, ".csv");
      }

      return new Dictionary<string, object?>
      {
        ["handle"] = table.Handle.ToString(),
        ["rows"] = rowCount,
        ["columns"] = columnCount,
        ["returnedRows"] = rowLimit,
        ["returnedColumns"] = columnLimit,
        ["truncated"] = rowLimit < rowCount || columnLimit < columnCount,
        ["layer"] = table.Layer,
        ["style"] = table.TableStyleName,
        ["path"] = path,
        ["data"] = data,
      };
    });
  }

  public static Task<object?> SetTableCellAsync(JsonObject? parameters)
  {
    var handle = PluginRuntime.GetRequiredString(parameters, "handle");
    var row = PluginRuntime.GetRequiredInt(parameters, "row");
    var column = PluginRuntime.GetRequiredInt(parameters, "column");
    var text = ReadText(parameters, "text")
      ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'text' is required.");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = ResolveTable(database, transaction, handle);
      ValidateCell(table, row, column);
      table.UpgradeOpen();
      var previous = table.Cells[row, column].TextString ?? string.Empty;
      table.Cells[row, column].TextString = text;
      return new Dictionary<string, object?>
      {
        ["handle"] = table.Handle.ToString(),
        ["row"] = row,
        ["column"] = column,
        ["previous"] = previous,
        ["text"] = text,
      };
    });
  }

  public static Task<object?> FillTableAsync(JsonObject? parameters)
  {
    var handle = PluginRuntime.GetRequiredString(parameters, "handle");
    var cellsNode = PluginRuntime.GetParameter(parameters, "cells") as JsonArray
      ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'cells' must be an array of {row, column, text}.");

    var updates = new List<(int Row, int Column, string Text)>();
    foreach (var item in cellsNode)
    {
      if (item is not JsonObject cell)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each 'cells' entry must be an object with row, column and text.");
      }

      var row = cell["row"]?.GetValue<int>()
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each 'cells' entry requires an integer 'row'.");
      var column = cell["column"]?.GetValue<int>()
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each 'cells' entry requires an integer 'column'.");
      var text = cell["text"] is JsonValue value && value.TryGetValue<string>(out var textValue)
        ? textValue
        : string.Empty;
      updates.Add((row, column, text));
    }

    if (updates.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'cells' must contain at least one entry.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = ResolveTable(database, transaction, handle);
      foreach (var update in updates)
      {
        ValidateCell(table, update.Row, update.Column);
      }

      table.UpgradeOpen();
      foreach (var update in updates)
      {
        table.Cells[update.Row, update.Column].TextString = update.Text;
      }

      return new Dictionary<string, object?>
      {
        ["handle"] = table.Handle.ToString(),
        ["updated"] = updates.Count,
        ["rows"] = table.Rows.Count,
        ["columns"] = table.Columns.Count,
      };
    });
  }

  public static Task<object?> AddTableRowsAsync(JsonObject? parameters)
  {
    var handle = PluginRuntime.GetRequiredString(parameters, "handle");
    var count = PluginRuntime.GetOptionalInt(parameters, "count") ?? 1;

    if (count < 1 || count > 200)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'count' must be 1..200.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = ResolveTable(database, transaction, handle);
      var index = PluginRuntime.GetOptionalInt(parameters, "index") ?? table.Rows.Count;
      if (index < 0 || index > table.Rows.Count)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'index' must be 0..{table.Rows.Count}.");
      }

      table.UpgradeOpen();
      var rowHeight = PluginRuntime.GetOptionalDouble(parameters, "rowHeight")
        ?? (table.Rows.Count > 0 ? table.Rows[0].Height : 2.5);
      table.InsertRows(index, rowHeight, count);
      return new Dictionary<string, object?>
      {
        ["handle"] = table.Handle.ToString(),
        ["inserted"] = count,
        ["index"] = index,
        ["rows"] = table.Rows.Count,
        ["columns"] = table.Columns.Count,
      };
    });
  }

  private static Table ResolveTable(Database database, Transaction transaction, string? handle)
  {
    if (!string.IsNullOrWhiteSpace(handle))
    {
      var objectId = EntityCommands.ResolveHandle(database, handle!);
      return transaction.GetObject(objectId, OpenMode.ForRead, false) as Table
        ?? throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Handle '{handle}' does not reference an AutoCAD table.");
    }

    var modelSpace = GetModelSpace(database, transaction, OpenMode.ForRead);
    foreach (ObjectId id in modelSpace)
    {
      if (!id.IsErased && transaction.GetObject(id, OpenMode.ForRead, false) is Table table && !table.IsErased)
      {
        return table;
      }
    }

    throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", "No table entity was found in model space. Pass 'handle' explicitly.");
  }

  private static void ValidateCell(Table table, int row, int column)
  {
    var rowCount = table.Rows.Count;
    var columnCount = table.Columns.Count;
    if (row < 0 || row >= rowCount)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'row' must be 0..{rowCount - 1}.");
    }

    if (column < 0 || column >= columnCount)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'column' must be 0..{columnCount - 1}.");
    }
  }

  private static string? ReadText(JsonObject? parameters, string name)
    => PluginRuntime.GetParameter(parameters, name) is JsonValue value && value.TryGetValue<string>(out var text)
      ? text
      : null;

  private static string Escape(string value)
    => value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
      ? "\"" + value.Replace("\"", "\"\"") + "\""
      : value;

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
