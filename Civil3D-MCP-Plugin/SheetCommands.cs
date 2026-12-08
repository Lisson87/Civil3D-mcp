using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class SheetCommands
{
  public static Task<object?> ListLayoutsAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var dictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.LayoutDictionaryId, OpenMode.ForRead);
      var layouts = new List<Dictionary<string, object?>>();
      var current = LayoutManager.Current.CurrentLayout;
      foreach (DBDictionaryEntry entry in dictionary)
      {
        var layout = transaction.GetObject(entry.Value, OpenMode.ForRead, false) as Layout;
        if (layout == null)
        {
          continue;
        }

        layouts.Add(new Dictionary<string, object?>
        {
          ["name"] = layout.LayoutName,
          ["handle"] = layout.Handle.ToString(),
          ["isCurrent"] = string.Equals(layout.LayoutName, current, StringComparison.OrdinalIgnoreCase),
        });
      }

      return new Dictionary<string, object?>
      {
        ["layoutCount"] = layouts.Count,
        ["currentLayout"] = current,
        ["layouts"] = layouts,
      };
    });
  }

  public static Task<object?> CreateLayoutAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var dictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.LayoutDictionaryId, OpenMode.ForRead);
      if (dictionary.Contains(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Layout '{name}' already exists.");
      }

      var id = LayoutManager.Current.CreateLayout(name);
      return new Dictionary<string, object?>
      {
        ["name"] = name,
        ["handle"] = id.Handle.ToString(),
      };
    });
  }

  public static Task<object?> CopyLayoutAsync(JsonObject? parameters)
  {
    var source = PluginRuntime.GetRequiredString(parameters, "source");
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var dictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.LayoutDictionaryId, OpenMode.ForRead);
      if (!dictionary.Contains(source))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Source layout '{source}' was not found.");
      }

      if (dictionary.Contains(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Layout '{name}' already exists.");
      }

      LayoutManager.Current.CopyLayout(source, name);
      return new Dictionary<string, object?>
      {
        ["source"] = source,
        ["name"] = name,
      };
    });
  }

  public static Task<object?> CreateViewportAsync(JsonObject? parameters)
  {
    var layoutName = PluginRuntime.GetOptionalString(parameters, "layout");
    var centerX = PluginRuntime.GetRequiredDouble(parameters, "centerX");
    var centerY = PluginRuntime.GetRequiredDouble(parameters, "centerY");
    var width = PluginRuntime.GetRequiredDouble(parameters, "width");
    var height = PluginRuntime.GetRequiredDouble(parameters, "height");
    var viewCenterX = PluginRuntime.GetOptionalDouble(parameters, "viewCenterX") ?? 0d;
    var viewCenterY = PluginRuntime.GetOptionalDouble(parameters, "viewCenterY") ?? 0d;
    var viewHeight = PluginRuntime.GetOptionalDouble(parameters, "viewHeight") ?? height;
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale");
    var locked = PluginRuntime.GetOptionalBool(parameters, "locked") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var targetLayout = string.IsNullOrWhiteSpace(layoutName) ? LayoutManager.Current.CurrentLayout : layoutName!;
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      if (!blockTable.Has(targetLayout))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Paper space block for layout '{targetLayout}' was not found.");
      }

      var paperSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[targetLayout], OpenMode.ForWrite);
      using var viewport = new Viewport
      {
        CenterPoint = new Point3d(centerX, centerY, 0d),
        Width = width,
        Height = height,
        ViewCenter = new Point2d(viewCenterX, viewCenterY),
        ViewHeight = viewHeight,
        Locked = locked,
      };

      if (scale.HasValue && scale.Value > 0)
      {
        viewport.CustomScale = scale.Value;
      }

      paperSpace.AppendEntity(viewport);
      transaction.AddNewlyCreatedDBObject(viewport, true);

      return new Dictionary<string, object?>
      {
        ["handle"] = viewport.Handle.ToString(),
        ["layout"] = targetLayout,
        ["width"] = width,
        ["height"] = height,
        ["viewHeight"] = viewHeight,
        ["customScale"] = scale,
        ["locked"] = locked,
      };
    });
  }
}
