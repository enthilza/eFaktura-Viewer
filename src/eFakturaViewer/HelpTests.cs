using System.Windows;
using System.Windows.Controls;

namespace eFakturaViewer;

internal static class HelpTests
{
    internal static void Run(ViewerWindow window, List<string> checks)
    {
        void Check(bool value, string name) { if (!value) throw new Exception(name); checks.Add(name); }
        var original = window.openLink; var opened = new List<string>(); window.openLink = opened.Add;
        try
        {
            var tools = window.HeaderToolsForTest.Children.OfType<Button>().Select(x => x.ToolTip as string).ToList();
            Check(tools.IndexOf("Videonávody") == tools.IndexOf("Ďalšie nástroje") + 1, "Tlacidlo s otaznikom je v zahlavi hned za ponukou dalsich nastrojov");
            Check(ViewerWindow.HelpTopics.Length == 4 && ViewerWindow.HelpTopics.All(x => x.Title.Length > 0 && System.Text.RegularExpressions.Regex.IsMatch(x.Url, "^https://youtu\\.be/[A-Za-z0-9_-]{11}$")) && ViewerWindow.HelpTopics.Select(x => x.Url).Distinct().Count() == 4, "Styri temy napovedy maju rozne odkazy na YouTube");
            var items = window.HelpMenu().Items.OfType<MenuItem>().ToList();
            Check(items.Select(x => (string)x.Header).SequenceEqual(ViewerWindow.HelpTopics.Select(x => "Video: " + x.Title)), "Ponuka napovedy vypise vsetky temy v poradi");
            foreach (var item in items) item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(opened.SequenceEqual(ViewerWindow.HelpTopics.Select(x => x.Url)), "Kazda tema otvori svoje video");
            opened.Clear(); var main = window.MenuForTest().Items.OfType<MenuItem>().Where(x => ((string)x.Header).StartsWith("Video: ")).ToList();
            foreach (var item in main) item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(main.Count == 4 && opened.SequenceEqual(ViewerWindow.HelpTopics.Select(x => x.Url)), "Rovnake temy su aj v ponuke dalsich nastrojov");
        }
        finally { window.openLink = original; }
    }
}
