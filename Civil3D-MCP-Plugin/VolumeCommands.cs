using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.Civil;
using Autodesk.Civil.DatabaseServices;
using System.Globalization;
using System.Text.Json.Nodes;
using CivilSurface = Autodesk.Civil.DatabaseServices.Surface;
using Table = Autodesk.AutoCAD.DatabaseServices.Table;

namespace Civil3DMcpPlugin;

public static class VolumeCommands
{
  public static Task<object?> CreateVolumeSurfaceAsync(JsonObject? parameters)
  {
    var baseName = PluginRuntime.GetRequiredString(parameters, "baseSurface");
    var comparisonName = PluginRuntime.GetRequiredString(parameters, "comparisonSurface");
    var requestedName = PluginRuntime.GetOptionalString(parameters, "name");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style");
    var description = PluginRuntime.GetOptionalString(parameters, "description");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var baseSurface = CivilObjectUtils.FindSurfaceByName(civilDoc, transaction, baseName, OpenMode.ForRead);
      var comparisonSurface = CivilObjectUtils.FindSurfaceByName(civilDoc, transaction, comparisonName, OpenMode.ForRead);

      if (string.Equals(baseSurface.Name, comparisonSurface.Name, StringComparison.OrdinalIgnoreCase))
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'baseSurface' and 'comparisonSurface' must differ.");
      }

      var name = string.IsNullOrWhiteSpace(requestedName)
        ? $"{baseSurface.Name}_{comparisonSurface.Name}_Volume"
        : requestedName!;

      var existing = FindSurfaceByName(civilDoc, transaction, name);
      if (existing != null)
      {
        if (!existing.IsVolumeSurface)
        {
          throw new JsonRpcDispatchException(
            "CIVIL3D.INVALID_INPUT",
            $"Surface '{name}' exists and is not a volume surface; refusing to replace it.");
        }

        if (!overwrite)
        {
          throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Volume surface '{name}' already exists. Set overwrite=true to rebuild it.");
        }

        CivilObjectUtils.GetRequiredObject<CivilSurface>(transaction, existing.ObjectId, OpenMode.ForWrite).Erase();
      }

      ObjectId surfaceId;
      if (string.IsNullOrWhiteSpace(styleName))
      {
        surfaceId = TinVolumeSurface.Create(name, baseSurface.ObjectId, comparisonSurface.ObjectId);
      }
      else
      {
        var styleId = LookupUtils.GetSurfaceStyleId(civilDoc, transaction, styleName);
        surfaceId = TinVolumeSurface.Create(name, baseSurface.ObjectId, comparisonSurface.ObjectId, styleId);
      }

      var volumeSurface = CivilObjectUtils.GetRequiredObject<TinVolumeSurface>(transaction, surfaceId, OpenMode.ForWrite);
      volumeSurface.Description = string.IsNullOrWhiteSpace(description)
        ? $"base={baseSurface.Name}; comparison={comparisonSurface.Name}"
        : description!;

      var properties = volumeSurface.GetVolumeProperties();
      return new Dictionary<string, object?>
      {
        ["name"] = volumeSurface.Name,
        ["handle"] = surfaceId.Handle.ToString(),
        ["baseSurface"] = baseSurface.Name,
        ["comparisonSurface"] = comparisonSurface.Name,
        ["cutVolume"] = properties.UnadjustedCutVolume,
        ["fillVolume"] = properties.UnadjustedFillVolume,
        ["netVolume"] = properties.UnadjustedNetVolume,
        ["units"] = CivilObjectUtils.VolumeUnits(database),
        ["replaced"] = existing != null,
      };
    });
  }

  public static Task<object?> ListVolumeSurfacesAsync(JsonObject? parameters)
  {
    var limit = Math.Clamp(PluginRuntime.GetOptionalInt(parameters, "limit") ?? 100, 1, 500);

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var surfaces = new List<Dictionary<string, object?>>();
      var total = 0;
      foreach (ObjectId id in civilDoc.GetSurfaceIds())
      {
        if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not TinVolumeSurface volumeSurface)
        {
          continue;
        }

        total++;
        if (surfaces.Count >= limit)
        {
          continue;
        }

        VolumeSurfaceProperties properties;
        try
        {
          properties = volumeSurface.GetVolumeProperties();
        }
        catch (Exception exception)
        {
          surfaces.Add(new Dictionary<string, object?>
          {
            ["name"] = volumeSurface.Name,
            ["handle"] = id.Handle.ToString(),
            ["error"] = exception.Message,
          });
          continue;
        }

        surfaces.Add(new Dictionary<string, object?>
        {
          ["name"] = volumeSurface.Name,
          ["handle"] = id.Handle.ToString(),
          ["description"] = string.IsNullOrWhiteSpace(volumeSurface.Description) ? null : volumeSurface.Description,
          ["cutVolume"] = properties.UnadjustedCutVolume,
          ["fillVolume"] = properties.UnadjustedFillVolume,
          ["netVolume"] = properties.UnadjustedNetVolume,
          ["style"] = volumeSurface.StyleName,
        });
      }

      return new Dictionary<string, object?>
      {
        ["volumeSurfaceCount"] = total,
        ["returnedCount"] = surfaces.Count,
        ["limited"] = total > surfaces.Count,
        ["units"] = CivilObjectUtils.VolumeUnits(database),
        ["surfaces"] = surfaces,
      };
    });
  }

  public static Task<object?> DeleteVolumeSurfaceAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");
    var force = PluginRuntime.GetOptionalBool(parameters, "force") ?? false;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var surface = CivilObjectUtils.FindSurfaceByName(civilDoc, transaction, name, OpenMode.ForWrite);
      if (!surface.IsVolumeSurface && !force)
      {
        throw new JsonRpcDispatchException(
          "CIVIL3D.INVALID_INPUT",
          $"Surface '{name}' is not a volume surface. Pass force=true to delete it anyway.");
      }

      surface.Erase();
      return new Dictionary<string, object?>
      {
        ["name"] = name,
        ["deleted"] = true,
        ["forced"] = force,
      };
    });
  }

  public static Task<object?> BuildVolumeReportTableAsync(JsonObject? parameters)
  {
    var x = PluginRuntime.GetRequiredDouble(parameters, "x");
    var y = PluginRuntime.GetRequiredDouble(parameters, "y");
    var baseName = PluginRuntime.GetOptionalString(parameters, "baseSurface");
    var comparisonName = PluginRuntime.GetOptionalString(parameters, "comparisonSurface");
    var requestedNames = ReadStringArray(parameters, "surfaces");
    var styleName = PluginRuntime.GetOptionalString(parameters, "style") ?? "Standard";
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var rowHeight = PluginRuntime.GetOptionalDouble(parameters, "rowHeight");
    var columnWidth = PluginRuntime.GetOptionalDouble(parameters, "columnWidth");

    if ((baseName == null) != (comparisonName == null))
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "Pass both 'baseSurface' and 'comparisonSurface', or neither of them.");
    }

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var units = CivilObjectUtils.VolumeUnits(database);
      var rows = new List<(string Name, double Cut, double Fill, double Net)>();

      foreach (var volumeSurface in CollectVolumeSurfaces(civilDoc, transaction))
      {
        if (requestedNames.Count > 0 &&
            !requestedNames.Any(name => string.Equals(name, volumeSurface.Name, StringComparison.OrdinalIgnoreCase)))
        {
          continue;
        }

        var properties = volumeSurface.GetVolumeProperties();
        rows.Add((volumeSurface.Name, properties.UnadjustedCutVolume, properties.UnadjustedFillVolume, properties.UnadjustedNetVolume));
      }

      if (baseName != null)
      {
        var baseSurface = CivilObjectUtils.FindSurfaceByName(civilDoc, transaction, baseName!, OpenMode.ForRead);
        var comparisonSurface = CivilObjectUtils.FindSurfaceByName(civilDoc, transaction, comparisonName!, OpenMode.ForRead);
        var temporaryName = $"MCP_TMP_VOLUME_{Guid.NewGuid():N}";
        var temporaryId = TinVolumeSurface.Create(temporaryName, baseSurface.ObjectId, comparisonSurface.ObjectId);
        var temporary = CivilObjectUtils.GetRequiredObject<TinVolumeSurface>(transaction, temporaryId, OpenMode.ForWrite);
        var properties = temporary.GetVolumeProperties();
        temporary.Erase();
        rows.Add(($"{baseSurface.Name} / {comparisonSurface.Name}", properties.UnadjustedCutVolume, properties.UnadjustedFillVolume, properties.UnadjustedNetVolume));
      }

      if (rows.Count == 0)
      {
        throw new JsonRpcDispatchException(
          "CIVIL3D.OBJECT_NOT_FOUND",
          "No volume surfaces matched. Create one with volume_surface_create or pass baseSurface/comparisonSurface.");
      }

      var headers = new[] { "Поверхность", "Выемка", "Насыпь", "Нетто", "Ед." };
      var styleDictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.TableStyleDictionaryId, OpenMode.ForRead);
      if (!styleDictionary.Contains(styleName))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Table style '{styleName}' was not found.");
      }

      var table = new Table { TableStyle = styleDictionary.GetAt(styleName) };
      table.SetSize(rows.Count + 1, headers.Length);
      table.Position = new Point3d(x, y, 0d);
      if (rowHeight.HasValue && rowHeight.Value > 0)
      {
        table.SetRowHeight(rowHeight.Value);
      }

      if (columnWidth.HasValue && columnWidth.Value > 0)
      {
        table.SetColumnWidth(columnWidth.Value);
      }

      for (var column = 0; column < headers.Length; column++)
      {
        table.Cells[0, column].TextString = headers[column];
      }

      for (var index = 0; index < rows.Count; index++)
      {
        var row = rows[index];
        table.Cells[index + 1, 0].TextString = row.Name;
        table.Cells[index + 1, 1].TextString = FormatVolume(row.Cut);
        table.Cells[index + 1, 2].TextString = FormatVolume(row.Fill);
        table.Cells[index + 1, 3].TextString = FormatVolume(row.Net);
        table.Cells[index + 1, 4].TextString = units;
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
        ["rows"] = rows.Count + 1,
        ["dataRows"] = rows.Count,
        ["columns"] = headers.Length,
        ["units"] = units,
        ["layer"] = table.Layer,
      };
    });
  }

  private static List<TinVolumeSurface> CollectVolumeSurfaces(
    Autodesk.Civil.ApplicationServices.CivilDocument civilDoc,
    Transaction transaction)
  {
    var surfaces = new List<TinVolumeSurface>();
    foreach (ObjectId id in civilDoc.GetSurfaceIds())
    {
      if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not TinVolumeSurface volumeSurface)
      {
        continue;
      }

      surfaces.Add(volumeSurface);
    }

    return surfaces;
  }

  private static CivilSurface? FindSurfaceByName(
    Autodesk.Civil.ApplicationServices.CivilDocument civilDoc,
    Transaction transaction,
    string name)
  {
    foreach (ObjectId id in civilDoc.GetSurfaceIds())
    {
      if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not CivilSurface surface)
      {
        continue;
      }

      if (string.Equals(surface.Name, name, StringComparison.OrdinalIgnoreCase))
      {
        return surface;
      }
    }

    return null;
  }

  private static List<string> ReadStringArray(JsonObject? parameters, string name)
  {
    var node = PluginRuntime.GetParameter(parameters, name) as JsonArray;
    return node?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
  }

  private static string FormatVolume(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
