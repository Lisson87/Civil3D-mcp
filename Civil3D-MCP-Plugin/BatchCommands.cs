using System.Text.Json.Nodes;
using App = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Civil3DMcpPlugin;

public static class BatchCommands
{
  public static Task<object?> BeginBatchAsync(JsonObject? parameters)
  {
    var label = PluginRuntime.GetOptionalString(parameters, "label");

    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");
      var identity = PluginRuntime.GetDrawingIdentity(doc) ?? "unknown";

      using var documentLock = doc.LockDocument();
      var transaction = doc.Database.TransactionManager.StartTransaction();
      var batch = BatchRegistry.Begin(identity, transaction);

      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["active"] = true,
        ["document"] = identity,
        ["label"] = label,
        ["operationCount"] = 0,
        ["maxAgeSeconds"] = (int)BatchRegistry.MaxAge.TotalSeconds,
        ["startedUtc"] = batch.StartedUtc.ToString("O"),
      });
    });
  }

  public static Task<object?> CommitBatchAsync(JsonObject? parameters)
  {
    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var batch = BatchRegistry.Detach();
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      try
      {
        batch.Transaction.Commit();
      }
      finally
      {
        batch.Transaction.Dispose();
      }

      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["committed"] = true,
        ["document"] = batch.DocumentIdentity,
        ["operationCount"] = batch.OperationCount,
        ["ageSeconds"] = (int)batch.Age.TotalSeconds,
      });
    });
  }

  public static Task<object?> RollbackBatchAsync(JsonObject? parameters)
  {
    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var batch = BatchRegistry.Detach();
      var doc = App.DocumentManager.MdiActiveDocument
        ?? throw new JsonRpcDispatchException("CIVIL3D.NO_DRAWING", "No active drawing is open in Civil 3D.");

      using var documentLock = doc.LockDocument();
      try
      {
        batch.Transaction.Abort();
      }
      finally
      {
        batch.Transaction.Dispose();
      }

      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["rolledBack"] = true,
        ["document"] = batch.DocumentIdentity,
        ["operationCount"] = batch.OperationCount,
        ["ageSeconds"] = (int)batch.Age.TotalSeconds,
      });
    });
  }

  public static Task<object?> GetBatchStatusAsync(JsonObject? parameters)
  {
    return CivilExecution.ExecuteInCommandContextAsync(() =>
    {
      var batch = BatchRegistry.Peek();
      return Task.FromResult<object?>(new Dictionary<string, object?>
      {
        ["active"] = batch != null,
        ["document"] = batch?.DocumentIdentity,
        ["operationCount"] = batch?.OperationCount ?? 0,
        ["ageSeconds"] = batch == null ? 0 : (int)batch.Age.TotalSeconds,
        ["maxAgeSeconds"] = (int)BatchRegistry.MaxAge.TotalSeconds,
      });
    });
  }
}
