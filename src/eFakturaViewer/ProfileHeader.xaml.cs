using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace eFakturaViewer;

internal sealed partial class ProfileHeader : Grid
{
    internal ProfileHeader() => InitializeComponent();
    internal InvoiceCheck? Report { get; private set; }

    // Profil patri XML dokladu. Vyber PDF prilohy meni iba popis zdroja vedla neho.
    internal void SetProfile(bool? extended, InvoiceCheck? report = null)
    {
        Report = report;
        int count = report?.Issues.Count ?? 0;
        IssuesButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var hint = count > 0 ? $"Zobraziť upozornenia k XML ({count})" : "";
        IssuesButton.ToolTip = hint;
        AutomationProperties.SetName(IssuesButton, hint);
        AppIcon.Visibility = extended == null ? Visibility.Visible : Visibility.Collapsed;
        Layers.Visibility = Details.Visibility = extended == null ? Visibility.Collapsed : Visibility.Visible;
        PreviewSource.Text = "";
        Profile.Text = extended switch { true => "BIS3 · FMCG", false => "BIS3", null => "" };
        ToolTip = extended switch { true => "BIS3 · Rozšírený formát FMCG", false => "BIS3 · Základný formát", null => null };
        AutomationProperties.SetName(Layers, ToolTip as string ?? "");

        // Samostatnu vrstvu vycentrujeme. Vypln aj obrys reaguju na zmenu temy za behu.
        Canvas.SetTop(TopLayer, extended == true ? 0 : 7.6);
        ExtraLayers.Visibility = extended == true ? Visibility.Visible : Visibility.Collapsed;
        if (extended == true) TopLayer.SetResourceReference(Shape.FillProperty, "Text");
        else TopLayer.ClearValue(Shape.FillProperty);
    }
}
