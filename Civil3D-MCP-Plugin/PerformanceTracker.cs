using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

internal static class PerformanceTracker
{
  private const int MaxMethods = 500;

  private sealed class Stats
  {
    public long Count;
    public double TotalMs;
    public double MaxMs;
  }

  private static readonly object Sync = new();
  private static readonly Dictionary<string, Stats> Methods = new(StringComparer.OrdinalIgnoreCase);
  private static long _totalCalls;
  private static double _totalMs;
  private static DateTime _sinceUtc = DateTime.UtcNow;

  public static void Record(string method, double elapsedMs)
  {
    lock (Sync)
    {
      if (!Methods.TryGetValue(method, out var stats))
      {
        if (Methods.Count >= MaxMethods)
        {
          return;
        }

        stats = new Stats();
        Methods[method] = stats;
      }

      stats.Count++;
      stats.TotalMs += elapsedMs;
      if (elapsedMs > stats.MaxMs)
      {
        stats.MaxMs = elapsedMs;
      }

      _totalCalls++;
      _totalMs += elapsedMs;
    }
  }

  public static Task<object?> StatsAsync(JsonObject? parameters)
  {
    var reset = PluginRuntime.GetOptionalBool(parameters, "reset") ?? false;
    var limit = Math.Clamp(PluginRuntime.GetOptionalInt(parameters, "limit") ?? 20, 1, 200);

    List<Dictionary<string, object?>> methods;
    long totalCalls;
    double totalMs;
    DateTime sinceUtc;

    lock (Sync)
    {
      methods = Methods
        .Select(pair => new Dictionary<string, object?>
        {
          ["method"] = pair.Key,
          ["count"] = pair.Value.Count,
          ["totalMs"] = Math.Round(pair.Value.TotalMs, 2),
          ["avgMs"] = Math.Round(pair.Value.TotalMs / Math.Max(pair.Value.Count, 1), 2),
          ["maxMs"] = Math.Round(pair.Value.MaxMs, 2),
        })
        .OrderByDescending(item => (double)item["totalMs"]!)
        .Take(limit)
        .ToList();

      totalCalls = _totalCalls;
      totalMs = _totalMs;
      sinceUtc = _sinceUtc;

      if (reset)
      {
        Methods.Clear();
        _totalCalls = 0;
        _totalMs = 0;
        _sinceUtc = DateTime.UtcNow;
      }
    }

    return Task.FromResult<object?>(new Dictionary<string, object?>
    {
      ["totalCalls"] = totalCalls,
      ["totalMs"] = Math.Round(totalMs, 2),
      ["avgMs"] = Math.Round(totalMs / Math.Max(totalCalls, 1), 2),
      ["sinceUtc"] = sinceUtc.ToString("O"),
      ["reset"] = reset,
      ["methods"] = methods,
    });
  }
}
