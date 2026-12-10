using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace eFakturaViewer;

internal sealed partial class ViewerWindow
{
    // Testy nahradzaju spustenie, aby neotvarali cudzie aplikacie na pocitaci vyvojara.
    internal Action<string> launchFile = path => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    Button CreateAttachmentsButton()
    {
        var button = VisualStyle.Button("attach", "Prílohy", "Otvoriť prílohu faktúry v aplikácii, ktorú má pre daný typ súboru nastavenú Windows", ShowAttachmentsMenu);
        button.Visibility = Visibility.Collapsed; return button;
    }

    void RefreshAttachmentsButton()
    {
        var count = invoice?.IsInvoice == true ? invoice.Files.Count : 0;
        attachmentsButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (((StackPanel)attachmentsButton.Content).Children.OfType<TextBlock>().LastOrDefault() is { } label) label.Text = $"Prílohy ({count})";
    }

    void ShowAttachmentsMenu()
    {
        if (invoice == null || invoice.Files.Count == 0) return;
        var m = new ContextMenu { Background = dock.Background, Foreground = Foreground, PlacementTarget = attachmentsButton, Placement = PlacementMode.Bottom }; activeMenu = m;
        foreach (var file in invoice.Files) { var item = new MenuItem { Header = file.Name }; item.Click += (_, _) => _ = OpenAttachment(file); m.Items.Add(item); }
        m.IsOpen = true;
    }

    internal async Task OpenAttachment(EmbeddedFile file)
    {
        if (EmbeddedFiles.IsBlocked(file.Name))
        {
            AppDialog.Info(this, "Príloha sa neotvorí", $"Súbor „{file.Name}“ je spustiteľný alebo systémový typ. Prílohy tohto typu aplikácia z bezpečnostných dôvodov neotvára.");
            return;
        }
        try
        {
            status.Text = "Otváram prílohu…";
            var path = await Task.Run(() => EmbeddedFiles.Extract(file, EmbeddedFiles.Root));
            launchFile(path);
            if (!closed) status.Text = "Príloha otvorená vo Windows: " + file.Name;
        }
        catch (Exception e)
        {
            if (closed) return; status.Text = "";
            var reason = e is FormatException ? "Obsah prílohy v XML je poškodený." : e is System.ComponentModel.Win32Exception ? "Windows nemá pre tento typ súboru nastavenú aplikáciu alebo ju nepodarilo spustiť. " + e.Message : e.Message;
            AppDialog.Info(this, "Prílohu sa nepodarilo otvoriť", reason);
        }
    }

    internal Button AttachmentsButtonForTest => attachmentsButton;
}
