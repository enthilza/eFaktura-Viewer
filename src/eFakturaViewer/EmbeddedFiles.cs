using System.IO;
using System.Xml.Linq;

namespace eFakturaViewer;

internal sealed record EmbeddedFile(string Name, string Mime, XElement Element)
{
    // Velkost odhadujeme z dlzky base64, aby zoznam nemusel dekodovat kazdy dokument.
    internal string Description
    {
        get
        {
            var extension = Path.GetExtension(Name).TrimStart('.').ToUpperInvariant(); double bytes = Element.Value.Length * 3.0 / 4;
            var size = bytes < 1024 * 1024 ? Math.Max(1, Math.Round(bytes / 1024)).ToString("0") + " kB" : (bytes / 1024 / 1024).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("sk-SK")) + " MB";
            return (extension.Length > 0 ? extension : "Neznámy typ") + "  ·  približne " + size;
        }
    }
    internal byte[] Read()
    {
        // Rovnako ako pri PDF dekodujeme az na poziadanie; chybna priloha neblokuje nahlad faktury.
        var bytes = Convert.FromBase64String(Element.Value);
        if (bytes.Length > Invoice.MaxBytes) throw new InvalidDataException("Vložená príloha presahuje limit veľkosti.");
        return bytes;
    }
}

internal static class EmbeddedFiles
{
    // Prilohu posiela cudzia strana. Typy, ktore Windows po otvoreni priamo vykona alebo
    // ktore menia system, nikdy neodovzdame shellu. Zoznam je zakaz, nie potvrdenie bezpecnosti
    // ostatnych typov: tie dostanu znacku povodu z internetu a otvara ich asociovana aplikacia.
    static readonly HashSet<string> Blocked = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".scr", ".pif", ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".ps1xml", ".psc1", ".vbs", ".vbe", ".vb", ".js", ".jse", ".ws", ".wsf", ".wsc", ".wsh", ".hta",
        ".msi", ".msp", ".mst", ".msu", ".appx", ".appxbundle", ".msix", ".msixbundle", ".appinstaller", ".application", ".appref-ms", ".gadget", ".jar", ".jnlp", ".py", ".pyw",
        ".lnk", ".url", ".website", ".scf", ".reg", ".inf", ".cpl", ".msc", ".dll", ".ocx", ".sys", ".drv", ".chm", ".hlp", ".iso", ".img", ".vhd", ".vhdx",
        ".settingcontent-ms", ".library-ms", ".search-ms", ".searchconnector-ms", ".xll", ".wll", ".ade", ".adp", ".mde", ".accde", ".diagcab", ".diagpkg", ".theme", ".themepack", ".sct", ".shb", ".shs"
    };
    static readonly Dictionary<string, string> MimeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["text/plain"] = ".txt", ["text/csv"] = ".csv", ["text/xml"] = ".xml", ["application/xml"] = ".xml", ["application/json"] = ".json", ["text/html"] = ".html", ["application/pdf"] = ".pdf",
        ["image/png"] = ".png", ["image/jpeg"] = ".jpg", ["image/gif"] = ".gif", ["image/tiff"] = ".tif", ["image/bmp"] = ".bmp", ["application/zip"] = ".zip", ["application/rtf"] = ".rtf",
        ["application/msword"] = ".doc", ["application/vnd.ms-excel"] = ".xls", ["application/vnd.ms-powerpoint"] = ".ppt",
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = ".docx", ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = ".xlsx", ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = ".pptx",
        ["application/vnd.oasis.opendocument.text"] = ".odt", ["application/vnd.oasis.opendocument.spreadsheet"] = ".ods"
    };
    static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase) { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };

    internal static string Root => Path.Combine(Preferences.TestDirectory ?? Path.GetTempPath(), "eFakturaViewer-prilohy");

    internal static string SafeName(string? filename, string? mime, int number)
    {
        // Nazov z XML je iba popis. Pouzijeme posledny segment bez znakov, ktore by zmenili
        // priecinok, datovy prud NTFS alebo priponu (Windows koncove bodky a medzery odstrani).
        var name = (filename ?? "").Replace('/', '\\'); name = name[(name.LastIndexOf('\\') + 1)..];
        var invalid = Path.GetInvalidFileNameChars();
        name = new string(name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '-' : c).ToArray()).Trim().TrimEnd('.', ' ');
        if (name.Length > 120) { var ext = Path.GetExtension(name); if (ext.Length > 20) ext = ""; name = name[..(120 - ext.Length)].TrimEnd('.', ' ') + ext; }
        if (name.Length == 0 || name.All(c => c is '.' or '-' or ' ')) name = "Príloha " + number;
        if (Reserved.Contains(Path.GetFileNameWithoutExtension(name))) name = "_" + name;
        if (Path.GetExtension(name).Length == 0 && mime != null && MimeExtensions.TryGetValue(mime.Trim(), out var known)) name += known;
        return name;
    }

    internal static bool IsBlocked(string name) => Blocked.Contains(Path.GetExtension(name));

    internal static string Extract(EmbeddedFile file, string root)
    {
        if (IsBlocked(file.Name)) throw new InvalidDataException("Prílohy typu " + Path.GetExtension(file.Name) + " sa z bezpečnostných dôvodov neotvárajú.");
        var bytes = file.Read();
        // Kazde otvorenie ma vlastny priecinok: rovnaky nazov z inej faktury nic neprepise
        // a skor otvorena kopia moze zostat pouzivana inou aplikaciou.
        var directory = Path.Combine(root, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, file.Name);
        using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) output.Write(bytes);
        // Znacka zony internet: Office otvori dokument v chranenom zobrazeni. Na zvazku bez
        // datovych prudov (FAT, niektore sietove disky) zapis zlyha a priloha zostane bez znacky.
        try { File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException) { }
        // Kopia nie je sucast faktury. Atribut iba na citanie naznaci, ze upravy sa do XML nevratia.
        File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
        return path;
    }

    internal static void Cleanup(string root, TimeSpan age)
    {
        // Mazeme iba vlastne podpriecinky s nahodnym nazvom. Subor otvoreny v inej aplikacii
        // sa zmazat neda; zostane do dalsieho spustenia.
        if (!Directory.Exists(root)) return;
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            try
            {
                if (Path.GetFileName(directory).Length != 32 || DateTime.UtcNow - Directory.GetCreationTimeUtc(directory) < age) continue;
                foreach (var f in Directory.EnumerateFiles(directory)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
                Directory.Delete(directory);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
