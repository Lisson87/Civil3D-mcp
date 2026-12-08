using Autodesk.AutoCAD.DatabaseServices;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class TextStyleCommands
{
  public static Task<object?> ListTextStylesAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<TextStyleTable>(transaction, database.TextStyleTableId, OpenMode.ForRead);
      var styles = new List<Dictionary<string, object?>>();
      foreach (ObjectId id in table)
      {
        var record = CivilObjectUtils.GetRequiredObject<TextStyleTableRecord>(transaction, id, OpenMode.ForRead);
        styles.Add(new Dictionary<string, object?>
        {
          ["name"] = record.Name,
          ["handle"] = record.Handle.ToString(),
          ["textSize"] = record.TextSize,
          ["xScale"] = record.XScale,
          ["fileName"] = record.FileName,
          ["bigFontFileName"] = record.BigFontFileName,
          ["isVertical"] = record.IsVertical,
          ["isCurrent"] = id == database.Textstyle,
        });
      }

      return new Dictionary<string, object?>
      {
        ["styleCount"] = styles.Count,
        ["styles"] = styles,
      };
    });
  }

  public static Task<object?> CreateTextStyleAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<TextStyleTable>(transaction, database.TextStyleTableId, OpenMode.ForWrite);
      if (table.Has(name))
      {
        if (!overwrite)
        {
          throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Text style '{name}' already exists. Pass overwrite:true.");
        }

        var existing = CivilObjectUtils.GetRequiredObject<TextStyleTableRecord>(transaction, table[name], OpenMode.ForWrite);
        Apply(existing, parameters);
        return Describe(existing, database);
      }

      using var record = new TextStyleTableRecord { Name = name };
      Apply(record, parameters);
      table.Add(record);
      transaction.AddNewlyCreatedDBObject(record, true);
      return Describe(record, database);
    });
  }

  public static Task<object?> UpdateTextStyleAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<TextStyleTable>(transaction, database.TextStyleTableId, OpenMode.ForRead);
      if (!table.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Text style '{name}' was not found.");
      }

      var record = CivilObjectUtils.GetRequiredObject<TextStyleTableRecord>(transaction, table[name], OpenMode.ForWrite);
      Apply(record, parameters);
      return Describe(record, database);
    });
  }

  public static Task<object?> SetCurrentTextStyleAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<TextStyleTable>(transaction, database.TextStyleTableId, OpenMode.ForRead);
      if (!table.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Text style '{name}' was not found.");
      }

      database.Textstyle = table[name];
      return new Dictionary<string, object?> { ["currentStyle"] = name, ["handle"] = table[name].Handle.ToString() };
    });
  }

  public static Task<object?> EditMTextAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var contents = PluginRuntime.GetOptionalString(parameters, "contents");
    var width = PluginRuntime.GetOptionalDouble(parameters, "width");
    var textHeight = PluginRuntime.GetOptionalDouble(parameters, "textHeight");
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg");
    var attachment = PluginRuntime.GetOptionalInt(parameters, "attachment");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var mtext = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForWrite, false) as MText
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference MTEXT.");

      if (!string.IsNullOrEmpty(contents))
      {
        mtext.Contents = contents;
      }

      if (width.HasValue)
      {
        mtext.Width = width.Value;
      }

      if (textHeight.HasValue && textHeight.Value > 0)
      {
        mtext.TextHeight = textHeight.Value;
      }

      if (rotationDeg.HasValue)
      {
        mtext.Rotation = rotationDeg.Value * Math.PI / 180.0;
      }

      if (attachment.HasValue)
      {
        if (attachment.Value < 1 || attachment.Value > 9)
        {
          throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'attachment' must be between 1 and 9 (TopLeft..BottomRight).");
        }

        mtext.Attachment = (AttachmentPoint)attachment.Value;
      }

      if (!string.IsNullOrWhiteSpace(styleName))
      {
        var styleTable = CivilObjectUtils.GetRequiredObject<TextStyleTable>(transaction, database.TextStyleTableId, OpenMode.ForRead);
        if (!styleTable.Has(styleName))
        {
          throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Text style '{styleName}' was not found.");
        }

        mtext.TextStyleId = styleTable[styleName];
      }

      return new Dictionary<string, object?>
      {
        ["handle"] = mtext.Handle.ToString(),
        ["contents"] = mtext.Contents,
        ["width"] = mtext.Width,
        ["textHeight"] = mtext.TextHeight,
        ["attachment"] = (int)mtext.Attachment,
        ["layer"] = mtext.Layer,
      };
    });
  }

  private static void Apply(TextStyleTableRecord record, JsonObject? parameters)
  {
    if (PluginRuntime.GetOptionalDouble(parameters, "textSize") is double textSize && textSize >= 0)
    {
      record.TextSize = textSize;
    }

    if (PluginRuntime.GetOptionalDouble(parameters, "xScale") is double xScale && xScale > 0)
    {
      record.XScale = xScale;
    }

    if (PluginRuntime.GetOptionalString(parameters, "fileName") is string fileName)
    {
      record.FileName = fileName;
    }

    if (PluginRuntime.GetOptionalString(parameters, "bigFontFileName") is string bigFont)
    {
      record.BigFontFileName = bigFont;
    }

    if (PluginRuntime.GetOptionalBool(parameters, "isVertical") is bool vertical)
    {
      record.IsVertical = vertical;
    }
  }

  private static Dictionary<string, object?> Describe(TextStyleTableRecord record, Database database)
    => new()
    {
      ["name"] = record.Name,
      ["handle"] = record.Handle.ToString(),
      ["textSize"] = record.TextSize,
      ["xScale"] = record.XScale,
      ["fileName"] = record.FileName,
      ["bigFontFileName"] = record.BigFontFileName,
      ["isVertical"] = record.IsVertical,
      ["isCurrent"] = record.ObjectId == database.Textstyle,
    };
}
