using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace eFakturaViewer;

internal static class InvoicExtract
{
    // Vydanie so sukromnymi podkladmi ma presne pomenovane obrazky. Verejny
    // zdrojovy kod bez tychto zdrojov zobrazi rovnake vysvetlenia aj cisla stran.
    internal static BitmapSource? Load(InvoicRow row)
    {
        using var stream = typeof(InvoicExtract).Assembly.GetManifestResourceStream($"Invoic.{row}.png");
        if (stream == null) return null;
        var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        bitmap.Freeze();
        return bitmap;
    }

    static Image ImageOf(BitmapSource source)
    {
        var image = new Image { Source = source, Stretch = Stretch.Uniform, SnapsToDevicePixels = true };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    const int Split = 1700;

    static FrameworkElement Thumb(BitmapSource bitmap, InvoicRow row)
    {
        if (row == InvoicRow.Limit)
            return ImageOf(new CroppedBitmap(bitmap, new Int32Rect(0, 0, 720, bitmap.PixelHeight)));

        // V karte by mal cely riadok pismo velke iba 4 px. Zobrazime nazov pola
        // a stlpce povinnosti s poznamkou. Technicke stlpce zostanu v detaile.
        var strips = new StackPanel { Width = bitmap.PixelWidth - Split };
        void Part(int start, int end)
        {
            var strip = ImageOf(new CroppedBitmap(bitmap, new Int32Rect(start, 0, end - start, bitmap.PixelHeight)));
            strip.Width = end - start;
            strip.HorizontalAlignment = HorizontalAlignment.Left;
            if (start > 0) strip.Margin = new Thickness(0, 12, 0, 0);
            strips.Children.Add(strip);
        }
        Part(0, 980);
        Part(Split, bitmap.PixelWidth);
        return new Viewbox { Stretch = Stretch.Uniform, Child = strips };
    }

    internal static FrameworkElement Preview(AppDialog owner, InvoicRow row)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 9, 0, 3) };
        var header = new DockPanel();
        var caption = new TextBlock { Text = row.Caption(), FontSize = 12, FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var bitmap = Load(row);
        if (bitmap != null)
        {
            var zoom = VisualStyle.Button("", "Zväčšiť", $"Zväčšiť výrez z PDF · {row.Caption()}", () => Show(owner, row, bitmap));
            zoom.Tag = row;
            zoom.MinHeight = 24;
            zoom.Margin = new Thickness(6, 0, 0, 0);
            zoom.Padding = new Thickness(8, 3, 8, 3);
            DockPanel.SetDock(zoom, Dock.Right);
            header.Children.Add(zoom);
        }
        header.Children.Add(caption);
        panel.Children.Add(header);
        panel.Children.Add(new TextBlock { Text = row.Explanation(), TextWrapping = TextWrapping.Wrap, FontSize = 12.5,
            Margin = new Thickness(0, 3, 0, 0) });
        if (bitmap != null)
        {
            var paper = new Border
            {
                Background = Brushes.White, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 6, 0, 0),
                Padding = new Thickness(6, 8, 6, 8), Cursor = Cursors.Hand, Child = Thumb(bitmap, row),
                ToolTip = "Kliknutím zväčšíte výrez z pôvodného PDF"
            };
            paper.MouseLeftButtonUp += (_, e) => { e.Handled = true; Show(owner, row, bitmap); };
            panel.Children.Add(paper);
        }
        return panel;
    }

    static void Show(AppDialog owner, InvoicRow row, BitmapSource original)
    {
        var window = new AppDialog(owner, row.Caption(), row.Explanation())
        {
            Width = Math.Min(1120, WindowPlacement.WorkWidth(owner) - 12)
        };
        var body = new StackPanel();
        void Part(string label, int start, int end)
        {
            var caption = new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 16, 0, 6), TextWrapping = TextWrapping.Wrap };
            body.Children.Add(caption);
            var part = new CroppedBitmap(original, new Int32Rect(start, 0, end - start, original.PixelHeight));
            // Obe polovice maju rovnaku mierku, aby aj viacriadkove poznamky ostali citatelne.
            var image = ImageOf(part);
            image.Width = part.PixelWidth * Math.Min(.60, (window.Width - 116) / Split);
            image.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(new Border { Background = Brushes.White, Padding = new Thickness(10, 14, 10, 14),
                CornerRadius = new CornerRadius(8), Child = image });
        }

        // Stlpec povinnosti zacina za zarovnanim. Delime iba zobrazenie, povodny
        // riadok sa kopiruje cely aj na monitore, kde by ho nebolo mozne precitat.
        if (row == InvoicRow.Limit)
            Part("Poznámka k počtu položiek", 0, Split);
        else
        {
            Part("Číslo a názov poľa, typ, dĺžka, pozícia a zarovnanie", 0, Split);
            Part("Povinnosť a poznámka", Split, original.PixelWidth);
        }

        window.AddContent(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxHeight = Math.Clamp(owner.ActualHeight - 220, 148, 510) });
        var copy = VisualStyle.Button("", "Kopírovať výrez", "Skopírovať pôvodný výrez do schránky", () =>
        {
            try { Clipboard.SetImage(original); }
            catch (ExternalException) { AppDialog.Info(window, "Schránka", "Schránka je momentálne nedostupná. Skúste to znova."); }
        });
        window.Actions.Children.Add(copy);
        window.Actions.Children.Add(VisualStyle.Button("", "Zavrieť", "Zavrieť výrez", window.Close));
        window.ShowDialog();
    }
}
