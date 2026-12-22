using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Xml.Linq;

namespace eFakturaViewer;

internal static class EditelTests
{
    // Testy v distribuovanom EXE nepouzivaju skutocny zosit, internet ani profil pouzivatela.
    static byte[] Workbook(bool broken = false, bool required = false)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            XNamespace x = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
            var sheets = new XElement(x + "sheets");
            var rels = new XElement(rel + "Relationships");
            void Part(string path, XElement root)
            {
                using var output = zip.CreateEntry(path).Open();
                root.Save(output);
            }
            void Sheet(string name, List<Dictionary<string, string>> rows)
            {
                int id = sheets.Elements().Count() + 1;
                sheets.Add(new XElement(x + "sheet", new XAttribute("name", name), new XAttribute(r + "id", id)));
                var target = $"worksheets/sheet{id}.xml";
                rels.Add(new XElement(rel + "Relationship", new XAttribute("Id", id),
                    new XAttribute("Type", r.NamespaceName + "/worksheet"), new XAttribute("Target", target)));
                var data = new XElement(x + "sheetData");
                int row = 0;
                foreach (var values in rows)
                {
                    row++;
                    data.Add(new XElement(x + "row", values.Select(v => new XElement(x + "c",
                        new XAttribute("r", v.Key + row), new XAttribute("t", "inlineStr"),
                        new XElement(x + "is", new XElement(x + "t", v.Value))))));
                }
                Part("xl/" + target, new XElement(x + "worksheet", data));
            }
            // Zamerne ine poradie listov a stlpcov ako v publikovanom Exceli.
            Sheet("Overview", [new() { ["D"]="Version", ["E"]="Date" }, new() { ["D"]="v1.11", ["E"]="46326" }]);
            var fields = EditelMap.BuiltIn.Fields.Append(new EditelField("sample_number", "num", "Skúšobné číslo")).ToArray();
            var defs = new List<Dictionary<string, string>>
            {
                new() { ["A"]="List of Additional Item Property Names", ["B"]="Type", ["C"]="Specification" }
            };
            var links = new List<Dictionary<string, string>>
            {
                new() { ["B"]="Data specification SK", ["E"]="ID", ["H"]="CIUS SK Cardinality", ["O"]="Peppol BIS 3 XPath" },
                new() { ["Q"]="Additional Property Name", ["R"]="ID", ["U"]="CIUS SK Cardinality", ["AB"]="Peppol BIS 3 Xpath" }
            };
            foreach (var pair in EditelMap.HeaderPaths)
                links.Add(new() { ["E"]=pair.Key, ["H"]="nevyžaduje sa", ["O"]=pair.Value });
            foreach (var f in fields)
            {
                defs.Add(new() { ["A"]=f.Name, ["B"]=f.Type, ["C"]=f.Label });
                string sk = required && f.Name == "sample_number" ? "vyžaduje sa" : "nevyžaduje sa";
                links.Add(new() { ["E"]="BT-161", ["H"]=sk, ["U"]=sk, ["R"]="BT-160", ["Q"]=f.Name,
                    ["O"]="/cac:Item/cac:AdditionalItemProperty/cbc:Value",
                    ["AB"]=broken ? "/cac:Other" : "/cac:Item/cac:AdditionalItemProperty/cbc:Name" });
            }
            Sheet("AdditionalItemProperty", defs);
            Sheet(EditelWorkbook.Invoic, links);
            Part("xl/workbook.xml", new XElement(x + "workbook", sheets));
            Part("xl/_rels/workbook.xml.rels", rels);
        }
        return buffer.ToArray();
    }

    internal static async Task Run(ViewerWindow window, string output, string examples, List<string> checks, bool render)
    {
        void Check(bool success, string name)
        {
            if (!success) throw new InvalidOperationException(name);
            checks.Add(name);
        }
        void Reject(Action action, string name)
        {
            try { action(); }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException) { checks.Add(name); return; }
            throw new InvalidOperationException(name);
        }
        const string prefix = "/sk/PEPPOL-BIS3.0_SK_FMCG_version_v";
        var found = EditelDownload.Find($"<a href='{prefix}1.9.xlsx'><a href='{prefix}1.11.xlsx?q=1'><a href='https://invalid.example{prefix}1.12.xlsx'>");
        Check(found.Version == new Version(1,11) && found.Link.Host == "www.editelgroup.com", "EDITEL vyberie najnovsiu verziu iba z povolenej domeny");
        Reject(() => EditelDownload.Find($"<a href='http://www.editelgroup.com{prefix}1.11.xlsx'>"), "EDITEL odmietne nezabezpeceny odkaz");
        Reject(() => EditelDownload.Find($"<a href='https://www.editelgroup.com.example.org{prefix}1.11.xlsx'>"), "EDITEL odmietne podobny nazov domeny");
        Reject(() => EditelWorkbook.Read([1, 2, 3]), "EDITEL odmietne chybny ZIP");
        Reject(() => EditelWorkbook.Read(Workbook(true)), "EDITEL odmietne neznamu cestu v mapovani");
        string file = Path.Combine(output, "example-editel.xlsx");
        await File.WriteAllBytesAsync(file, Workbook());
        var map = await EditelDownload.Check(file, default);
        var changed = EditelWorkbook.Read(Workbook(required: true));
        Check(map.Date == new DateOnly(2026, 10, 31) && map.Version == new Version(1,11) &&
            map.Lookup["sample_number"].Type == "num", "EDITEL lokalny XLSX, datum, typ a ine poradie listov");
        Check(!changed.SameFields(map) && changed.Differences(map).Count() == 1, "EDITEL rozpozna zmenu povinnosti pri rovnakej verzii");
        var reordered = new EditelMap(map.Version, map.Date, map.Fields.Reverse().ToArray(), []);
        Check(reordered.SameFields(map), "EDITEL zmena poradia riadkov nie je zmena mapovania");

        var original = EditelStore.Current;
        var xml = XDocument.Load(Path.Combine(examples, "01_zaklad.xml"));
        var item = xml.Descendants(Invoice.A + "InvoiceLine").First().Element(Invoice.A + "Item")!;
        item.Add(new XElement(Invoice.A + "AdditionalItemProperty", new XElement(Invoice.C + "Name", "sample_number"),
            new XElement(Invoice.C + "Value", "text")));
        var sample = Path.Combine(output, "editel-sample.xml");
        xml.Save(sample);
        await window.OpenPath(sample);
        Check(window.ProfileForTest.Profile.Text == "BIS3", "Neznama vlastnost pred aktualizaciou nemeni profil");
        // Klik cez Dispatcher ma rovnaky priebeh ako potvrdenie pouzivatelom, bez ovladania pracovnej plochy.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        int ticks = 0;
        timer.Tick += (_, _) =>
        {
            var dialog = window.OwnedWindows.OfType<AppDialog>().FirstOrDefault(d => d.IsVisible);
            if (dialog == null) return;
            var apply = (Button)dialog.Actions.Children[1];
            if (apply.IsVisible)
            {
                timer.Stop();
                dialog.UpdateLayout();
                if (render) SelfTest.SaveWindow(dialog, Path.Combine(output, "editel-light.png"));
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else if (++ticks > 120) { timer.Stop(); dialog.Close(); }
        };
        window.SetThemeForTest(true);
        timer.Start();
        try { await window.ManageEditel((_, _) => Task.FromResult(map)); }
        finally { timer.Stop(); }
        Check(window.ProfileForTest.Profile.Text.Contains("FMCG") && window.ProfileForTest.Report!.Issues.Any(i =>
            i.Area == CheckArea.Editel && i.Rows.ToString() == "1"), "EDITEL po potvrdeni zmeni profil a ihned oznaci chybny typ v otvorenej fakture");
        var installed = EditelStore.Load();
        Check(installed.Active.SameRevision(map) && installed.Previous!.SameRevision(original.Active), "EDITEL uchova aktivne aj povodne mapovanie po nacitani z disku");
        Reject(() => EditelStore.Save(installed, reordered), "EDITEL rovnaky obsah neprepise zalohu");
        Reject(() => EditelStore.Save(original, changed), "EDITEL ochrana pred prepisom z inej instancie");
        Reject(() => EditelStore.Save(installed, original.Active), "EDITEL bez schvalenej obnovy neprejde na starsiu verziu");
        var saved = EditelStore.Save(installed, changed);
        var input = Invoice.Load(Path.Combine(examples, "02_fmcg.xml"), default);
        Check(InvoiceCheck.Run(input, default).Issues.Any(i => i.Area == CheckArea.Editel &&
            i.Path.Contains("sample_number") && i.Rows.Count == input.Lines.Count()), "EDITEL povinne pole sa kontroluje na kazdom riadku");
        Check(!InvoiceCheck.Run(Invoice.Load(Path.Combine(examples, "01_zaklad.xml"), default), default).Issues.Any(i =>
            i.Area == CheckArea.Editel), "EDITEL povinne pole sa nevztahuje na zakladny BIS3");
        var restored = EditelStore.Save(saved, saved.Previous!, true);
        Check(restored.Active.SameRevision(map) && !InvoiceCheck.Run(input.Remap(), default).Issues.Any(i =>
            i.Area == CheckArea.Editel && i.Path.Contains("sample_number")), "EDITEL obnova vrati povodnu povinnost");
        window.SetThemeForTest(false);
        var preview = window.EditelDialog(restored, (_, _) => Task.FromResult(changed));
        preview.Show();
        try
        {
            for (int i = 0; i < 80 && !preview.Actions.Children[1].IsVisible; i++) await Task.Delay(20);
            Check(preview.Actions.Children[1].IsVisible, "EDITEL ponukne zmenenu reviziu rovnakej verzie");
            preview.UpdateLayout();
            if (render) SelfTest.SaveWindow(preview, Path.Combine(output, "editel-dark.png"));
        }
        finally { preview.Close(); window.SetThemeForTest(true); }
        Check(EditelStore.Load().Revision == restored.Revision, "EDITEL zavretie okna nezmeni aktivnu verziu");
        var unavailable = window.EditelDialog(restored, (_, _) => Task.FromException<EditelMap>(new TimeoutException()));
        unavailable.Show();
        try
        {
            await Task.Delay(150);
            Check(!unavailable.Actions.Children[1].IsVisible && EditelStore.Load().Revision == restored.Revision,
                "EDITEL vypadok siete neuvolni potvrdenie a nemení mapovanie");
        }
        finally { unavailable.Close(); }
        string cache = Path.Combine(Preferences.TestDirectory!, "editel.json");
        File.WriteAllText(cache, "chyba");
        Check(EditelStore.Refresh().Recovered && EditelStore.Current.Active == EditelMap.BuiltIn, "EDITEL pri poskodenej lokalnej kopii pouzije zabudovanu verziu");
        File.Delete(cache);
        EditelStore.Refresh();
        // Zosit EDITEL 1.9 mal pri poplatkoch vymeneny typ kodu a sumy na jednotku
        // (opravene v 1.11). Zabudovana kopia preto v tychto styroch riadkoch
        // zamerne nesleduje zosit 1.9, inak hlasi chybu pri spravnej fakture.
        string fees = File.ReadAllText(Path.Combine(examples, "02_fmcg.xml"));
        string Fee(string name, string value) => $"<cac:AdditionalItemProperty><cbc:Name>{name}</cbc:Name><cbc:Value>{value}</cbc:Value></cac:AdditionalItemProperty>";
        int at = fees.IndexOf("<cac:AdditionalItemProperty>", StringComparison.Ordinal);
        Invoice WithFees(string perUnit) => Invoice.Parse(System.Text.Encoding.UTF8.GetBytes(fees.Insert(at,
            Fee("recycling_fee_type", "EE") + Fee("recycling_fee_per_unit", perUnit) + Fee("copyright_fee_type", "AV") + Fee("copyright_fee_per_unit", "1.50"))));
        Check(EditelStore.Current.Active == EditelMap.BuiltIn && !InvoiceCheck.Run(WithFees("0.12"), default).Issues.Any(i => i.Area == CheckArea.Editel),
            "EDITEL zabudovane mapovanie prijme textovy typ poplatku a ciselny poplatok na jednotku");
        var wrongFee = InvoiceCheck.Run(WithFees("dvanast"), default).Issues.Where(i => i.Area == CheckArea.Editel).ToArray();
        Check(wrongFee.Length == 1 && wrongFee[0].Path.Contains("recycling_fee_per_unit"), "EDITEL zabudovane mapovanie odmietne neciselny poplatok na jednotku");
    }
}
