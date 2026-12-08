using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;
using App = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Civil3DMcpPlugin;

public static class ViewCommands
{
  public static Task<object?> ZoomExtentsAsync(JsonObject? parameters)
  {
    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      using var transaction = doc.Database.TransactionManager.StartTransaction();
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, doc.Database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

      Extents3d? union = null;
      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased)
        {
          continue;
        }

        try
        {
          if (transaction.GetObject(id, OpenMode.ForRead, false) is Entity entity && !entity.IsErased)
          {
            var extents = entity.GeometricExtents;
            union = union == null ? extents : Union(union.Value, extents);
          }
        }
        catch
        {
          // Entities without extents are skipped.
        }
      }

      if (union == null)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "The drawing has no entities with extents.");
      }

      doc.Editor.SetCurrentView(BuildView(doc, union.Value));
      transaction.Commit();

      return Task.FromResult<object?>(DescribeExtents(union.Value));
    });
  }

  public static Task<object?> ZoomWindowAsync(JsonObject? parameters)
  {
    var x1 = PluginRuntime.GetRequiredDouble(parameters, "x1");
    var y1 = PluginRuntime.GetRequiredDouble(parameters, "y1");
    var x2 = PluginRuntime.GetRequiredDouble(parameters, "x2");
    var y2 = PluginRuntime.GetRequiredDouble(parameters, "y2");

    if (Math.Abs(x2 - x1) < 1e-9 || Math.Abs(y2 - y1) < 1e-9)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Zoom window must have a non-zero width and height.");
    }

    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      var extents = new Extents3d(
        new Point3d(Math.Min(x1, x2), Math.Min(y1, y2), 0d),
        new Point3d(Math.Max(x1, x2), Math.Max(y1, y2), 0d));
      doc.Editor.SetCurrentView(BuildView(doc, extents));

      return Task.FromResult<object?>(DescribeExtents(extents));
    });
  }

  public static Task<object?> ZoomObjectsAsync(JsonObject? parameters)
  {
    var handlesNode = PluginRuntime.GetParameter(parameters, "handles") as JsonArray;
    var handles = handlesNode?
      .Select(item => item?.GetValue<string>())
      .Where(text => !string.IsNullOrWhiteSpace(text))
      .Cast<string>()
      .ToList() ?? new List<string>();
    if (handles.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'handles' must contain at least one handle.");
    }

    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      using var transaction = doc.Database.TransactionManager.StartTransaction();
      Extents3d? union = null;
      foreach (var handle in handles)
      {
        var entity = transaction.GetObject(EntityCommands.ResolveHandle(doc.Database, handle), OpenMode.ForRead, false) as Entity;
        if (entity == null)
        {
          continue;
        }

        var extents = entity.GeometricExtents;
        union = union == null ? extents : Union(union.Value, extents);
      }

      if (union == null)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "No valid entities were found for zoom.");
      }

      doc.Editor.SetCurrentView(BuildView(doc, union.Value));
      transaction.Commit();

      return Task.FromResult<object?>(DescribeExtents(union.Value));
    });
  }

  private static ViewTableRecord BuildView(Autodesk.AutoCAD.ApplicationServices.Document doc, Extents3d extents)
  {
    using var current = doc.Editor.GetCurrentView();
    var width = Math.Max(extents.MaxPoint.X - extents.MinPoint.X, 1e-6);
    var height = Math.Max(extents.MaxPoint.Y - extents.MinPoint.Y, 1e-6);
    return new ViewTableRecord
    {
      CenterPoint = new Point2d(
        (extents.MinPoint.X + extents.MaxPoint.X) / 2d,
        (extents.MinPoint.Y + extents.MaxPoint.Y) / 2d),
      Height = height * 1.1,
      Width = width * 1.1,
      Target = new Point3d(
        (extents.MinPoint.X + extents.MaxPoint.X) / 2d,
        (extents.MinPoint.Y + extents.MaxPoint.Y) / 2d,
        extents.MinPoint.Z),
      ViewDirection = current.ViewDirection,
      PerspectiveEnabled = current.PerspectiveEnabled,
    };
  }

  private static Extents3d Union(Extents3d a, Extents3d b) => new Extents3d(
    new Point3d(Math.Min(a.MinPoint.X, b.MinPoint.X), Math.Min(a.MinPoint.Y, b.MinPoint.Y), Math.Min(a.MinPoint.Z, b.MinPoint.Z)),
    new Point3d(Math.Max(a.MaxPoint.X, b.MaxPoint.X), Math.Max(a.MaxPoint.Y, b.MaxPoint.Y), Math.Max(a.MaxPoint.Z, b.MaxPoint.Z)));

  private static Dictionary<string, object?> DescribeExtents(Extents3d extents) => new()
  {
    ["minX"] = extents.MinPoint.X,
    ["minY"] = extents.MinPoint.Y,
    ["maxX"] = extents.MaxPoint.X,
    ["maxY"] = extents.MaxPoint.Y,
  };

  public static Task<object?> SaveViewAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      using var current = doc.Editor.GetCurrentView();
      using var transaction = doc.Database.TransactionManager.StartTransaction();
      var table = CivilObjectUtils.GetRequiredObject<ViewTable>(transaction, doc.Database.ViewTableId, OpenMode.ForWrite);

      ViewTableRecord record;
      var existed = table.Has(name);
      if (existed)
      {
        record = CivilObjectUtils.GetRequiredObject<ViewTableRecord>(transaction, table[name], OpenMode.ForWrite);
      }
      else
      {
        record = new ViewTableRecord();
        table.Add(record);
        transaction.AddNewlyCreatedDBObject(record, true);
      }

      record.Name = name;
      record.CenterPoint = current.CenterPoint;
      record.Height = current.Height;
      record.Width = current.Width;
      record.ViewDirection = current.ViewDirection;
      record.Target = current.Target;
      record.PerspectiveEnabled = current.PerspectiveEnabled;

      var handle = record.Handle.ToString();
      transaction.Commit();

      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["name"] = name,
        ["handle"] = handle,
        ["replaced"] = existed,
      });
    });
  }

  public static Task<object?> ListViewsAsync(JsonObject? parameters)
  {
    return CivilExecution.ReadAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var table = CivilObjectUtils.GetRequiredObject<ViewTable>(transaction, database.ViewTableId, OpenMode.ForRead);
      var views = new List<Dictionary<string, object?>>();
      foreach (ObjectId id in table)
      {
        var record = CivilObjectUtils.GetRequiredObject<ViewTableRecord>(transaction, id, OpenMode.ForRead);
        views.Add(new Dictionary<string, object?>
        {
          ["name"] = record.Name,
          ["handle"] = record.Handle.ToString(),
          ["centerX"] = record.CenterPoint.X,
          ["centerY"] = record.CenterPoint.Y,
          ["height"] = record.Height,
          ["width"] = record.Width,
          ["directionX"] = record.ViewDirection.X,
          ["directionY"] = record.ViewDirection.Y,
          ["directionZ"] = record.ViewDirection.Z,
        });
      }

      return new Dictionary<string, object?>
      {
        ["viewCount"] = views.Count,
        ["views"] = views,
      };
    });
  }

  public static Task<object?> RestoreViewAsync(JsonObject? parameters)
  {
    var name = PluginRuntime.GetRequiredString(parameters, "name");

    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      using var transaction = doc.Database.TransactionManager.StartTransaction();
      var table = CivilObjectUtils.GetRequiredObject<ViewTable>(transaction, doc.Database.ViewTableId, OpenMode.ForRead);
      if (!table.Has(name))
      {
        throw new JsonRpcDispatchException("CIVIL3D.OBJECT_NOT_FOUND", $"View '{name}' was not found.");
      }

      var record = CivilObjectUtils.GetRequiredObject<ViewTableRecord>(transaction, table[name], OpenMode.ForRead);
      doc.Editor.SetCurrentView(record);

      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["name"] = name,
        ["restored"] = true,
      });
    });
  }

  public static Task<object?> SetViewDirectionAsync(JsonObject? parameters)
  {
    var directionX = PluginRuntime.GetOptionalDouble(parameters, "directionX") ?? -1d;
    var directionY = PluginRuntime.GetOptionalDouble(parameters, "directionY") ?? -1d;
    var directionZ = PluginRuntime.GetOptionalDouble(parameters, "directionZ") ?? 1d;
    var direction = new Vector3d(directionX, directionY, directionZ);
    if (direction.Length < 1e-9)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "View direction must not be zero.");
    }

    var normalized = direction.GetNormal();

    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      using var current = doc.Editor.GetCurrentView();
      using var record = new ViewTableRecord
      {
        CenterPoint = current.CenterPoint,
        Height = current.Height,
        Width = current.Width,
        Target = current.Target,
        PerspectiveEnabled = current.PerspectiveEnabled,
        ViewDirection = normalized,
      };

      doc.Editor.SetCurrentView(record);

      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["directionX"] = normalized.X,
        ["directionY"] = normalized.Y,
        ["directionZ"] = normalized.Z,
      });
    });
  }
}
