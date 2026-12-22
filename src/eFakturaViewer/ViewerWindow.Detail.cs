using System.Windows;
using System.Windows.Controls;

namespace eFakturaViewer;

internal sealed partial class ViewerWindow
{
    Button detailButton = null!, xmlButton = null!;
    // Volba plati pri listovani medzi fakturami; po restarte sa zacina jednoduchym nahladom.
    bool detailed, pdfDetailed;
    // Doklad, pre ktory podrobny nahlad prekrocil limit stran. Iny doklad sa skusi znova.
    Invoice? detailRefused, pdfInvoice;
    string detailNotice = "";
    internal uint DetailPageLimit = PdfView.MaxPages;
    internal long DetailRowLimit = InvoicePdf.DetailMaxRows;

    void CreateViewButtons()
    {
        detailButton = VisualStyle.Button("detail", "Podrobnejšie zobrazenie", "Zobraziť pri každej položke aj GTIN, čísla tovaru, cenu pred zľavou a doplnkové údaje z XML. Predvolený je jednoduchý náhľad.", () => _ = ToggleDetail());
        xmlButton = VisualStyle.Button("tree", "Štruktúra XML", "Zobraziť štruktúru súboru XML; druhým kliknutím sa vráti náhľad faktúry", ToggleXml);
        viewing.Children.Add(detailButton); viewing.Children.Add(xmlButton);
    }

    void RefreshViewButtons()
    {
        if (detailButton == null) return;
        detailButton.Background = VisualStyle.Brush(detailed ? "Selected" : "ButtonBackground");
        xmlButton.Background = VisualStyle.Brush(showingXml && invoice != null ? "Selected" : "ButtonBackground");
        // Ine XML nez faktura ma iba strom, nie je kam prepnut.
        xmlButton.IsEnabled = invoice?.IsInvoice == true;
    }

    async Task ToggleDetail()
    {
        detailed = !detailed; RefreshViewButtons();
        // Podrobnosti patria nahladu z XML; vlozene PDF je hotovy subor dodavatela.
        if (invoice?.IsInvoice == true) await SelectSource(0);
    }

    void ToggleXml()
    {
        if (invoice == null) return;
        if (!showingXml) { ShowTree(invoice.Root, invoice.IsInvoice ? "Údaje XML" : "Toto nie je eFaktúra."); return; }
        if (!invoice.IsInvoice) return;
        // Bez pouzitelneho nahladu (chyba alebo zmenene mapovanie) ho vytvorime znova.
        if (pdf == null || pdfInvoice != invoice) { _ = SelectSource(embeddedSwitch.IsChecked == true ? Math.Max(0, sources.SelectedIndex) + 1 : 0); return; }
        showingXml = false; stage.Children[1].Visibility = Visibility.Collapsed; scroll.Visibility = Visibility.Visible;
        UpdateZoomControl(); RefreshViewButtons(); _ = RenderVisible();
    }

    const string DetailRefusedText = "Táto faktúra je na podrobné zobrazenie príliš rozsiahla, preto sa nedá použiť. Zobrazený je jednoduchý náhľad.";
    string IdleStatus(bool quick) => detailNotice.Length > 0 ? detailNotice + (quick ? " " + PartialStatus : "") : quick ? PartialStatus : directoryWarning;

    async Task<bool> UseDetail(Invoice doc, CancellationToken token)
    {
        if (!detailed) return false;
        // Rozsah zistime pred generovanim: pri prilis velkom doklade by nasledovalo dlhe cakanie
        // a gigabajty pamate. Pocet stran je znamy az po vygenerovani a kontroluje sa osobitne.
        if (detailRefused != doc && await Task.Run(() => InvoicePdf.DetailTableRows(doc, token), token) > DetailRowLimit) detailRefused = doc;
        if (detailRefused != doc) return true;
        detailNotice = DetailRefusedText; return false;
    }

    async Task RefuseDetail(Invoice doc, long id)
    {
        if (id != sequence || closed) return;
        detailRefused = doc; await SelectSource(0);
    }

    internal Task TestToggleDetail() => ToggleDetail();
    internal void TestToggleXml() => ToggleXml();
    internal int ViewButtonsIndexForTest => viewing.Children.IndexOf(xmlButton) - viewing.Children.IndexOf(detailButton) == 1 ? viewing.Children.IndexOf(detailButton) : -1;
    internal Button DetailButtonForTest => detailButton;
    internal Button XmlButtonForTest => xmlButton;
    internal bool DetailedForTest => pdfDetailed && pdf != null;
    internal bool ShowingXmlForTest => showingXml;
}
