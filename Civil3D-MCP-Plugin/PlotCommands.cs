using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.PlottingServices;
using System.Text.Json.Nodes;
using PlotType = Autodesk.AutoCAD.DatabaseServices.PlotType;

namespace Civil3DMcpPlugin;

public static class PlotCommands
{
  public static Task<object?> PageSetupAsync(JsonObject? parameters)
  {
    var layoutName = PluginRuntime.GetRequiredString(parameters, "layout");
    var device = PluginRuntime.GetOptionalString(parameters, "device");
    var media = PluginRuntime.GetOptionalString(parameters, "media");
    var units = ParseUnits(PluginRuntime.GetOptionalString(parameters, "units"));
    var rotation = ParseRotation(PluginRuntime.GetOptionalDouble(parameters, "rotationDeg"));
    var plotType = ParsePlotType(PluginRuntime.GetOptionalString(parameters, "plotType"));

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var layout = GetLayout(database, transaction, layoutName, OpenMode.ForWrite);
      var validator = PlotSettingsValidator.Current;
      validator.RefreshLists(layout);

      var applied = new List<string>();
      if (!string.IsNullOrWhiteSpace(device))
      {
        validator.SetPlotConfigurationName(layout, device!, media ?? string.Empty);
        applied.Add("device");
      }

      if (!string.IsNullOrWhiteSpace(media))
      {
        validator.SetCanonicalMediaName(layout, media!);
        applied.Add("media");
      }

      if (units.HasValue)
      {
        validator.SetPlotPaperUnits(layout, units.Value);
        applied.Add("units");
      }

      if (rotation.HasValue)
      {
        validator.SetPlotRotation(layout, rotation.Value);
        applied.Add("rotation");
      }

      if (plotType.HasValue)
      {
        validator.SetPlotType(layout, plotType.Value);
        applied.Add("plotType");
      }

      return new Dictionary<string, object?>
      {
        ["layout"] = layout.LayoutName,
        ["device"] = layout.PlotConfigurationName,
        ["media"] = layout.CanonicalMediaName,
        ["units"] = layout.PlotPaperUnits.ToString(),
        ["rotation"] = layout.PlotRotation.ToString(),
        ["plotType"] = layout.PlotType.ToString(),
        ["applied"] = applied,
      };
    });
  }

  public static Task<object?> PlotToPdfAsync(JsonObject? parameters)
  {
    var layoutName = PluginRuntime.GetRequiredString(parameters, "layout");
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var dryRun = PluginRuntime.GetOptionalBool(parameters, "dryRun") ?? false;
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".pdf");

    var device = PluginRuntime.GetOptionalString(parameters, "device");
    var media = PluginRuntime.GetOptionalString(parameters, "media");
    var units = ParseUnits(PluginRuntime.GetOptionalString(parameters, "units"));
    var rotation = ParseRotation(PluginRuntime.GetOptionalDouble(parameters, "rotationDeg"));

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var layout = GetLayout(database, transaction, layoutName, OpenMode.ForRead);
      var result = PlotOne(doc, database, layout, path, device, media, units, rotation, overwrite, dryRun);
      return result;
    });
  }

  public static Task<object?> PublishPdfAsync(JsonObject? parameters)
  {
    var namesNode = PluginRuntime.GetParameter(parameters, "layouts") as JsonArray;
    var layoutNames = namesNode?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    if (layoutNames.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'layouts' must contain at least one layout name.");
    }

    var directory = PluginRuntime.GetRequiredString(parameters, "directory");
    if (!Path.IsPathFullyQualified(directory))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "The output directory must be absolute.");
    }

    var prefix = PluginRuntime.GetOptionalString(parameters, "prefix");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var dryRun = PluginRuntime.GetOptionalBool(parameters, "dryRun") ?? false;
    var device = PluginRuntime.GetOptionalString(parameters, "device");
    var media = PluginRuntime.GetOptionalString(parameters, "media");
    var units = ParseUnits(PluginRuntime.GetOptionalString(parameters, "units"));
    var rotation = ParseRotation(PluginRuntime.GetOptionalDouble(parameters, "rotationDeg"));

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var drawingName = Path.GetFileNameWithoutExtension(database.Filename ?? "drawing");
      var basePrefix = string.IsNullOrWhiteSpace(prefix) ? drawingName : prefix!;
      var sheets = new List<Dictionary<string, object?>>();
      foreach (var layoutName in layoutNames)
      {
        try
        {
          var layout = GetLayout(database, transaction, layoutName, OpenMode.ForRead);
          var fileName = $"{Sanitize(basePrefix)}_{Sanitize(layoutName)}.pdf";
          var path = FileBoundary.ResolveExportPath(Path.Combine(directory, fileName), overwrite, ".pdf");
          sheets.Add(PlotOne(doc, database, layout, path, device, media, units, rotation, overwrite, dryRun));
        }
        catch (Exception exception)
        {
          sheets.Add(new Dictionary<string, object?>
          {
            ["layout"] = layoutName,
            ["ok"] = false,
            ["error"] = exception.Message,
          });
        }
      }

      return new Dictionary<string, object?>
      {
        ["requestedCount"] = layoutNames.Count,
        ["succeededCount"] = sheets.Count(sheet => sheet.TryGetValue("ok", out var ok) && ok is true),
        ["dryRun"] = dryRun,
        ["sheets"] = sheets,
      };
    });
  }

  private static Dictionary<string, object?> PlotOne(
    Autodesk.AutoCAD.ApplicationServices.Document doc,
    Database database,
    Layout layout,
    string path,
    string? device,
    string? media,
    PlotPaperUnit? units,
    PlotRotation? rotation,
    bool overwrite,
    bool dryRun)
  {
    using var settings = new PlotSettings(layout.ModelType);
    settings.CopyFrom(layout);

    var validator = PlotSettingsValidator.Current;
    validator.RefreshLists(settings);
    if (!string.IsNullOrWhiteSpace(device))
    {
      validator.SetPlotConfigurationName(settings, device!, media ?? string.Empty);
    }

    if (!string.IsNullOrWhiteSpace(media))
    {
      validator.SetCanonicalMediaName(settings, media!);
    }

    if (units.HasValue)
    {
      validator.SetPlotPaperUnits(settings, units.Value);
    }

    if (rotation.HasValue)
    {
      validator.SetPlotRotation(settings, rotation.Value);
    }

    validator.SetPlotType(settings, PlotType.Layout);

    var info = new PlotInfo { Layout = layout.ObjectId, OverrideSettings = settings };
    var infoValidator = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
    infoValidator.Validate(info);

    if (dryRun)
    {
      return new Dictionary<string, object?>
      {
        ["layout"] = layout.LayoutName,
        ["ok"] = true,
        ["dryRun"] = true,
        ["path"] = path,
        ["device"] = settings.PlotConfigurationName,
        ["media"] = settings.CanonicalMediaName,
      };
    }

    if (File.Exists(path) && overwrite)
    {
      File.Delete(path);
    }

    var documentName = Path.GetFileNameWithoutExtension(database.Filename ?? "drawing");
    using var engine = PlotFactory.CreatePublishEngine();
    engine.BeginPlot(null, null);
    try
    {
      engine.BeginDocument(info, documentName, null, 1, true, path);
      var page = new PlotPageInfo();
      engine.BeginPage(page, info, true, null);
      engine.BeginGenerateGraphics(null);
      engine.EndGenerateGraphics(null);
      engine.EndPage(null);
      engine.EndDocument(null);
    }
    finally
    {
      engine.EndPlot(null);
    }

    return new Dictionary<string, object?>
    {
      ["layout"] = layout.LayoutName,
      ["ok"] = File.Exists(path),
      ["path"] = path,
      ["device"] = settings.PlotConfigurationName,
      ["media"] = settings.CanonicalMediaName,
      ["sizeBytes"] = File.Exists(path) ? new FileInfo(path).Length : 0,
    };
  }

  private static Layout GetLayout(Database database, Transaction transaction, string name, OpenMode mode)
  {
    var dictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.LayoutDictionaryId, OpenMode.ForRead);
    if (!dictionary.Contains(name))
    {
      throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layout '{name}' was not found.");
    }

    return CivilObjectUtils.GetRequiredObject<Layout>(transaction, dictionary.GetAt(name), mode);
  }

  private static PlotPaperUnit? ParseUnits(string? value)
  {
    if (string.IsNullOrWhiteSpace(value))
    {
      return null;
    }

    return value.Trim().ToLowerInvariant() switch
    {
      "mm" or "millimeters" => PlotPaperUnit.Millimeters,
      "inch" or "inches" => PlotPaperUnit.Inches,
      "pixel" or "pixels" => PlotPaperUnit.Pixels,
      _ => throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Unknown paper units '{value}'. Use mm, inches or pixels."),
    };
  }

  private static PlotRotation? ParseRotation(double? degrees)
  {
    if (!degrees.HasValue)
    {
      return null;
    }

    return ((int)Math.Round(degrees.Value / 90.0) * 90 % 360) switch
    {
      90 => PlotRotation.Degrees090,
      180 => PlotRotation.Degrees180,
      270 => PlotRotation.Degrees270,
      _ => PlotRotation.Degrees000,
    };
  }

  private static PlotType? ParsePlotType(string? value)
  {
    if (string.IsNullOrWhiteSpace(value))
    {
      return null;
    }

    return value.Trim().ToLowerInvariant() switch
    {
      "layout" => PlotType.Layout,
      "extents" => PlotType.Extents,
      "limits" => PlotType.Limits,
      "display" => PlotType.Display,
      "view" => PlotType.View,
      "window" => PlotType.Window,
      _ => throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Unknown plot type '{value}'."),
    };
  }

  private static string Sanitize(string value)
  {
    var invalid = Path.GetInvalidFileNameChars();
    var cleaned = new string(value.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
    return string.IsNullOrWhiteSpace(cleaned) ? "sheet" : cleaned.Trim();
  }
}
