using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Text.Json.Nodes;

namespace Civil3DMcpPlugin;

public static class PolylineCommands
{
  public static Task<object?> EditPolylineAsync(JsonObject? parameters)
  {
    var handleText = PluginRuntime.GetRequiredString(parameters, "handle");
    var operation = PluginRuntime.GetRequiredString(parameters, "operation").Trim().ToLowerInvariant();
    var index = PluginRuntime.GetOptionalInt(parameters, "index");
    var x = PluginRuntime.GetOptionalDouble(parameters, "x");
    var y = PluginRuntime.GetOptionalDouble(parameters, "y");
    var bulge = PluginRuntime.GetOptionalDouble(parameters, "bulge");
    var startWidth = PluginRuntime.GetOptionalDouble(parameters, "startWidth");
    var endWidth = PluginRuntime.GetOptionalDouble(parameters, "endWidth");
    var closed = PluginRuntime.GetOptionalBool(parameters, "closed");

    return CivilExecution.WriteAsync<object?>((doc, civilDoc, database, transaction) =>
    {
      var polyline = transaction.GetObject(EntityCommands.ResolveHandle(database, handleText), OpenMode.ForWrite, false) as Polyline
        ?? throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"Handle '{handleText}' does not reference a lightweight polyline.");

      switch (operation)
      {
        case "list_vertices":
          return Describe(polyline);

        case "set_vertex":
        {
          var target = RequireIndex(index, polyline.NumberOfVertices - 1);
          if (!x.HasValue || !y.HasValue)
          {
            throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "set_vertex requires 'x' and 'y'.");
          }

          polyline.SetPointAt(target, new Point2d(x.Value, y.Value));
          break;
        }

        case "add_vertex":
        {
          var target = RequireIndex(index, polyline.NumberOfVertices);
          if (!x.HasValue || !y.HasValue)
          {
            throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "add_vertex requires 'x' and 'y'.");
          }

          polyline.AddVertexAt(target, new Point2d(x.Value, y.Value), bulge ?? 0d, 0d, 0d);
          break;
        }

        case "delete_vertex":
        {
          if (polyline.NumberOfVertices <= 2)
          {
            throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "A polyline must keep at least two vertices.");
          }

          polyline.RemoveVertexAt(RequireIndex(index, polyline.NumberOfVertices - 1));
          break;
        }

        case "set_bulge":
        {
          var target = RequireIndex(index, polyline.NumberOfVertices - 1);
          if (!bulge.HasValue)
          {
            throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "set_bulge requires 'bulge'.");
          }

          polyline.SetBulgeAt(target, bulge.Value);
          break;
        }

        case "set_width":
        {
          var target = RequireIndex(index, polyline.NumberOfVertices - 1);
          var start = startWidth ?? 0d;
          var end = endWidth ?? start;
          polyline.SetStartWidthAt(target, start);
          polyline.SetEndWidthAt(target, end);
          break;
        }

        case "set_closed":
          if (!closed.HasValue)
          {
            throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "set_closed requires 'closed'.");
          }

          polyline.Closed = closed.Value;
          break;

        default:
          throw new JsonRpcDispatchException(
            "CIVIL3D.INVALID_INPUT",
            $"Unknown operation '{operation}'. Use list_vertices, set_vertex, add_vertex, delete_vertex, set_bulge, set_width or set_closed.");
      }

      return Describe(polyline);
    });
  }

  private static Dictionary<string, object?> Describe(Polyline polyline)
  {
    var vertices = new List<Dictionary<string, object?>>();
    for (var index = 0; index < polyline.NumberOfVertices; index++)
    {
      var point = polyline.GetPoint2dAt(index);
      vertices.Add(new Dictionary<string, object?>
      {
        ["index"] = index,
        ["x"] = point.X,
        ["y"] = point.Y,
        ["bulge"] = polyline.GetBulgeAt(index),
      });
    }

    return new Dictionary<string, object?>
    {
      ["handle"] = polyline.Handle.ToString(),
      ["layer"] = polyline.Layer,
      ["vertexCount"] = polyline.NumberOfVertices,
      ["closed"] = polyline.Closed,
      ["area"] = polyline.Closed ? polyline.Area : null,
      ["length"] = polyline.Length,
      ["vertices"] = vertices,
    };
  }

  private static int RequireIndex(int? index, int maximum)
  {
    if (!index.HasValue)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", "'index' is required for this operation.");
    }

    if (index.Value < 0 || index.Value > maximum)
    {
      throw new JsonRpcDispatchException("CIVIL3D.INVALID_INPUT", $"'index' must be between 0 and {maximum}.");
    }

    return index.Value;
  }
}
