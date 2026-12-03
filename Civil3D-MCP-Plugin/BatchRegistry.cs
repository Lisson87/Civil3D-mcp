using Autodesk.AutoCAD.DatabaseServices;

namespace Civil3DMcpPlugin;

internal sealed class BatchState
{
  public BatchState(string documentIdentity, Transaction transaction)
  {
    DocumentIdentity = documentIdentity;
    Transaction = transaction;
    StartedUtc = DateTime.UtcNow;
  }

  public string DocumentIdentity { get; }

  public Transaction Transaction { get; }

  public DateTime StartedUtc { get; }

  public int OperationCount { get; set; }

  public bool Closed { get; set; }

  public TimeSpan Age => DateTime.UtcNow - StartedUtc;
}

internal static class BatchRegistry
{
  private static readonly object Sync = new object();
  private static BatchState? _current;

  public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(10);

  public static bool IsActive
  {
    get
    {
      lock (Sync)
      {
        return _current is { Closed: false };
      }
    }
  }

  public static BatchState? Peek()
  {
    lock (Sync)
    {
      if (_current == null || _current.Closed)
      {
        return null;
      }

      return _current;
    }
  }

  public static BatchState Begin(string documentIdentity, Transaction transaction)
  {
    lock (Sync)
    {
      if (_current is { Closed: false })
      {
        throw new JsonRpcDispatchException(
          "CIVIL3D.BATCH_ACTIVE",
          "A drawing batch is already open. Commit or roll it back before starting another one.");
      }

      _current = new BatchState(documentIdentity, transaction);
      return _current;
    }
  }

  public static BatchState Detach()
  {
    lock (Sync)
    {
      var batch = _current ?? throw new JsonRpcDispatchException("CIVIL3D.BATCH_NOT_ACTIVE", "No drawing batch is open.");
      _current = null;
      batch.Closed = true;
      return batch;
    }
  }

  public static void RecordOperation()
  {
    lock (Sync)
    {
      if (_current is { Closed: false })
      {
        _current.OperationCount++;
      }
    }
  }

  public static void EnsureUsable(BatchState batch)
  {
    if (batch.Age > MaxAge)
    {
      throw new JsonRpcDispatchException(
        "CIVIL3D.BATCH_EXPIRED",
        $"The drawing batch has been open for more than {MaxAge.TotalMinutes:0} minutes. Roll it back with rollbackBatch and start a new one.");
    }
  }
}
