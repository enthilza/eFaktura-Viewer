using System.Globalization;
using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

// Kontrola dodacich udajov na spracovanie tovaru. Nie su to vseobecne povinne polia BIS3.
// BT-7 nie je datum dodania BT-72 a cislo objednavky nenahradza cislo dodacieho listu.
internal sealed class DeliveryCheck
{
    sealed class Field(string title, string key, string headerPath, string header, Func<string, bool> valid,
        InvoicRow single, InvoicRow multiple)
    {
        readonly RowRanges invalid = new();
        internal RowRanges Missing { get; } = new();
        internal bool EmptyHeader => header.Length == 0;
        internal bool SeenAt(int row) => seen == row;
        string? first;
        int seen;
        internal bool Multiple { get; private set; }
        internal bool Complete => Missing.Count == 0 && invalid.Count == 0 && first != null;

        internal void ValueAt(int row, string value)
        {
            if (value.Length == 0) return;
            seen = row;
            if (!valid(value)) { invalid.Add(row); return; }
            first ??= value;
            if (value != first) Multiple = true;
        }

        internal void EndLine(int row)
        {
            if (seen != row) Missing.Add(row);
        }

        internal IEnumerable<Finding> Findings(bool consolidated, string itemPath, RowRanges? unresolved = null)
        {
            // Pri jednej dodavke spolocna hodnota plati pre vsetky polozky. Pri viacerych
            // dodacich listoch datum z hlavicky neurcuje datum jednotlivych dodavok.
            bool useHeader = !consolidated && valid(header);
            var source = consolidated ? multiple : single;
            string path = itemPath + key + " · BT-161";
            if (invalid.Count > 0) yield return new(title + " – neplatná hodnota", path, invalid, CheckArea.Delivery, source);
            var missing = unresolved ?? Missing;
            if (!useHeader && missing.Count > 0)
            {
                bool headerInvalid = !consolidated && header.Length > 0;
                yield return new(title + (headerInvalid ? " – neplatný údaj v hlavičke a chýbajúci údaj v položkách" : " – chýba"),
                    consolidated ? path : headerPath + "\n" + path, missing, CheckArea.Delivery, source);
            }
        }
    }

    readonly Field date, location, note;
    readonly RowRanges withoutBoth = new(), withLineNote = new();
    internal RowRanges ByDespatch { get; private set; } = new();
    readonly string itemPath;
    readonly bool orderConsolidated;
    internal bool Consolidated => date.Multiple || location.Multiple || note.Multiple || orderConsolidated;
    internal bool AllLineDates => date.Complete;

    internal DeliveryCheck(Invoice invoice)
    {
        var root = invoice.Root;
        var delivery = root.Element(A + "Delivery");
        var id = delivery?.Element(A + "DeliveryLocation")?.Element(C + "ID");
        var gln = id?.Value.Trim() ?? "";
        // Identifikator dodacieho miesta nie je GLN odberatela ani sietova adresa 0245:DIC.
        if (gln.Length > 0 && (string?)id?.Attribute("schemeID") != "0088") gln = "?";
        location = new("GLN miesta dodania (predajne alebo skladu)", "delivery_party_gln", "cac:Delivery/cac:DeliveryLocation/cbc:ID [0088] · BT-71", gln, ValidGln,
            InvoicRow.HDR28, InvoicRow.LIN19);
        date = new("Dátum dodania", "delivery_date", "cac:Delivery/cbc:ActualDeliveryDate · BT-72", Value(delivery, "ActualDeliveryDate").Trim(),
            s => DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            InvoicRow.HDR08, InvoicRow.LIN20);
        note = new("Číslo dodacieho listu", "delivery_note_number", "cac:DespatchDocumentReference/cbc:ID · BT-16",
            Value(root.Element(A + "DespatchDocumentReference"), "ID").Trim(), s => s.Length > 0,
            InvoicRow.HDR18, InvoicRow.LIN25);
        orderConsolidated = Value(root.Element(A + "OrderReference"), "ID").Trim().Equals("Consolidated Invoice", StringComparison.OrdinalIgnoreCase);
        itemPath = (invoice.Credit ? "CreditNoteLine" : "InvoiceLine") + "/Item/AdditionalItemProperty · ";
    }

    // Kontrolna cislica GS1 je sucastou 13-miestneho GLN. Uvodne nuly sa nesmu stratit.
    internal static bool ValidGln(string value)
    {
        if (value.Length != 13 || value == "0000000000000") return false;
        int sum = 0;
        for (int i = 0; i < value.Length; i++)
        {
            if (!char.IsAsciiDigit(value[i])) return false;
            sum += (value[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }
        return sum % 10 == 0;
    }

    internal void ReadLine(XElement line, int row, CancellationToken token)
    {
        var item = line.Element(A + "Item");
        if (item != null)
            foreach (var attribute in item.Elements(A + "AdditionalItemProperty"))
            {
                token.ThrowIfCancellationRequested();
                var field = Value(attribute, "Name").Trim() switch
                {
                    "delivery_date" => date, "delivery_party_gln" => location, "delivery_note_number" => note, _ => null
                };
                field?.ValueAt(row, Value(attribute, "Value").Trim());
            }
        date.EndLine(row);
        location.EndLine(row);
        note.EndLine(row);
        if (!location.SeenAt(row))
            (note.SeenAt(row) ? withLineNote : withoutBoth).Add(row);
    }

    internal IEnumerable<Finding> Findings(bool buyerGln)
    {
        // Predajnu mozno dohladat cez dodaci list. Nikdy neprepisujeme XML ani
        // nezakryvame neplatny kod prevadzky. Pri zbernej FA rozhoduje list na riadku.
        RowRanges? unresolved = null;
        if (buyerGln && (Consolidated || location.EmptyHeader))
        {
            bool commonNote = !Consolidated && !note.EmptyHeader;
            ByDespatch = commonNote ? location.Missing : withLineNote;
            unresolved = commonNote ? new RowRanges() : withoutBoth;
        }
        return date.Findings(Consolidated, itemPath).Concat(location.Findings(Consolidated, itemPath, unresolved))
            .Concat(note.Findings(Consolidated, itemPath));
    }
}
