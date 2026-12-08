using Autodesk.AutoCAD.DatabaseServices;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class DataExtractionCommands
{
  public static Task<object?> ExportAttributesCsvAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var blockFilter = PluginRuntime.GetOptionalString(parameters, "blockName");
    var layerFilter = PluginRuntime.GetOptionalString(parameters, "layer");
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".csv");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

      var builder = new StringBuilder();
      builder.AppendLine("block,handle,x,y,tag,value");
      var blockCount = 0;
      var attributeCount = 0;
      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased)
        {
          continue;
        }

        if (transaction.GetObject(id, OpenMode.ForRead, false) is not BlockReference reference || reference.IsErased)
        {
          continue;
        }

        var blockRecord = transaction.GetObject(reference.BlockTableRecord, OpenMode.ForRead, false) as BlockTableRecord;
        var blockName = blockRecord?.Name ?? reference.Name;
        if (!string.IsNullOrWhiteSpace(blockFilter) &&
            !string.Equals(blockName, blockFilter, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        if (!string.IsNullOrWhiteSpace(layerFilter) &&
            !string.Equals(reference.Layer, layerFilter, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        var matchedBlock = false;
        foreach (ObjectId attributeId in reference.AttributeCollection)
        {
          var attribute = transaction.GetObject(attributeId, OpenMode.ForRead, false) as AttributeReference;
          if (attribute == null)
          {
            continue;
          }

          builder.Append(Escape(blockName)).Append(',')
            .Append(Escape(reference.Handle.ToString())).Append(',')
            .Append(reference.Position.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(reference.Position.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(Escape(attribute.Tag)).Append(',')
            .Append(Escape(attribute.TextString)).AppendLine();
          attributeCount++;
          matchedBlock = true;
        }

        if (matchedBlock)
        {
          blockCount++;
        }
      }

      FileBoundary.WriteAllTextAtomic(path, builder.ToString(), new UTF8Encoding(true), overwrite, ".csv");

      return new Dictionary<string, object?>
      {
        ["path"] = path,
        ["blockCount"] = blockCount,
        ["attributeCount"] = attributeCount,
        ["layer"] = layerFilter,
      };
    });
  }

  private static string Escape(string value)
  {
    if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
    {
      return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    return value;
  }
}
