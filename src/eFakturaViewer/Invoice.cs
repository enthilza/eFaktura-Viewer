using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace eFakturaViewer;

internal sealed record Attachment(string Name, XElement Element)
{
    public byte[] Read()
    {
        // Prilohu dekodujeme az na poziadanie. Chybne PDF tak nezablokuje nahlad vytvoreny z XML.
        // Hlavicka je iba rychla kontrola; skutocnu citatelnost overi PDF komponent Windows.
        var bytes = Convert.FromBase64String(Element.Value);
        if (bytes.Length > Invoice.MaxBytes || bytes.Length < 5 || System.Text.Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-")
            throw new InvalidDataException("Vložená príloha nie je čitateľné PDF.");
        return bytes;
    }
}

internal sealed class Invoice
{
    // Zberne tovarove faktury maju desattisice poloziek. Limity chrania pamat pocitaca, nie su
    // obmedzenim BIS: 100 000 poloziek FMCG ma priblizne 180 MB XML a pri nahlade asi 3 GB pamate.
    internal const int MaxBytes = 256 * 1024 * 1024;
    internal const int MaxLines = 100000;
    // Prefixy cbc/cac si moze dodavatel pomenovat inak; rozhoduje URI namespace.
    internal static readonly XNamespace C = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    internal static readonly XNamespace A = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    internal const string Profile = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";
    internal XDocument Xml { get; }
    internal XElement Root => Xml.Root!;
    internal bool IsInvoice { get; }
    internal bool Credit => Root.Name.LocalName == "CreditNote";
    internal string Number => Value(Root, "ID");
    internal string Currency => Value(Root, "DocumentCurrencyCode");
    // Samotna priloha ani lubovolna vlastnost nedokazuju FMCG. Oznacenie viazeme na znamy slovnik doplnkov.
    internal bool Extended { get; }
    internal List<Attachment> Attachments { get; }
    // Vsetky vlozene dokumenty vratane PDF; zo zoznamu ich otvara asociovana aplikacia Windows.
    internal List<EmbeddedFile> Files { get; }
    const string TooLarge = "XML presahuje limit 256 MB.";
    internal IEnumerable<XElement> Lines => Root.Elements(A + (Credit ? "CreditNoteLine" : "InvoiceLine"));
    internal byte[] Source { get; }
    internal string Path { get; }
    internal static string Value(XElement? e, string name) => e?.Element(C + name)?.Value ?? "";
    // Rezerva na dlhy nazov dodavatela, datumy a koncove cislo. Prilis dlhu referenciu neskracujeme na iny VS.
    static readonly Regex PaymentSymbol = new(@"\A(?<vs>[0-9]{1,64})\z|(?:\A|/)\s*VS\s*(?:[:=]\s*)?(?<vs>[0-9]{1,64})\s*(?=/|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal string? VariableSymbol()
    {
        // PaymentID moze byt aj volna referencia alebo kombinacia /VS.../SS.../KS...
        // Cislice z roznych symbolov nespajame a VS nechavame ako text kvoli uvodnym nulam.
        string? symbol = null;
        foreach (var payment in Root.Elements(A + "PaymentMeans").Elements(C + "PaymentID"))
        {
            foreach (Match match in PaymentSymbol.Matches(payment.Value.Trim()))
            {
                var value = match.Groups["vs"].Value;
                if (symbol != null && symbol != value) return null;
                symbol = value;
            }
        }
        return symbol;
    }

    internal static string Date(string s)
    {
        // Datum faktury je kalendarny den, nie okamih na casovej osi. Pasmo nesmie posunut den.
        if (!System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d{4}-\d{2}-\d{2}(?:Z|[+-](?:(?:0\d|1[0-3]):[0-5]\d|14:00))?$")) return s;
        return DateOnly.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : s;
    }
    internal static string Money(string s)
    {
        // Cena za jednotku moze mat aj viac ako 28 desatinnych miest. Formatujeme zapis bez
        // aritmetiky: zachovame kazdu cifru a nevnesieme zaokruhlenie ani limit typu decimal.
        var match = System.Text.RegularExpressions.Regex.Match(s, @"^([+-]?)([0-9]+)(?:\.([0-9]+))?$");
        if (!match.Success) return s;
        var whole = match.Groups[2].Value.TrimStart('0'); if (whole.Length == 0) whole = "0";
        whole = System.Text.RegularExpressions.Regex.Replace(whole, @"\B(?=(?:[0-9]{3})+(?![0-9]))", "\u00a0");
        return match.Groups[1].Value + whole + "," + match.Groups[3].Value.PadRight(2, '0');
    }
    internal static Invoice Load(string path, CancellationToken token)
    {
        // Cely nahlad vychadza z jednej nacitanej kopie bajtov. Zdroj neotvarame na zapis
        // a FileShare.Delete dovoluje inemu programu subor premenovat alebo nahradit.
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (f.Length > MaxBytes) throw new InvalidDataException(TooLarge);
        using var m = new MemoryStream(); var buffer = new byte[65536]; int n;
        while ((n = f.Read(buffer)) > 0) { token.ThrowIfCancellationRequested(); if (m.Length + n > MaxBytes) throw new InvalidDataException(TooLarge); m.Write(buffer, 0, n); }
        return Parse(m.ToArray(), path);
    }
    internal static Invoice Parse(byte[] bytes, string path = "")
    {
        if (bytes.Length > MaxBytes) throw new InvalidDataException(TooLarge);
        using var stream = new MemoryStream(bytes);
        // Zakaz DTD patri do parsera: hladanie textu DOCTYPE by sa dalo obist inym kodovanim.
        // Resolver je vypnuty, aby XML nemohlo citat dalsie lokalne subory ani pristupovat na siet.
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxBytes, IgnoreComments = false });
        return new Invoice(XDocument.Load(reader, LoadOptions.PreserveWhitespace), bytes, path);
    }
    Invoice(XDocument doc, byte[] bytes, string path)
    {
        Xml = doc; Source = bytes; Path = path;
        if (doc.Root == null) throw new InvalidDataException("XML nemá koreňový prvok.");
        // Za zakladnym profilom pripustame iba oddelovac #. Podobny zaciatok identifikatora
        // nestaci na rozpoznanie BIS; ani uspesne rozpoznanie vsak nie je validacia celeho dokladu.
        // Niektori dodavatelia formatuju XML tak, ze za identifikatorom zostane novy riadok a tabulator.
        // Okrajove biele znaky XML preto ignorujeme iba pri porovnani; hodnota v doklade sa nemeni.
        var customization = Value(Root, "CustomizationID").Trim(' ', '\t', '\r', '\n');
        IsInvoice = (Root.Name == XName.Get("Invoice", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2") || Root.Name == XName.Get("CreditNote", "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2")) &&
            (customization == Profile || customization.StartsWith(Profile + "#", StringComparison.Ordinal));
        // Limit je ochrana desktopoveho nahladu, nie obmedzenie BIS. Nadlimitny doklad odmietneme cely,
        // pretoze tiche zobrazenie iba casti poloziek by vyzeralo ako uplna faktura.
        if (IsInvoice && Lines.Take(MaxLines + 1).Count() > MaxLines) throw new InvalidDataException("Faktúra presahuje limit " + MaxLines.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '\u00a0') + " položiek.");
        // Zohladnime iba skutocne vlastnosti tovaru. Rozsirenie mimo poloziek nesmie
        // zapnut kontrolu dodacich udajov na obycajnej fakture.
        Extended = IsInvoice && Lines.Elements(A + "Item").Elements(A + "AdditionalItemProperty")
            .Any(x => Properties.Value.ContainsKey(Value(x, "Name").Trim()));
        Attachments = Root.Elements(A + "AdditionalDocumentReference").SelectMany(x => x.Elements(A + "Attachment")).SelectMany(x => x.Elements(C + "EmbeddedDocumentBinaryObject"))
            .Where(x => string.Equals((string?)x.Attribute("mimeCode"), "application/pdf", StringComparison.OrdinalIgnoreCase))
            .Select((x, i) => new Attachment((string?)x.Attribute("filename") ?? $"Príloha {i + 1}.pdf", x)).ToList();
        Files = Root.Elements(A + "AdditionalDocumentReference").SelectMany(x => x.Elements(A + "Attachment")).SelectMany(x => x.Elements(C + "EmbeddedDocumentBinaryObject"))
            .Select((x, i) => new EmbeddedFile(EmbeddedFiles.SafeName((string?)x.Attribute("filename"), (string?)x.Attribute("mimeCode"), i + 1), (string?)x.Attribute("mimeCode") ?? "", x)).ToList();
    }
    static readonly Lazy<Dictionary<string, (string Label, bool Date)>> Properties = new(() =>
    {
        using var s = typeof(Invoice).Assembly.GetManifestResourceStream("eFakturaViewer.Assets.fmcg-properties.json")!;
        using var json = JsonDocument.Parse(s);
        return json.RootElement.EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()!, x => (x.GetProperty("label").GetString()!, x.GetProperty("type").GetString() == "date"));
    });
    internal static string Property(XElement e)
    {
        var name = Value(e, "Name"); var value = Value(e, "Value");
        // Nezname doplnky zachovame aj bez prekladu. Text nemenime na cislo, aby sa nestratili uvodne nuly.
        return Properties.Value.TryGetValue(name, out var p) ? $"{p.Label}: {(p.Date ? Date(value) : value)}" : $"{name}: {value}";
    }
}
