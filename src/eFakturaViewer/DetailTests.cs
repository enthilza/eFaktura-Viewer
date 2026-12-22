using System.IO;
using System.Text;
using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

internal static class DetailTests
{
    internal static async Task Run(string output, string examples, List<string> checks, bool canRender)
    {
        void Check(bool value, string name) { if (!value) throw new Exception(name); checks.Add(name); }
        static async Task<uint> Pages(byte[] pdf) { using var view = await PdfView.Open(pdf); return view.Document.PageCount; }

        var fmcg = Invoice.Load(Path.Combine(examples, "02_fmcg.xml"), CancellationToken.None);
        var fields = InvoicePdf.DetailFields(fmcg, fmcg.Lines.First());
        Check(fields.Contains(("Dátum dodania", "02.11.2026")) && fields.Contains(("Číslo dodacieho listu", "DL-DEMO-1")) && fields.Any(x => x.Label == "vlastny_udaj"),
            "Podrobne udaje polozky maju slovenske popisy, datum DD.MM.YYYY a zachovaju neznamu vlastnost");

        // Synteticka polozka so vsetkymi doplnkami; hodnoty sa nesmu prepocitat ani stratit uvodne nuly.
        var doc = new XDocument(fmcg.Xml); var line = doc.Root!.Elements(A + "InvoiceLine").First(); var item = line.Element(A + "Item")!;
        item.Element(C + "Name")!.AddBeforeSelf(new XElement(C + "Description", "Podrobný popis tovaru"));
        item.Element(C + "Name")!.AddAfterSelf(new XElement(A + "BuyersItemIdentification", new XElement(C + "ID", "000123")),
            new XElement(A + "SellersItemIdentification", new XElement(C + "ID", "43585")),
            new XElement(A + "StandardItemIdentification", new XElement(C + "ID", new XAttribute("schemeID", "0160"), "8588000695287")),
            new XElement(A + "OriginCountry", new XElement(C + "IdentificationCode", "SK")));
        item.Add(new XElement(A + "AdditionalItemProperty", new XElement(C + "Name", "prazdny_udaj"), new XElement(C + "Value", "  ")),
            new XElement(A + "AdditionalItemProperty", new XElement(C + "Name", "dlhy_udaj"), new XElement(C + "Value", new string('x', 900))));
        line.Element(A + "Item")!.AddBeforeSelf(new XElement(A + "AllowanceCharge", new XElement(C + "ChargeIndicator", "false"), new XElement(C + "AllowanceChargeReason", "Akcia"),
            new XElement(C + "MultiplierFactorNumeric", "7.5"), new XElement(C + "Amount", new XAttribute("currencyID", "EUR"), "1.5")));
        line.Element(A + "Price")!.Add(new XElement(A + "AllowanceCharge", new XElement(C + "ChargeIndicator", "false"), new XElement(C + "Amount", new XAttribute("currencyID", "EUR"), "5.00"), new XElement(C + "BaseAmount", new XAttribute("currencyID", "EUR"), "125.00")));
        line.Element(C + "ID")!.AddAfterSelf(new XElement(C + "Note", "Poznámka k položke"));
        foreach (var key in new[] { "ordered_by_gln", "store_number_gln", "ultimate_customer_gln", "delivery_party_gln", "buyer_order_number" })
            item.Add(new XElement(A + "AdditionalItemProperty", new XElement(C + "Name", key),
                new XElement(C + "Value", "0000000000123")));
        var full = Invoice.Parse(Encoding.UTF8.GetBytes(doc.ToString(SaveOptions.DisableFormatting)));
        fields = InvoicePdf.DetailFields(full, full.Lines.First());
        Check(fields[0] == ("Číslo tovaru odb.", "000123") && fields[1] == ("Krajina pôvodu", "SK") && fields.Contains(("Zľava", "1,50 (7,5 %) · Akcia")) && fields.Contains(("Zľava z ceny", "5,00")) &&
            fields.Contains(("Popis", "Podrobný popis tovaru")) && fields.Contains(("Poznámka", "Poznámka k položke")), "Podrobne udaje obsahuju cisla tovaru, zlavy, popis a poznamku bez prepoctu");
        Check(!fields.Any(x => x.Label == "prazdny_udaj") && fields.Single(x => x.Label == "dlhy_udaj").Value.Length == 401, "Prazdne polia sa vynechaju a mimoriadne dlhy udaj sa skrati");
        var rows = InvoicePdf.DetailRows(full, full.Lines.First());
        Check(rows.All(r => r.Count is >= 1 and <= 4) && rows.Any(r => r.Count == 1 && r[0].Label == "dlhy_udaj") && rows.Sum(r => r.Count) == fields.Count &&
            InvoicePdf.DetailTableRows(full, default) == InvoicePdf.DetailItemRows + InvoicePdf.DetailRowCount(rows), "Udaje sa rozlozia najviac po štyroch na riadok a dlhy udaj ma vlastny riadok");
        Check(rows[0].Select(f => f.Label).SequenceEqual(["Typ položky", "Číslo tovaru odb.", "Miesto dodania", "Objednávateľ"]) &&
            rows[1].Any(f => f.Column == 2 && f.Label == "Koncový zákazník") &&
            rows[2].Single().Label == "Predajné miesto" && rows[3].Single().Value == "0000000000123" &&
            rows[4].Single().Label == "Číslo dodacieho listu", "Pevné stĺpce a samostatný blok dokladov");
        var before = full.Root.ToString();
        var detailPdf = await Task.Run(() => InvoicePdf.Create(full, CancellationToken.None, false, true));
        File.WriteAllBytes(Path.Combine(output, "podrobny-nahlad.pdf"), detailPdf);
        var simplePdf = await Task.Run(() => InvoicePdf.Create(full, CancellationToken.None));
        Check(await Pages(detailPdf) >= 1 && !detailPdf.SequenceEqual(simplePdf) && full.Root.ToString() == before, "Podrobny nahlad vznikne ako samostatne PDF a nemeni XML");

        // Dlhe doklady: polozky bez doplnkovych udajov su najhustejsie, preto overuju rychly nahlad.
        var many = XDocument.Load(Path.Combine(examples, "01_zaklad.xml")); var basic = many.Root!.Elements(A + "InvoiceLine").First();
        many.Root.Elements(A + "InvoiceLine").Remove();
        for (int i = 1; i <= 1200; i++) { var copy = new XElement(basic); copy.Element(C + "ID")!.Value = i.ToString(); many.Root.Add(copy); }
        var dense = Invoice.Parse(Encoding.UTF8.GetBytes(many.ToString(SaveOptions.DisableFormatting)));
        var denseFull = await Task.Run(() => InvoicePdf.Create(dense, CancellationToken.None, false, true));
        var denseQuick = await Task.Run(() => InvoicePdf.Create(dense, CancellationToken.None, true, true));
        Check(await Pages(denseQuick) == InvoicePdf.QuickPages && await Pages(denseFull) > InvoicePdf.QuickPages, "Rychly podrobny nahlad ma presne 5 stran aj pri polozkach bez doplnkov");
        foreach (var copy in many.Root.Elements(A + "InvoiceLine")) copy.Element(A + "Item")!.Add(fmcg.Lines.First().Element(A + "Item")!.Elements(A + "AdditionalItemProperty").Select(x => new XElement(x)));
        var longPath = Path.Combine(output, "dlha-podrobna.xml"); many.Save(longPath);
        var rich = Invoice.Load(longPath, CancellationToken.None);
        var richDetail = await Pages(await Task.Run(() => InvoicePdf.Create(rich, CancellationToken.None, false, true)));
        var richSimple = await Pages(await Task.Run(() => InvoicePdf.Create(rich, CancellationToken.None)));
        Check(richDetail > richSimple, "Podrobny nahlad ma pri rovnakom doklade viac stran nez jednoduchy");

        var window = new ViewerWindow(null); window.Show();
        try
        {
            var path = Path.Combine(examples, "02_fmcg.xml");
            await window.OpenPath(path);
            Check(window.ViewButtonsIndexForTest > 0 && window.DetailButtonForTest.IsVisible && window.XmlButtonForTest.IsVisible && window.XmlButtonForTest.IsEnabled && !window.DetailedForTest,
                "Horna lista ma tlacidla Podrobnejsie zobrazenie a Struktura XML, predvoleny nahlad je jednoduchy");
            var simple = window.PdfBytesForTest;
            await window.TestToggleDetail();
            Check(window.DetailedForTest && window.HasPdf && !window.PdfBytesForTest!.SequenceEqual(simple!) && window.ProfileForTest.PreviewSource.Text == "Z XML", "Tlacidlo prepne nahlad z XML na podrobne polozky");
            if (canRender) await window.Capture(Path.Combine(output, "viewer-detail.png"), true);
            var shown = window.PdfBytesForTest;
            window.TestToggleXml();
            Check(window.ShowingXmlForTest && window.EmptyTitle == "Údaje XML", "Tlacidlo Struktura XML zobrazi strom suboru");
            window.TestToggleXml();
            Check(!window.ShowingXmlForTest && ReferenceEquals(window.PdfBytesForTest, shown) && window.ScrollForTest.IsVisible, "Druhe kliknutie vrati ten isty nahlad bez noveho generovania");
            await window.OpenPath(Path.Combine(examples, "04_dobropis.xml"));
            Check(window.DetailedForTest, "Podrobne zobrazenie zostava zapnute pri prechode na dalsiu fakturu");
            await window.OpenPath(Path.Combine(examples, "03_s_pdf.xml")); await window.TestSelectSource(1);
            Check(!window.DetailedForTest && window.EmbeddedSwitchChecked, "Vlozene PDF sa podrobnym zobrazenim nemeni");
            await window.TestSelectSource(0);
            Check(window.DetailedForTest, "Navrat z vlozeneho PDF obnovi podrobny nahlad");

            await window.OpenPath(longPath);
            Check(window.DetailedForTest && window.PartialForTest && window.PageFramesForTest == InvoicePdf.QuickPages, "Dlha faktura sa aj podrobne otvori rychlym nahladom");
            // Snimka viacerych poloziek pod sebou sluzi na kontrolu medzery pred polozkou.
            if (canRender) await window.Capture(Path.Combine(output, "viewer-detail-items.png"), true);
            await window.LoadFull();
            Check(window.DetailedForTest && !window.PartialForTest && window.PageFramesForTest == (int)richDetail, "Po docitani je v okne cely podrobny nahlad");
            // Limity su v teste znizene; skutocne hranice by potrebovali gigabajty pamate.
            window.DetailPageLimit = InvoicePdf.QuickPages + 1;
            await window.OpenPath(longPath); await window.LoadFull();
            Check(!window.DetailedForTest && window.HasPdf && window.PartialForTest && window.StatusForTest.Contains("príliš rozsiahla"), "Pri prekroceni limitu stran sa zobrazi oznam a jednoduchy nahlad");
            await window.LoadFull();
            Check(!window.PartialForTest && window.PageFramesForTest == (int)richSimple && window.StatusForTest.Contains("príliš rozsiahla"), "Jednoduchy nahlad odmietnuteho dokladu sa da docitat cely");
            window.DetailPageLimit = PdfView.MaxPages; window.DetailRowLimit = 1000;
            await window.OpenPath(longPath);
            Check(!window.DetailedForTest && window.PartialForTest && window.StatusForTest.Contains("príliš rozsiahla") && window.FullTaskForTest == null, "Prilis rozsiahly doklad sa odmietne este pred generovanim");
            await window.OpenPath(path);
            Check(window.DetailedForTest && !window.StatusForTest.Contains("príliš rozsiahla"), "Odmietnutie plati iba pre dany doklad");
            window.DetailRowLimit = InvoicePdf.DetailMaxRows;

            var other = Path.Combine(output, "detail-ine.xml"); File.WriteAllText(other, "<settings><enabled>true</enabled></settings>");
            await window.OpenPath(other);
            Check(window.ShowingXmlForTest && !window.XmlButtonForTest.IsEnabled, "Pri inom XML nez fakture nie je kam prepnut");
            await window.TestToggleDetail(); await window.OpenPath(path);
            Check(!window.DetailedForTest && window.PdfBytesForTest!.Length == simple!.Length, "Vypnutie vrati jednoduchy nahlad");
        }
        finally { window.Close(); }
        var fresh = new ViewerWindow(null); fresh.Show();
        try { await fresh.OpenPath(Path.Combine(examples, "02_fmcg.xml")); Check(!fresh.DetailedForTest, "Nove okno zacina jednoduchym nahladom"); }
        finally { fresh.Close(); }
    }
}
