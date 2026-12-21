using System.Globalization;
using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

internal sealed class EditelCheck
{
    readonly Dictionary<(string, string), Finding> issues = new();
    readonly EditelMap mapping;
    readonly string linePath;
    readonly HashSet<string> present = new(StringComparer.Ordinal);
    internal IEnumerable<Finding> Issues => issues.Values;

    internal EditelCheck(Invoice invoice)
    {
        mapping = invoice.Mapping;
        linePath = invoice.Credit ? "cac:CreditNoteLine/" : "cac:InvoiceLine/";
        // Pozadovany udaj v hlavicke nemoze nahradit rovnomenna vlastnost riadka.
        // Vyhodnocujeme vylucne overene cesty, nikdy lubovolny XPath zo siete.
        foreach (var id in mapping.RequiredHeaders)
        {
            string path = EditelMap.HeaderPaths[id];
            IEnumerable<XElement> nodes = [invoice.Root];
            foreach (var part in path[1..].Split('/'))
                nodes = nodes.Elements((part.StartsWith("cac:", StringComparison.Ordinal) ? A : C) + part[4..]);
            if (id is "BT-46" or "BT-29" or "BT-71")
                nodes = nodes.Where(n => (string?)n.Attribute("schemeID") == "0088");
            if (!nodes.Any(n => !string.IsNullOrWhiteSpace(n.Value)))
                Add($"V hlavičke chýba údaj {id} podľa mapovania EDITEL", path[1..], 0);
        }
    }

    void Add(string title, string path, int row)
    {
        if (!issues.TryGetValue((title, path), out var finding))
            issues[(title, path)] = finding = new Finding(title, path, new RowRanges(), CheckArea.Editel);
        if (row > 0) finding.Rows.Add(row);
    }

    string PathFor(EditelField field) => linePath + "cac:Item/cac:AdditionalItemProperty · " + field.Name + " · BT-160 / BT-161";

    internal void ReadLine(XElement line, int row, CancellationToken token)
    {
        present.Clear();
        foreach (var property in line.Elements(A + "Item").Elements(A + "AdditionalItemProperty"))
        {
            token.ThrowIfCancellationRequested();
            string name = Value(property, "Name").Trim();
            if (!mapping.Lookup.TryGetValue(name, out var field)) continue;
            string value = Value(property, "Value").Trim();
            if (value.Length == 0) continue;
            if (field.Required) present.Add(name);
            // Hodnotu len overime. Nemenime zapis, desatinne miesta ani uvodne nuly identifikatora.
            bool valid = field.Type switch
            {
                "num" => decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out _),
                "date" => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
                _ => true
            };
            // Nespravny datum dodania uz zobrazuje kontrola dodavok aj s odkazom na LIN 20.
            if (!valid && !(name == "delivery_date" && field.Type == "date"))
                Add($"Nesprávny formát · {field.Label} (očakáva sa {field.Format})", PathFor(field), row);
        }
        foreach (var field in mapping.Required)
            if (!present.Contains(field.Name))
                Add($"Chýba povinný údaj · {field.Label}", PathFor(field), row);
    }
}
