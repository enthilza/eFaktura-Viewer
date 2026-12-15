using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

// Povinne prvky a atributy podla stromov UBL Invoice a CreditNote v Peppol BIS Billing 3.0.
// Volitelna skupina moze chybat cela. Len ked ju dodavatel pouzije, vyzadujeme jej povinne deti.
internal static class BisFields
{
    internal sealed class Field(XName name, string? label, params Field[] children)
    {
        internal readonly XName Name = name;
        internal readonly string? Label = label;
        internal readonly Field[] Children = children;
        internal string Path { get; private set; } = "";

        internal void Bind(string prefix)
        {
            Path = prefix + (Name.Namespace == A ? "cac:" : Name.Namespace == C ? "cbc:" : "@") + Name.LocalName;
            foreach (var child in Children) child.Bind(Path + "/");
        }
    }

    static Field Basic(string name, string? label, params Field[] attributes) => new(C + name, label, attributes);
    static Field Group(string name, string label, params Field[] children) => new(A + name, label, children);
    static Field Optional(string name, params Field[] children) => new(A + name, null, children);
    static Field Scheme() => new("schemeID", "Schéma identifikátora");
    static Field Amount(string name, string? label = null) => Basic(name, label, new Field("currencyID", "Mena sumy"));
    static Field Reference(string name, string label) => Optional(name, Basic("ID", label));
    static Field TaxScheme() => Group("TaxScheme", "Daňový systém", Basic("ID", "Kód daňového systému"));
    static Field Address(bool delivery = false) => new(A + (delivery ? "Address" : "PostalAddress"), delivery ? null : "Poštová adresa",
        Optional("AddressLine", Basic("Line", "Riadok adresy")),
        Group("Country", "Krajina", Basic("IdentificationCode", "Kód krajiny")));
    static Field TaxId(bool required = false) => new(A + "PartyTaxScheme", required ? "Daňová identifikácia" : null,
        Basic("CompanyID", "Daňový identifikátor"), TaxScheme());

    static Field Partner(bool seller) => Group(seller ? "AccountingSupplierParty" : "AccountingCustomerParty",
        seller ? "Dodávateľ" : "Odberateľ", Group("Party", seller ? "Údaje dodávateľa" : "Údaje odberateľa",
            Basic("EndpointID", seller ? "Elektronická adresa dodávateľa (BT-34)" : "Elektronická adresa odberateľa (BT-49)", Scheme()),
            Reference("PartyIdentification", "Identifikátor partnera"),
            Optional("PartyName", Basic("Name", "Obchodné meno")), Address(), TaxId(),
            Group("PartyLegalEntity", "Identifikačné údaje", Basic("RegistrationName", seller ? "Názov dodávateľa (BT-27)" : "Názov odberateľa (BT-44)"))));

    static Field Tax(bool line = false) => Group(line ? "ClassifiedTaxCategory" : "TaxCategory", "Kategória DPH",
        Basic("ID", "Kód kategórie DPH"), TaxScheme());
    static Field Adjustment(bool document = false) => Optional("AllowanceCharge", [
        Basic("ChargeIndicator", "Rozlíšenie zľavy a prirážky"), Amount("Amount", "Suma zľavy alebo prirážky"),
        Amount("BaseAmount"), .. (document ? new[] { Tax() } : Array.Empty<Field>())]);

    static Field[] Header(bool credit) =>
    [
        Basic("CustomizationID", "Identifikátor špecifikácie (BT-24)"), Basic("ProfileID", "Identifikátor procesu (BT-23)"),
        Basic("ID", "Číslo dokladu (BT-1)"), Basic("IssueDate", "Dátum vystavenia (BT-2)"),
        Basic(credit ? "CreditNoteTypeCode" : "InvoiceTypeCode", "Druh dokladu (BT-3)"),
        Basic("DocumentCurrencyCode", "Mena dokladu (BT-5)"),
        Reference("OrderReference", "Číslo objednávky"),
        Optional("BillingReference", Group("InvoiceDocumentReference", "Odkaz na pôvodný doklad", Basic("ID", "Číslo pôvodného dokladu"))),
        Reference("DespatchDocumentReference", "Číslo dodacieho listu (BT-16)"), Reference("ReceiptDocumentReference", "Číslo príjemky"),
        Reference("OriginatorDocumentReference", "Číslo ponuky alebo verejného obstarávania"), Reference("ContractDocumentReference", "Číslo zmluvy"),
        Optional("AdditionalDocumentReference", Basic("ID", "Identifikátor súvisiaceho dokumentu"),
            Optional("Attachment", Basic("EmbeddedDocumentBinaryObject", null, new Field("mimeCode", "Typ prílohy"), new Field("filename", "Názov prílohy")),
                Optional("ExternalReference", Basic("URI", "Adresa externej prílohy")))),
        .. (credit ? Array.Empty<Field>() : new[] { Reference("ProjectReference", "Číslo projektu") }),
        Partner(true), Partner(false),
        Optional("PayeeParty", Reference("PartyIdentification", "Identifikátor príjemcu platby"),
            Group("PartyName", "Meno príjemcu platby", Basic("Name", "Meno príjemcu platby")),
            Optional("PartyLegalEntity", Basic("CompanyID", "Registračné číslo príjemcu platby"))),
        Optional("TaxRepresentativeParty", Group("PartyName", "Meno daňového zástupcu", Basic("Name", "Meno daňového zástupcu")), Address(), TaxId(true)),
        Optional("Delivery", Optional("DeliveryLocation", Address(true)), Optional("DeliveryParty", Group("PartyName", "Názov príjemcu", Basic("Name", "Názov príjemcu")))),
        Optional("PaymentMeans", Basic("PaymentMeansCode", "Spôsob úhrady (BT-81)"),
            Optional("CardAccount", Basic("PrimaryAccountNumberID", "Identifikátor karty"), Basic("NetworkID", "Kartová sieť")),
            Optional("PayeeFinancialAccount", Basic("ID", "Účet príjemcu (BT-84)"), Reference("FinancialInstitutionBranch", "Identifikátor banky")),
            Optional("PaymentMandate", Reference("PayerFinancialAccount", "Účet platiteľa"))),
        Optional("PaymentTerms", Basic("Note", "Platobné podmienky (BT-20)")), Adjustment(true),
        Group("TaxTotal", "Celková DPH", Amount("TaxAmount", "Suma DPH (BT-110)"),
            Optional("TaxSubtotal", Amount("TaxableAmount", "Základ dane (BT-116)"), Amount("TaxAmount", "Suma dane (BT-117)"), Tax())),
        Group("LegalMonetaryTotal", "Celkové sumy dokladu", Amount("LineExtensionAmount", "Súčet položiek (BT-106)"),
            Amount("TaxExclusiveAmount", "Suma bez DPH (BT-109)"), Amount("TaxInclusiveAmount", "Suma s DPH (BT-112)"),
            Amount("AllowanceTotalAmount"), Amount("ChargeTotalAmount"), Amount("PrepaidAmount"), Amount("PayableRoundingAmount"),
            Amount("PayableAmount", "Suma na úhradu (BT-115)"))
    ];

    static Field[] Line(bool credit) =>
    [
        Basic("ID", "Číslo položky (BT-126)"),
        Basic(credit ? "CreditedQuantity" : "InvoicedQuantity", "Množstvo (BT-129)", new Field("unitCode", "Merná jednotka (BT-130)")),
        Amount("LineExtensionAmount", "Suma položky bez DPH (BT-131)"),
        Optional("OrderLineReference", Basic("LineID", "Číslo položky objednávky")),
        Optional("DocumentReference", Basic("ID", "Odkaz na dokument"), Basic("DocumentTypeCode", "Druh dokumentu")),
        Adjustment(),
        Group("Item", "Údaje o položke", Basic("Name", "Názov položky (BT-153)"),
            Reference("BuyersItemIdentification", "Kód položky u odberateľa"), Reference("SellersItemIdentification", "Kód položky u dodávateľa"),
            Optional("StandardItemIdentification", Basic("ID", "Štandardný kód položky", Scheme())),
            Optional("OriginCountry", Basic("IdentificationCode", "Kód krajiny pôvodu")),
            Optional("CommodityClassification", Basic("ItemClassificationCode", "Klasifikácia položky", new Field("listID", "Číselník klasifikácie"))),
            Tax(true), Optional("AdditionalItemProperty", Basic("Name", "Názov vlastnosti (BT-160)"), Basic("Value", "Hodnota vlastnosti (BT-161)"))),
        Group("Price", "Cena položky", Amount("PriceAmount", "Jednotková cena (BT-146)"), Adjustment())
    ];

    // Cesty zostavime raz, aby sa pri velkych fakturach nevytvarali pre kazdu polozku.
    internal static readonly Field[] InvoiceHeader = Header(false), CreditHeader = Header(true);
    internal static readonly Field[] InvoiceLine = Line(false), CreditLine = Line(true);
    static BisFields()
    {
        foreach (var f in InvoiceHeader.Concat(CreditHeader)) f.Bind("");
        foreach (var f in InvoiceLine) f.Bind("cac:InvoiceLine/");
        foreach (var f in CreditLine) f.Bind("cac:CreditNoteLine/");
    }
}
