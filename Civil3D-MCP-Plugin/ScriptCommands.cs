using Autodesk.AutoCAD.DatabaseServices;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class ScriptCommands
{
  private const int MaxSteps = 200;
  private const int MaxDiffEntries = 50;

  private static readonly string[] ForbiddenMethods =
  [
    "runScript",
    "beginBatch",
    "commitBatch",
    "rollbackBatch",
  ];

  private sealed record EntitySnapshot(string Type, string Layer, double MinX, double MinY, double MaxX, double MaxY);

  public static async Task<object?> RunScriptAsync(JsonObject? parameters, CancellationToken cancellationToken)
  {
    var stepsNode = PluginRuntime.GetParameter(parameters, "script") as JsonArray
      ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'script' must be an array of { method, params } objects.");

    if (stepsNode.Count == 0)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'script' must contain at least one step.");
    }

    if (stepsNode.Count > MaxSteps)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'script' is limited to {MaxSteps} entries.");
    }

    var stopOnError = PluginRuntime.GetOptionalBool(parameters, "stopOnError") ?? true;
    var simulate = PluginRuntime.GetOptionalBool(parameters, "simulate") ?? false;
    var diff = PluginRuntime.GetOptionalBool(parameters, "diff") ?? false;
    var tolerance = PluginRuntime.GetOptionalDouble(parameters, "tolerance") ?? 0.001;

    var steps = new List<(string Method, JsonObject? Parameters)>();
    foreach (var node in stepsNode)
    {
      if (node is not JsonObject step)
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each step must be an object with 'method' and optional 'params'.");
      }

      var method = step["method"] is JsonValue value && value.TryGetValue<string>(out var methodName)
        ? methodName
        : null;
      if (string.IsNullOrWhiteSpace(method))
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "Each step requires a non-empty 'method'.");
      }

      if (ForbiddenMethods.Contains(method, StringComparer.OrdinalIgnoreCase))
      {
        throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'{method}' cannot be used inside run_script.");
      }

      steps.Add((method, step["params"] as JsonObject));
    }

    if (simulate && BatchRegistry.IsActive)
    {
      throw new JsonRpcDispatchException("CIVIL3D.CONFLICT", "simulate requires no open batch. Commit or roll back the current batch first.");
    }

    var before = diff ? await CaptureSnapshotAsync() : null;

    var startedBatch = false;
    var results = new List<Dictionary<string, object?>>();
    var succeeded = 0;
    var failed = 0;
    object? diffResult = null;

    try
    {
      if (simulate)
      {
        await BatchCommands.BeginBatchAsync(new JsonObject());
        startedBatch = true;
      }

      for (var index = 0; index < steps.Count; index++)
      {
        var (method, stepParameters) = steps[index];
        try
        {
          var result = await CommandDispatcher.DispatchAsync(method, stepParameters, cancellationToken);
          succeeded++;
          results.Add(new Dictionary<string, object?>
          {
            ["index"] = index,
            ["method"] = method,
            ["ok"] = true,
            ["result"] = result,
          });
        }
        catch (JsonRpcDispatchException exception)
        {
          failed++;
          results.Add(new Dictionary<string, object?>
          {
            ["index"] = index,
            ["method"] = method,
            ["ok"] = false,
            ["code"] = exception.Code,
            ["error"] = exception.Message,
          });

          if (stopOnError)
          {
            throw;
          }
        }
        catch (Exception exception)
        {
          failed++;
          results.Add(new Dictionary<string, object?>
          {
            ["index"] = index,
            ["method"] = method,
            ["ok"] = false,
            ["code"] = "CIVIL3D.COMMAND_FAILED",
            ["error"] = exception.Message,
          });

          if (stopOnError)
          {
            throw;
          }
        }
      }

      if (before != null)
      {
        diffResult = BuildDiff(before, await CaptureSnapshotAsync(), tolerance);
      }
    }
    finally
    {
      if (startedBatch)
      {
        await BatchCommands.RollbackBatchAsync(new JsonObject());
      }
    }

    return new Dictionary<string, object?>
    {
      ["executed"] = steps.Count,
      ["succeeded"] = succeeded,
      ["failed"] = failed,
      ["simulate"] = simulate,
      ["rolledBack"] = simulate,
      ["diff"] = diffResult,
      ["steps"] = results,
    };
  }

  private static Task<Dictionary<string, EntitySnapshot>> CaptureSnapshotAsync()
  {
    return CivilExecution.ReadAsync<Dictionary<string, EntitySnapshot>>((doc, civilDoc, database, transaction) =>
    {
      var snapshot = new Dictionary<string, EntitySnapshot>(StringComparer.OrdinalIgnoreCase);
      var blockTable = CivilObjectUtils.GetRequiredObject<BlockTable>(transaction, database.BlockTableId, OpenMode.ForRead);
      var modelSpace = CivilObjectUtils.GetRequiredObject<BlockTableRecord>(transaction, blockTable[BlockTableRecord.ModelSpace], OpenMode.ForRead);

      foreach (ObjectId id in modelSpace)
      {
        if (id.IsErased || transaction.GetObject(id, OpenMode.ForRead, false) is not Entity entity || entity.IsErased)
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

        snapshot[entity.Handle.ToString()] = new EntitySnapshot(entity.GetType().Name, entity.Layer, minX, minY, maxX, maxY);
      }

      return snapshot;
    });
  }

  private static Dictionary<string, object?> BuildDiff(
    Dictionary<string, EntitySnapshot> before,
    Dictionary<string, EntitySnapshot> after,
    double tolerance)
  {
    var added = new List<Dictionary<string, object?>>();
    var removed = new List<Dictionary<string, object?>>();
    var modified = new List<Dictionary<string, object?>>();
    var addedCount = 0;
    var removedCount = 0;
    var modifiedCount = 0;
    var unchangedCount = 0;

    foreach (var (handle, current) in after)
    {
      if (!before.TryGetValue(handle, out var previous))
      {
        addedCount++;
        if (added.Count < MaxDiffEntries)
        {
          added.Add(Describe(handle, current));
        }

        continue;
      }

      if (IsModified(previous, current, tolerance))
      {
        modifiedCount++;
        if (modified.Count < MaxDiffEntries)
        {
          modified.Add(Describe(handle, current));
        }
      }
      else
      {
        unchangedCount++;
      }
    }

    foreach (var (handle, previous) in before)
    {
      if (after.ContainsKey(handle))
      {
        continue;
      }

      removedCount++;
      if (removed.Count < MaxDiffEntries)
      {
        removed.Add(Describe(handle, previous));
      }
    }

    return new Dictionary<string, object?>
    {
      ["addedCount"] = addedCount,
      ["removedCount"] = removedCount,
      ["modifiedCount"] = modifiedCount,
      ["unchangedCount"] = unchangedCount,
      ["added"] = added,
      ["removed"] = removed,
      ["modified"] = modified,
      ["truncated"] = addedCount > added.Count || removedCount > removed.Count || modifiedCount > modified.Count,
    };
  }

  private static bool IsModified(EntitySnapshot previous, EntitySnapshot current, double tolerance)
    => !string.Equals(previous.Type, current.Type, StringComparison.Ordinal)
      || !string.Equals(previous.Layer, current.Layer, StringComparison.OrdinalIgnoreCase)
      || Math.Abs(previous.MinX - current.MinX) > tolerance
      || Math.Abs(previous.MinY - current.MinY) > tolerance
      || Math.Abs(previous.MaxX - current.MaxX) > tolerance
      || Math.Abs(previous.MaxY - current.MaxY) > tolerance;

  private static Dictionary<string, object?> Describe(string handle, EntitySnapshot snapshot) => new()
  {
    ["handle"] = handle,
    ["type"] = snapshot.Type,
    ["layer"] = snapshot.Layer,
    ["minX"] = snapshot.MinX,
    ["minY"] = snapshot.MinY,
    ["maxX"] = snapshot.MaxX,
    ["maxY"] = snapshot.MaxY,
  };
}
