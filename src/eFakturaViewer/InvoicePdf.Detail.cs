using System.Xml.Linq;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

// Podrobne zobrazenie poloziek je vedoma volba pouzivatela (pokyn 22.12.2026); predvoleny
// nahlad zostava jednoduchy. Hlavicka dokladu, rozpis DPH a sucty su v oboch zhodne.
internal static partial class InvoicePdf
{
    static readonly double[] DetailWidths = [12, 25, 18, 39, 18, 12, 17, 17, 20];
    // Dvojice udajov pod polozkou stoja v troch stlpcoch zlozenych zo stlpcov tabulky.
    static readonly (int First, int Span)[] DetailSlots = [(0, 3), (3, 2), (5, 4)];
    // Dlhsi udaj dostane cely riadok, inak by sa v uzkom stlpci lamal na vela riadkov.
    const int DetailWide = 70, DetailLongest = 400;

    static Table DetailItems(Section s)
    {
        var t = HeaderTable(s, DetailWidths, ["R.", "GTIN", "Č. tovaru dod.", "Názov", "Množstvo", "DPH", "Cena pred zľavou", "Cena", "Bez DPH"]);
        t.LeftPadding = t.RightPadding = Unit.FromMillimeter(1.2); t.Format.Font.Size = 8;
        var head = t.Rows[0]; head.Format.Font.Size = 7; head.TopPadding = 5; head.BottomPadding = 5;
        for (int i = 1; i < 4; i++) head.Cells[i].Format.Alignment = ParagraphAlignment.Left;
        return t;
    }

    // Vrati uplny nazov, ak sa do tabulky nezmestil a ma pokracovat za nou.
    static string? DetailItem(Table table, Invoice invoice, XElement line)
    {
        var item = line.Element(A + "Item"); var price = line.Element(A + "Price");
        var q = line.Element(C + (invoice.Credit ? "CreditedQuantity" : "InvoicedQuantity"));
        var rows = DetailRows(invoice, line);
        var row = table.AddRow(); row.TopPadding = 5; row.BottomPadding = rows.Count > 0 ? 3 : 5; row.Shading.Color = PaperPanel;
        // MigraDoc riadok nedeli; KeepWith udrzi polozku s jej udajmi na jednej strane.
        row.KeepWith = rows.Count;
        var name = Value(item, "Name"); if (name == "") name = Value(item, "Description");
        row.Cells[0].AddParagraph(Wrap(Value(line, "ID"), 6));
        row.Cells[1].AddParagraph(Wrap(Value(item?.Element(A + "StandardItemIdentification"), "ID"), 14));
        row.Cells[2].AddParagraph(Wrap(Value(item?.Element(A + "SellersItemIdentification"), "ID"), 10));
        row.Cells[3].AddParagraph(Wrap(name.Length <= 160 ? name : name[..160] + "…", 14)).Format.Font.Bold = true;
        row.Cells[4].AddParagraph(Wrap((q?.Value ?? "") + " " + UnitName((string?)q?.Attribute("unitCode")), 10));
        row.Cells[5].AddParagraph(Wrap(TaxRate(item?.Element(A + "ClassifiedTaxCategory")), 7));
        // Cenu pred zlavou neprepocitavame; zobrazi sa iba vtedy, ked ju dodavatel v XML uviedol.
        var gross = Value(price?.Element(A + "AllowanceCharge"), "BaseAmount");
        if (gross != "") row.Cells[6].AddParagraph(Wrap(Money(gross), 9));
        row.Cells[7].AddParagraph(Wrap(Money(Value(price, "PriceAmount")), 9));
        var basis = Value(price, "BaseQuantity");
        if (basis != "")
        {
            var p = row.Cells[7].AddParagraph(Wrap("za " + basis + " " + UnitName((string?)price?.Element(C + "BaseQuantity")?.Attribute("unitCode") ?? (string?)q?.Attribute("unitCode")), 9));
            p.Format.Font.Size = 6.5; p.Format.Font.Color = Muted;
        }
        row.Cells[8].AddParagraph(Wrap(Money(Value(line, "LineExtensionAmount")), 11)).Format.Font.Bold = true;
        for (int c = 4; c < 9; c++) row.Cells[c].Format.Alignment = ParagraphAlignment.Right;
        Row last = row;
        foreach (var fields in rows)
        {
            last = table.AddRow(); last.TopPadding = 1; last.BottomPadding = 1; last.Format.Font.Size = 7.5;
            bool wide = fields.Count == 1 && fields[0].Label.Length + fields[0].Value.Length > DetailWide;
            for (int i = 0; i < DetailSlots.Length; i++)
            {
                var (first, span) = wide ? (0, DetailWidths.Length) : DetailSlots[i];
                var cell = last.Cells[first]; cell.MergeRight = span - 1;
                if (i < fields.Count)
                {
                    var p = cell.AddParagraph(); p.AddFormattedText(fields[i].Label + ": ").Color = Muted;
                    p.AddText(Wrap(fields[i].Value, wide ? 40 : 16));
                }
                if (wide) break;
            }
        }
        if (last != row) last.BottomPadding = 4;
        last.Borders.Bottom.Width = 0.4; last.Borders.Bottom.Color = Line; last.Borders.Bottom.Visible = true;
        return name.Length > 160 ? name : null;
    }

    // Rozlozenie udajov do riadkov pouziva kreslenie aj odhad poctu stran, aby sa nerozisli.
    internal static List<List<(string Label, string Value)>> DetailRows(Invoice invoice, XElement line)
    {
        var rows = new List<List<(string Label, string Value)>>(); List<(string, string)>? open = null;
        foreach (var field in DetailFields(invoice, line))
        {
            if (field.Label.Length + field.Value.Length > DetailWide) { rows.Add([field]); open = null; continue; }
            if (open == null || open.Count == DetailSlots.Length) rows.Add(open = []);
            open.Add(field);
        }
        return rows;
    }

    // Vsetky udaje, ktore polozka v XML naozaj obsahuje a nie su uz v stlpcoch tabulky.
    // Prazdne polia sa vynechaju; hodnoty sa neprepocitavaju a text nemeni na cislo.
    internal static List<(string Label, string Value)> DetailFields(Invoice invoice, XElement line)
    {
        var fields = new List<(string Label, string Value)>(); var item = line.Element(A + "Item");
        void Add(string label, string value)
        {
            value = value.Trim(); if (value == "") return;
            // Riadok tabulky sa neda rozdelit cez strany. Cely dlhy text zostava v strome XML.
            fields.Add((label, value.Length > DetailLongest ? value[..DetailLongest] + "…" : value));
        }
        Add("Číslo tovaru odb.", Value(item?.Element(A + "BuyersItemIdentification"), "ID"));
        Add("Krajina pôvodu", Value(item?.Element(A + "OriginCountry"), "IdentificationCode"));
        foreach (var property in item?.Elements(A + "AdditionalItemProperty") ?? [])
        {
            var name = Value(property, "Name").Trim(); var value = Value(property, "Value");
            // Nezname doplnky zachovame pod povodnym nazvom, rovnako ako v strome XML.
            if (invoice.Mapping.Lookup.TryGetValue(name, out var known)) Add(known.Label, known.Type == "date" ? Date(value) : value);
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
    internal static long DetailTableRows(Invoice invoice, CancellationToken token)
    {
        long rows = 0;
        foreach (var line in invoice.Lines) { token.ThrowIfCancellationRequested(); rows += 1 + DetailRows(invoice, line).Count; }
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
