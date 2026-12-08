using Autodesk.AutoCAD.DatabaseServices;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class TextFindCommands
{
  public static Task<object?> FindReplaceTextAsync(JsonObject? parameters)
  {
    var find = PluginRuntime.GetRequiredString(parameters, "find");
    var replace = PluginRuntime.GetOptionalString(parameters, "replace") ?? string.Empty;
    var caseSensitive = PluginRuntime.GetOptionalBool(parameters, "caseSensitive") ?? false;
    var layerFilter = PluginRuntime.GetOptionalString(parameters, "layer");
    var blockFilter = PluginRuntime.GetOptionalString(parameters, "blockName");
    var includeAttributes = PluginRuntime.GetOptionalBool(parameters, "includeAttributes") ?? true;
    var includeMText = PluginRuntime.GetOptionalBool(parameters, "includeMText") ?? true;
    var includeText = PluginRuntime.GetOptionalBool(parameters, "includeText") ?? true;
    var handles = ReadHandles(parameters);
    var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    if (string.IsNullOrEmpty(find))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'find' must be a non-empty string.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForRead);
      var handleSet = handles.Count > 0 ? new HashSet<string>(handles, StringComparer.OrdinalIgnoreCase) : null;
      var textChanged = 0;
      var mtextChanged = 0;
      var attributeChanged = 0;
      var replacements = 0;
      var entityHandles = new List<string>();

      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased)
        {
          continue;
        }

        var dbObject = transaction.GetObject(id, OpenMode.ForRead, false);
        if (dbObject is not Entity entity || entity.IsErased)
        {
          continue;
        }

        if (!string.IsNullOrWhiteSpace(layerFilter) &&
            !string.Equals(entity.Layer, layerFilter, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        if (dbObject is DBText text && includeText)
        {
          if (handleSet != null && !handleSet.Contains(entity.Handle.ToString()))
          {
            continue;
          }

          var content = text.TextString;
          var matches = CountOccurrences(content, find, comparison);
          if (matches > 0)
          {
            text.UpgradeOpen();
            text.TextString = content.Replace(find, replace, comparison);
            textChanged++;
            replacements += matches;
            entityHandles.Add(entity.Handle.ToString());
          }

          continue;
        }

        if (dbObject is MText mtext && includeMText)
        {
          if (handleSet != null && !handleSet.Contains(entity.Handle.ToString()))
          {
            continue;
          }

          var content = mtext.Contents;
          var matches = CountOccurrences(content, find, comparison);
          if (matches > 0)
          {
            mtext.UpgradeOpen();
            mtext.Contents = content.Replace(find, replace, comparison);
            mtextChanged++;
            replacements += matches;
            entityHandles.Add(entity.Handle.ToString());
          }

          continue;
        }

        if (dbObject is BlockReference reference && includeAttributes)
        {
          var blockRecord = transaction.GetObject(reference.BlockTableRecord, OpenMode.ForRead, false) as BlockTableRecord;
          var blockName = blockRecord?.Name ?? reference.Name;
          if (!string.IsNullOrWhiteSpace(blockFilter) &&
              !string.Equals(blockName, blockFilter, StringComparison.OrdinalIgnoreCase))
          {
            continue;
          }

          foreach (ObjectId attributeId in reference.AttributeCollection)
          {
            if (transaction.GetObject(attributeId, OpenMode.ForRead, false) is not AttributeReference attribute)
            {
              continue;
            }

            var content = attribute.TextString;
            var matches = CountOccurrences(content, find, comparison);
            if (matches == 0)
            {
              continue;
            }

            attribute.UpgradeOpen();
            attribute.TextString = content.Replace(find, replace, comparison);
            attributeChanged++;
            replacements += matches;
            entityHandles.Add(reference.Handle.ToString());
          }
        }
      }

      return new Dictionary<string, object?>
      {
        ["replacements"] = replacements,
        ["textObjects"] = textChanged,
        ["mtextObjects"] = mtextChanged,
        ["attributeValues"] = attributeChanged,
        ["handles"] = entityHandles.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
      };
    });
  }

  private static int CountOccurrences(string content, string find, StringComparison comparison)
  {
    if (content.Length == 0 || find.Length == 0 || content.Length < find.Length)
    {
      return 0;
    }

    var count = 0;
    var index = 0;
    while (index <= content.Length - find.Length)
    {
      var found = content.IndexOf(find, index, comparison);
      if (found < 0)
      {
        break;
      }

      count++;
      index = found + find.Length;
    }

    return count;
  }

  private static List<string> ReadHandles(JsonObject? parameters)
  {
    var node = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    return node?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
  }

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
