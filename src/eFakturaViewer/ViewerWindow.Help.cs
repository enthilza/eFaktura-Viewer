using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace eFakturaViewer;

internal sealed partial class ViewerWindow
{
    // Odkazy na videonavody su pevne v programe a overuju ich testy.
    // Pri vymene videa na YouTube za ine treba vydat novu verziu.
    internal static readonly (string Title, string Url)[] HelpTopics =
    [
        ("Zoznámenie s programom", "https://youtu.be/O48mGtLynWE"),
        ("Hromadné premenovanie faktúr", "https://youtu.be/PWM0tfxWTWE"),
        ("Triedenie a presun faktúr do priečinkov", "https://youtu.be/Sc2OH2YDY7M"),
        ("Aktualizácia mapovania EDITEL", "https://youtu.be/PwIc0SE4CSc"),
    ];
    // Testy nahradzaju otvorenie, aby nespustali prehliadac.
    internal Action<string> openLink = url => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();

    Button CreateHelpButton()
    {
        Button? button = null;
        button = Button("?", "Videonávody", () => { var m = HelpMenu(); m.PlacementTarget = button; m.Placement = PlacementMode.Bottom; m.IsOpen = true; });
        return button;
    }
    internal ContextMenu HelpMenu()
    {
        var m = new ContextMenu { Background = dock.Background, Foreground = Foreground }; activeMenu = m;
        foreach (var (title, url) in HelpTopics) { var i = new MenuItem { Header = "Video: " + title }; i.Click += (_, _) => OpenHelp(url); m.Items.Add(i); }
        return m;
    }
    void OpenHelp(string url)
    {
        // Bez predvoleneho prehliadaca alebo pri zakaze v systeme ukazeme odkaz, aby sa dal otvorit inde.
        try { openLink(url); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.IOException)
        { AppDialog.Info(this, "Video sa nepodarilo otvoriť", "Otvorte tento odkaz v prehliadači:\n" + url); }
    }
}
