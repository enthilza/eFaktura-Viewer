using System.Collections.Frozen;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace eFakturaViewer;

internal sealed record EditelField(string Name, string Type, string Label, bool Required = false)
{
    internal string Format => Type switch { "num" => "číslo", "date" => "dátum", _ => "text" };
}

internal sealed class EditelMap
{
    internal static readonly Dictionary<string, string> HeaderPaths = new()
    {
        ["BT-16"] = "/cac:DespatchDocumentReference/cbc:ID",
        ["BT-72"] = "/cac:Delivery/cbc:ActualDeliveryDate",
        ["BT-71"] = "/cac:Delivery/cac:DeliveryLocation/cbc:ID",
        ["BT-46"] = "/cac:AccountingCustomerParty/cac:Party/cac:PartyIdentification/cbc:ID",
        ["BT-29"] = "/cac:AccountingSupplierParty/cac:Party/cac:PartyIdentification/cbc:ID"
    };

    // Ak by sa premenovalo pole potrebne pre INVOIC, nesmieme vsetkym
    // fakturam zacat hlasit, ze v nom chybaju udaje.
    static readonly string[] Core = ["item_type", "ordered_by_gln", "delivery_date", "delivery_party_gln", "delivery_note_number",
        "invoice_reference_number", "invoice_reference_date", "invoice_reference_type",
        "excise_duty_amount", "excise_duty_basis", "excise_duty_category_code"];

    public Version Version { get; }
    public DateOnly Date { get; }
    public EditelField[] Fields { get; }
    public string[] RequiredHeaders { get; }
    internal FrozenDictionary<string, EditelField> Lookup { get; }
    internal EditelField[] Required { get; }
    internal string Description => $"{Version}   ·   {Date:dd.MM.yyyy}   ·   Počet vlastností: {Fields.Length}";
    internal static readonly EditelMap BuiltIn = Embedded();

    public EditelMap(Version version, DateOnly date, EditelField[] fields, string[] requiredHeaders)
    {
        if (version < new Version(1, 9) || version.Major != 1 || date.Year < 2026 ||
            fields.Length is < 11 or > 512 || requiredHeaders.Any(key => !HeaderPaths.ContainsKey(key)) ||
            requiredHeaders.Distinct().Count() != requiredHeaders.Length ||
            fields.Any(f => !Regex.IsMatch(f.Name, @"\A[a-zA-Z][a-zA-Z0-9_]{0,95}\z") ||
                f.Type is not ("char" or "num" or "date") || string.IsNullOrWhiteSpace(f.Label) ||
                f.Label.Length > 240 || f.Label.Any(char.IsControl))) throw new InvalidDataException();
        Version = version;
        Date = date;
        Fields = fields.OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
        RequiredHeaders = requiredHeaders.Order(StringComparer.Ordinal).ToArray();
        Lookup = Fields.ToFrozenDictionary(f => f.Name, StringComparer.Ordinal);
        Required = Fields.Where(f => f.Required).ToArray();
        if (Lookup.Count != Fields.Length || Fields.DistinctBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Count() != Fields.Length ||
            !Core.All(Lookup.ContainsKey)) throw new InvalidDataException();
    }

    static EditelMap Embedded()
    {
        using var stream = typeof(EditelMap).Assembly.GetManifestResourceStream("eFakturaViewer.Assets.fmcg-properties.json")!;
        using var json = JsonDocument.Parse(stream);
        var fields = json.RootElement.EnumerateArray().Select(x => new EditelField(
            x.GetProperty("name").GetString()!, x.GetProperty("type").GetString()!, x.GetProperty("label").GetString()!)).ToArray();
        return new EditelMap(new Version(1, 9), new DateOnly(2026, 9, 2), fields, []);
    }

    internal bool SameFields(EditelMap other) => Fields.SequenceEqual(other.Fields) && RequiredHeaders.SequenceEqual(other.RequiredHeaders);
    internal bool SameRevision(EditelMap other) => Version == other.Version && Date == other.Date && SameFields(other);

    internal IEnumerable<string> Differences(EditelMap previous)
    {
        foreach (var field in Fields)
        {
            if (!previous.Lookup.TryGetValue(field.Name, out var old))
                yield return $"+  {field.Label} ({field.Name}, {field.Format}{(field.Required ? ", povinné" : "")})";
            else
            {
                if (old.Type != field.Type) yield return $"{field.Name}   ·   {old.Format} → {field.Format}";
                if (old.Required != field.Required) yield return field.Name + (field.Required ? "   ·   povinné" : "   ·   voliteľné");
                if (old.Label != field.Label) yield return $"{field.Name}   ·   {old.Label} → {field.Label}";
            }
        }
        foreach (var old in previous.Fields.Where(f => !Lookup.ContainsKey(f.Name)))
            yield return $"−  {old.Label} ({old.Name})";
        foreach (var key in RequiredHeaders.Except(previous.RequiredHeaders)) yield return $"{key}   ·   povinné v hlavičke";
        foreach (var key in previous.RequiredHeaders.Except(RequiredHeaders)) yield return $"{key}   ·   voliteľné v hlavičke";
    }
}

internal sealed record EditelState(EditelMap Active, EditelMap? Previous, Guid Revision)
{
    internal bool Recovered { get; init; }
}

internal static class EditelStore
{
    static string FilePath => Path.Combine(Preferences.DirectoryPath, "editel.json");
    static EditelState current = Load();
    internal static EditelState Current => Volatile.Read(ref current);
    internal static EditelState Refresh()
    {
        var state = Load();
        Volatile.Write(ref current, state);
        return state;
    }

    internal static EditelState Load()
    {
        var fallback = new EditelState(EditelMap.BuiltIn, null, Guid.Empty);
        try
        {
            using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length > 3 * 1024 * 1024) throw new InvalidDataException();
            var state = JsonSerializer.Deserialize<EditelState>(stream);
            if (state?.Active == null || state.Revision == Guid.Empty || state.Recovered) throw new InvalidDataException();
            return state;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return fallback; }
        catch (Exception e) when (e is not OutOfMemoryException) { return fallback with { Recovered = true }; }
    }

    internal static EditelState Save(EditelState expected, EditelMap next, bool restore = false)
    {
        bool updateAvailable = next.Version > expected.Active.Version ||
            (next.Version == expected.Active.Version && !next.SameFields(expected.Active));
        if (restore ? !ReferenceEquals(next, expected.Previous) : !updateAvailable) throw new InvalidOperationException();
        Directory.CreateDirectory(Preferences.DirectoryPath);
        using var guard = new FileStream(FilePath + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        var saved = Load();
        if (saved.Revision != expected.Revision || saved.Recovered != expected.Recovered) throw new InvalidOperationException();
        // Obe verzie patria do jednej transakcie. Pri pade pred premenovanim
        // zostane na disku povodna dvojica, rozpracovany subor nikto nenacita.
        var state = new EditelState(next, expected.Active, Guid.NewGuid());
        var temp = FilePath + "." + state.Revision.ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, state);
                if (stream.Length > 3 * 1024 * 1024) throw new InvalidDataException();
                stream.Flush(true);
            }
            File.Move(temp, FilePath, true);
            Volatile.Write(ref current, state);
            return state;
        }
        finally { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
