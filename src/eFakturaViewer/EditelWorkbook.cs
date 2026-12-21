using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace eFakturaViewer;

// Citame iba udaje troch listov. Vzorce, externe vztahy ani cesty zo zosita
// nikdy nevykonavame. Vsetky odkazy na casti zostavaju v pamati vnutri ZIP.
internal sealed class EditelWorkbook(ZipArchive zip, CancellationToken token)
{
    internal const int MaxBytes = 5 * 1024 * 1024;
    internal const string Invoic = "INVOIC_D01B_BIS3.0";
    static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    readonly Dictionary<string, string> paths = new(StringComparer.Ordinal);
    string[] shared = [];
    static InvalidDataException Bad() => new("Súbor nemá podporovanú štruktúru mapovania EDITEL.");

    internal static EditelMap Read(byte[] data, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (data.Length > MaxBytes) throw Bad();
        using var archive = new ZipArchive(new MemoryStream(data, false), ZipArchiveMode.Read);
        if (archive.Entries.Count > 512 || archive.Entries.Any(e => e.FullName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)
                && !e.FullName.StartsWith("xl/printerSettings/", StringComparison.Ordinal)) ||
            archive.Entries.Select(e => e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != archive.Entries.Count) throw Bad();
        return new EditelWorkbook(archive, token).Import();
    }

    XElement Part(string path)
    {
        var entry = zip.GetEntry(path) ?? throw Bad();
        const int limit = 4 * 1024 * 1024;
        if (entry.Length > limit) throw Bad();
        using var stream = entry.Open();
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = limit };
        using var reader = XmlReader.Create(stream, settings);
        return XElement.Load(reader);
    }

    static string Text(XElement node) => string.Concat(node.Elements().Where(e => e.Name == X + "t" || e.Name == X + "r")
        .Select(e => e.Name == X + "t" ? e.Value : e.Element(X + "t")?.Value)).Trim();

    IEnumerable<Dictionary<string, string>> Rows(string name)
    {
        if (!paths.TryGetValue(name, out string? path)) throw Bad();
        var data = Part(path).Element(X + "sheetData") ?? throw Bad();
        foreach (var row in data.Elements(X + "row"))
        {
            token.ThrowIfCancellationRequested();
            var values = new Dictionary<string, string>();
            foreach (var cell in row.Elements(X + "c"))
            {
                string address = (string?)cell.Attribute("r") ?? throw Bad();
                var column = new string(address.TakeWhile(char.IsAsciiLetterUpper).ToArray());
                if (column.Length is < 1 or > 3 || cell.Element(X + "f") != null) throw Bad();
                string value = cell.Element(X + "v")?.Value.Trim() ?? "";
                if ((string?)cell.Attribute("t") == "s")
                {
                    if (!int.TryParse(value, out int index) || index < 0 || index >= shared.Length) throw Bad();
                    value = shared[index];
                }
                else if (cell.Element(X + "is") is { } inline) value = Text(inline);
                if (value.Length > 32000 || !values.TryAdd(column, value)) throw Bad();
            }
            yield return values;
        }
    }

    // Stlpce urcuju popisy v zahlavi. Pozicia riadka v novom vydani nie je identifikator.
    static string Column(Dictionary<string, string> header, string title) =>
        header.Single(pair => pair.Value.Equals(title, StringComparison.OrdinalIgnoreCase)).Key;

    (Version, DateOnly) Revision(XElement workbook)
    {
        var rows = Rows("Overview").SkipWhile(r => !r.ContainsValue("Version")).ToArray();
        if (rows.Length == 0) throw Bad();
        var v = Column(rows[0], "Version");
        var d = Column(rows[0], "Date");
        var offset = (string?)workbook.Element(X + "workbookPr")?.Attribute("date1904") is "1" or "true" ? 1462 : 0;
        Version? version = null;
        DateOnly date = default;
        foreach (var row in rows.Skip(1))
        {
            if (!row.TryGetValue(v, out var value) || value.Length == 0) continue;
            if (!Version.TryParse(value.TrimStart('v','V'), out var parsed) || parsed <= version) throw Bad();
            string text = row[d];
            if (int.TryParse(text, out int days) && days is > 30000 and < 80000)
                date = DateOnly.FromDateTime(DateTime.FromOADate(days + offset));
            else if (!DateOnly.TryParseExact(text, ["dd.MM.yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) throw Bad();
            version = parsed;
        }
        return (version ?? throw Bad(), date);
    }

    EditelMap Import()
    {
        var workbook = Part("xl/workbook.xml");
        var rels = Part("xl/_rels/workbook.xml.rels").Elements(Rel + "Relationship")
            .Where(e => (string?)e.Attribute("Type") == R.NamespaceName + "/worksheet" && (string?)e.Attribute("TargetMode") != "External")
            .ToDictionary(e => (string)e.Attribute("Id")!, e => (string)e.Attribute("Target")!);
        foreach (var sheet in workbook.Descendants(X + "sheet"))
        {
            var name = (string?)sheet.Attribute("name") ?? throw Bad();
            if (name is not ("Overview" or Invoic or "AdditionalItemProperty")) continue;
            var target = rels[(string)sheet.Attribute(R + "id")!];
            var path = target.StartsWith('/') ? target[1..] : "xl/" + target;
            if (!Regex.IsMatch(path, @"\Axl/worksheets/[a-zA-Z0-9_-]+\.xml\z")) throw Bad();
            paths.Add(name, path);
        }
        if (zip.GetEntry("xl/sharedStrings.xml") != null)
            shared = Part("xl/sharedStrings.xml").Elements(X + "si").Select(Text).ToArray();
        var (version, date) = Revision(workbook);
        var catalogue = Rows("AdditionalItemProperty").SkipWhile(r => !r.ContainsValue("List of Additional Item Property Names")).ToArray();
        if (catalogue.Length < 2) throw Bad();
        var key = Column(catalogue[0], "List of Additional Item Property Names");
        var type = Column(catalogue[0], "Type");
        var label = Column(catalogue[0], "Specification");
        var definitions = catalogue.Skip(1).Where(r => !string.IsNullOrEmpty(r.GetValueOrDefault(key)))
            .ToDictionary(r => r[key], r => new EditelField(r[key], r[type], r[label]));

        var rows = Rows(Invoic).SkipWhile(r => !r.ContainsValue("Data specification SK")).ToArray();
        if (rows.Length < 3) throw Bad();
        var id = Column(rows[0], "ID");
        var xpath = Column(rows[0], "Peppol BIS 3 XPath");
        var sk = Column(rows[0], "CIUS SK Cardinality");
        var propColumn = Column(rows[1], "Additional Property Name");
        var nameId = Column(rows[1], "ID");
        var namePath = Column(rows[1], "Peppol BIS 3 XPath");
        var nameSk = Column(rows[1], "CIUS SK Cardinality");
        var mapped = new List<EditelField>();
        var headers = new Dictionary<string, bool>();
        foreach (var row in rows.Skip(2))
        {
            string bt = row.GetValueOrDefault(id, "");
            if (EditelMap.HeaderPaths.TryGetValue(bt, out string? expected))
            {
                if (row[xpath] != expected) throw Bad();
                headers.Add(bt, Required(row[sk]));
            }
            string prop = row.GetValueOrDefault(propColumn, "");
            if (prop is ("" or "-") && bt != "BT-161") continue;
            // BT-160 a BT-161 musia tvorit dvojicu na tej istej polozke. XPath zo
            // zosita je len doklad o podporovanej vazbe, nie spustitelny vyraz.
            if (bt != "BT-161" || row[nameId] != "BT-160" ||
                row[xpath] != "/cac:Item/cac:AdditionalItemProperty/cbc:Value" ||
                row[namePath] != "/cac:Item/cac:AdditionalItemProperty/cbc:Name" ||
                !definitions.Remove(prop, out var field) || Required(row[sk]) != Required(row[nameSk])) throw Bad();
            mapped.Add(field with { Required = Required(row[sk]) });
        }
        if (definitions.Count != 0 || headers.Count != EditelMap.HeaderPaths.Count) throw Bad();
        return new EditelMap(version, date, mapped.ToArray(), headers.Where(h => h.Value).Select(h => h.Key).ToArray());
    }

    static bool Required(string value) => value switch
    {
        "nevyžaduje sa" => false, "vyžaduje sa" => true, _ => throw Bad()
    };
}
