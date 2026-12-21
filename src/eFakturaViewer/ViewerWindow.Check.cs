using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace eFakturaViewer;

internal sealed partial class ViewerWindow
{
    void ShowInvoiceCheck()
    {
        if (movingInvoices || invoice == null || brand.Report == null) return;
        CheckDialog(invoice, brand.Report).ShowDialog();
    }

    internal AppDialog CheckDialog(Invoice document, InvoiceCheck report)
    {
        string type = document.Credit ? "Dobropis" : "Faktúra";
        string scope = document.Extended ? "BIS3 · FMCG" : "BIS3";
        string number = document.Number.Trim();
        string heading = type + (number.Length == 0 ? "" : " " + number) + "   /   " + scope;
        var dialog = new AppDialog(this, "Kontrola údajov", heading.Length <= 80 ? heading : type + "   /   " + scope)
        {
            Width = Math.Clamp(ActualWidth - 16, 334, 600)
        };
        var body = new StackPanel();
        var summary = new StringBuilder().AppendLine(heading);
        if (document.Extended)
        {
            string mapping = $"Mapovanie EDITEL SK FMCG {document.Mapping.Version}   ·   {document.Mapping.Date:dd.MM.yyyy}";
            body.Children.Add(Text(mapping, "Muted", 12));
            summary.AppendLine(mapping);
        }
        TextBlock Text(string text, string brush = "Text", double size = 13, bool bold = false)
        {
            var label = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 3, 0, 2) };
            label.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return label;
        }

        void Section(CheckArea area, string title, string description)
        {
            var group = report.Issues.Where(x => x.Area == area).ToArray();
            if (group.Length == 0) return;
            var caption = Text($"{title} ({group.Length})", "Text", 15, true);
            caption.Margin = new Thickness(0, 14, 0, 2);
            body.Children.Add(caption);
            body.Children.Add(Text(description, "Muted", 12));
            summary.AppendLine().AppendLine(title).AppendLine(description);
            foreach (var finding in group)
            {
                var lines = new StackPanel();
                var card = new Border { Child = lines, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1),
                    Padding = new Thickness(12, 7, 12, 8), Margin = new Thickness(0, 7, 6, 0) };
                card.SetResourceReference(Border.BorderBrushProperty, "Border");
                card.SetResourceReference(Border.BackgroundProperty, "Input");
                lines.Children.Add(Text(finding.Title, "Alert", 14, true));
                summary.AppendLine().AppendLine(finding.Title);
                if (finding.Rows.Count > 0)
                {
                    var rows = finding.Rows.Count == 1 ? $"Položka č. {finding.Rows}" : $"Položky v XML ({finding.Rows.Count}) · {finding.Rows}";
                    lines.Children.Add(Text(rows));
                    summary.AppendLine(rows);
                }
                lines.Children.Add(Text(finding.Path, "Muted", 12));
                summary.AppendLine(finding.Path);
                if (finding.Reference is { } source)
                {
                    lines.Children.Add(InvoicExtract.Preview(dialog, source));
                    summary.AppendLine(source.Caption()).AppendLine(source.Explanation());
                }
                body.Children.Add(card);
            }
        }

        Section(CheckArea.Bis, "Povinné údaje BIS3", "Nasledujúce údaje v XML chýbajú alebo sú prázdne.");
        Section(CheckArea.Editel, "Mapovanie polí EDITEL", "Kontrola povinnosti a formátu údajov podľa aktívneho mapovania SK FMCG.");
        Section(CheckArea.Delivery, "Dodacie údaje FMCG", report.Consolidated
            ? "Zberný doklad vyžaduje údaje pri každej položke. Samotná hlavička nestačí."
            : "Údaj môže byť spoločný v hlavičke alebo uvedený pri jednotlivých položkách.");
        Section(CheckArea.Invoic, "Údaje pre spracovanie INVOIC",
            "Tieto údaje sú potrebné pri spracovaní tovaru. V samotnom BIS3 môžu byť voliteľné.");
        if (report.Issues.Count == 0)
            body.Children.Add(Text("V kontrolovaných údajoch sa nenašli nedostatky.", "Text", 14, true));

        if (report.ByDespatch.Count > 0)
        {
            string notice = "Pri týchto položkách je k dispozícii GLN odberateľa a číslo dodacieho listu. " +
                $"Predajňu alebo sklad treba dohľadať podľa dodacieho listu. Položky v XML: {report.ByDespatch}.";
            body.Children.Add(Text(notice));
            summary.AppendLine().AppendLine(notice);
        }
        string details = $"Skontrolované položky v XML: {report.LinesChecked:N0}. " +
            (document.Extended ? "Požiadavky INVOIC platia pre automatické spracovanie tovarových faktúr. " : "") +
            "Kontrola nenahrádza úplné overenie súladu s Peppol BIS3.";
        var note = Text(details, "Muted", 12);
        note.Margin = new Thickness(0, 12, 6, 0);
        body.Children.Add(note);
        dialog.AddContent(new ScrollViewer
        {
            Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxHeight = Math.Clamp(ActualHeight - 250, 118, 540)
        });
        if (report.Issues.Count > 0)
        {
            var copy = VisualStyle.Button("", "Kopírovať", "Skopírovať všetky upozornenia", () =>
            {
                try { Clipboard.SetText(summary.ToString()); }
                catch (ExternalException) { AppDialog.Info(dialog, "Schránka", "Schránka je momentálne nedostupná. Skúste to znova."); }
            });
            dialog.Actions.Children.Add(copy);
        }
        dialog.Actions.Children.Add(VisualStyle.Button("", "Zavrieť", "Zavrieť kontrolu", dialog.Close));
        return dialog;
    }
}
