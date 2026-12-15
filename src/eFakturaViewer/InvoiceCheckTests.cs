using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

internal static class InvoiceCheckTests
{
    internal static Invoice Run(string examples, List<string> checks)
    {
        void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException(description);
            checks.Add(description);
        }
        static Invoice ParseDoc(XElement r) => Invoice.Parse(Encoding.UTF8.GetBytes(r.ToString(SaveOptions.DisableFormatting)));
        static InvoiceCheck RunCheck(XElement r) => InvoiceCheck.Run(ParseDoc(r), CancellationToken.None);
        static void SetProperty(XElement line, string name, string value) =>
            line.Element(A + "Item")!.Add(new XElement(A + "AdditionalItemProperty", new XElement(C + "Name", name), new XElement(C + "Value", value)));
        var resources = typeof(Invoice).Assembly.GetManifestResourceNames();
        Check(resources.All(n => !n.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)), "V aplikacii nie je vlozene cele PDF");
        var snippets = resources.Where(n => n.StartsWith("Invoic.", StringComparison.Ordinal)).ToArray();
        if (snippets.Length > 0)
        {
            var codes = Enum.GetValues<InvoicRow>();
            Check(snippets.Length == codes.Length && codes.All(code => !code.Caption().Contains("stran") &&
                InvoicExtract.Load(code) is { PixelWidth: 2960, PixelHeight: >= 32 and <= 320 }),
                "Vsetky schvalene vyrezy INVOIC su citatelne a maju rozmery riadkov");
        }
        Check(InvoicRow.LIN18.Explanation().Contains("nepovinný") && InvoicRow.LIN27_29.Explanation().Contains("nepovinný"),
            "Volitelne riadky nemaju byt oznacene ako povinne");
        const string gln = "1234567890128";
        var basic = XElement.Load(System.IO.Path.Combine(examples, "01_zaklad.xml"));
        Check(RunCheck(basic).Issues.Any(i => i.Path.Contains("BR-61")), "Pri prevode sa kontroluje ucet prijemcu");
        basic.Element(A + "PaymentMeans")!.Remove();
        Check(RunCheck(basic).Issues.Count == 0, "Zakladny BIS3 s endpointom 0245 nepotrebuje GLN, dodaci list ani datum dodania");
        var intra = new XElement(basic);
        var tax = intra.Descendants(A + "TaxSubtotal").First().Element(A + "TaxCategory")!;
        tax.SetElementValue(C + "ID", "K");
        tax.SetElementValue(C + "Percent", "0");
        tax.SetElementValue(C + "TaxExemptionReason", "Dodanie do iného členského štátu");
        var lineTax = intra.Descendants(A + "ClassifiedTaxCategory").First();
        lineTax.SetElementValue(C + "ID", "K");
        lineTax.SetElementValue(C + "Percent", "0");
        intra.Element(A + "AccountingCustomerParty")!.Element(A + "Party")!.Elements(A + "PartyTaxScheme").Remove();
        var conditional = RunCheck(intra);
        Check(conditional.Issues.Count == 3 && conditional.Issues.All(x => x.Path.Contains("BR-IC-") && !x.Delivery),
            "Pri kategorii K sa kontroluje datum alebo obdobie, krajina a IC DPH odberatela aj v zakladnom BIS3");
        intra.Add(new XElement(A + "InvoicePeriod", new XElement(C + "EndDate", "2026-01-31")));
        Check(!RunCheck(intra).Issues.Any(i => i.Path.Contains("BR-IC-11")), "Fakturacne obdobie nahradi datum dodania pri kategorii K");
        var bad = new XElement(basic);
        bad.Element(C + "IssueDate")!.Value = " ";
        bad.Element(A + "AccountingCustomerParty")!.Element(A + "Party")!.Element(C + "EndpointID")!.Attribute("schemeID")!.Remove();
        var badLine = bad.Element(A + "InvoiceLine")!;
        badLine.Element(C + "InvoicedQuantity")!.Attribute("unitCode")!.Remove();
        badLine.Element(A + "Item")!.Element(C + "Name")!.Name = XName.Get("Name", "urn:ine");
        bad.Element(A + "LegalMonetaryTotal")!.Element(C + "PayableAmount")!.Attribute("currencyID")!.Remove();
        bad.Element(C + "BuyerReference")!.Remove();
        var result = RunCheck(bad);
        Check(result.Issues.Count == 6 && result.Issues.All(x => !x.Delivery) &&
            result.Issues.Count(x => x.Rows.Count == 1) == 2, "Naraz odhali prazdne pole, cudzi menny priestor, chybajuce atributy aj referenciu");
        Check(result.Issues.All(i => i.Reference == null), "Zakladny BIS3 nezobrazuje odkazy na INVOIC");
        var credit = XElement.Load(System.IO.Path.Combine(examples, "04_dobropis.xml"));
        credit.Element(A + "CreditNoteLine")!.Element(C + "CreditedQuantity")!.Remove();
        Check(RunCheck(credit).Issues.Any(i => i.Path == "cac:CreditNoteLine/cbc:CreditedQuantity"), "Dobropis kontroluje vlastne elementy mnozstva");

        var root = new XElement(basic);
        var first = root.Element(A + "InvoiceLine")!;
        SetProperty(first, "item_type", "Z");
        root.SetElementValue(C + "TaxPointDate", "2026-01-02");
        var buyer = root.Element(A + "AccountingCustomerParty")!.Element(A + "Party")!;
        buyer.Add(new XElement(A + "PartyIdentification", new XElement(C + "ID", new XAttribute("schemeID", "0088"), gln)));
        result = RunCheck(root);
        Check(result.Issues.Count(i => i.Delivery) == 3, "GLN odberatela ani datum ZP nenahradia udaje dodavky");
        root.Add(new XElement(A + "Delivery", new XElement(C + "ActualDeliveryDate", "2026-12-01"),
            new XElement(A + "DeliveryLocation", new XElement(C + "ID", new XAttribute("schemeID", "0088"), gln))),
            new XElement(A + "DespatchDocumentReference", new XElement(C + "ID", "DL-1")));
        Check(!RunCheck(root).Issues.Any(i => i.Delivery), "FMCG s jednou dodavkou akceptuje vsetky tri udaje v hlavicke");
        // Vzorka bez konstantneho symbolu. Prepojenie s EDI sa nema vyzadovat na zakladnom BIS3.
        var complete = new XElement(root);
        var supplier = complete.Element(A + "AccountingSupplierParty")!.Element(A + "Party")!;
        supplier.Add(new XElement(A + "PartyIdentification", new XElement(C + "ID", new XAttribute("schemeID", "0088"), gln)));
        supplier.Element(A + "PartyLegalEntity")!.SetElementValue(C + "CompanyLegalForm", "Register, oddiel Sro");
        complete.Element(A + "Delivery")!.Add(new XElement(A + "DeliveryParty", new XElement(A + "PartyName", new XElement(C + "Name", "Predajňa"))));
        complete.Add(new XElement(A + "PaymentMeans", new XElement(C + "PaymentMeansCode", "30"), new XElement(C + "PaymentID", "/VS0002/SS12"),
            new XElement(A + "PayeeFinancialAccount", new XElement(C + "ID", "SK0000000000000000000000"),
                new XElement(A + "FinancialInstitutionBranch", new XElement(C + "ID", "TESTSKXX")))));
        var completeLine = complete.Element(A + "InvoiceLine")!;
        SetProperty(completeLine, "ordered_by_gln", gln);
        completeLine.Element(A + "Item")!.Add(new XElement(A + "StandardItemIdentification",
            new XElement(C + "ID", new XAttribute("schemeID", "0160"), "12345670")));
        Check(RunCheck(complete).Issues.Count == 0, "Uplne udaje pre INVOIC nepotrebuju konstantny symbol");
        var centre = new XElement(complete);
        var centreId = centre.Element(A + "AccountingCustomerParty")!.Element(A + "Party")!.Element(A + "PartyIdentification")!;
        centreId.Element(C + "ID")!.SetAttributeValue("schemeID", "0245");
        Check(RunCheck(centre).Issues.Single().Title == "Chýba GLN odberateľa (BT-46)",
            "GLN objednavatela, prevadzky ani sietova adresa 0245 nesmu nahradit BT-46");
        centreId.Element(C + "ID")!.SetAttributeValue("schemeID", "0088");
        centreId.SetElementValue(C + "ID", "1234567890129");
        Check(RunCheck(centre).Issues.Single().Title == "Neplatný GLN odberateľa (BT-46)",
            "Nespravna kontrolna cislica v BT-46 sa odlisuje od chybajuceho GLN");
        centreId.SetElementValue(C + "ID", gln);
        centre.Descendants(A + "DeliveryLocation").Remove();
        var byNote = RunCheck(centre);
        Check(byNote.Issues.Count == 0 && byNote.ByDespatch.ToString() == "1", "Pri chybajucej prevadzke mozno pouzit hlavny GLN a dodaci list");
        centreId.Remove();
        Check(RunCheck(centre).Issues.Count == 2 && RunCheck(centre).ByDespatch.Count == 0, "Bez BT-46 samostatny dodaci list nestaci");
        var noOrder = new XElement(complete);
        noOrder.Descendants(A + "AdditionalItemProperty").Single(e => Value(e, "Name") == "ordered_by_gln").Remove();
        Check(RunCheck(noOrder).Issues.Single().Path.Contains("ordered_by_gln"), "GLN objednavatela sa kontroluje samostatne");
        var simple = new XElement(complete);
        simple.Element(A + "DespatchDocumentReference")!.Remove();
        Check(RunCheck(simple).Issues.Single().Reference == InvoicRow.HDR18 && InvoicRow.HDR18.Caption() == "INVOIC  ·  HDR 18",
            "Jednotkova faktura pouziva pre dodaci list HDR 18");
        simple.Element(C + "IssueDate")!.Remove();
        simple.Element(A + "InvoiceLine")!.Element(C + "InvoicedQuantity")!.Attribute("unitCode")!.Remove();
        var shared = RunCheck(simple).Issues;
        Check(shared.Any(i => i.Reference == InvoicRow.HDR05) && shared.Any(i => i.Reference == InvoicRow.LIN13),
            "Spolocne polia v rozsirenej fakture maju odkaz na spravny riadok INVOIC");
        var broken = new XElement(complete);
        var brokenSupplier = broken.Element(A + "AccountingSupplierParty")!.Element(A + "Party")!;
        brokenSupplier.Element(A + "PartyIdentification")!.Element(C + "ID")!.SetAttributeValue("schemeID", "0245");
        brokenSupplier.Element(A + "PartyLegalEntity")!.Element(C + "CompanyID")!.Remove();
        brokenSupplier.Element(A + "PostalAddress")!.Element(C + "PostalZone")!.Remove();
        broken.Element(C + "TaxPointDate")!.Remove();
        broken.Element(A + "PaymentMeans")!.SetElementValue(C + "PaymentID", "/KS0308/SS12");
        broken.Descendants(A + "FinancialInstitutionBranch").Remove();
        broken.Descendants(A + "StandardItemIdentification").Remove();
        var problems = RunCheck(broken);
        Check(new[] { InvoicRow.HDR30, InvoicRow.HDR31, InvoicRow.HDD23, InvoicRow.HDR06, InvoicRow.HDR37, InvoicRow.HDR43, InvoicRow.LIN03 }.All(code =>
            problems.Issues.Any(i => i.Area == CheckArea.Invoic && i.Reference == code)), "Chybajuce udaje INVOIC sa hlasia oddelene od BIS3");
        var corrected = new XElement(complete);
        corrected.SetElementValue(C + "InvoiceTypeCode", "383");
        Check(RunCheck(corrected).Issues.Single().Reference == InvoicRow.HDR20_22, "Vrubopis potrebuje odkaz na povodny doklad");
        corrected.Add(new XElement(A + "BillingReference", new XElement(A + "InvoiceDocumentReference",
            new XElement(C + "ID", "FA-1"), new XElement(C + "IssueDate", "2026-01-02"))));
        SetProperty(corrected.Element(A + "InvoiceLine")!, "invoice_reference_number", "FA-1");
        Check(RunCheck(corrected).Issues.Count == 0, "Uplnu referenciu z hlavicky netreba opakovat na riadku");
        var grouped = new XElement(complete);
        grouped.Add(new XElement(A + "OrderReference", new XElement(C + "ID", "Consolidated Invoice")));
        var groupFirst = grouped.Element(A + "InvoiceLine")!;
        SetProperty(groupFirst, "delivery_date", "2026-01-02");
        SetProperty(groupFirst, "delivery_party_gln", gln);
        SetProperty(groupFirst, "delivery_note_number", "DL1");
        var groupSecond = new XElement(groupFirst);
        groupSecond.SetElementValue(C + "ID", "2");
        groupSecond.Descendants(C + "Value").Single(x => x.Value == "2026-01-02").Value = "2026-01-03";
        grouped.Add(groupSecond);
        Check(RunCheck(grouped).Issues.Count == 0, "Obdobie zberneho dokladu mozno urcit z datumov vsetkych poloziek");
        groupSecond.Descendants(C + "Value").Single(x => x.Value == "2026-01-03").Parent!.Remove();
        Check(RunCheck(grouped).Issues.Any(i => i.Reference == InvoicRow.HDR09_10), "Jeden datum neurcuje obdobie vsetkych dodavok");
        grouped.Add(new XElement(A + "InvoicePeriod", new XElement(C + "StartDate", "2026-01-02"), new XElement(C + "EndDate", "2026-01-04")));
        Check(RunCheck(grouped).Issues.Single().Rows.ToString() == "2", "Obdobie v hlavicke nenahradi datum dodania polozky");
        var withoutLocation = new XElement(grouped);
        withoutLocation.Descendants(A + "AdditionalItemProperty").Where(e => Value(e, "Name") == "delivery_party_gln").Remove();
        withoutLocation.Elements(A + "InvoiceLine").Last().Descendants(A + "AdditionalItemProperty").Single(e => Value(e, "Name") == "delivery_note_number").Remove();
        var partial = RunCheck(withoutLocation);
        Check(partial.Issues.Any(i => i.Reference == InvoicRow.LIN19) && partial.Issues.Any(i => i.Reference == InvoicRow.LIN20),
            "Miesto a datum dodania pri zbernej fakture odkazuju na LIN 19 a LIN 20");
        var missingNote = new XElement(grouped);
        missingNote.Elements(A + "InvoiceLine").Last().Descendants(A + "AdditionalItemProperty").Single(e => Value(e, "Name") == "delivery_note_number").Remove();
        missingNote.Elements(A + "InvoiceLine").Last().Element(A + "Item")!.Add(new XElement(A + "AdditionalItemProperty",
            new XElement(C + "Name", "delivery_date"), new XElement(C + "Value", "2026-01-03")));
        var noteIssue = RunCheck(missingNote).Issues.Single();
        Check(noteIssue.Reference == InvoicRow.LIN25 && noteIssue.Rows.ToString() == "2" &&
            InvoicRow.LIN25.Caption() == "INVOIC  ·  LIN 25" && InvoicRow.LIN25.Explanation().Contains("sumárnej"),
            "Chybajuci dodaci list na druhej polozke odkazuje na LIN 25 a podmienku sumarnej fakturacie");
        Check(partial.ByDespatch.ToString() == "1" && partial.Issues.Any(i => i.Path.Contains("delivery_party_gln") && i.Rows.ToString() == "2"),
            "Pri zbernej fakture sa nahrada prevadzky dodacim listom posudzuje pre kazdu polozku");
        var lineGln = groupSecond.Descendants(A + "AdditionalItemProperty").Single(e => Value(e, "Name") == "delivery_party_gln");
        lineGln.SetElementValue(C + "Value", "1234567890129");
        Check(RunCheck(grouped).Issues.Any(i => i.Path.Contains("delivery_party_gln") && i.Rows.ToString() == "2"),
            "Nespravny GLN predajne sa neskryje za platny hlavny GLN");

        var id = root.Element(A + "Delivery")!.Element(A + "DeliveryLocation")!.Element(C + "ID")!;
        id.SetAttributeValue("schemeID", "0160");
        Check(RunCheck(root).Issues.Single(i => i.Delivery).Path.Contains("BT-71") && !DeliveryCheck.ValidGln("1234567890129"),
            "GTIN ani nespravna kontrolna cislica neprejdu ako GLN miesta dodania");

        SetProperty(first, "delivery_party_gln", gln);
        SetProperty(first, "delivery_note_number", "DL-1");
        var second = new XElement(first);
        second.SetElementValue(C + "ID", "2");
        second.Descendants(C + "Value").Single(e => e.Value == "DL-1").Value = "DL-2";
        root.Add(second);
        result = RunCheck(root);
        Check(result.Consolidated && result.Issues.Single(i => i.Delivery).Rows.ToString() == "1–2" && result.Issues.Single(i => i.Delivery).Path.Contains("delivery_date"),
            "Pri roznych dodacich listoch datum z hlavicky nepokryje polozky zbernej faktury");
        SetProperty(first, "delivery_date", "2026-12-01");
        Check(RunCheck(root).Issues.Single(i => i.Delivery).Rows.ToString() == "2", "Ciastocne vyplnenie nezakryje chybajuci datum na druhej polozke");
        SetProperty(second, "delivery_date", "2026-12-02");
        Check(!RunCheck(root).Issues.Any(i => i.Delivery), "Uplne riadkove udaje pokryju zbernu fakturu");
        var late = new XElement(second);
        late.Descendants(C + "Value").Single(e => e.Value == "2026-12-02").Value = "2026-02-29";
        for (int i = 3; i <= 505; i++) root.Add(new XElement(i is 501 or 502 or 505 ? late : second));
        result = RunCheck(root);
        Check(result.LinesChecked == 505 && result.Issues.Single(i => i.Delivery).Rows.ToString() == "501–502, 505",
            "Kontrola aj za rychlym nahladom zoskupi vsetky chybne datumy bez straty poloziek");
        SetProperty(first, "batch_number", " ");
        Check(RunCheck(root).Issues.Any(i => i.Path.EndsWith("AdditionalItemProperty/cbc:Value")), "Pouzita vlastnost vyzaduje aj neprazdnu hodnotu");
        try { InvoiceCheck.Run(ParseDoc(basic), new CancellationToken(true)); throw new InvalidOperationException("Nezrusena kontrola"); }
        catch (OperationCanceledException) { checks.Add("Neaktualnu kontrolu mozno pri listovani zrusit"); }
        return ParseDoc(missingNote);
    }

    static IEnumerable<Button> Buttons(DependencyObject parent)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is Button button) yield return button;
            else foreach (var nested in Buttons(child)) yield return nested;
        }
    }

    internal static void Dialog(ViewerWindow window, string? output, bool light, Invoice sample)
    {
        // Skutocne kliknutie otvara modalne okno. Uzavrieme ho z jeho vlastnej slucky sprav.
        bool opened = false;
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var dialog = window.OwnedWindows.OfType<AppDialog>().SingleOrDefault();
            if (dialog == null) return;
            try
            {
                opened = dialog.Title == "Kontrola údajov";
                if (output != null) SelfTest.SaveWindow(dialog, System.IO.Path.Combine(output, light ? "check-light.png" : "check-dark.png"));
            }
            finally { dialog.Close(); }
        }));
        window.ProfileForTest.IssuesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!opened) throw new InvalidOperationException("Tlacidlo neotvorilo podrobnosti kontroly");

        var example = window.CheckDialog(sample, InvoiceCheck.Run(sample, default));
        if (!light) example.Width = 334;
        example.Show();
        try
        {
            example.UpdateLayout();
            if (output != null) SelfTest.SaveWindow(example, System.IO.Path.Combine(output, light ? "lin25-light.png" : "lin25-narrow-dark.png"));
            if (InvoicExtract.Load(InvoicRow.LIN25) == null) return;
            var zoom = Buttons(example).Single(b => b.Tag is InvoicRow.LIN25);
            bool enlarged = false;
            example.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var detail = example.OwnedWindows.OfType<AppDialog>().SingleOrDefault();
                if (detail == null) return;
                try
                {
                    enlarged = detail.Title == InvoicRow.LIN25.Caption();
                    if (output != null) SelfTest.SaveWindow(detail, System.IO.Path.Combine(output, light ? "extract-light.png" : "extract-dark.png"));
                }
                finally { detail.Close(); }
            }));
            zoom.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (!enlarged) throw new InvalidOperationException("Chyba zvacseny vyrez LIN 25");
        }
        finally { example.Close(); }
    }
}
