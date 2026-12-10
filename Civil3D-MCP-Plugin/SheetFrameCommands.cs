using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;
using App = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Civil3DMcpPlugin;

public static class SheetFrameCommands
{
  public static Task<object?> SheetsFromFramesAsync(JsonObject? parameters)
  {
    var frameLayer = PluginRuntime.GetOptionalString(parameters, "frameLayer");
    var namePrefix = PluginRuntime.GetOptionalString(parameters, "namePrefix") ?? "Лист";
    var requestedScale = PluginRuntime.GetOptionalDouble(parameters, "scale");
    var locked = PluginRuntime.GetOptionalBool(parameters, "locked") ?? true;
    var maxFrames = Math.Clamp(PluginRuntime.GetOptionalInt(parameters, "maxFrames") ?? 20, 1, 100);
    var minArea = PluginRuntime.GetOptionalDouble(parameters, "minArea") ?? 0d;
    var onExisting = (PluginRuntime.GetOptionalString(parameters, "onExisting") ?? "skip").Trim().ToLowerInvariant();

    if (onExisting is not ("skip" or "error"))
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'onExisting' must be skip or error.");
    }

    if (requestedScale.HasValue && requestedScale.Value <= 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'scale' must be positive.");
    }

    return CivilExecution.ExecuteInCommandContextAsync<object?>(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");
      using var documentLock = doc.LockDocument();
      var database = doc.Database;

      var frames = new List<(double MinX, double MinY, double MaxX, double MaxY)>();
      using (var transaction = database.TransactionManager.StartTransaction())
      {
        var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
        var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

        foreach (ObjectId id in modelSpace)
        {
          if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not Polyline polyline || polyline.IsErased)
          {
            continue;
          }

          if (!polyline.Closed)
          {
            continue;
          }

          if (!string.IsNullOrWhiteSpace(frameLayer) &&
              !string.Equals(polyline.Layer, frameLayer, StringComparison.OrdinalIgnoreCase))
          {
            continue;
          }

          Extents3d extents;
          try
          {
            extents = polyline.GeometricExtents;
          }
          catch
          {
            continue;
          }

          var area = (extents.MaxPoint.X - extents.MinPoint.X) * (extents.MaxPoint.Y - extents.MinPoint.Y);
          if (area <= 0 || area < minArea)
          {
            continue;
          }

          frames.Add((extents.MinPoint.X, extents.MinPoint.Y, extents.MaxPoint.X, extents.MaxPoint.Y));
        }

        transaction.Commit();
      }

      frames = frames
        .OrderBy(frame => Math.Round(frame.MinY, 3))
        .ThenBy(frame => Math.Round(frame.MinX, 3))
        .Take(maxFrames)
        .ToList();

      if (frames.Count == 0)
      {
        throw new JsonRpcDispatchException(
          "CIVIL3D.OBJECT_NOT_FOUND",
          "No closed polylines that look like sheet frames were found in model space.");
      }

      var created = new List<(string Name, (double MinX, double MinY, double MaxX, double MaxY) Frame)>();
      var skipped = new List<string>();
      var index = 0;

      foreach (var frame in frames)
      {
        index++;
        var name = $"{namePrefix} {index}".Trim();
        if (LayoutManager.Current.LayoutExists(name))
        {
          if (onExisting == "error")
          {
            throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", $"Layout '{name}' already exists.");
          }

          skipped.Add(name);
          continue;
        }

        LayoutManager.Current.CreateLayout(name);
        created.Add((name, frame));
      }

      var results = new List<Dictionary<string, object?>>();
      using (var transaction = database.TransactionManager.StartTransaction())
      {
        var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);

        foreach (var (name, frame) in created)
        {
          if (!blockTable.Has(name))
          {
            skipped.Add(name);
            continue;
          }

          var paperSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[name], OpenMode.ForWrite);
          var layout = CivilObjectUtils.GetRequiredObject<Layout>(transaction, LayoutManager.Current.GetLayoutId(name), OpenMode.ForRead);

          var paper = layout.PlotPaperSize;
          var paperWidth = Math.Abs(paper.X);
          var paperHeight = Math.Abs(paper.Y);
          if (paperWidth <= 0 || paperHeight <= 0)
          {
            paperWidth = 420d;
            paperHeight = 297d;
          }

          var margin = Math.Min(10d, Math.Min(paperWidth, paperHeight) / 10d);
          var viewportWidth = paperWidth - margin * 2d;
          var viewportHeight = paperHeight - margin * 2d;
          var centerPaper = new Point3d(paperWidth / 2d, paperHeight / 2d, 0d);

          var frameWidth = Math.Max(frame.MaxX - frame.MinX, 1e-6);
          var frameHeight = Math.Max(frame.MaxY - frame.MinY, 1e-6);
          var scale = requestedScale ?? Math.Min(viewportWidth / frameWidth, viewportHeight / frameHeight);

          using var viewport = new Viewport
          {
            CenterPoint = centerPaper,
            Width = viewportWidth,
            Height = viewportHeight,
            ViewCenter = new Point2d((frame.MinX + frame.MaxX) / 2d, (frame.MinY + frame.MaxY) / 2d),
            ViewHeight = viewportHeight / scale,
            Locked = locked,
          };

          paperSpace.AppendEntity(viewport);
          transaction.AddNewlyCreatedDBObject(viewport, true);
          results.Add(new Dictionary<string, object?>
          {
            ["layout"] = name,
            ["viewportHandle"] = viewport.Handle.ToString(),
            ["scale"] = scale,
            ["frameWidth"] = frameWidth,
            ["frameHeight"] = frameHeight,
          });
        }

        transaction.Commit();
      }

      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["frameCount"] = frames.Count,
        ["createdCount"] = results.Count,
        ["skipped"] = skipped,
        ["sheets"] = results,
      });
    });
  }

  public static Task<object?> ValidateSheetAsync(JsonObject? parameters)
  {
    var namesNode = PluginRuntime.GetParameter(parameters, "layouts") as JsonArray;
    var requestedLayouts = namesNode?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    var minTextHeight = PluginRuntime.GetOptionalDouble(parameters, "minTextHeight") ?? 0d;
    var requireViewport = PluginRuntime.GetOptionalBool(parameters, "requireViewport") ?? true;

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var layoutDictionary = CivilObjectUtils.GetRequiredObject<DBDictionary>(transaction, database.LayoutDictionaryId, OpenMode.ForRead);

      var names = requestedLayouts.Count > 0
        ? requestedLayouts
        : layoutDictionary
          .Cast<DBDictionaryEntry>()
          .Select(entry => entry.Key)
          .Where(name => !string.Equals(name, "Model", StringComparison.OrdinalIgnoreCase))
          .ToList();

      var layouts = new List<Dictionary<string, object?>>();
      var totalIssues = 0;

      foreach (var name in names)
      {
        if (!layoutDictionary.Contains(name))
        {
          throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"Layout '{name}' was not found.");
        }

        var issues = new List<string>();
        var unlocked = new List<string>();
        var viewportCount = 0;
        var textCount = 0;

        if (!blockTable.Has(name))
        {
          issues.Add("paper space block is missing");
        }
        else
        {
          var paperSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[name], OpenMode.ForRead);
          foreach (ObjectId id in paperSpace)
          {
            if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not Entity entity || entity.IsErased)
            {
              continue;
            }

            switch (entity)
            {
              case Viewport viewport when viewport.Number != 1:
                viewportCount++;
                if (!viewport.Locked)
                {
                  unlocked.Add(viewport.Handle.ToString());
                }

                break;
              case DBText:
              case MText:
                textCount++;
                break;
            }
          }
        }

        if (requireViewport && viewportCount == 0)
        {
          issues.Add("no viewports");
        }

        if (unlocked.Count > 0)
        {
          issues.Add($"{unlocked.Count} unlocked viewport(s)");
        }

        if (textCount == 0)
        {
          issues.Add("no text in paper space (title block may be empty)");
        }

        totalIssues += issues.Count;
        layouts.Add(new Dictionary<string, object?>
        {
          ["layout"] = name,
          ["viewportCount"] = viewportCount,
          ["textCount"] = textCount,
          ["unlockedViewports"] = unlocked,
          ["issues"] = issues,
        });
      }

      var belowCount = 0;
      var belowHandles = new List<string>();
      if (minTextHeight > 0)
      {
        var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);
        foreach (ObjectId id in modelSpace)
        {
          if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not Entity entity || entity.IsErased)
          {
            continue;
          }

          var height = entity switch
          {
            DBText text => text.Height,
            MText mtext => mtext.TextHeight,
            _ => (double?)null,
          };

          if (height.HasValue && height.Value < minTextHeight)
          {
            belowCount++;
            if (belowHandles.Count < 10)
            {
              belowHandles.Add(entity.Handle.ToString());
            }
          }
        }

        totalIssues += belowCount > 0 ? 1 : 0;
      }

      return new Dictionary<string, object?>
      {
        ["layoutCount"] = layouts.Count,
        ["issueCount"] = totalIssues,
        ["layouts"] = layouts,
        ["model"] = new Dictionary<string, object?>
        {
          ["minTextHeight"] = minTextHeight,
          ["textBelowMinCount"] = belowCount,
          ["textBelowMinHandles"] = belowHandles,
        },
      };
    });
  }
}
