using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.PlottingServices;
using System.Text.Json.Nodes;
using PlotType = Autodesk.AutoCAD.DatabaseServices.PlotType;

namespace Civil3DMcpPlugin;

public static class PreviewCommands
{
  private static readonly string[] RasterDevices =
  [
    "PublishToWeb PNG.pc3",
    "PublishToWeb JPG.pc3",
  ];

  public static Task<object?> PreviewPngAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var layoutName = PluginRuntime.GetOptionalString(parameters, "layout");
    var requestedDevice = PluginRuntime.GetOptionalString(parameters, "device");
    var requestedMedia = PluginRuntime.GetOptionalString(parameters, "media");
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".png");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var name = string.IsNullOrWhiteSpace(layoutName)
        ? LayoutManager.Current.CurrentLayout
        : layoutName!;
      var layout = GetLayout(database, transaction, name);

      using var settings = new PlotSettings(layout.ModelType);
      settings.CopyFrom(layout);

      var validator = PlotSettingsValidator.Current;
      validator.RefreshLists(settings);

      var device = ResolveRasterDevice(validator, requestedDevice);
      validator.SetPlotConfigurationName(settings, device, string.Empty);

      var media = ResolveMedia(validator, settings, requestedMedia);
      validator.SetCanonicalMediaName(settings, media);
      validator.SetPlotType(settings, PlotType.Layout);

      var info = new PlotInfo { Layout = layout.ObjectId, OverrideSettings = settings };
      var infoValidator = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
      infoValidator.Validate(info);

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
        engine.BeginPage(new PlotPageInfo(), info, true, null);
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
    });
  }

  private static string ResolveRasterDevice(PlotSettingsValidator validator, string? requestedDevice)
  {
    var devices = validator.GetPlotDeviceList().Cast<string>().ToList();
    var candidates = new List<string>();
    if (!string.IsNullOrWhiteSpace(requestedDevice))
    {
      candidates.Add(requestedDevice!);
    }

    candidates.AddRange(RasterDevices);

    foreach (var candidate in candidates)
    {
      var match = devices.FirstOrDefault(device => string.Equals(device, candidate, StringComparison.OrdinalIgnoreCase));
      if (match != null)
      {
        return match;
      }
    }

    var raster = devices
      .Where(device => device.Contains("PublishToWeb", StringComparison.OrdinalIgnoreCase))
      .ToList();
    throw new JsonRpcDispatchException(
      "CIVIL3D.OBJECT_NOT_FOUND",
      raster.Count > 0
        ? $"No PNG plotter found. Raster devices available: {string.Join(", ", raster)}."
        : "No PublishToWeb PNG/JPG plotter is installed. Use plot_to_pdf instead.");
  }

  private static string ResolveMedia(PlotSettingsValidator validator, PlotSettings settings, string? requestedMedia)
  {
    var media = validator.GetCanonicalMediaNameList(settings).Cast<string>().ToList();
    if (media.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", "The raster plotter exposes no media sizes.");
    }

    if (!string.IsNullOrWhiteSpace(requestedMedia))
    {
      var match = media.FirstOrDefault(name => string.Equals(name, requestedMedia, StringComparison.OrdinalIgnoreCase));
      return match ?? throw new JsonRpcDispatchException(
        "CIVIL3D.OBJECT_NOT_FOUND",
        $"Media '{requestedMedia}' is not available for this plotter. Available: {string.Join(", ", media)}.");
    }

    return media.FirstOrDefault(name => name.Contains("1600", StringComparison.Ordinal))
      ?? media.FirstOrDefault(name => name.Contains("Pixels", StringComparison.OrdinalIgnoreCase))
      ?? media[0];
  }

  private static Layout GetLayout(Database database, Transaction transaction, string name)
  {
    var dictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.LayoutDictionaryId, OpenMode.ForRead);
    if (!dictionary.Contains(name))
    {
      throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layout '{name}' was not found.");
    }

    return CivilObjectUtils.GetRequiredObject<Layout>(transaction, dictionary.GetAt(name), OpenMode.ForRead);
  }
}
