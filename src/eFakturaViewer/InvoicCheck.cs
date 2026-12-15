using System.Globalization;
using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

// Dodatocne udaje pre tuzemske tovarove faktury. Povinnost v INVOIC neznamena,
// ze ide o povinne pole Peppol. Udaje spolocne s BIS3 kontroluje InvoiceCheck iba raz.
internal sealed class InvoicCheck
{
    readonly Dictionary<string, Finding> issues = new(StringComparer.Ordinal);
    readonly XElement root;
    readonly string linePath;
    readonly bool referenceRequired;
    readonly HashSet<(string Category, decimal? Rate)> breakdown = [];
    bool ordererSpecified, hasLineReference;
    internal bool HasBuyerGln { get; private set; }

    internal InvoicCheck(Invoice invoice)
    {
        root = invoice.Root;
        linePath = invoice.Credit ? "cac:CreditNoteLine/" : "cac:InvoiceLine/";
        Partner(false);
        Partner(true);
        if (!IsDate(Value(root, "TaxPointDate")))
            Add("Dátum zdaniteľného plnenia chýba alebo je neplatný", "cbc:TaxPointDate · BT-7", InvoicRow.HDR06);
        Payment(invoice);

        // Typ referencie v UBL vyplyva z BillingReference. Pri viacerych povodnych
        // fakturach datum jednej nesmie zakryt chybajuci datum druhej.
        var references = root.Elements(A + "BillingReference").Elements(A + "InvoiceDocumentReference");
        referenceRequired = !references.Any() && (invoice.Credit || Value(root, "InvoiceTypeCode").Trim() is "381" or "383" or "384" or "386");
        if (references.Any(r => !IsDate(Value(r, "IssueDate"))))
            Add("Dátum pôvodného dokladu chýba alebo je neplatný", "cac:BillingReference/cac:InvoiceDocumentReference/cbc:IssueDate · BT-26", InvoicRow.HDR22);

        foreach (var tax in root.Elements(A + "TaxTotal").Elements(A + "TaxSubtotal").Elements(A + "TaxCategory"))
            breakdown.Add(VatKey(tax));
        var discounts = root.Elements(A + "AllowanceCharge").Where(x => Value(x, "ChargeIndicator").Trim() is "false" or "0");
        if (discounts.Any())
        {
            if (discounts.Any(x => !Has(x, "MultiplierFactorNumeric")))
                Add("Chýba percento zľavy na faktúre", "cac:AllowanceCharge/cbc:MultiplierFactorNumeric · BT-94", InvoicRow.SUM20);
            if (!Has(root.Element(A + "LegalMonetaryTotal"), "AllowanceTotalAmount"))
                Add("Chýba celková zľava na faktúre", "cac:LegalMonetaryTotal/cbc:AllowanceTotalAmount · BT-107", InvoicRow.SUM21);
        }
    }

    static bool Has(XElement? node, string key) => !string.IsNullOrWhiteSpace(Value(node, key));
    static bool IsDate(string value) => DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd",
        CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    static (string, decimal?) VatKey(XElement tax) =>
        (Value(tax, "ID").Trim(), decimal.TryParse(Value(tax, "Percent").Trim(), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var rate) ? rate : null);

    void Add(string title, string path, InvoicRow source, int row = 0)
    {
        if (!issues.TryGetValue(path, out var finding))
            issues[path] = finding = new Finding(title, path, new RowRanges(), CheckArea.Invoic, source);
        finding.Rows.Add(row);
    }

    void Partner(bool supplier)
    {
        string prefix = supplier ? "cac:AccountingSupplierParty/cac:Party/" : "cac:AccountingCustomerParty/cac:Party/";
        string role = supplier ? "dodávateľa" : "odberateľa";
        var party = root.Element(A + (supplier ? "AccountingSupplierParty" : "AccountingCustomerParty"))?.Element(A + "Party");
        var ids = party?.Elements(A + "PartyIdentification").Elements(C + "ID") ?? [];
        var legal = party?.Element(A + "PartyLegalEntity");
        var glns = ids.Where(x => (string?)x.Attribute("schemeID") == "0088");
        // Adresa Peppol 0245, GLN skladu a GLN koncoveho zakaznika identifikuju ine roly.
        bool missing = !glns.Any(id => !string.IsNullOrWhiteSpace(id.Value));
        bool valid = !missing && glns.All(id => DeliveryCheck.ValidGln(id.Value.Trim()));
        // BT-46 musi byt priamo pri odberatelovi, aj ked objednavatelom je ta ista centrala.
        if (!supplier) HasBuyerGln = valid;
        if (!valid)
        {
            string code = supplier ? "BT-29" : "BT-46";
            Add((missing ? "Chýba GLN " : "Neplatný GLN ") + role + " (" + code + ")",
                prefix + "cac:PartyIdentification/cbc:ID [0088]", supplier ? InvoicRow.HDR30 : InvoicRow.HDR24);
        }
        var company = legal?.Element(C + "CompanyID");
        if (!(company != null && (string?)company.Attribute("schemeID") is (null or "0158") && !string.IsNullOrWhiteSpace(company.Value)) &&
            !ids.Any(id => (string?)id.Attribute("schemeID") == "0158" && !string.IsNullOrWhiteSpace(id.Value)))
            Add("Chýba IČO " + role, prefix + "cac:PartyLegalEntity/cbc:CompanyID · " + (supplier ? "BT-30" : "BT-47"),
                supplier ? InvoicRow.HDR31 : InvoicRow.HDR25);
        if (!supplier && !HasTaxNumber(party))
            Add("Chýba DIČ odberateľa", prefix + "cbc:EndpointID [0245] · BT-49", InvoicRow.HDR26);
        if (supplier && !Has(legal, "CompanyLegalForm"))
            Add("Chýba zápis dodávateľa v obchodnom registri", prefix + "cac:PartyLegalEntity/cbc:CompanyLegalForm · BT-33", InvoicRow.HDD24);

        var address = party?.Element(A + "PostalAddress");
        void Address(string key, string label, InvoicRow source)
        {
            if (!Has(address, key))
                Add("Chýba " + label + " " + role, prefix + "cac:PostalAddress/cbc:" + key, source);
        }
        Address("StreetName", "ulica", supplier ? InvoicRow.HDD18 : InvoicRow.HDD07);
        Address("CityName", "mesto", supplier ? InvoicRow.HDD22 : InvoicRow.HDD11);
        Address("PostalZone", "PSČ", supplier ? InvoicRow.HDD23 : InvoicRow.HDD12);
    }

    static bool HasTaxNumber(XElement? party)
    {
        static bool TaxNumber(string text) => text.Length == 10 && text.All(char.IsAsciiDigit);
        var endpoint = party?.Element(C + "EndpointID");
        if ((string?)endpoint?.Attribute("schemeID") == "0245" && TaxNumber(endpoint.Value.Trim())) return true;
        return party?.Elements(A + "PartyTaxScheme").Elements(C + "CompanyID").Any(id =>
        {
            string text = id.Value.Trim();
            return TaxNumber(text.StartsWith("SK", StringComparison.OrdinalIgnoreCase) ? text[2..] : text);
        }) == true;
    }

    void Payment(Invoice invoice)
    {
        var payments = root.Elements(A + "PaymentMeans");
        if (!IsDate(Value(root, "DueDate")) && !payments.Any(p => IsDate(Value(p, "PaymentDueDate"))))
            Add("Dátum splatnosti chýba alebo je neplatný", (invoice.Credit ? "cac:PaymentMeans/cbc:PaymentDueDate" : "cbc:DueDate") + " · BT-9", InvoicRow.HDR11);
        if (!payments.Any())
            Add("Chýba spôsob úhrady", "cac:PaymentMeans/cbc:PaymentMeansCode · BT-81", InvoicRow.HDR12);
        if (invoice.VariableSymbol() == null)
            Add("Variabilný symbol chýba alebo je nejednoznačný", "cac:PaymentMeans/cbc:PaymentID · BT-83", InvoicRow.HDR37);

        var accounts = payments.Elements(A + "PayeeFinancialAccount");
        static bool IsIban(XElement account)
        {
            string id = Value(account, "ID").Replace(" ", "");
            return id.Length is >= 15 and <= 34 && char.IsAsciiLetter(id[0]) && char.IsAsciiLetter(id[1]) &&
                char.IsAsciiDigit(id[2]) && char.IsAsciiDigit(id[3]) && id.All(char.IsAsciiLetterOrDigit);
        }
        static bool HasBic(XElement account)
        {
            string code = Value(account.Element(A + "FinancialInstitutionBranch"), "ID").Trim();
            return code.Length is 8 or 11 && code.All(char.IsAsciiLetterOrDigit);
        }
        const string prefix = "cac:PaymentMeans/cac:PayeeFinancialAccount/";
        bool iban = accounts.Any(IsIban);
        if (!iban)
            Add("Chýba účet vo formáte IBAN", prefix + "cbc:ID · BT-84", InvoicRow.HDR42);
        // Pri viacerych uctoch treba mat oba udaje pri tom istom ucte.
        if (!accounts.Any(a => (!iban || IsIban(a)) && HasBic(a)))
            Add("Chýba BIC (SWIFT) banky k účtu", prefix + "cac:FinancialInstitutionBranch/cbc:ID · BT-86", InvoicRow.HDR43);
    }

    internal void ReadLine(XElement line, int row, CancellationToken token)
    {
        var item = line.Element(A + "Item");
        const string properties = "cac:Item/cac:AdditionalItemProperty · ";
        if (item == null) return; // Chybajucu celu skupinu uz oznacil BIS3.
        var product = item.Element(A + "StandardItemIdentification")?.Element(C + "ID");
        if ((string?)product?.Attribute("schemeID") != "0160" || string.IsNullOrWhiteSpace(product.Value))
            Add("Chýba EAN (GTIN) tovaru", linePath + "cac:Item/cac:StandardItemIdentification/cbc:ID [0160] · BT-157", InvoicRow.LIN03, row);

        string type = "", reference = "", referenceDate = "", referenceType = "";
        bool dutyCode = false, dutyBasis = false, dutyAmount = false;
        foreach (var attribute in item.Elements(A + "AdditionalItemProperty"))
        {
            token.ThrowIfCancellationRequested();
            string value = Value(attribute, "Value").Trim();
            if (value.Length == 0) continue;
            switch (Value(attribute, "Name").Trim())
            {
                case "item_type": type = value; break;
                case "ordered_by_gln":
                    ordererSpecified = true;
                    if (!DeliveryCheck.ValidGln(value))
                        Add("Neplatný GLN objednávateľa", linePath + properties + "ordered_by_gln · BT-161", InvoicRow.LIN18, row);
                    break;
                case "invoice_reference_number": reference = value; break;
                case "invoice_reference_date": referenceDate = value; break;
                case "invoice_reference_type": referenceType = value; break;
                case "excise_duty_category_code": dutyCode = true; break;
                case "excise_duty_basis": dutyBasis = true; break;
                case "excise_duty_amount": dutyAmount = true; break;
            }
        }
        if (type is not ("Z" or "O"))
            Add("Typ položky pre tovar (Z) alebo obal (O) chýba alebo je neplatný", linePath + properties + "item_type · BT-161", InvoicRow.LIN05, row);
        // Polozkovy odkaz LIN27–29 je volitelny. Ak hlavicka obsahuje odkaz,
        // samotne zopakovanie jeho cisla pri tovare nevyzaduje dalsi datum.
        if (referenceRequired && reference.Length + referenceType.Length + referenceDate.Length > 0)
        {
            hasLineReference = true;
            if (reference.Length == 0 || referenceType.Length == 0 || !IsDate(referenceDate))
                Add("Neúplný odkaz na pôvodný doklad", linePath + properties +
                    "invoice_reference_type / invoice_reference_number / invoice_reference_date", InvoicRow.LIN27_29, row);
        }

        // Bez zlavy je cena pred zlavou totozna s jednotkovou cenou.
        var price = line.Element(A + "Price");
        if (price?.Elements(A + "AllowanceCharge").Any(a => !Has(a, "BaseAmount")) == true)
            Add("Chýba cena pred zľavou", linePath + "cac:Price/cac:AllowanceCharge/cbc:BaseAmount · BT-148", InvoicRow.LIN07, row);
        if ((dutyCode || dutyBasis || dutyAmount) && !(dutyCode && dutyBasis && dutyAmount) &&
            (price?.Element(A + "AllowanceCharge") != null || line.Elements(A + "AllowanceCharge").Any(a => Value(a, "ChargeIndicator").Trim() == "false")))
            Add("Neúplné údaje o spotrebnej dani pri zľave", linePath + properties +
                "excise_duty_category_code / excise_duty_basis / excise_duty_amount", InvoicRow.LIN15_17, row);

        // Pozadujeme rozpis len pre pouzite sadzby, bez doplnania fiktivnych nulovych skupin.
        foreach (var tax in item.Elements(A + "ClassifiedTaxCategory"))
        {
            var key = VatKey(tax);
            if (breakdown.Count != 0 && key.Item1.Length > 0 && !breakdown.Contains(key))
                Add("V rozpise DPH chýba kategória alebo sadzba položky",
                    "cac:TaxTotal/cac:TaxSubtotal/cac:TaxCategory · BT-118 / BT-119", InvoicRow.SUM02_10, row);
        }
    }

    internal IEnumerable<Finding> Finish(DeliveryCheck delivery, int count)
    {
        if (!ordererSpecified)
            Add("Chýba GLN objednávateľa (centrály)", linePath + "cac:Item/cac:AdditionalItemProperty · ordered_by_gln · BT-161", InvoicRow.HDR27);
        if (referenceRequired && !hasLineReference)
            Add("Chýba odkaz na pôvodný doklad s číslom a dátumom",
                "cac:BillingReference/cac:InvoiceDocumentReference · BT-25 / BT-26", InvoicRow.HDR20_22);

        if (delivery.Consolidated)
        {
            var period = root.Element(A + "InvoicePeriod");
            string start = Value(period, "StartDate").Trim(), end = Value(period, "EndDate").Trim();
            // Ak su pri vsetkych polozkach datumy, krajny den z kazdej strany
            // obdobia sa da zistit aj bez samostatneho zaznamu v hlavicke.
            if ((!delivery.AllLineDates && (!IsDate(start) || !IsDate(end))) ||
                (start.Length > 0 && !IsDate(start)) || (end.Length > 0 && !IsDate(end)) ||
                (start.Length > 0 && end.Length > 0 && string.CompareOrdinal(start, end) > 0))
                Add("Obdobie zbernej faktúry chýba alebo je neplatné",
                    "cac:InvoicePeriod/cbc:StartDate a cbc:EndDate alebo delivery_date pri každej položke", InvoicRow.HDR09_10);
        }
        else if (!Has(root.Element(A + "Delivery")?.Element(A + "DeliveryParty")?.Element(A + "PartyName"), "Name"))
            Add("Chýba názov miesta dodania", "cac:Delivery/cac:DeliveryParty/cac:PartyName/cbc:Name · BT-70", InvoicRow.HDR46);

        if (count > 25000)
            Add("Doklad prekračuje limit 25 000 položiek pre INVOIC", "Počet položiek v XML", InvoicRow.Limit);
        return issues.Values;
    }
}
