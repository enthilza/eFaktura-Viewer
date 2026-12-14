using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace eFakturaViewer;

internal sealed class RenameReport
{
    internal List<MoveSuccess> Renamed { get; } = [];
    internal List<string> Problems { get; } = [];
    internal int AlreadyNamed { get; set; }
    internal int OtherXml { get; set; }
    internal bool Cancelled { get; set; }
}

internal static class InvoiceRenamer
{
    internal const string MissingTaxDate = "bez-datumu-ZP";
    const string MissingSymbol = "bez-VS";
    sealed record Candidate(string Path, string Supplier, string Prefix, string? PreferredName, string Fingerprint, DateTime Modified);
    // Starsie nazvy nemaju cast s VS. Oba tvary rezervuju posledne cislo v tom istom rade dodavatela.
    static readonly Regex Named = new(@"^(?<supplier>.+)_(?<issue>\d{4}-\d{2}-\d{2})_(?<tax>\d{4}-\d{2}-\d{2}|bez-datumu-ZP)_(?:(?<vs>[0-9]+|bez-VS)_)?(?<number>[1-9][0-9]*)\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    // Rezerva na dlhy nazov dodavatela, datumy a koncove cislo. Prilis dlhu referenciu neskracujeme na iny VS.
    static readonly Regex PaymentSymbol = new(@"\A(?<vs>[0-9]{1,64})\z|(?:\A|/)\s*VS\s*(?:[:=]\s*)?(?<vs>[0-9]{1,64})\s*(?=/|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string Supplier(Invoice invoice)
    {
        var party = invoice.Root.Element(Invoice.A + "AccountingSupplierParty")?.Element(Invoice.A + "Party");
        var name = Invoice.Value(party?.Element(Invoice.A + "PartyLegalEntity"), "RegistrationName");
        if (string.IsNullOrWhiteSpace(name)) name = Invoice.Value(party?.Element(Invoice.A + "PartyName"), "Name");
        var clean = new StringBuilder();
        foreach (var rune in name.Normalize(NormalizationForm.FormC).EnumerateRunes())
        {
            // Zachovame diakritiku. Windows zakazuje riadiace znaky a <>:"/\|?*;
            // kratky limit nechava miesto datumom, cislu a pripone aj pri dlhom nazve firmy.
            if (clean.Length + rune.Utf16SequenceLength > 120) break;
            clean.Append(rune.Value < 32 || "<>:\"/\\|?*".Contains(rune.ToString(), StringComparison.Ordinal) ? "-" : rune.ToString());
        }
        var result = Regex.Replace(clean.ToString(), @"\s+", " ").Trim(' ', '.');
        if (result.Length == 0 || result.All(c => c is '-' or '_' or '.')) throw new IOException("V XML chýba použiteľný názov dodávateľa.");
        // Windows rezervuje napr. CON aj pred bodkou. Pripona s datumom preto
        // sama nestaci pre dodavatela CON.s.r.o.; neutralny znak zmeni prvy segment.
        if (Regex.IsMatch(result.Split('.')[0].TrimEnd(), @"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            result = "_" + result; // Rezervovane mena su kratke, ale ponechame rovnaky limit aj pri dodatkoch.
        if (result.Length > 120) result = result[..(char.IsHighSurrogate(result[119]) ? 119 : 120)];
        return result;
    }
    static string DatePart(string value, string description)
    {
        var date = Invoice.Date(value.Trim());
        if (!DateOnly.TryParseExact(date, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            throw new IOException("V XML chýba alebo nie je platný " + description + ".");
        return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
    static string VariableSymbol(Invoice invoice)
    {
        // PaymentID moze byt aj volna referencia alebo kombinacia /VS.../SS.../KS...
        // Cislice z roznych symbolov nespajame a VS nechavame ako text kvoli uvodnym nulam.
        string? symbol = null;
        foreach (var payment in invoice.Root.Elements(Invoice.A + "PaymentMeans").Elements(Invoice.C + "PaymentID"))
        {
            foreach (Match match in PaymentSymbol.Matches(payment.Value.Trim()))
            {
                var value = match.Groups["vs"].Value;
                if (symbol != null && symbol != value) return MissingSymbol;
                symbol = value;
            }
        }
        return symbol ?? MissingSymbol;
    }
    internal static string Prefix(Invoice invoice, string supplier)
    {
        var tax = Invoice.Value(invoice.Root, "TaxPointDate");
        return supplier + "_" + DatePart(Invoice.Value(invoice.Root, "IssueDate"), "dátum vystavenia") + "_" +
            (string.IsNullOrWhiteSpace(tax) ? MissingTaxDate : DatePart(tax, "dátum zdaniteľného plnenia")) + "_" +
            VariableSymbol(invoice) + "_";
    }
    static Match? Existing(string path)
    {
        var match = Named.Match(Path.GetFileName(path));
        if (!match.Success || !DateOnly.TryParseExact(match.Groups["issue"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return null;
        var tax = match.Groups["tax"].Value;
        if (!tax.Equals(MissingTaxDate, StringComparison.OrdinalIgnoreCase) && !DateOnly.TryParseExact(tax, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return null;
        return match;
    }
    internal static RenameReport Run(string directory, IProgress<int>? progress, CancellationToken token)
    {
        // Zachovame pouzivatelovu podobu cesty (napr. mapovany disk): pod nou su
        // ulozene priradenia aj otvorena faktura. SMB zamok funguje aj cez UNC alias.
        directory = WorkflowStore.DirectoryPath(directory);
        using var batchLock = DirectoryBatchLock.Acquire(directory);
        var report = new RenameReport(); var candidates = new List<Candidate>();
        var highest = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        // Rezervujeme cisla aj z necitatelnych XML a rovnako pomenovanych adresarov.
        // Nevyprazdnene medzery v cislovani nevyuzivame: pokracujeme za najvyssim cislom.
        var entries = Directory.GetFileSystemEntries(directory);
        foreach (var entry in entries)
        {
            if (Existing(entry) is not { } named) continue;
            var supplier = named.Groups["supplier"].Value;
            if (!long.TryParse(named.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) number = long.MaxValue;
            highest[supplier] = Math.Max(highest.GetValueOrDefault(supplier), number);
        }
        var paths = entries.Where(p => Path.GetExtension(p).Equals(".xml", StringComparison.OrdinalIgnoreCase) && !Directory.Exists(p)).ToArray();
        for (int i = 0; i < paths.Length; i++)
        {
            if (token.IsCancellationRequested) { report.Cancelled = true; return report; }
            try
            {
                batchLock.EnsureHeld();
                var path = ViewerWindow.CanonicalPath(paths[i]); var invoice = Invoice.Load(path, token);
                if (!invoice.IsInvoice) { report.OtherXml++; continue; }
                var supplier = Supplier(invoice);
                string prefix;
                string? preferredName = null;
                if (Existing(path) is { } named && supplier.Equals(named.Groups["supplier"].Value, StringComparison.OrdinalIgnoreCase))
                {
                    // Starsi nazov uz ma pridelene cislo. Vlozime iba VS, aj ked
                    // dodavatel obsahuje podciarkovniky. Hotovy ciselny VS nemenime.
                    var vs = named.Groups["vs"];
                    if (vs.Success && !vs.Value.Equals(MissingSymbol, StringComparison.OrdinalIgnoreCase)) { report.AlreadyNamed++; continue; }
                    var symbol = VariableSymbol(invoice);
                    if (vs.Success && symbol == MissingSymbol) { report.AlreadyNamed++; continue; }
                    var numberIndex = named.Groups["number"].Index;
                    prefix = named.Value[..(vs.Success ? vs.Index : numberIndex)] + symbol + "_";
                    preferredName = prefix + named.Value[numberIndex..];
                }
                else prefix = Prefix(invoice, supplier);
                candidates.Add(new(path, supplier, prefix, preferredName, WorkflowStore.Fingerprint(invoice.Source), File.GetLastWriteTimeUtc(path)));
            }
            catch (BatchLockLostException e) { report.Problems.Add(e.Message); return report; }
            catch (OperationCanceledException) { report.Cancelled = true; return report; }
            catch (Exception e) { report.Problems.Add(Path.GetFileName(paths[i]) + ": " + e.Message); }
            finally { progress?.Report((i + 1) * 40 / Math.Max(1, paths.Length)); }
        }
        var ordered = candidates.OrderBy(x => x.Modified).ThenBy(x => x.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        for (int i = 0; i < ordered.Length; i++)
        {
            if (token.IsCancellationRequested) { report.Cancelled = true; break; }
            var item = ordered[i];
            try
            {
                batchLock.EnsureHeld();
                // Pri kolizii aj pocas samotneho premenovania skusime dalsie
                // cislo za maximom dodavatela, povodny ciel nikdy neprepiseme.
                var preferredName = item.PreferredName;
                string NextName()
                {
                    if (preferredName is { } first) { preferredName = null; return first; }
                    var last = highest.GetValueOrDefault(item.Supplier);
                    if (last == long.MaxValue) throw new IOException("Poradové číslo dodávateľa je príliš veľké.");
                    highest[item.Supplier] = ++last;
                    return item.Prefix + last.ToString(CultureInfo.InvariantCulture) + ".xml";
                }
                var result = InvoiceMover.RenameInPlace(item.Path, item.Fingerprint, NextName, batchLock.EnsureHeld, token);
                report.Renamed.Add(result.File);
                if (result.Warning != null) report.Problems.Add(result.Warning);
            }
            catch (BatchLockLostException e) { report.Problems.Add(e.Message); break; }
            catch (OperationCanceledException) { report.Cancelled = true; break; }
            catch (Exception e) { report.Problems.Add(Path.GetFileName(item.Path) + ": " + e.Message); }
            progress?.Report(40 + (i + 1) * 60 / ordered.Length);
        }
        return report;
    }
}
