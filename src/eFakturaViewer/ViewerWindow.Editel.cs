using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace eFakturaViewer;

internal sealed partial class ViewerWindow
{
    internal async Task ManageEditel(Func<string?, CancellationToken, Task<EditelMap>>? read = null)
    {
        if (movingInvoices || closed) return;
        var before = EditelStore.Current;
        var window = EditelDialog(EditelStore.Refresh(), read ?? EditelDownload.Check);
        window.ShowDialog();
        if (closed || before.Revision == EditelStore.Current.Revision || currentPath == null) return;
        // Ak sa subor este len nacitaval, jeho vysledok so starsim mapovanim uz nesmie vyhrat.
        if (invoice == null) { await OpenPath(currentPath); return; }
        if (!invoice.IsInvoice) return;
        var original = invoice;
        // Prepnutie PDF rusi jeho nacitanie, nie kontrolu toho isteho XML.
        // Pri odchode na iny doklad zastavime kontrolu osobitne.
        remapping?.Cancel();
        using var recheck = new CancellationTokenSource();
        remapping = recheck;
        var token = recheck.Token;
        try
        {
            // Znovu pouzijeme to iste XML v pamati, aj ked sa medzitym odpojil disk.
            var (updated, report) = await Task.Run(() =>
            {
                var doc = original.Remap();
                return (doc, InvoiceCheck.Run(doc, token));
            }, token);
            if (closed || invoice != original || !updated.Mapping.SameRevision(EditelStore.Current.Active)) return;
            invoice = updated;
            string source = brand.PreviewSource.Text;
            brand.SetProfile(updated.Extended, report);
            brand.PreviewSource.Text = source;
            // Podrobny nahlad nesie popisy vlastnosti z mapovania, preto sa po jeho zmene vytvori znova.
            if ((original.Extended != updated.Extended || pdfDetailed) && !showingXml && embeddedSwitch.IsChecked != true)
                await SelectSource(0);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (!closed && invoice == original && currentPath != null) await OpenPath(currentPath); }
        finally { if (remapping == recheck) remapping = null; }
    }

    internal AppDialog EditelDialog(EditelState state, Func<string?, CancellationToken, Task<EditelMap>> read)
    {
        var active = state.Active;
        var dialog = new AppDialog(this, "Mapovanie polí EDITEL",
            "Peppol BIS Billing 3.0   /   SK FMCG\nAktívna verzia " + active.Description +
            (state.Recovered ? "\nUložené údaje sa nepodarilo načítať. Používa sa zabudované mapovanie." : ""))
        { Width = Math.Clamp(ActualWidth - 16, 395, 586) };
        var body = new StackPanel();
        var actions = new WrapPanel { Margin = new Thickness(-3, 10, 0, 7) };
        var headline = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 15, FontWeight = FontWeights.SemiBold };
        var info = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) };
        info.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var details = new StackPanel();
        var card = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(14, 11, 14, 11), Child = details };
        card.SetResourceReference(Border.BackgroundProperty, "Input");
        card.SetResourceReference(Border.BorderBrushProperty, "Border");
        details.Children.Add(headline);
        details.Children.Add(info);
        var difference = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 19, Margin = new Thickness(0, 7, 5, 0) };
        difference.Visibility = Visibility.Collapsed;
        var changes = VisualStyle.Button("more", "Podrobnosti", "Zobraziť alebo skryť zmenené polia", () =>
            difference.Visibility = difference.IsVisible ? Visibility.Collapsed : Visibility.Visible);
        changes.Margin = new Thickness(0, 10, 0, 0);
        changes.HorizontalAlignment = HorizontalAlignment.Left;
        details.Children.Add(changes);
        details.Children.Add(difference);
        body.Children.Add(actions);
        body.Children.Add(card);
        var privacy = new TextBlock { Text = "Kontrola faktúr prebieha v počítači. EDITELu sa neposielajú žiadne doklady.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 11, 0, 0) };
        privacy.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        body.Children.Add(privacy);
        dialog.AddContent(new ScrollViewer { Content = body, MaxHeight = Math.Clamp(ActualHeight - 260, 145, 420),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });

        CancellationTokenSource? loading = null;
        EditelMap? pending = null;
        bool restore = false;
        Button apply = null!;
        apply = VisualStyle.Button("", "Použiť mapovanie", "Použiť vybrané mapovanie pre toto konto Windows", Commit);
        apply.SetResourceReference(Control.BackgroundProperty, "Accent");
        apply.SetResourceReference(Control.ForegroundProperty, "AccentText");
        apply.Visibility = Visibility.Collapsed;
        dialog.Actions.Children.Add(VisualStyle.Button("", "Zavrieť", "Zavrieť bez zmeny", dialog.Close));
        dialog.Actions.Children.Add(apply);

        void ShowStatus(string title, string note, bool error = false)
        {
            headline.Text = title;
            headline.SetResourceReference(TextBlock.ForegroundProperty, error ? "Alert" : "Text");
            info.Text = note;
            difference.Visibility = Visibility.Collapsed;
            changes.Visibility = Visibility.Collapsed;
            apply.Visibility = Visibility.Collapsed;
            pending = null;
        }

        void Preview(EditelMap map, string source, bool rollback = false)
        {
            string caption = $"{source}   ·   {map.Description}";
            if (!rollback && map.Version < active.Version)
            {
                ShowStatus("Dostupné mapovanie je staršie", caption + "\nAktívna verzia zostáva v platnosti.");
                return;
            }
            if (!rollback && map.Version == active.Version && map.SameFields(active))
            {
                ShowStatus("Mapovanie je aktuálne", caption + "\nV podporovaných poliach sa nenašli zmeny.");
                return;
            }
            int added = map.Fields.Count(f => !active.Lookup.ContainsKey(f.Name));
            int removed = active.Fields.Count(f => !map.Lookup.ContainsKey(f.Name));
            int types = map.Fields.Count(f => active.Lookup.TryGetValue(f.Name, out var from) && from.Type != f.Type);
            int labels = map.Fields.Count(f => active.Lookup.TryGetValue(f.Name, out var from) && from.Label != f.Label);
            int required = map.Fields.Count(f => active.Lookup.TryGetValue(f.Name, out var from) && from.Required != f.Required)
                + EditelMap.HeaderPaths.Keys.Count(key => active.RequiredHeaders.Contains(key) != map.RequiredHeaders.Contains(key));
            var summary = new List<string>();
            if (added > 0) summary.Add($"Nové polia: {added}");
            if (types > 0) summary.Add($"Zmeny typu: {types}");
            if (required > 0) summary.Add($"Zmeny povinnosti: {required}");
            if (labels > 0) summary.Add($"Zmeny popisu: {labels}");
            if (removed > 0) summary.Add($"Odstránené polia: {removed}");
            string title = rollback ? "Obnoviť predchádzajúce mapovanie?" :
                map.Version == active.Version ? "Zmenil sa obsah rovnakej verzie" : "Je dostupné nové mapovanie";
            ShowStatus(title, caption + "\n" + (summary.Count == 0 ? "Podporované polia zostali rovnaké." :
                string.Join("   ·   ", summary)));
            difference.Text = string.Join("\n\n", map.Differences(active));
            changes.Visibility = difference.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            pending = map;
            restore = rollback;
            apply.Visibility = Visibility.Visible;
        }

        async Task Load(string? path)
        {
            loading?.Cancel();
            using var cancel = new CancellationTokenSource();
            loading = cancel;
            ShowStatus(path == null ? "Kontrolujem mapovanie na stránke EDITEL…" : "Kontrolujem vybraný súbor…",
                path == null ? "www.editelgroup.com" : Path.GetFileName(path));
            try
            {
                var map = await Task.Run(() => read(path, cancel.Token), cancel.Token);
                if (!cancel.IsCancellationRequested) Preview(map, path == null ? "EDITEL" : "Súbor XLSX");
            }
            catch (Exception e)
            {
                if (cancel.IsCancellationRequested) return;
                string message = e switch
                {
                    HttpRequestException or TimeoutException => "Spojenie so stránkou EDITEL sa nepodarilo. Skúste to znova alebo načítajte súbor XLSX.",
                    IOException or UnauthorizedAccessException when path != null => "Súbor sa nepodarilo otvoriť. Skontrolujte prístup k súboru.",
                    _ => "Odkaz, verzia alebo štruktúra XLSX nezodpovedá podporovanému mapovaniu SK FMCG."
                };
                ShowStatus("Mapovanie zostáva nezmenené", message, true);
            }
            finally { if (loading == cancel) loading = null; }
        }

        void Commit()
        {
            if (pending == null) return;
            try
            {
                EditelStore.Save(state, pending, restore);
                dialog.DialogResult = true;
            }
            catch (InvalidOperationException)
            {
                ShowStatus("Mapovanie sa medzitým zmenilo", "Zatvorte okno a znova otvorte aktualizáciu mapovania.", true);
            }
            catch (Exception)
            {
                ShowStatus("Mapovanie sa neuložilo", "Skontrolujte voľné miesto a oprávnenia na zápis. Pôvodné mapovanie zostáva aktívne.", true);
            }
        }

        void ActionButton(string icon, string label, Action click)
        {
            var button = VisualStyle.Button(icon, label, label, click);
            button.Margin = new Thickness(3, 0, 3, 6);
            actions.Children.Add(button);
        }
        ActionButton("update", "Skontrolovať", () => _ = Load(null));
        ActionButton("folder", "Načítať zo súboru…", () =>
        {
            var picker = new OpenFileDialog { Filter = "Mapovanie EDITEL (*.xlsx)|*.xlsx", Title = "Vybrať mapovanie SK FMCG" };
            if (picker.ShowDialog(dialog) == true) _ = Load(picker.FileName);
        });
        if (state.Previous is { } previous)
            ActionButton("left", "Obnoviť predošlé", () => { loading?.Cancel(); Preview(previous, "Záloha", true); });
        dialog.Closed += (_, _) => loading?.Cancel();
        dialog.Loaded += (_, _) => _ = Load(null);
        return dialog;
    }
}
