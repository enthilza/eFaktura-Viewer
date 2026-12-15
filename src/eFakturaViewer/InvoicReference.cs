namespace eFakturaViewer;

// Identifikator je viazany na pravidlo, nie na preklad chybovej spravy ani na text od dodavatela.
// Kazdy obrazok je len vyrez prislusneho riadka z vydania 01.10.2025.
internal enum InvoicRow
{
    HDR02, HDR03, HDR05, HDR06, HDR08, HDR09_10, HDR11, HDR12, HDR18, HDR20_22, HDR21, HDR22, HDR24, HDR25, HDR26, HDR27, HDR28, HDR30, HDR31, HDR37, HDR39,
    HDR42, HDR43, HDR46, HDD02, HDD07, HDD11, HDD12, HDD13, HDD18, HDD22, HDD23, HDD24, LIN02, LIN03, LIN05,
    LIN06, LIN07, LIN10, LIN11, LIN12, LIN13, LIN15_17, LIN18, LIN19, LIN20, LIN25, LIN27_29, LIN34,
    SUM02_10, SUM05, SUM10, SUM20, SUM21, SUM30, SUM34,
    Limit,
}

internal static class InvoicReference
{
    internal static string Caption(this InvoicRow row)
    {
        if (row == InvoicRow.Limit) return "INVOIC  ·  Poznámky";
        var code = row.ToString();
        return "INVOIC  ·  " + code[..3] + " " + code[3..].TrimStart('0').Replace('_', '–');
    }

    internal static string Explanation(this InvoicRow row) => row switch
    {
        InvoicRow.HDR08 or InvoicRow.HDR18 or InvoicRow.HDR28 or InvoicRow.HDR46 =>
            "Pri jednotkovej fakturácii je tento údaj povinný v hlavičke správy INVOIC.",
        InvoicRow.LIN25 => "Pri sumárnej fakturácii je číslo dodacieho listu povinné pri každej položke.",
        InvoicRow.LIN20 => "Pri sumárnej fakturácii je dátum dodania povinný pri každej položke.",
        InvoicRow.LIN19 => "Pri sumárnej fakturácii je GLN miesta dodania povinný pri každej položke.",
        InvoicRow.HDR09_10 => "Pri sumárnej fakturácii je povinné obdobie od prvej do poslednej dodávky. V XML ho možno určiť aj z dátumov všetkých položiek.",
        InvoicRow.HDR20_22 or InvoicRow.HDR22 =>
            "Pri dobropise, vrubopise alebo zálohovej faktúre je povinný odkaz na pôvodný doklad s číslom a dátumom.",
        InvoicRow.HDR21 => "Číslo je povinné pri odkaze na pôvodný doklad s uvedeným dátumom.",
        InvoicRow.HDR24 => "V správe INVOIC je GLN odberateľa povinný. V XML patrí do BT-46 so schémou 0088.",
        InvoicRow.HDR27 => "V správe INVOIC je GLN objednávateľa povinný v hlavičke. V rozšírenom XML sa uvádza ako ordered_by_gln.",
        InvoicRow.LIN18 => "GLN objednávateľa je pri položke nepovinný. Ak je uvedený, kontroluje sa jeho platnosť.",
        InvoicRow.LIN27_29 => "Odkaz pri položke je nepovinný. Ak nahrádza povinný odkaz v hlavičke, musí obsahovať typ, číslo a dátum.",
        InvoicRow.LIN15_17 => "Údaje o spotrebnej dani sú povinné pri zľave z ceny bez spotrebnej dane.",
        InvoicRow.SUM20 or InvoicRow.SUM21 =>
            "Údaj je povinný pri zľave z celej faktúry. Samotné zľavy na položkách nestačia.",
        InvoicRow.SUM02_10 => "V správe INVOIC je povinný rozpis DPH. V XML sa kontrolujú sadzby použité na doklade.",
        InvoicRow.Limit => "Štruktúra INVOIC povoľuje najviac 25 000 položiek. Prehliadač skontroloval všetky položky.",
        _ => "V štruktúre správy INVOIC je tento údaj povinný."
    };

    // Aj polia spolocne s BIS3 maju zdroj v INVOIC. Odkaz pridavame iba pri
    // rozsirenej fakture a iba pre zhodny vyznam (napr. mena dokladu, nie atribut sumy).
    internal static InvoicRow? ForBis(string path, bool consolidated)
    {
        const string invoice = "cac:InvoiceLine/", credit = "cac:CreditNoteLine/";
        var line = path.StartsWith(invoice, StringComparison.Ordinal) ? path[invoice.Length..] :
            path.StartsWith(credit, StringComparison.Ordinal) ? path[credit.Length..] : null;
        if (line != null)
            return line switch
            {
                "cbc:ID" => InvoicRow.LIN02,
                "cbc:InvoicedQuantity" or "cbc:CreditedQuantity" => InvoicRow.LIN06,
                "cac:Price" or "cac:Price/cbc:PriceAmount" => InvoicRow.LIN10,
                "cbc:LineExtensionAmount" => InvoicRow.LIN11,
                "cac:Item/cac:ClassifiedTaxCategory/cbc:Percent" => InvoicRow.LIN12,
                "cbc:InvoicedQuantity/@unitCode" or "cbc:CreditedQuantity/@unitCode" => InvoicRow.LIN13,
                "cac:Item/cbc:Name" => InvoicRow.LIN34,
                _ => null
            };

        return path switch
        {
            "cbc:ID" => InvoicRow.HDR02,
            "cbc:InvoiceTypeCode" or "cbc:CreditNoteTypeCode" => InvoicRow.HDR03,
            "cbc:IssueDate" => InvoicRow.HDR05,
            "cac:PaymentMeans/cbc:PaymentMeansCode" => InvoicRow.HDR12,
            "cac:DespatchDocumentReference/cbc:ID" when !consolidated => InvoicRow.HDR18,
            "cac:BillingReference/cac:InvoiceDocumentReference/cbc:ID" => InvoicRow.HDR21,
            "cbc:DocumentCurrencyCode" => InvoicRow.HDR39,
            "cac:AccountingCustomerParty/cac:Party/cac:PartyLegalEntity/cbc:RegistrationName" => InvoicRow.HDD02,
            "cac:AccountingSupplierParty/cac:Party/cac:PartyLegalEntity/cbc:RegistrationName" => InvoicRow.HDD13,
            "cac:TaxTotal/cac:TaxSubtotal · BR-CO-18" => InvoicRow.SUM02_10,
            "cac:LegalMonetaryTotal/cbc:TaxExclusiveAmount" => InvoicRow.SUM05,
            "cac:TaxTotal/cbc:TaxAmount" => InvoicRow.SUM10,
            "cac:LegalMonetaryTotal/cbc:TaxInclusiveAmount" => InvoicRow.SUM30,
            "cac:LegalMonetaryTotal/cbc:PayableAmount" => InvoicRow.SUM34,
            _ => null
        };
    }
}
