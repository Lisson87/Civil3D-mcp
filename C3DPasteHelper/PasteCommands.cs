using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.ApplicationServices;
using Autodesk.Civil.DatabaseServices;

[assembly: CommandClass(typeof(C3DPasteHelper.PasteCommands))]

namespace C3DPasteHelper
{
  /// <summary>
  /// One-shot helper: pastes piece surfaces named "Красная к2 NN" into the
  /// combined surface "Красная_0 (часть 2)" and writes a plain-text log.
  /// </summary>
  public class PasteCommands
  {
    private const string LogPath = @"C:\Users\Public\c3d_paste_log.txt";
    private const string TargetName = "Красная_0 (часть 2)";
    private const string PiecePrefix = "Красная к2 ";

    [CommandMethod("C3DK2PASTE")]
    public static void PasteAll()
    {
      var log = new System.Text.StringBuilder();
      try
      {
        var doc = Application.DocumentManager.MdiActiveDocument;
        if (doc == null)
        {
          System.IO.File.WriteAllText(LogPath, "no active document");
          return;
        }

        using (var tr = doc.Database.TransactionManager.StartTransaction())
        {
          var civilDoc = CivilApplication.ActiveDocument;
          ObjectId targetId = ObjectId.Null;
          var sources = new List<(string Name, ObjectId Id)>();
          foreach (ObjectId id in civilDoc.GetSurfaceIds())
          {
            if (id.IsErased) continue;
            var surface = tr.GetObject(id, OpenMode.ForRead) as Autodesk.Civil.DatabaseServices.Surface;
            if (surface == null) continue;
            if (string.Equals(surface.Name, TargetName, StringComparison.Ordinal))
            {
              targetId = id;
            }
            else if (surface.Name.StartsWith(PiecePrefix, StringComparison.Ordinal))
            {
              sources.Add((surface.Name, id));
            }
          }

          log.AppendLine($"target found: {!targetId.IsNull}; piece surfaces: {sources.Count}");
          sources.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
          if (targetId.IsNull || sources.Count == 0)
          {
            System.IO.File.WriteAllText(LogPath, log.ToString());
            return;
          }

          var target = (TinSurface)tr.GetObject(targetId, OpenMode.ForWrite);
          foreach (var (name, id) in sources)
          {
            try
            {
              target.PasteSurface(id);
              log.AppendLine($"pasted: {name}");
            }
            catch (System.Exception ex)
            {
              log.AppendLine($"FAILED: {name}: {ex.Message}");
            }
          }

          target.Rebuild();
          log.AppendLine("rebuild done");
          tr.Commit();
        }

        System.IO.File.WriteAllText(LogPath, log.ToString());
      }
      catch (System.Exception ex)
      {
        try { System.IO.File.WriteAllText(LogPath, "FATAL: " + ex); } catch { }
      }
    }
  }
}
