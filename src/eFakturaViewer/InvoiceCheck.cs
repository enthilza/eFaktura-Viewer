using System.Globalization;
using System.Text;
using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

// Pri 100 000 polozkach by samostatna sprava pre kazdy riadok zahltila okno.
// Rozsahy pouzivaju poradie poloziek v XML, aj ked dodavatel vynechal alebo opakoval ID.
internal sealed class RowRanges
{
    readonly StringBuilder finished = new();
    int start, end;
    internal int Count { get; private set; }

    internal void Add(int row)
    {
        if (row <= end) return;
        if (row != end + 1 && end > 0) { finished.Append(Last()).Append(", "); start = row; }
        if (end == 0) start = row;
        end = row;
        Count++;
    }

    string Last() => start == end ? start.ToString(CultureInfo.InvariantCulture) : $"{start}–{end}";
    public override string ToString() => Count == 0 ? "" : finished.ToString() + Last();
}

internal enum CheckArea { Bis, Delivery, Invoic, Editel }
internal sealed record Finding(string Title, string Path, RowRanges Rows, CheckArea Area = CheckArea.Bis,
    InvoicRow? Reference = null)
{
    internal bool Delivery => Area == CheckArea.Delivery;
}

internal sealed class InvoiceCheck
{
    readonly Dictionary<(string Title, string Path), Finding> issues = new();
    readonly HashSet<string> vatCategories = new(StringComparer.Ordinal);
    internal IReadOnlyCollection<Finding> Issues => issues.Values;
    internal bool Consolidated { get; private set; }
    internal int LinesChecked { get; private set; }
    internal RowRanges ByDespatch { get; private set; } = new();

    internal static InvoiceCheck Run(Invoice invoice, CancellationToken token)
    {
        var result = new InvoiceCheck();
        if (!invoice.IsInvoice) return result;
        token.ThrowIfCancellationRequested();
        result.Required(invoice.Root, invoice.Credit ? BisFields.CreditHeader : BisFields.InvoiceHeader, 0, token);
        result.Conditions(invoice);
        var fields = invoice.Credit ? BisFields.CreditLine : BisFields.InvoiceLine;
        var delivery = invoice.Extended ? new DeliveryCheck(invoice) : null;
        var invoic = invoice.Extended ? new InvoicCheck(invoice) : null;
        var editel = invoice.Extended ? new EditelCheck(invoice) : null;
        foreach (var line in invoice.Lines)
        {
            token.ThrowIfCancellationRequested();
            int row = ++result.LinesChecked;
            result.Required(line, fields, row, token);
            result.PeriodAndAdjustments(line, row);
            delivery?.ReadLine(line, row, token);
            invoic?.ReadLine(line, row, token);
            editel?.ReadLine(line, row, token);
        }
        if (result.LinesChecked == 0)
            result.Add("Chýbajú položky dokladu", invoice.Credit ? "cac:CreditNoteLine" : "cac:InvoiceLine");
        result.TaxIdentifiers(invoice.Root);
        if (delivery != null && invoic != null)
        {
            result.Consolidated = delivery.Consolidated;
            foreach (var (key, finding) in result.issues)
                if (InvoicReference.ForBis(finding.Path, result.Consolidated) is { } source)
                    result.issues[key] = finding with { Reference = source };
            foreach (var issue in delivery.Findings(invoic.HasBuyerGln).Concat(invoic.Finish(delivery, result.LinesChecked)).Concat(editel!.Issues))
                result.issues.Add((issue.Title, issue.Path), issue);
            result.ByDespatch = delivery.ByDespatch;
        }
        return result;
    }

    void Add(string title, string path, int row = 0)
    {
        if (!issues.TryGetValue((title, path), out var issue))
            issues[(title, path)] = issue = new Finding(title, path, new RowRanges());
        issue.Rows.Add(row);
    }

    static bool Has(XElement? node, string key) => !string.IsNullOrWhiteSpace(Value(node, key));

    void Required(XElement parent, BisFields.Field[] fields, int row, CancellationToken token)
    {
        foreach (var field in fields)
        {
            // Atributy UBL nemaju prefix. Cudzi element s rovnakym lokalnym menom nepocitame.
            if (field.Name.Namespace == XNamespace.None)
            {
                if (string.IsNullOrWhiteSpace((string?)parent.Attribute(field.Name))) Add(field.Label!, field.Path, row);
                continue;
            }
            if (parent.Element(field.Name) == null)
            {
                if (field.Label != null) Add(field.Label, field.Path, row);
                continue;
            }
            foreach (var child in parent.Elements(field.Name))
            {
                token.ThrowIfCancellationRequested();
                if (field.Label != null && field.Name.Namespace == C &&
                    (child.HasElements || string.IsNullOrWhiteSpace(child.Value)))
                    Add(field.Label, field.Path, row);
                if (field.Children.Length > 0) Required(child, field.Children, row, token);
                if (field.Name == A + "TaxCategory" || field.Name == A + "ClassifiedTaxCategory")
                {
                    var category = Value(child, "ID").Trim();
                    if (parent.Name != A + "TaxSubtotal" && category.Length is 1 or 2 && IsVat(child))
                        vatCategories.Add(category);
                    if (category is ("S" or "Z" or "E" or "AE" or "K" or "G" or "L" or "M") && !Has(child, "Percent"))
                        Add("Sadzba DPH", field.Path + "/cbc:Percent", row);
                    if (parent.Name == A + "TaxSubtotal" && category is ("AE" or "E" or "K" or "G" or "O") &&
                        !Has(child, "TaxExemptionReason") && !Has(child, "TaxExemptionReasonCode"))
                        Add("Dôvod oslobodenia od DPH alebo jeho kód", field.Path + "/cbc:TaxExemptionReason · BT-120 / BT-121");
                }
            }
        }
    }

    void PeriodAndAdjustments(XElement parent, int row)
    {
        foreach (var period in parent.Elements(A + "InvoicePeriod"))
            if (!Has(period, "StartDate") && !Has(period, "EndDate") && (row != 0 || !Has(period, "DescriptionCode")))
                Add("Začiatok alebo koniec obdobia", row == 0 ? "cac:InvoicePeriod · BR-CO-19" : "cac:InvoicePeriod · BR-CO-20", row);
        foreach (var adjustment in parent.Elements(A + "AllowanceCharge"))
            if (!Has(adjustment, "AllowanceChargeReason") && !Has(adjustment, "AllowanceChargeReasonCode"))
                Add("Dôvod zľavy alebo prirážky, prípadne jeho kód", row == 0 ? "cac:AllowanceCharge · BR-CO-21/22" : "cac:AllowanceCharge · BR-CO-23/24", row);
    }

    static bool IsVat(XElement group) => Value(group.Element(A + "TaxScheme"), "ID").Trim().Equals("VAT", StringComparison.OrdinalIgnoreCase);

    static bool HasVatId(XElement? party) =>
        party?.Elements(A + "PartyTaxScheme").Any(x => Has(x, "CompanyID") && IsVat(x)) == true;

    void TaxIdentifiers(XElement root)
    {
        var seller = root.Element(A + "AccountingSupplierParty")?.Element(A + "Party");
        var buyer = root.Element(A + "AccountingCustomerParty")?.Element(A + "Party");
        // Adresa v sieti Peppol (napr. 0245:DIC) nie je nahradou registracie pre DPH.
        bool intra = vatCategories.Contains("K");
        if (seller != null && !HasVatId(seller) && !HasVatId(root.Element(A + "TaxRepresentativeParty")))
        {
            if (intra || vatCategories.Contains("G"))
                Add("IČ DPH dodávateľa alebo daňového zástupcu", "BT-31 / BT-63");
            else if (vatCategories.Overlaps(["S", "Z", "E", "AE", "L", "M"]) &&
                !seller.Elements(A + "PartyTaxScheme").Any(x => Has(x, "CompanyID")))
                Add("Daňový identifikátor dodávateľa alebo IČ DPH jeho zástupcu", "BT-31 / BT-32 / BT-63");
        }
        if (buyer == null || HasVatId(buyer)) return;
        if (intra) Add("IČ DPH odberateľa", "BT-48 · BR-IC-02/03/04");
        else if (vatCategories.Contains("AE") && !Has(buyer.Element(A + "PartyLegalEntity"), "CompanyID"))
            Add("IČ DPH alebo registračné číslo odberateľa", "BT-48 / BT-47 · BR-AE-02/03/04");
    }

    void Conditions(Invoice invoice)
    {
        var root = invoice.Root;
        if (!Has(root, "BuyerReference") && root.Element(A + "OrderReference") == null)
            Add("Referencia odberateľa alebo číslo objednávky", "cbc:BuyerReference / cac:OrderReference/cbc:ID · R003");
        var seller = root.Element(A + "AccountingSupplierParty")?.Element(A + "Party");
        if (seller != null &&
            !seller.Elements(A + "PartyIdentification").Elements(C + "ID").Any(x => (string?)x.Attribute("schemeID") != "SEPA" && !string.IsNullOrWhiteSpace(x.Value)) &&
            !Has(seller.Element(A + "PartyLegalEntity"), "CompanyID") &&
            !HasVatId(seller))
            Add("Identifikátor, registračné číslo alebo IČ DPH dodávateľa", "BT-29 / BT-30 / BT-31 · BR-CO-26");
        var breakdown = root.Elements(A + "TaxTotal").Elements(A + "TaxSubtotal");
        if (root.Element(A + "TaxTotal") != null && !breakdown.Any())
            Add("Rozpis DPH podľa kategórií", "cac:TaxTotal/cac:TaxSubtotal · BR-CO-18");
        if (breakdown.Elements(A + "TaxCategory").Any(x => IsVat(x) && Value(x, "ID").Trim() == "K"))
        {
            // Aj zakladny BIS3 vyzaduje pri dodani do ineho clenskeho statu datum
            // alebo obdobie a krajinu dodania. GLN prevadzky tym povinne nie je.
            var delivery = root.Element(A + "Delivery");
            if (!Has(delivery, "ActualDeliveryDate") && root.Element(A + "InvoicePeriod") == null)
                Add("Dátum dodania alebo fakturačné obdobie", "BT-72 / BG-14 · BR-IC-11");
            var address = delivery?.Element(A + "DeliveryLocation")?.Element(A + "Address");
            if (address == null) Add("Krajina dodania", "cac:Delivery/cac:DeliveryLocation/cac:Address/cac:Country/cbc:IdentificationCode · BR-IC-12");
        }

        var due = Value(root.Element(A + "LegalMonetaryTotal"), "PayableAmount").Trim();
        if (!invoice.Credit && decimal.TryParse(due, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            && amount > 0 && !Has(root, "DueDate") && root.Element(A + "PaymentTerms") == null)
            Add("Dátum splatnosti alebo platobné podmienky", "cbc:DueDate / cac:PaymentTerms/cbc:Note · BR-CO-25");
        foreach (var payment in root.Elements(A + "PaymentMeans"))
            if (Value(payment, "PaymentMeansCode").Trim() is "30" or "58" && payment.Element(A + "PayeeFinancialAccount") == null)
                Add("Účet príjemcu bankového prevodu", "cac:PaymentMeans/cac:PayeeFinancialAccount/cbc:ID · BR-61");
        PeriodAndAdjustments(root, 0);
    }
}
