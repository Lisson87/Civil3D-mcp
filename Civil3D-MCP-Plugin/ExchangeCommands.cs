using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using App = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Civil3DMcpPlugin;

public static class ExchangeCommands
{
  public static Task<object?> ImportDxfAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var x = PluginRuntime.GetOptionalDouble(parameters, "x") ?? 0d;
    var y = PluginRuntime.GetOptionalDouble(parameters, "y") ?? 0d;
    var z = PluginRuntime.GetOptionalDouble(parameters, "z") ?? 0d;
    var scale = PluginRuntime.GetOptionalDouble(parameters, "scale") ?? 1d;
    var rotationDeg = PluginRuntime.GetOptionalDouble(parameters, "rotationDeg") ?? 0d;
    var layerName = PluginRuntime.GetOptionalString(parameters, "layer");
    var path = FileBoundary.ResolveImportPath(rawPath, ".dxf");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      using var source = new Database(false, true);
      source.DxfIn(path, null);

      using var sourceTransaction = source.TransactionManager.StartTransaction();
      var sourceBlockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(sourceTransaction, source.BlockTableId, OpenMode.ForRead);
      var sourceModelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(sourceTransaction, sourceBlockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);
      var ids = new ObjectIdCollection();
      foreach (ObjectId id in sourceModelSpace)
      {
        if (!id.IsErased)
        {
          ids.Add(id);
        }
      }

      if (ids.Count == 0)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "The DXF file contains no model-space entities.");
      }

      var targetModelSpace = GetModelSpace(database, transaction, OpenMode.ForWrite);
      var mapping = new IdMapping();
      database.WblockCloneObjects(ids, targetModelSpace.ObjectId, mapping, DuplicateRecordCloning.Ignore, false);
      sourceTransaction.Commit();

      var created = new List<string>();
      foreach (IdPair pair in mapping)
      {
        if (!pair.IsCloned || !pair.Value.IsValid)
        {
          continue;
        }

        var entity = transaction.GetObject(pair.Value, OpenMode.ForWrite, false) as Entity;
        if (entity == null || entity.IsErased)
        {
          continue;
        }

        if (Math.Abs(scale - 1d) > 1e-9)
        {
          entity.TransformBy(Matrix3d.Scaling(scale, Point3d.Origin));
        }

        if (Math.Abs(rotationDeg) > 1e-9)
        {
          entity.TransformBy(Matrix3d.Rotation(rotationDeg * Math.PI / 180.0, Vector3d.ZAxis, Point3d.Origin));
        }

        if (Math.Abs(x) > 1e-9 || Math.Abs(y) > 1e-9 || Math.Abs(z) > 1e-9)
        {
          entity.TransformBy(Matrix3d.Displacement(new Vector3d(x, y, z)));
        }

        if (!string.IsNullOrWhiteSpace(layerName))
        {
          entity.LayerId = LookupUtils.GetLayerId(database, transaction, layerName);
        }

        created.Add(entity.Handle.ToString());
      }

      return new Dictionary<string, object?>
      {
        ["path"] = path,
        ["importedCount"] = created.Count,
        ["handles"] = created.Take(20).ToList(),
        ["truncated"] = created.Count > 20,
      };
    });
  }

  public static Task<object?> SaveAsAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var versionText = PluginRuntime.GetOptionalString(parameters, "version");
    var dwgVersion = ParseDwgVersion(versionText);
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".dwg");

    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");
      using var documentLock = doc.LockDocument();
      if (File.Exists(path) && overwrite)
      {
        File.Delete(path);
      }

      doc.Database.SaveAs(path, dwgVersion);
      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["path"] = path,
        ["saved"] = true,
        ["version"] = versionText ?? "current",
        ["dwgVersion"] = dwgVersion.ToString(),
      });
    });
  }

  private static DwgVersion ParseDwgVersion(string? value)
  {
    return (value ?? "current").Trim().ToLowerInvariant() switch
    {
      "current" => DwgVersion.Current,
      "2018" => DwgVersion.AC1032,
      "2013" => DwgVersion.AC1027,
      "2010" => DwgVersion.AC1024,
      "2007" => DwgVersion.AC1021,
      "2000" => DwgVersion.AC1015,
      _ => throw new JsonRpcDispatchException(
        "CIVIL3D.INVALID_INPUT",
        "'version' must be current, 2018, 2013, 2010, 2007 or 2000."),
    };
  }

  public static Task<object?> ExportSummaryCsvAsync(JsonObject? parameters)
  {
    var rawPath = PluginRuntime.GetRequiredString(parameters, "path");
    var overwrite = PluginRuntime.GetOptionalBool(parameters, "overwrite") ?? false;
    var layerFilter = PluginRuntime.GetOptionalString(parameters, "layer");
    var path = FileBoundary.ResolveExportPath(rawPath, overwrite, ".csv");

    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForRead);
      var builder = new StringBuilder();
      builder.AppendLine("handle,type,layer,minX,minY,maxX,maxY,length,area");
      var rows = 0;
      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased)
        {
          continue;
        }

        var entity = transaction.GetObject(id, OpenMode.ForRead, false) as Entity;
        if (entity == null || entity.IsErased)
        {
          continue;
        }

        if (!string.IsNullOrWhiteSpace(layerFilter) &&
            !string.Equals(entity.Layer, layerFilter, StringComparison.OrdinalIgnoreCase))
        {
          continue;
        }

        double minX = 0, minY = 0, maxX = 0, maxY = 0;
        try
        {
          var extents = entity.GeometricExtents;
          minX = extents.MinPoint.X;
          minY = extents.MinPoint.Y;
          maxX = extents.MaxPoint.X;
          maxY = extents.MaxPoint.Y;
        }
        catch
        {
          // Entities without extents keep zeroes.
        }

        double? length = entity switch
        {
          Line line => line.Length,
          Polyline polyline => polyline.Length,
          Arc arc => arc.Length,
          Circle circle => circle.Circumference,
          _ => null,
        };

        double? area = entity switch
        {
          Polyline closed when closed.Closed => closed.Area,
          Circle circle => circle.Area,
          Hatch hatch => hatch.Area,
          Region region => region.Area,
          _ => null,
        };

        builder.Append(entity.Handle).Append(',')
          .Append(entity.GetType().Name).Append(',')
          .Append(Escape(entity.Layer)).Append(',')
          .Append(Format(minX)).Append(',').Append(Format(minY)).Append(',')
          .Append(Format(maxX)).Append(',').Append(Format(maxY)).Append(',')
          .Append(length.HasValue ? Format(length.Value) : string.Empty).Append(',')
          .Append(area.HasValue ? Format(area.Value) : string.Empty)
          .AppendLine();
        rows++;
      }

      FileBoundary.WriteAllTextAtomic(path, builder.ToString(), new UTF8Encoding(true), overwrite, ".csv");
      return new Dictionary<string, object?>
      {
        ["path"] = path,
        ["entityCount"] = rows,
      };
    });
  }

  public static Task<object?> AuditFixAsync(JsonObject? parameters)
  {
    var tolerance = PluginRuntime.GetOptionalDouble(parameters, "tolerance") ?? 0.001;
    var limit = PluginRuntime.GetOptionalInt(parameters, "limit") ?? 5000;

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var modelSpace = GetModelSpace(database, transaction, OpenMode.ForRead);
      var lineKeys = new HashSet<string>();
      var circleKeys = new HashSet<string>();
      var toErase = new List<ObjectId>();
      var zeroLength = 0;
      var duplicateLines = 0;
      var duplicateCircles = 0;
      var scanned = 0;

      foreach (ObjectId id in modelSpace)
      {
        if (scanned++ > limit)
        {
          break;
        }

        if (transaction.GetObject(id, OpenMode.ForRead, false) is not Entity entity || entity.IsErased)
        {
          continue;
        }

        switch (entity)
        {
          case Line line:
            if (line.Length <= tolerance)
            {
              toErase.Add(id);
              zeroLength++;
              continue;
            }

            var start = Round(line.StartPoint, tolerance);
            var end = Round(line.EndPoint, tolerance);
            var key = string.CompareOrdinal(start, end) <= 0 ? $"{start}|{end}" : $"{end}|{start}";
            if (!lineKeys.Add(key))
            {
              toErase.Add(id);
              duplicateLines++;
            }

            break;
          case Circle circle:
            var circleKey = $"{Round(circle.Center, tolerance)}|{Math.Round(circle.Radius / Math.Max(tolerance, 1e-9))}";
            if (!circleKeys.Add(circleKey))
            {
              toErase.Add(id);
              duplicateCircles++;
            }

            break;
        }
      }

      foreach (var id in toErase)
      {
        var entity = transaction.GetObject(id, OpenMode.ForWrite, false) as Entity;
        entity?.Erase();
      }

      return new Dictionary<string, object?>
      {
        ["scanned"] = Math.Min(scanned, limit),
        ["erasedCount"] = toErase.Count,
        ["zeroLengthLines"] = zeroLength,
        ["duplicateLines"] = duplicateLines,
        ["duplicateCircles"] = duplicateCircles,
      };
    });
  }

  private static string Round(Point3d point, double tolerance)
  {
    var step = Math.Max(tolerance, 1e-9);
    return $"{Math.Round(point.X / step)},{Math.Round(point.Y / step)},{Math.Round(point.Z / step)}";
  }

  private static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

  private static string Escape(string value)
    => value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

  private static BlockTableRecord GetModelSpace(Database database, Transaction transaction, OpenMode mode)
  {
    var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
    return CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], mode);
  }
}
