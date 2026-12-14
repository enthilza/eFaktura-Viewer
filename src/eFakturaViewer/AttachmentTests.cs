using System.IO;
using System.Text;
using System.Xml.Linq;
using static eFakturaViewer.Invoice;

namespace eFakturaViewer;

internal static class AttachmentTests
{
    internal static async Task Run(string output, string examples, List<string> checks)
    {
        void Check(bool value, string name) { if (!value) throw new Exception(name); checks.Add(name); }
        void Reject(Action action, string name) { try { action(); } catch { checks.Add(name); return; } throw new Exception(name); }

        // Zberna faktura: pocet poloziek nad povodnym limitom 2000, bez realnych udajov.
        var many = XDocument.Load(Path.Combine(examples, "01_zaklad.xml")); var line = many.Root!.Elements(A + "InvoiceLine").First();
        many.Root.Elements(A + "InvoiceLine").Remove();
        for (int i = 1; i <= 6000; i++) { var copy = new XElement(line); copy.Element(C + "ID")!.Value = i.ToString(); copy.Element(A + "Item")!.Element(C + "Name")!.Value = "Rožok " + i; many.Root.Add(copy); }
        var big = Invoice.Parse(Encoding.UTF8.GetBytes(many.ToString(SaveOptions.DisableFormatting)));
        Check(big.IsInvoice && big.Lines.Count() == 6000, "Zberna faktura so 6000 polozkami sa nacita");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var bigPdf = await Task.Run(() => InvoicePdf.Create(big, CancellationToken.None)); watch.Stop();
        File.WriteAllBytes(Path.Combine(output, "6000-poloziek.pdf"), bigPdf);
        using (var view = await PdfView.Open(bigPdf))
        {
            Check(view.Document.PageCount > 200 && view.Document.PageCount <= PdfView.MaxPages, "6000 poloziek sa strankuje v ramci limitu nahladu");
            await view.Render(view.Document.PageCount - 1, 800); checks.Add("Posledna strana zbernej faktury sa vykresli");
        }
        // Volny strop: jedna dlha tabulka trvala pri tomto pocte nasobne dlhsie nez delena.
        Check(watch.Elapsed < TimeSpan.FromSeconds(60), "Generovanie 6000 poloziek skonci v rozumnom case");
        var over = new XDocument(many); over.Root!.Elements(A + "InvoiceLine").Remove();
        over.Root.Add(Enumerable.Range(0, Invoice.MaxLines + 1).Select(_ => new XElement(A + "InvoiceLine")));
        var overBytes = Encoding.UTF8.GetBytes(over.ToString(SaveOptions.DisableFormatting));
        var message = ""; try { Invoice.Parse(overBytes); } catch (InvalidDataException e) { message = e.Message; }
        Check(message.Contains("100\u00a0000"), "Nad 100 000 poloziek sa doklad odmietne cely so zrozumitelnym hlasenim");

        // Nazov prilohy je cudzi vstup: nesmie urcit priecinok, datovy prud ani skrytu priponu.
        Check(EmbeddedFiles.SafeName(@"..\..\Windows\cennik.xlsx", null, 1) == "cennik.xlsx" && EmbeddedFiles.SafeName("a/b/dodaci list.txt", null, 1) == "dodaci list.txt", "Nazov prilohy sa obmedzi na posledny segment cesty");
        Check(EmbeddedFiles.SafeName("tabulka.txt:skryte.exe", null, 1) == "tabulka.txt-skryte.exe" && EmbeddedFiles.IsBlocked(EmbeddedFiles.SafeName("tabulka.txt:skryte.exe", null, 1)), "Datovy prud v nazve neobide kontrolu pripony");
        Check(EmbeddedFiles.IsBlocked(EmbeddedFiles.SafeName("faktura.pdf.exe. ", null, 1)) && EmbeddedFiles.IsBlocked("makro.JS") && EmbeddedFiles.IsBlocked("odkaz.lnk"), "Spustitelne pripony su zakazane aj s koncovou bodkou a velkymi pismenami");
        Check(!EmbeddedFiles.IsBlocked("cennik.xlsx") && !EmbeddedFiles.IsBlocked("list.docx") && !EmbeddedFiles.IsBlocked("poznamka.txt") && !EmbeddedFiles.IsBlocked("stary.xls"), "Bezne kancelarske prilohy su povolene");
        Check(EmbeddedFiles.SafeName(null, "text/plain", 3) == "Príloha 3.txt" && EmbeddedFiles.SafeName("vykaz", "application/vnd.ms-excel", 1) == "vykaz.xls" && EmbeddedFiles.SafeName("CON.txt", null, 1) == "_CON.txt", "Chybajuci nazov a pripona sa doplnia podla typu, rezervovane meno sa osetri");
        Check(EmbeddedFiles.SafeName(new string('a', 300) + ".docx", null, 1) is { Length: 120 } shortened && shortened.EndsWith(".docx"), "Dlhy nazov prilohy sa skrati so zachovanim pripony");

        var text = Encoding.UTF8.GetBytes("Syntetická textová príloha\r\nriadok 2");
        var doc = XDocument.Load(Path.Combine(examples, "03_s_pdf.xml")); var reference = doc.Root!.Elements(A + "AdditionalDocumentReference").First();
        XElement Extra(string id, string mime, string? name, byte[] data)
        {
            var binary = new XElement(C + "EmbeddedDocumentBinaryObject", new XAttribute("mimeCode", mime), Convert.ToBase64String(data)); if (name != null) binary.Add(new XAttribute("filename", name));
            return new XElement(A + "AdditionalDocumentReference", new XElement(C + "ID", id), new XElement(A + "Attachment", binary));
        }
        reference.AddAfterSelf(Extra("TXT", "text/plain", @"..\poznamka.txt", text), Extra("XLS", "application/vnd.ms-excel", null, [1, 2, 3]), Extra("EXE", "application/octet-stream", "nastroj.exe", [77, 90]), Extra("ZLE", "text/plain", "zle.txt", []));
        doc.Descendants(C + "EmbeddedDocumentBinaryObject").Last().Value = "%%%";
        var path = Path.Combine(output, "prilohy.xml"); doc.Save(path); var sourceHash = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path));
        var invoice = Invoice.Load(path, CancellationToken.None);
        Check(invoice.Attachments.Count == 1 && invoice.Files.Select(x => x.Name).SequenceEqual(["ukazka.pdf", "poznamka.txt", "Príloha 3.xls", "nastroj.exe", "zle.txt"]) && invoice.Files[1].Description.StartsWith("TXT"), "Zoznam vlozenych dokumentov obsahuje PDF aj ostatne typy");
        invoice.Files.RemoveAt(0);
        var root = Path.Combine(output, "prilohy-" + Guid.NewGuid().ToString("N"));
        var extracted = EmbeddedFiles.Extract(invoice.Files[0], root);
        Check(File.ReadAllBytes(extracted).SequenceEqual(text) && Path.GetFileName(extracted) == "poznamka.txt" && Path.GetFullPath(extracted).StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar) && File.GetAttributes(extracted).HasFlag(FileAttributes.ReadOnly), "Priloha sa rozbali bez zmeny bajtov do vlastneho docasneho priecinka iba na citanie");
        var zone = ""; try { zone = File.ReadAllText(extracted + ":Zone.Identifier"); } catch (IOException) { }
        Check(zone.Contains("ZoneId=3"), "Rozbalena priloha nesie znacku povodu z internetu");
        var second = EmbeddedFiles.Extract(invoice.Files[0], root);
        Check(second != extracted && File.Exists(extracted), "Opakovane otvorenie neprepise skor rozbalenu kopiu");
        Reject(() => EmbeddedFiles.Extract(invoice.Files[2], root), "Spustitelna priloha sa nerozbali");
        Reject(() => EmbeddedFiles.Extract(invoice.Files[3], root), "Poskodena priloha ohlasi chybu");
        Check(Directory.GetDirectories(root).Length == 2, "Odmietnute prilohy nezanechaju subory");
        EmbeddedFiles.Cleanup(root, TimeSpan.FromDays(1)); Check(File.Exists(extracted), "Upratovanie ponecha cerstve kopie");
        EmbeddedFiles.Cleanup(root, TimeSpan.Zero); Check(Directory.GetDirectories(root).Length == 0, "Upratovanie zmaze stare kopie vratane suborov iba na citanie");

        var window = new ViewerWindow(null); window.Show();
        try
        {
            // Dlha faktura: najprv rychly nahlad piatich stran, cely dokument az pri posune za ne.
            var longPath = Path.Combine(output, "dlha-faktura.xml"); many.Save(longPath);
            var quickPdf = InvoicePdf.Create(big, CancellationToken.None, true);
            using (var quickView = await PdfView.Open(quickPdf)) Check(quickView.Document.PageCount == InvoicePdf.QuickPages, "Rychly nahlad ma presne 5 stran");
            await window.OpenPath(longPath);
            Check(window.PartialForTest && window.PageFramesForTest == InvoicePdf.QuickPages && window.FirstPageRendered && window.FullTaskForTest == null && window.StatusForTest.Contains("prvých 5 strán"), "Dlha faktura sa otvori rychlym nahladom prvych 5 stran");
            window.ScrollToEndForTest(); await Task.Delay(50); var reached = window.ScrollOffsetForTest;
            Check(window.FullTaskForTest != null, "Posun za piatu stranu spusti nacitanie celej faktury");
            await window.LoadFull(); window.UpdateLayout();
            Check(reached > 0 && Math.Abs(window.ScrollOffsetForTest - reached) < 2, "Po docitani zostane obraz na mieste, kde pouzivatel cakal");
            using (var fullView = await PdfView.Open(bigPdf)) Check(!window.PartialForTest && window.PageFramesForTest == (int)fullView.Document.PageCount && window.PdfBytesForTest!.Length > quickPdf.Length * 5 && !window.StatusForTest.Contains("5 strán"), "Po nacitani su v okne vsetky strany a export ma cely dokument");
            await window.OpenPath(longPath); var export = window.LoadFull(); await export;
            Check(!window.PartialForTest && window.PageFramesForTest > InvoicePdf.QuickPages, "Cely dokument sa da vyziadat aj bez posunu (ulozenie, tlac)");
            await window.OpenPath(longPath); var abandoned = window.LoadFull(); await window.OpenPath(Path.Combine(examples, "01_zaklad.xml")); await abandoned;
            Check(!window.PartialForTest && window.PageFramesForTest == 1, "Prechod na inu fakturu zrusi nacitavanie predoslej");

            var launched = new List<string>(); window.launchFile = launched.Add;
            await window.OpenPath(path);
            Check(window.AttachmentsButtonForTest.IsVisible && window.HasPdf && window.ProfileForTest.PreviewSource.Text == "Z XML", "Tlacidlo Prilohy sa zobrazi a predvoleny nahlad zostava z XML");
            var dialog = window.CreateAttachmentsDialog(out var list); dialog.Show(); dialog.UpdateLayout();
            try
            {
                Check(list.Items.Count == 5 && list.SelectedIndex == 0, "Dialog vypise vsetky vlozene dokumenty vratane PDF");
                async Task DoubleClick(int index)
                {
                    list.SelectedIndex = index; var item = (System.Windows.Controls.ListBoxItem)list.Items[index];
                    item.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = System.Windows.Controls.Control.MouseDoubleClickEvent });
                    for (int i = 0; i < 100 && window.StatusForTest.StartsWith("Otváram"); i++) await Task.Delay(20);
                }
                await DoubleClick(1);
                Check(launched.Count == 1 && File.ReadAllBytes(launched[0]).SequenceEqual(text) && window.StatusForTest.Contains("poznamka.txt"), "Dvojklik odovzda rozbaleny dokument Windows");
                await DoubleClick(0);
                Check(launched.Count == 2 && launched[1].EndsWith("ukazka.pdf") && File.ReadAllBytes(launched[1]).AsSpan(0, 5).SequenceEqual("%PDF-"u8), "Dvojklik otvori vo Windows aj vlozene PDF");
            }
            finally { dialog.Close(); }
            await window.OpenPath(Path.Combine(examples, "01_zaklad.xml"));
            Check(!window.AttachmentsButtonForTest.IsVisible, "Bez priloh je tlacidlo Prilohy skryte");
            Check(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(sourceHash), "Otvaranie priloh nemeni zdrojove XML");
        }
        finally { window.Close(); EmbeddedFiles.Cleanup(EmbeddedFiles.Root, TimeSpan.Zero); }
    }
}
