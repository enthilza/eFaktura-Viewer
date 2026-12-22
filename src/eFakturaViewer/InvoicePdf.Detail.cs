using System.Xml.Linq;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

// Podrobne zobrazenie poloziek je vedoma volba pouzivatela (pokyn 22.12.2026); predvoleny
// nahlad zostava jednoduchy. Hlavicka dokladu, rozpis DPH a sucty su v oboch zhodne.
internal static partial class InvoicePdf
{
    static readonly double[] DetailWidths = [25, 20, 45, 17, 11, 16, 19, 25];
    // Styri dvojice popis/hodnota sa delia o stlpce hlavnej tabulky.
    static readonly (int First, int Span)[] DetailSlots = [(0, 2), (2, 1), (3, 3), (6, 2)];
    static readonly (string Key, string Label, int Column, int Order)[] DetailGrid =
    [
        ("item_type", "Typ položky", 0, 0), ("origin", "Krajina pôvodu", 0, 1),
        ("buyer", "Číslo tovaru odb.", 1, 0), ("delivery_party_gln", "Miesto dodania", 2, 0),
        ("ultimate_customer_gln", "Koncový zákazník", 2, 1), ("store_number_gln", "Predajné miesto", 2, 2),
        ("ordered_by_gln", "Objednávateľ", 3, 0)
    ];
    // Dlhsi udaj dostane cely riadok, inak by sa v uzkom stlpci lamal na vela riadkov.
    const int DetailWide = 70, DetailLongest = 400;
    const double DetailItemGap = 7;

    static Table DetailItems(Section s)
    {
        var t = HeaderTable(s, DetailWidths, ["GTIN", "Č. tovaru dod.", "Názov", "Množstvo", "DPH", "Cena pred zľavou", "Cena", "Bez DPH"]);
        t.LeftPadding = t.RightPadding = Unit.FromMillimeter(1.2); t.Format.Font.Size = 8;
        var head = t.Rows[0]; head.Format.Font.Size = 7; head.TopPadding = 5; head.BottomPadding = 5;
        for (int i = 0; i < 3; i++) head.Cells[i].Format.Alignment = ParagraphAlignment.Left;
        return t;
    }

    // Vrati uplny nazov, ak sa do tabulky nezmestil a ma pokracovat za nou.
    static string? DetailItem(Table table, Invoice invoice, XElement line)
    {
        var item = line.Element(A + "Item"); var price = line.Element(A + "Price");
        var q = line.Element(C + (invoice.Credit ? "CreditedQuantity" : "InvoicedQuantity"));
        var rows = DetailRows(invoice, line);
        // Medzera oddeli zaciatok polozky od udajov predoslej. Bez KeepWith zostane pri deleni
        // stran na konci predoslej strany, kde ju nevidno.
        if (table.Rows.Count > 1)
        {
            var space = table.AddRow();
            space.Cells[0].MergeRight = DetailWidths.Length - 1;
            space.HeightRule = RowHeightRule.Exactly;
            space.Height = DetailItemGap;
        }
        var row = table.AddRow(); row.TopPadding = 5; row.BottomPadding = rows.Count > 0 ? 3 : 5; row.Shading.Color = PaperPanel;
        // MigraDoc riadok nedeli; KeepWith udrzi polozku s jej udajmi na jednej strane.
        row.KeepWith = DetailRowCount(rows);
        var name = Value(item, "Name"); if (name == "") name = Value(item, "Description");
        row.Cells[0].AddParagraph(Wrap(Value(item?.Element(A + "StandardItemIdentification"), "ID"), 14));
        row.Cells[1].AddParagraph(Wrap(Value(item?.Element(A + "SellersItemIdentification"), "ID"), 10));
        row.Cells[2].AddParagraph(Wrap(name.Length <= 160 ? name : name[..160] + "…", 14)).Format.Font.Bold = true;
        row.Cells[3].AddParagraph(Wrap((q?.Value ?? "") + " " + UnitName((string?)q?.Attribute("unitCode")), 10));
        row.Cells[4].AddParagraph(Wrap(TaxRate(item?.Element(A + "ClassifiedTaxCategory")), 7));
        // Cenu pred zlavou neprepocitavame; zobrazi sa iba vtedy, ked ju dodavatel v XML uviedol.
        var gross = Value(price?.Element(A + "AllowanceCharge"), "BaseAmount");
        if (gross != "") row.Cells[5].AddParagraph(Wrap(Money(gross), 9));
        row.Cells[6].AddParagraph(Wrap(Money(Value(price, "PriceAmount")), 9));
        var basis = Value(price, "BaseQuantity");
        if (basis != "")
        {
            var p = row.Cells[6].AddParagraph(Wrap("za " + basis + " " + UnitName((string?)price?.Element(C + "BaseQuantity")?.Attribute("unitCode") ?? (string?)q?.Attribute("unitCode")), 9));
            p.Format.Font.Size = 6.5; p.Format.Font.Color = Muted;
        }
        row.Cells[7].AddParagraph(Wrap(Money(Value(line, "LineExtensionAmount")), 11)).Format.Font.Bold = true;
        for (int c = 3; c < 8; c++) row.Cells[c].Format.Alignment = ParagraphAlignment.Right;
        Row last = row;
        for (int n = 0; n < rows.Count; n++)
        {
            var fields = rows[n];
            var group = fields[0].Group;
            if (n > 0 && fields[0].Group == 1 && rows[n - 1][0].Group == 0)
            {
                var gap = table.AddRow();
                gap.Cells[0].MergeRight = DetailWidths.Length - 1;
                gap.HeightRule = RowHeightRule.Exactly;
                gap.Height = 2.5;
            }
            last = table.AddRow(); last.TopPadding = 1; last.BottomPadding = 1;
            last.Format.Font.Size = group == 0 ? 6.3 : 7;
            bool firstRow = n == 0 || rows[n - 1][0].Group != group;
            bool lastRow = n == rows.Count - 1 || rows[n + 1][0].Group != group;
            if (firstRow) last.TopPadding = 3;
            if (lastRow) last.BottomPadding = 3;
            if (group < 2)
            {
                void Edge(Border border) { border.Width = 0.4; border.Color = Line; border.Visible = true; }
                Edge(last.Cells[0].Borders.Left); Edge(last.Cells[DetailWidths.Length - 1].Borders.Right);
                if (firstRow) Edge(last.Borders.Top);
                if (lastRow) Edge(last.Borders.Bottom);
            }
            if (group == 0)
                foreach (var (first, span) in DetailSlots) last.Cells[first].MergeRight = span - 1;
            else if (group == 1 || fields.Count == 1) last.Cells[0].MergeRight = 7;
            else { last.Cells[0].MergeRight = 2; last.Cells[3].MergeRight = 4; }
            foreach (var f in fields)
            {
                int col = group == 0 ? DetailSlots[f.Column].First : f.Column * 3;
                var p = last.Cells[col].AddParagraph();
                p.AddFormattedText(f.Label + ":").Color = Muted;
                if (group < 2)
                {
                    p.Format.AddTabStop(Unit.FromMillimeter(group == 0 ? 21 : 44));
                    p.AddTab();
                }
                else p.AddText(" ");
                p.AddText(Wrap(f.Value, group == 0 ? 14 : fields.Count == 1 ? 40 : 22));
            }
        }
        last.Borders.Bottom.Width = 0.4; last.Borders.Bottom.Color = Line; last.Borders.Bottom.Visible = true;
        return name.Length > 160 ? name : null;
    }

    internal record struct DetailField(string Label, string Value, int Group = 2, int Column = 0);
    // Medzera medzi ramcekmi sa pocita aj do limitu a pri deleni stran.
    internal static int DetailRowCount(List<List<DetailField>> rows) =>
        rows.Count + (rows.Any(r => r[0].Group == 0) && rows.Any(r => r[0].Group == 1) ? 1 : 0);

    internal static List<List<DetailField>> DetailRows(Invoice invoice, XElement line)
    {
        var fields = DetailValues(invoice, line);
        var rows = new List<List<DetailField>>();
        // Chybajuce polia nezaberaju vlastny riadok, stlpce vsak nemenia polohu.
        foreach (var field in DetailGrid)
        {
            int index = field.Order;
            foreach (var value in fields.Where(f => f.Key == field.Key))
            {
                while (index < rows.Count && rows[index].Any(f => f.Column == field.Column)) index++;
                while (rows.Count <= index) rows.Add([]);
                rows[index++].Add(new(field.Label, value.Value, 0, field.Column));
            }
            fields.RemoveAll(f => f.Key == field.Key);
        }
        rows.RemoveAll(r => r.Count == 0);
        foreach (var key in new[] { "buyer_order_number", "delivery_note_number" })
        {
            foreach (var f in fields.Where(f => f.Key == key)) rows.Add([new(f.Label, f.Value, 1)]);
            fields.RemoveAll(f => f.Key == key);
        }
        List<DetailField>? open = null;
        foreach (var f in fields)
        {
            if (f.Label.Length + f.Value.Length > DetailWide) { rows.Add([new(f.Label, f.Value)]); open = null; continue; }
            if (open == null || open.Count == 2) rows.Add(open = []);
            open.Add(new(f.Label, f.Value, 2, open.Count));
        }
        return rows;
    }

    // Vsetky udaje, ktore polozka v XML naozaj obsahuje a nie su uz v stlpcoch tabulky.
    // Prazdne polia sa vynechaju; hodnoty sa neprepocitavaju a text nemeni na cislo.
    internal static List<(string Label, string Value)> DetailFields(Invoice invoice, XElement line) =>
        DetailValues(invoice, line).Select(f => (f.Label, f.Value)).ToList();

    static List<(string Label, string Value, string Key)> DetailValues(Invoice invoice, XElement line)
    {
        var fields = new List<(string Label, string Value, string Key)>(); var item = line.Element(A + "Item");
        void Add(string label, string value, string key = "")
        {
            value = value.Trim(); if (value == "") return;
            // Riadok tabulky sa neda rozdelit cez strany. Cely dlhy text zostava v strome XML.
            fields.Add((label, value.Length > DetailLongest ? value[..DetailLongest] + "…" : value, key));
        }
        Add("Číslo tovaru odb.", Value(item?.Element(A + "BuyersItemIdentification"), "ID"), "buyer");
        Add("Krajina pôvodu", Value(item?.Element(A + "OriginCountry"), "IdentificationCode"), "origin");
        foreach (var property in item?.Elements(A + "AdditionalItemProperty") ?? [])
        {
            var name = Value(property, "Name").Trim(); var value = Value(property, "Value");
            // Nezname doplnky zachovame pod povodnym nazvom, rovnako ako v strome XML.
            if (invoice.Mapping.Lookup.TryGetValue(name, out var known)) Add(known.Label, known.Type == "date" ? Date(value) : value, name);
            else if (name != "") Add(name, value);
        }
        foreach (var code in item?.Elements(A + "CommodityClassification").Elements(C + "ItemClassificationCode") ?? [])
            Add("Klasifikácia tovaru", code.Value + ((string?)code.Attribute("listID") is { Length: > 0 } list ? " (" + list + ")" : ""));
        Add("Riadok objednávky", Value(line.Element(A + "OrderLineReference"), "LineID"));
        Add("Odkaz na doklad", Value(line.Element(A + "DocumentReference"), "ID"));
        foreach (var period in line.Elements(A + "InvoicePeriod"))
            Add("Obdobie", string.Join(" – ", new[] { Date(Value(period, "StartDate")), Date(Value(period, "EndDate")) }.Where(x => x != "")));
        Add("Účtovné stredisko", Value(line, "AccountingCost"));
        foreach (var change in line.Elements(A + "AllowanceCharge")) Add(Value(change, "ChargeIndicator").Trim() == "true" ? "Prirážka" : "Zľava", Change(change));
        foreach (var change in line.Elements(A + "Price").Elements(A + "AllowanceCharge")) Add("Zľava z ceny", Money(Value(change, "Amount")));
        var description = Value(item, "Description");
        if (description != Value(item, "Name") && Value(item, "Name") != "") Add("Popis", description);
        foreach (var note in line.Elements(C + "Note")) Add("Poznámka", note.Value);
        return fields;
    }

    // Pamat generovania rastie s poctom riadkov tabulky, nie s poctom stran. Merania 22.12.2026:
    // 80 000 riadkov 2,5 GB, 240 000 riadkov 7,1 GB a 61 s. Strop zodpoveda najvacsiemu jednoduchemu
    // nahladu (100 000 poloziek, asi 3 GB), takze podrobne zobrazenie nezvysuje naroky na pocitac.
    internal const int DetailMaxRows = 100000;
    // Hlavny riadok polozky a medzera pred nou; aj prazdny riadok zabera pamat generovania.
    internal const int DetailItemRows = 2;
    internal static long DetailTableRows(Invoice invoice, CancellationToken token)
    {
        long rows = 0;
        foreach (var line in invoice.Lines) { token.ThrowIfCancellationRequested(); rows += DetailItemRows + DetailRowCount(DetailRows(invoice, line)); }
        return rows;
    }

    static string Change(XElement change)
    {
        var text = Money(Value(change, "Amount")); var percent = Value(change, "MultiplierFactorNumeric");
        if (percent != "") text += " (" + percent.Replace('.', ',') + " %)";
        var reason = Value(change, "AllowanceChargeReason"); if (reason == "") reason = Value(change, "AllowanceChargeReasonCode");
        return reason == "" ? text : text + " · " + reason;
    }
}
