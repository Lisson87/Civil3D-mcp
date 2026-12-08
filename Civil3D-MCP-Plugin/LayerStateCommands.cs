using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class LayerStateCommands
{
  private static readonly object Sync = new();
  private static readonly Dictionary<string, string> States = new(StringComparer.OrdinalIgnoreCase);

  public static Task<object?> SaveLayerStateAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      var linetypes = CivilObjectUtils.GetRequiredObject<LinetypeTable>(transaction, database.LinetypeTableId, OpenMode.ForRead);
      var snapshot = new JsonArray();

      foreach (ObjectId id in table)
      {
        var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, id, OpenMode.ForRead);
        var linetypeName = CivilObjectUtils.GetRequiredObject<LinetypeTableRecord>(transaction, record.LinetypeObjectId, OpenMode.ForRead).Name;
        snapshot.Add(new JsonObject
        {
          ["name"] = record.Name,
          ["frozen"] = record.IsFrozen,
          ["off"] = record.IsOff,
          ["locked"] = record.IsLocked,
          ["colorIndex"] = record.Color.ColorIndex,
          ["lineweight"] = (int)record.LineWeight,
          ["linetype"] = linetypeName,
          ["plottable"] = record.IsPlottable,
          ["description"] = record.Description,
        });
      }

      var json = snapshot.ToJsonString();
      lock (Sync)
      {
        States[name] = json;
      }

      return new Dictionary<string, object?>
      {
        ["name"] = name,
        ["layerCount"] = snapshot.Count,
        ["bytes"] = json.Length,
      };
    });
  }

  public static Task<object?> ListLayerStatesAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      List<string> names;
      lock (Sync)
      {
        names = States.Keys.OrderBy(item => item, StringComparer.OrdinalIgnoreCase).ToList();
      }

      return new Dictionary<string, object?>
      {
        ["stateCount"] = names.Count,
        ["states"] = names,
        ["note"] = "Layer states are kept in the plugin process and are lost when Civil 3D restarts.",
      };
    });
  }

  public static Task<object?> RestoreLayerStateAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    string json;
    lock (Sync)
    {
      if (!States.TryGetValue(name, out json!))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layer state '{name}' was not found. Save it first.");
      }
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var snapshot = JsonNode.Parse(json) as JsonArray
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Layer state '{name}' is corrupted.");
      var table = CivilObjectUtils.GetRequiredObject<LayerTable>(transaction, database.LayerTableId, OpenMode.ForRead);
      var linetypes = CivilObjectUtils.GetRequiredObject<LinetypeTable>(transaction, database.LinetypeTableId, OpenMode.ForRead);

      var applied = 0;
      var missing = new List<string>();
      foreach (var node in snapshot)
      {
        if (node is not JsonObject item)
        {
          continue;
        }

        var layerName = item["name"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(layerName) || !table.Has(layerName!))
        {
          if (!string.IsNullOrWhiteSpace(layerName))
          {
            missing.Add(layerName!);
          }

          continue;
        }

        var record = CivilObjectUtils.GetRequiredObject<LayerTableRecord>(transaction, table[layerName!], OpenMode.ForWrite);
        if (item["frozen"] is JsonNode frozen) record.IsFrozen = frozen.GetValue<bool>();
        if (item["off"] is JsonNode off) record.IsOff = off.GetValue<bool>();
        if (item["locked"] is JsonNode locked) record.IsLocked = locked.GetValue<bool>();
        if (item["colorIndex"] is JsonNode colorIndex)
        {
          record.Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex.GetValue<short>());
        }

        if (item["lineweight"] is JsonNode lineweight) record.LineWeight = (LineWeight)lineweight.GetValue<int>();
        if (item["plottable"] is JsonNode plottable) record.IsPlottable = plottable.GetValue<bool>();
        if (item["description"] is JsonNode description) record.Description = description.GetValue<string>();
        if (item["linetype"] is JsonNode linetype)
        {
          var linetypeName = linetype.GetValue<string>();
          if (!string.IsNullOrWhiteSpace(linetypeName) && linetypes.Has(linetypeName))
          {
            record.LinetypeObjectId = linetypes[linetypeName];
          }
        }

        applied++;
      }

      return new Dictionary<string, object?>
      {
        ["name"] = name,
        ["appliedLayers"] = applied,
        ["missingLayers"] = missing,
      };
    });
  }
}
