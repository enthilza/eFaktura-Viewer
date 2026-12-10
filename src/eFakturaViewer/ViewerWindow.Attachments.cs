using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace eFakturaViewer;

internal sealed partial class ViewerWindow
{
    // Testy nahradzaju spustenie, aby neotvarali cudzie aplikacie na pocitaci vyvojara.
    internal Action<string> launchFile = path => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    Button CreateAttachmentsButton()
    {
        var button = VisualStyle.Button("attach", "Všetky vložené dokumenty", "Zobraziť všetky dokumenty vložené vo faktúre; dvojklikom sa dokument otvorí v aplikácii, ktorú má pre daný typ súboru nastavenú Windows", ShowAttachments);
        button.Visibility = Visibility.Collapsed; return button;
    }

    void RefreshAttachmentsButton()
    {
        var count = invoice?.IsInvoice == true ? invoice.Files.Count : 0;
        attachmentsButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (((StackPanel)attachmentsButton.Content).Children.OfType<TextBlock>().LastOrDefault() is { } label) label.Text = $"Všetky vložené dokumenty ({count})";
    }

    void ShowAttachments() { if (invoice != null && invoice.Files.Count > 0) CreateAttachmentsDialog(out _).ShowDialog(); }

    internal AppDialog CreateAttachmentsDialog(out ListBox list)
    {
        var files = invoice!.Files;
        var dialog = new AppDialog(this, "Vložené dokumenty", "Dvojklikom otvoríte dokument v aplikácii, ktorú má pre daný typ súboru nastavenú Windows. Otvára sa dočasná kópia iba na čítanie.");
        var box = new ListBox { MaxHeight = 320, Margin = new Thickness(0, 14, 0, 0), BorderThickness = new Thickness(1), Padding = new Thickness(2), HorizontalContentAlignment = HorizontalAlignment.Stretch };
        box.SetResourceReference(BackgroundProperty, "Input"); box.SetResourceReference(BorderBrushProperty, "Border"); box.SetResourceReference(ForegroundProperty, "Text");
        ScrollViewer.SetHorizontalScrollBarVisibility(box, ScrollBarVisibility.Disabled);
        foreach (var file in files)
        {
            var row = new StackPanel { Margin = new Thickness(6, 5, 6, 5) };
            row.Children.Add(new TextBlock { Text = file.Name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
            var detail = new TextBlock { Text = file.Description, FontSize = 11, Margin = new Thickness(0, 2, 0, 0) }; detail.SetResourceReference(TextBlock.ForegroundProperty, "Muted"); row.Children.Add(detail);
            var item = new ListBoxItem { Content = row, Tag = file, ToolTip = file.Name };
            // Udalost patri polozke: dvojklik na posuvnik alebo prazdne miesto zoznamu nic neotvara.
            item.MouseDoubleClick += (_, e) => { if (e.ChangedButton == MouseButton.Left) _ = OpenAttachment(file, dialog); };
            box.Items.Add(item);
        }
        box.SelectedIndex = 0;
        void Open() { if ((box.SelectedItem as ListBoxItem)?.Tag is EmbeddedFile file) _ = OpenAttachment(file, dialog); }
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Open(); } };
        dialog.AddContent(box);
        dialog.Actions.Children.Add(VisualStyle.Button("", "Zavrieť", "Zavrieť", dialog.Close));
        var open = VisualStyle.Button("", "Otvoriť", "Otvoriť vybraný dokument", Open); open.SetResourceReference(BackgroundProperty, "Accent"); open.SetResourceReference(ForegroundProperty, "AccentText"); dialog.Actions.Children.Add(open);
        dialog.Loaded += (_, _) => (box.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
        list = box; return dialog;
    }

    internal async Task OpenAttachment(EmbeddedFile file, Window? owner = null)
    {
        owner ??= this;
        if (EmbeddedFiles.IsBlocked(file.Name))
        {
            AppDialog.Info(owner, "Dokument sa neotvorí", $"Súbor „{file.Name}“ je spustiteľný alebo systémový typ. Dokumenty tohto typu aplikácia z bezpečnostných dôvodov neotvára.");
            return;
        }
        try
        {
            status.Text = "Otváram vložený dokument…";
            var path = await Task.Run(() => EmbeddedFiles.Extract(file, EmbeddedFiles.Root));
            launchFile(path);
            if (!closed) status.Text = "Dokument otvorený vo Windows: " + file.Name;
        }
        catch (Exception e)
        {
            if (closed) return; status.Text = "";
            var reason = e is FormatException ? "Obsah dokumentu v XML je poškodený." : e is System.ComponentModel.Win32Exception ? "Windows nemá pre tento typ súboru nastavenú aplikáciu alebo sa ju nepodarilo spustiť. " + e.Message : e.Message;
            AppDialog.Info(owner.IsVisible ? owner : this, "Dokument sa nepodarilo otvoriť", reason);
        }
    }

    internal Button AttachmentsButtonForTest => attachmentsButton;
}
