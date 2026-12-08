using System.IO.Compression;
using System.Text;

namespace Civil3DMcpPlugin;

internal static class XlsxWriter
{
  private const string ContentTypes = """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
  <Default Extension="xml" ContentType="application/xml"/>
  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
</Types>
""";

  private const string RootRels = """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
</Relationships>
""";

  private const string Workbook = """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
  <sheets>
    <sheet name="Sheet1" sheetId="1" r:id="rId1"/>
  </sheets>
</workbook>
""";

  private const string WorkbookRels = """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
</Relationships>
""";

  public static void Write(
    string path,
    IReadOnlyList<string> headers,
    IReadOnlyList<IReadOnlyList<string>> rows,
    bool overwrite)
  {
    using var buffer = new MemoryStream();
    using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, true))
    {
      Add(archive, "[Content_Types].xml", ContentTypes);
      Add(archive, "_rels/.rels", RootRels);
      Add(archive, "xl/workbook.xml", Workbook);
      Add(archive, "xl/_rels/workbook.xml.rels", WorkbookRels);
      Add(archive, "xl/worksheets/sheet1.xml", BuildSheet(headers, rows));
    }

    FileBoundary.WriteBytesAtomic(path, buffer.ToArray(), overwrite, ".xlsx");
  }

  private static string BuildSheet(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
  {
    var builder = new StringBuilder();
    builder.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
    builder.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");

    var rowIndex = 1;
    AppendRow(builder, rowIndex++, headers);
    foreach (var row in rows)
    {
      AppendRow(builder, rowIndex++, row);
    }

    builder.Append("</sheetData></worksheet>");
    return builder.ToString();
  }

  private static void AppendRow(StringBuilder builder, int rowIndex, IReadOnlyList<string> values)
  {
    builder.Append("<row r=\"").Append(rowIndex).Append("\">");
    for (var column = 0; column < values.Count; column++)
    {
      var reference = ColumnName(column) + rowIndex;
      var value = values[column] ?? string.Empty;
      if (IsNumeric(value))
      {
        builder.Append("<c r=\"").Append(reference).Append("\"><v>").Append(value).Append("</v></c>");
      }
      else
      {
        builder.Append("<c r=\"").Append(reference).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
          .Append(Escape(value))
          .Append("</t></is></c>");
      }
    }

    builder.Append("</row>");
  }

  private static bool IsNumeric(string value)
    => double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _);

  private static string ColumnName(int index)
  {
    var name = string.Empty;
    var current = index;
    do
    {
      name = (char)('A' + current % 26) + name;
      current = current / 26 - 1;
    }
    while (current >= 0);

    return name;
  }

  private static string Escape(string value)
    => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

  private static void Add(ZipArchive archive, string name, string content)
  {
    var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
    using var stream = entry.Open();
    var bytes = new UTF8Encoding(false).GetBytes(content);
    stream.Write(bytes, 0, bytes.Length);
  }
}
