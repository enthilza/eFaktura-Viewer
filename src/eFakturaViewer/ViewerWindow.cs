using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Documents;
using System.Windows.Threading;
using System.Xml.Linq;
using Microsoft.Win32;

namespace eFakturaViewer;

internal sealed partial class ViewerWindow : Window
{
    readonly Preferences preferences = Preferences.Load();
    readonly Border shell = new(), dock = new();
    readonly Grid header = new() { Background = Brushes.Transparent };
    readonly StackPanel headerTools = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    readonly WrapPanel viewing = new() { Margin = new Thickness(5, 6, 5, 10) };
    readonly ProfileHeader brand = new();
    readonly Grid root = new(), stage = new();
    readonly StackPanel pages = new() { HorizontalAlignment = HorizontalAlignment.Center };
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly TextBlock filename = new(), counter = new(), status = new(), pageCounter = new(), emptyTitle = new();
    readonly ComboBox sources = new() { Height = 34, Margin = new Thickness(8, 0, 8, 8), Visibility = Visibility.Collapsed };
    readonly CheckBox embeddedSwitch = new() { Content = "Vložené PDF", IsEnabled = false, Opacity = .4, Margin = new Thickness(16, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Zobraziť pôvodné PDF uložené v XML" };
    readonly Button fitHeightButton, fitWidthButton, updateButton, maximizeButton, renameButton, attachmentsButton;
    readonly TextBlock updateDot = new() { Text = "•", Margin = new Thickness(5, 0, 0, 0), Visibility = Visibility.Collapsed };
    readonly TreeView tree = new() { BorderThickness = new Thickness(0), Padding = new Thickness(12) };
    readonly StackPanel xmlPanel = new();
    readonly List<Button> buttons = new();
    // Vykreslovanie a uvolnenie PDF zdielaju zamok, aby stream nezanikol pocas asynchronneho citania strany.
    readonly SemaphoreSlim rendering = new(1, 1);
    // Narocne generovanie radime za seba aj medzi oknami, aby pri rychlom listovani nerastla spotreba pamate.
    static readonly SemaphoreSlim generation = new(1, 1);
    readonly List<Image> images = new();
    readonly List<Border> paper = new();
    CancellationTokenSource request = new();
    List<string> files = new();
    Invoice? invoice;
    PdfView? pdf;
    byte[]? pdfBytes;
    // Rychly nahlad dlhej faktury: pdf obsahuje iba prve strany, kym pouzivatel neprejde dalej.
    bool partial; Border? loadingFrame; System.Windows.Media.RotateTransform? loadingSpin; Task? fullTask; readonly HashSet<Image> stale = new();
    string? currentPath;
    long sequence;
    internal enum FitMode { Height, Width, Manual }
    bool sourceChanging, closed, showingXml;
    FitMode fitMode = FitMode.Height;
    double scale = 1;
    readonly string? initialPath;
    UpdateOffer? update;
    bool updating, renderPending;
    Task? renderTask;
    CancellationTokenSource? automaticCheck;
    CancellationTokenSource? remapping;
    readonly DispatcherTimer automaticOfferTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    ContextMenu? activeMenu;
    readonly DispatcherTimer placementTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    bool placementReady;
    readonly Func<string, IEnumerable<string>> listDirectory;
    readonly Func<CancellationToken, Task<UpdateOffer?>> updateChecker;
    string directoryWarning = "";
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
    internal ViewerWindow(string? path, Func<string, IEnumerable<string>>? listDirectory = null, Func<CancellationToken, Task<UpdateOffer?>>? updateChecker = null)
    {
        this.listDirectory = listDirectory ?? Directory.EnumerateFiles; this.updateChecker = updateChecker ?? Updates.Check;
        fitMode = preferences.Fit; scale = preferences.Zoom;
        initialPath = path; Title = "eFaktúra Viewer";
        Width = 680; Height = 960; MinWidth = 260; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.Manual; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize; AllowsTransparency = true; Background = Brushes.Transparent;
        // Pri priehladnom okne bez systemoveho ramca samotne CanResize nevytvori uchopitelne hrany.
        // Pas 20 bodov zahrna 12-bodovy tien a 8 bodov viditelneho okraja; titulok nadalej ovladame sami.
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(20), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
        SourceInitialized += (_, _) => { VisualStyle.RoundedShell(this); WindowPlacement.Restore(this, preferences.Window); };
        ContentRendered += (_, _) =>
        {
            if (placementReady) return;
            WindowPlacement.Restore(this, preferences.Window, maximize: true); placementReady = true;
        };
        // Pohyb a resize priebezne zapamatame, ale nezapisujeme register pri kazdom pixeli tahu.
        LocationChanged += (_, _) => SchedulePlacementSave();
        SizeChanged += (_, _) => SchedulePlacementSave();
        StateChanged += (_, _) => SavePlacement();
        placementTimer.Tick += (_, _) => { placementTimer.Stop(); SavePlacement(); };
        Closing += (_, _) => { placementTimer.Stop(); FlushZoomSave(); SavePlacement(); };
        FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"); FontSize = 13;
        using (var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico")).Stream)
        { var decoder = new System.Windows.Media.Imaging.IconBitmapDecoder(stream, System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad); Icon = decoder.Frames[^1]; }
        shell.CornerRadius = new CornerRadius(18); shell.Padding = new Thickness(14); shell.Margin = new Thickness(12);
        shell.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = .24 }; Content = shell; shell.Child = root;
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < 4; i++) header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        headerTools.VerticalAlignment = VerticalAlignment.Top;
        headerTools.Margin = new Thickness(0, 2, 0, 0);
        header.Children.Add(brand); header.Children.Add(headerTools);
        brand.IssuesButton.Click += (_, _) => ShowInvoiceCheck();
        // V uzkom okne nechame zavretie vpravo hore. Profil sa zmesti pod nastroje
        // aj s dlhsim oznacenim vlozeneho PDF a pri listovani nemeni polohu.
        void ArrangeBrand() => Grid.SetRow(brand, header.ActualWidth - headerTools.ActualWidth < 222 ? 1 : 0);
        header.SizeChanged += (_, _) => ArrangeBrand();
        headerTools.SizeChanged += (_, _) => ArrangeBrand();
        headerTools.Children.Add(Button("☼", "Prepnúť schému", ToggleTheme));
        updateButton = Button("⟳", "Aktualizovať aplikáciu", () => _ = CheckUpdates(true)); headerTools.Children.Add(updateButton);
        ((StackPanel)updateButton.Content).Children.Add(updateDot);
        headerTools.Children.Add(Button("⋯", "Ďalšie nástroje", () => { var m = Menu(); m.PlacementTarget = headerTools; m.Placement = PlacementMode.Bottom; m.IsOpen = true; }));
        headerTools.Children.Add(CreateHelpButton());
        maximizeButton = Button("□", "Maximalizovať", ToggleMaximize); headerTools.Children.Add(maximizeButton);
        // Ulozena maximalizacia sa moze obnovit skor, nez sa prihlasi tato obsluha.
        StateChanged += (_, _) => RefreshMaximizeButton(); Loaded += (_, _) => RefreshMaximizeButton();
        headerTools.Children.Add(Button("×", "Zavrieť (Esc)", () => Close()));
        root.Children.Add(header);
        // Pri mnohych cieloch sa posuva iba horna lista, aby nevytlacila dokument z okna.
        var viewingScroll = new ScrollViewer { Content = viewing, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        // Pri minimalnych rozmeroch zaberie dvojriadkove zahlavie s navigaciou vyse 200 bodov.
        // Nechame priestor aj dokumentu a v liste spristupnime aspon jeden cely riadok naraz.
        root.SizeChanged += (_, _) => viewingScroll.MaxHeight = Math.Clamp(root.ActualHeight - 260, 48, 160);
        Grid.SetRow(viewingScroll, 2); header.Children.Add(viewingScroll);
        fitHeightButton = VisualStyle.Button("height", "Prispôsobiť výške", "Prispôsobiť výške", () => Fit(FitMode.Height));
        fitWidthButton = VisualStyle.Button("width", "Prispôsobiť šírke", "Prispôsobiť šírke", () => Fit(FitMode.Width));
        viewing.Children.Add(fitHeightButton); viewing.Children.Add(fitWidthButton);
        viewing.Children.Add(CreateZoomControl());
        CreateViewButtons();
        renameButton = VisualStyle.Button("rename", "Premenuj", "Premenuje všetky faktúry v priečinku podľa dodávateľa, dátumov, variabilného symbolu a poradového čísla.", () => _ = RenameInvoices());
        attachmentsButton = CreateAttachmentsButton();
        viewing.Children.Add(renameButton); viewing.Children.Add(embeddedSwitch); viewing.Children.Add(attachmentsButton);
        Grid.SetRow(sources, 3); header.Children.Add(sources);
        InitializeWorkflows();
        PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (!CanDragHeader(e.OriginalSource as DependencyObject, e.GetPosition(this))) return;
            e.Handled = true;
            if (e.ClickCount == 2) ToggleMaximize();
            else if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        Grid.SetRow(stage, 1); root.Children.Add(stage); scroll.Content = pages; stage.Children.Add(scroll);
        xmlPanel.Children.Add(emptyTitle); xmlPanel.Children.Add(tree); var xmlScroll = new ScrollViewer { Content = xmlPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }; xmlScroll.Visibility = Visibility.Collapsed; stage.Children.Add(xmlScroll);
        dock.CornerRadius = new CornerRadius(14); dock.Padding = new Thickness(12); dock.Margin = new Thickness(0, 12, 0, 0); Grid.SetRow(dock, 2); root.Children.Add(dock);
        var controls = new StackPanel(); dock.Child = controls;
        var info = new DockPanel(); counter.FontSize = 11; counter.Margin = new Thickness(10, 0, 0, 0); DockPanel.SetDock(counter, Dock.Right); info.Children.Add(counter); filename.TextTrimming = TextTrimming.CharacterEllipsis; filename.FontSize = 12; info.Children.Add(filename); controls.Children.Add(info);
        var bar = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0) }; controls.Children.Add(bar);
        bar.Children.Add(Button("‹", "Predošlý súbor (←)", () => Navigate(-1)));
        bar.Children.Add(Button("›", "Ďalší súbor (→)", () => Navigate(1)));
        pageCounter.FontSize = 10; pageCounter.HorizontalAlignment = HorizontalAlignment.Center; pageCounter.Margin = new Thickness(0, 7, 0, 0); controls.Children.Add(pageCounter);
        status.TextWrapping = TextWrapping.Wrap; status.FontSize = 11; status.Margin = new Thickness(8); status.HorizontalAlignment = HorizontalAlignment.Center; status.VerticalAlignment = VerticalAlignment.Bottom; status.IsHitTestVisible = false; stage.Children.Add(status);
        emptyTitle.FontSize = 22; emptyTitle.Margin = new Thickness(20); emptyTitle.TextWrapping = TextWrapping.Wrap;
        // Programove nastavenie zoznamu tiez vyvola SelectionChanged. Bez sourceChanging by
        // synchronizacia prepinaca a zoznamu spustala dalsie nacitanie tej istej prilohy.
        sources.SelectionChanged += async (_, _) => { if (!sourceChanging && invoice != null && embeddedSwitch.IsChecked == true) await SelectSource(sources.SelectedIndex + 1); };
        embeddedSwitch.Click += async (_, _) => { if (!sourceChanging && invoice != null) await SelectSource(embeddedSwitch.IsChecked == true ? Math.Max(0, sources.SelectedIndex) + 1 : 0); };
        embeddedSwitch.IsEnabledChanged += (_, _) => embeddedSwitch.Opacity = embeddedSwitch.IsEnabled ? 1 : .4;
        scroll.ScrollChanged += async (_, _) => await RenderVisible();
        scroll.SizeChanged += (_, _) => LayoutPages();
        PreviewMouseWheel += (_, e) => { if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) { Zoom(e.Delta > 0 ? 1.15 : .87); e.Handled = true; } };
        PreviewKeyDown += (_, e) =>
        {
            // Sipky v otvorenom vybere a v XML strome patria danemu prvku, nie listovaniu fakturami.
            if (activeMenu?.IsOpen == true || sources.IsDropDownOpen || e.OriginalSource is TextBox) return;
            if (TryWorkflowKey(e.Key)) { e.Handled = true; return; }
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
            else if (e.Key == Key.Left && (!showingXml || !tree.IsKeyboardFocusWithin)) { Navigate(-1); e.Handled = true; }
            else if (e.Key == Key.Right && (!showingXml || !tree.IsKeyboardFocusWithin)) { Navigate(1); e.Handled = true; }
            else if (!showingXml && pdf != null && Keyboard.Modifiers == ModifierKeys.None && !sources.IsKeyboardFocusWithin && ScrollDocument(e.Key)) e.Handled = true;
            else if (e.Key == Key.O && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) OpenDialog();
            else if (e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) _ = SavePdf();
            else if (e.Key == Key.P && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) _ = Print();
        };
        MouseRightButtonUp += (_, e) => { if (e.OriginalSource is not TextBox) { var menu = Menu(); menu.IsOpen = true; e.Handled = true; } };
        AllowDrop = true; Drop += async (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0) await OpenPath(paths[0]); };
        Closed += (_, _) => { closed = true; request.Cancel(); remapping?.Cancel(); automaticCheck?.Cancel(); automaticOfferTimer.Stop(); ClearPdf(); };
        automaticOfferTimer.Tick += (_, _) =>
        {
            if (closed || update == null) { automaticOfferTimer.Stop(); return; }
            // Aktualizaciu nevrstvime nad vyber priecinka ani prebiehajuci presun.
            // Nativny dialog tiez vypne vlastnika, hoci nie je vo WPF OwnedWindows.
            if (updating || movingInvoices || !IsVisible || WindowState == WindowState.Minimized || activeMenu?.IsOpen == true || OwnedWindows.Cast<Window>().Any(w => w.IsVisible) || !IsWindowEnabled(new System.Windows.Interop.WindowInteropHelper(this).Handle)) return;
            automaticOfferTimer.Stop(); _ = CheckUpdates(true);
        };
        Loaded += async (_, _) => { if (initialPath != null) await OpenPath(initialPath); else Welcome(); if (preferences.CheckUpdates) _ = CheckUpdates(false); };
        Theme();
    }
    static SolidColorBrush B(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    Button Button(string text, string tip, Action action)
    {
        var icon = text switch { "☼" => "theme", "⟳" => "update", "⋯" => "more", "?" => "help", "×" => "close", "□" => "maximize", "‹" => "left", "›" => "right", "−" => "minus", "+" => "plus", _ => "width" };
        var b = VisualStyle.Button(icon, "", tip, action); buttons.Add(b); return b;
    }
    void ToggleTheme() { preferences.Light = !preferences.Light; SaveSettings(); Theme(); }
    void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void RefreshMaximizeButton()
    {
        bool maximized = WindowState == WindowState.Maximized; var tip = maximized ? "Obnoviť veľkosť" : "Maximalizovať";
        VisualStyle.SetIcon(maximizeButton, maximized ? "restore" : "maximize");
        maximizeButton.ToolTip = tip; System.Windows.Automation.AutomationProperties.SetName(maximizeButton, tip);
    }
    internal Button MaximizeButtonForTest => maximizeButton;
    void Theme()
    {
        var light = preferences.Light; VisualStyle.Apply(light); Foreground = VisualStyle.Brush("Text");
        // F2 znamena priblizne 95 % krytie, teda iba 5 % priehladnost. Nenastavovat Window.Opacity:
        // zoslablo by aj pismo a biely papier, nie iba pozadie okolo dokumentu.
        shell.Background = B(light ? "#F2F5F5F5" : "#F2191919"); dock.Background = B(light ? "#F7F7F7" : "#292929");
        shell.BorderBrush = B(light ? "#55FFFFFF" : "#55777777"); shell.BorderThickness = new Thickness(1);
        status.Foreground = Foreground; status.Background = dock.Background;
        counter.Foreground = B(light ? "#626262" : "#BEBEBE"); pageCounter.Foreground = counter.Foreground;
        tree.Background = Brushes.Transparent; tree.Foreground = Foreground;
        UpdateFitButtons();
        UpdateZoomControl();
        RefreshViewButtons();
    }
    void SaveSettings() { try { preferences.Save(); } catch (Exception e) { status.Text = "Nastavenia sa neuložili: " + e.Message; } }
    void SchedulePlacementSave() { if (!placementReady || closed) return; placementTimer.Stop(); placementTimer.Start(); }
    void SavePlacement()
    {
        if (!placementReady || WindowPlacement.Capture(this) is not { } saved || saved == preferences.Window) return;
        preferences.Window = saved; SaveSettings();
    }
    void Welcome()
    {
        dock.Visibility = Visibility.Visible; filename.Text = "Otvorte XML alebo ho sem presuňte"; status.Text = "Ctrl+O  •  Pravé tlačidlo: nástroje";
        ShowTree(null, "eFaktúra Viewer\nVaše faktúry. Prehľadne, lokálne.");
    }
    void OpenDialog() { var d = new OpenFileDialog { Filter = "XML súbory|*.xml|Všetky súbory|*.*", InitialDirectory = preferences.LastDirectory }; if (d.ShowDialog(this) == true) _ = OpenPath(d.FileName); }
    internal async Task OpenPath(string path)
    {
        if (movingInvoices) return;
        remapping?.Cancel();
        // Zrusenie je kooperativne a nie kazda operacia ho podporuje. Sequence preto navyse
        // brani starsiemu vysledku, aby po await prepisal novsi dokument v tom istom okne.
        var id = ++sequence; request.Cancel(); request.Dispose(); request = new(); var token = request.Token;
        files.Clear(); counter.Text = ""; dock.Visibility = Visibility.Collapsed; directoryWarning = ""; currentPath = null; invoice = null; ClearPdf(); tree.Items.Clear(); showingXml = false; detailNotice = ""; RefreshViewButtons(); brand.SetProfile(null);
        workflowDirectory = null; RefreshWorkflowButtons(); RefreshAttachmentsButton();
        filename.Text = Path.GetFileName(path); Title = filename.Text + " — eFaktúra Viewer"; status.Text = "Načítavam dokument…";
        sourceChanging = true; sources.Items.Clear(); embeddedSwitch.IsChecked = false; embeddedSwitch.IsEnabled = false; sources.Visibility = Visibility.Collapsed; sourceChanging = false;
        try
        {
            currentPath = CanonicalPath(path); var loadPath = currentPath;
            var directory = Path.GetDirectoryName(currentPath)!;
            workflowDirectory = directory;
            List<string> listing;
            try { listing = await Task.Run(() => listDirectory(directory).Where(p => string.Equals(Path.GetExtension(p), ".xml", StringComparison.OrdinalIgnoreCase)).Select(CanonicalPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), token); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Pravo precitat konkretne XML neznamena pravo vypisat obsah jeho priecinka.
                listing = new(); if (id == sequence) directoryWarning = "Obsah priečinka sa nepodarilo načítať. Zobrazený je iba otvorený súbor.";
            }
            token.ThrowIfCancellationRequested(); if (id != sequence) return;
            if (!listing.Contains(currentPath, StringComparer.OrdinalIgnoreCase)) listing.Add(currentPath);
            // Rovnako ako Prieskumnik radime faktura2 pred faktura10; obycajne textove radenie by ich prehodilo.
            listing.Sort((a, b) => StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b)) * (preferences.ReverseSort ? -1 : 1)); files = listing;
            dock.Visibility = files.Count <= 1 ? Visibility.Collapsed : Visibility.Visible;
            counter.Text = $"{files.FindIndex(x => string.Equals(x, currentPath, StringComparison.OrdinalIgnoreCase)) + 1} / {files.Count}";
            preferences.LastDirectory = directory; SaveSettings();
            // Kontrola patri k rovnakej kopii XML ako nahlad. Bezi mimo vlakna okna
            // aj pre riadky za prvymi piatimi stranami rychleho nahladu.
            var (loaded, report) = await Task.Run(() =>
            {
                var doc = Invoice.Load(loadPath, token);
                return (doc, doc.IsInvoice ? InvoiceCheck.Run(doc, token) : null);
            }, token);
            if (id != sequence || closed) return; invoice = loaded; RefreshWorkflows();
            if (!loaded.IsInvoice) { ShowTree(loaded.Xml.Root, "Toto nie je eFaktúra."); status.Text = directoryWarning.Length > 0 ? directoryWarning : "XML štruktúra  •  Pravé tlačidlo: nástroje a ďalší súbor"; return; }
            brand.SetProfile(loaded.Extended, report); RefreshAttachmentsButton();
            sourceChanging = true; foreach (var a in loaded.Attachments) sources.Items.Add(a.Name); sources.SelectedIndex = loaded.Attachments.Count > 0 ? 0 : -1; embeddedSwitch.IsEnabled = loaded.Attachments.Count > 0; sourceChanging = false;
            // PDF priloha nemusi zodpovedat XML ani byt fakturou. Pri novom subore vzdy zaciname generovanym nahladom.
            await SelectSource(0);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (id == sequence && !closed) { ShowTree(null, "Súbor sa nepodarilo otvoriť."); status.Text = Readable(e); RefreshWorkflowButtons(); } }
    }
    static string Readable(Exception e) => e is System.Xml.XmlException ? "XML nie je správne zapísané alebo obsahuje nepovolené DTD. " + e.Message : e.Message;
    async Task SelectSource(int index)
    {
        // Nula znamena generovane PDF; prilohy su od jednotky. ComboBox obsahuje iba prilohy,
        // preto jeho index musime posunut o jeden na oboch miestach synchronizacie.
        if (invoice == null || index < 0) return;
        sourceChanging = true; embeddedSwitch.IsChecked = index > 0; if (index > 0) sources.SelectedIndex = index - 1;
        sources.Visibility = index > 0 && invoice.Attachments.Count > 1 ? Visibility.Visible : Visibility.Collapsed; sourceChanging = false;
        var doc = invoice; var id = ++sequence; request.Cancel(); request.Dispose(); request = new(); var token = request.Token;
        ClearPdf(); status.Text = index == 0 ? "Vytváram náhľad z XML…" : "Načítavam vložené PDF…";
        brand.PreviewSource.Text = index == 0 ? "Z XML" : "Vložené PDF";
        try
        {
            byte[] bytes; var quick = false; var detail = false; detailNotice = "";
            if (index == 0)
            {
                detail = await UseDetail(doc, token);
                quick = doc.Lines.Skip(InvoicePdf.QuickThreshold).Any();
                bytes = await Generate(doc, quick, detail, token);
            }
            else bytes = await Task.Run(() => doc.Attachments[index - 1].Read(), token);
            token.ThrowIfCancellationRequested();
            if (id != sequence || closed) return;
            // Aj PDF nad limitom nahladu zostane dostupne na export v plnom rozsahu.
            pdfBytes = bytes;
            PdfView view;
            try { view = await PdfView.Open(bytes); }
            catch (PdfPageLimitException) when (detail) { await RefuseDetail(doc, id); return; }
            catch (PdfPageLimitException) { throw; }
            catch (Exception ex) { throw new InvalidDataException(index == 0 ? "Vygenerované PDF sa nepodarilo zobraziť. Údaje sú dostupné v XML strome. " + ex.Message : "Vložené PDF nie je čitateľné alebo je chránené heslom. Vypnite Vložené PDF pre návrat k náhľadu z XML. " + ex.Message, ex); }
            // Nacitanie PDF moze dobehnut aj po prepnuti dokladu. Nepouzity view musime aj uvolnit.
            if (id != sequence || closed) { view.Dispose(); return; }
            if (detail && view.Document.PageCount > DetailPageLimit) { view.Dispose(); await RefuseDetail(doc, id); return; }
            pdf = view; pdfBytes = bytes; pdfInvoice = doc; pdfDetailed = detail; showingXml = false; RefreshViewButtons(); stage.Children[1].Visibility = Visibility.Collapsed; scroll.Visibility = Visibility.Visible;
            for (uint i = 0; i < pdf.Document.PageCount; i++)
            {
                // Generovany nahlad je vzdy A4; pri tisickach stran setrime volanie PDF komponentu za kazdu stranu.
                double ratio = 297.0 / 210;
                if (index != 0) { using var page = pdf.Document.GetPage(i); ratio = page.Size.Height / page.Size.Width; }
                var image = new Image { Stretch = Stretch.Fill };
                var frame = new Border { Background = Brushes.White, Margin = new Thickness(10, 8, 10, 12), Child = image, Tag = ratio, Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = .17 } };
                images.Add(image); paper.Add(frame); pages.Children.Add(frame);
            }
            if (quick) { partial = true; loadingFrame = CreateLoadingFrame(); pages.Children.Add(loadingFrame); }
            LayoutPages(); scroll.ScrollToTop(); status.Text = IdleStatus(quick); await RenderVisible();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (id == sequence && !closed) { ShowTree(doc.Root, "Náhľad nie je dostupný."); status.Text = Readable(e); } }
    }
    const string PartialStatus = "Rýchly náhľad: prvých 5 strán. Celá faktúra sa načíta pri posune ďalej.";
    async Task<byte[]> Generate(Invoice doc, bool quick, bool detail, CancellationToken token)
    {
        await generation.WaitAsync(token);
        try
        {
            return await Task.Run(() =>
            {
                var created = InvoicePdf.Create(doc, token, quick, detail);
                // Model velkej zbernej faktury ma stovky MB. Uvolnime ho hned, nie az pri dalsom nahodnom zbere.
                if (created.Length > 1024 * 1024) { System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); }
                return created;
            }, token);
        }
        finally { generation.Release(); }
    }
    Border CreateLoadingFrame()
    {
        // Zastupna strana za rychlym nahladom. Farby su pevne, lebo dokument je biely v oboch temach.
        var gray = new SolidColorBrush(Color.FromRgb(0x6A, 0x6A, 0x6A)); loadingSpin = new RotateTransform();
        var arc = new System.Windows.Shapes.Path { Data = Geometry.Parse("M24,4 A20,20 0 1 1 4,24"), Stroke = gray, StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 48, Height = 48, RenderTransformOrigin = new Point(.5, .5), RenderTransform = loadingSpin, HorizontalAlignment = HorizontalAlignment.Center };
        var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; box.Children.Add(arc);
        box.Children.Add(new TextBlock { Text = "Načítavam celú faktúru…", FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = gray, Margin = new Thickness(0, 18, 0, 6), TextAlignment = TextAlignment.Center });
        box.Children.Add(new TextBlock { Text = "Doteraz bolo zobrazených iba prvých 5 strán.", FontSize = 12, Foreground = gray, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
        return new Border { Background = Brushes.White, Margin = new Thickness(10, 8, 10, 12), Child = box, Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = .17 } };
    }
    // Uplny nahlad vznikne najviac raz; posun, ulozenie aj tlac cakaju na tu istu ulohu.
    internal Task LoadFull() => fullTask ??= LoadFullCore();
    async Task LoadFullCore()
    {
        if (!partial || invoice == null || pdf == null) return;
        var doc = invoice; var id = sequence; var token = request.Token;
        status.Text = "Načítavam celú faktúru…";
        loadingSpin?.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(1)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever });
        try
        {
            var detail = pdfDetailed;
            var bytes = await Generate(doc, false, detail, token);
            token.ThrowIfCancellationRequested();
            if (id != sequence || closed) return;
            PdfView view;
            try { view = await PdfView.Open(bytes); }
            // Skutocny pocet stran podrobneho nahladu je znamy az teraz; vratime sa k jednoduchemu.
            catch (PdfPageLimitException) when (detail) { await RefuseDetail(doc, id); return; }
            // Od tejto chvile je na export k dispozicii cely dokument, aj keby presiahol limit stran nahladu.
            catch (PdfPageLimitException) { pdfBytes = bytes; partial = false; throw; }
            if (id != sequence || closed) { view.Dispose(); return; }
            if (detail && view.Document.PageCount > DetailPageLimit) { view.Dispose(); await RefuseDetail(doc, id); return; }
            pdfBytes = bytes; partial = false;
            // Pozicia sa zapamata v bodoch: po skoku na koniec by WPF inak zostal na konci predlzeneho dokumentu.
            var offset = scroll.VerticalOffset;
            var old = pdf; pdf = view; if (old != null) _ = DisposeLater(old);
            pages.Children.Remove(loadingFrame); loadingFrame = null; loadingSpin = null;
            // Prve strany ostanu na mieste, aby obraz neposkocil; prekreslia sa kvoli poctu stran v pate.
            foreach (var image in images) stale.Add(image);
            for (uint i = (uint)paper.Count; i < view.Document.PageCount; i++)
            {
                var image = new Image { Stretch = Stretch.Fill };
                var frame = new Border { Background = Brushes.White, Margin = new Thickness(10, 8, 10, 12), Child = image, Tag = 297.0 / 210, Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = .17 } };
                images.Add(image); paper.Add(frame); pages.Children.Add(frame);
            }
            LayoutPages(); scroll.UpdateLayout(); scroll.ScrollToVerticalOffset(offset); status.Text = IdleStatus(false); await RenderVisible();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (id == sequence && !closed) { partial = false; ShowTree(doc.Root, "Náhľad nie je dostupný."); status.Text = Readable(e); } }
    }
    void ClearPdf()
    {
        partial = false; loadingFrame = null; loadingSpin = null; fullTask = null; stale.Clear();
        var old = pdf; pdf = null; pdfBytes = null; images.Clear(); paper.Clear(); pages.Children.Clear();
        UpdateZoomControl();
        if (old != null) _ = DisposeLater(old);
    }
    async Task DisposeLater(PdfView old) { await rendering.WaitAsync(); try { old.Dispose(); } finally { rendering.Release(); } }
    void LayoutPages()
    {
        if (paper.Count == 0) return;
        foreach (var p in paper)
        {
            var ratio = (double)p.Tag;
            var availableWidth = Math.Max(80, scroll.ActualWidth - 38);
            // Fit-height zaroven respektuje sirku okna. Pri sirokej strane by samotny vypocet
            // z vysky odrezal boky; pomer berieme zo skutocnej strany, lebo priloha nemusi byt A4.
            var width = fitMode switch { FitMode.Width => availableWidth, FitMode.Height => Math.Min(availableWidth, Math.Max(80, scroll.ActualHeight - 24) / ratio), _ => 794 * scale };
            p.Width = Math.Clamp(width, 60, 5000); p.Height = p.Width * ratio;
        }
        if (loadingFrame != null) { loadingFrame.Width = paper[0].Width; loadingFrame.Height = paper[0].Height; }
        UpdateFitButtons();
        UpdateZoomControl();
        _ = RenderVisible();
    }
    bool ScrollDocument(Key key)
    {
        // Posun patri PDF aj vtedy, ked po kliknuti ostal fokus na hornom tlacidle.
        // Udalost spotrebujeme aj na kraji dokumentu, aby sipka nepresuvala fokus.
        // XML strom, vyber prilohy a otvorena ponuka si ponechavaju vlastne klavesy.
        switch (key)
        {
            case Key.Up: scroll.LineUp(); return true;
            case Key.Down: scroll.LineDown(); return true;
            case Key.PageUp: scroll.PageUp(); return true;
            case Key.PageDown: scroll.PageDown(); return true;
            default: return false;
        }
    }
    void Fit(FitMode mode) { zoomSaveTimer.Stop(); fitMode = mode; preferences.Fit = mode; SaveSettings(); LayoutPages(); }
    void UpdateFitButtons()
    {
        if (fitHeightButton == null) return;
        fitHeightButton.Background = VisualStyle.Brush(fitMode == FitMode.Height ? "Selected" : "ButtonBackground");
        fitWidthButton.Background = VisualStyle.Brush(fitMode == FitMode.Width ? "Selected" : "ButtonBackground");
    }
    // Rucny zoom nadvazuje na prave zobrazenu sirku, inak by prve kliknutie po fit-height sposobilo skok.
    // Zaklad 794 zodpoveda pribliznej sirke A4 pri 96 DPI a pouziva ho aj LayoutPages.
    void Zoom(double factor) => SetZoom((fitMode != FitMode.Manual && paper.Count > 0 ? paper[0].Width / 794 : scale) * factor);
    Task RenderVisible()
    {
        if (closed || pdf == null) return Task.CompletedTask;
        // Uplnu fakturu zacneme pripravovat, az ked je zastupna strana naozaj v okne. Rezerva 40 bodov
        // brani spusteniu pri prisposobeni vyske, kde pod piatou stranou vidno iba okraj dalsej.
        if (partial && fullTask == null && paper.Sum(p => p.Height + 20) <= scroll.VerticalOffset + scroll.ViewportHeight - 40) _ = LoadFull();
        // Zlucujeme udalosti, ale posledna poziadavka sa nesmie stratit pocas cakania na renderer.
        renderPending = true;
        if (renderTask == null || renderTask.IsCompleted) renderTask = RenderLoop();
        return renderTask;
    }
    async Task RenderLoop()
    {
        await rendering.WaitAsync();
        try
        {
            while (renderPending && !closed && pdf != null)
            {
                renderPending = false;
                var view = pdf; double top = 0; int current = 1;
                for (int i = 0; i < paper.Count; i++)
                {
                    if (view != pdf || closed || renderPending) break;
                    var frame = paper[i]; var height = frame.Height + 20;
                    var visible = top + height >= scroll.VerticalOffset - 300 && top <= scroll.VerticalOffset + scroll.ViewportHeight + 300;
                    if (top <= scroll.VerticalOffset + 30) current = i + 1;
                    var image = images[i]; var width = (uint)Math.Clamp(frame.Width * 1.5, 400, 1800);
                    if (visible && (image.Source == null || Math.Abs(image.Source.Width - width) > 200 || stale.Contains(image)))
                    {
                        var bitmap = await view.Render((uint)i, width);
                        if (view != pdf || closed) break;
                        image.Source = bitmap; stale.Remove(image);
                    }
                    else if (!visible) { image.Source = null; stale.Remove(image); }
                    top += height;
                }
                if (view == pdf) pageCounter.Text = $"Strana {current} / {paper.Count}{(partial ? "+" : "")}   •   Ctrl + koliesko: zoom   •   Koliesko: posun";
            }
        }
        catch (Exception e) { if (!closed) status.Text = "Stranu PDF sa nepodarilo zobraziť: " + e.Message; }
        finally { rendering.Release(); }
    }
    void ShowTree(XElement? element, string title)
    {
        showingXml = true; scroll.Visibility = Visibility.Collapsed; stage.Children[1].Visibility = Visibility.Visible; emptyTitle.Text = title; tree.Items.Clear();
        UpdateZoomControl();
        if (element != null) tree.Items.Add(Node(element)); pageCounter.Text = "";
        RefreshViewButtons();
    }
    static TreeViewItem Node(XElement e)
    {
        // Potomkov vytvarame az pri rozbaleni. Velke XML tak nevytvori tisice WPF prvkov naraz.
        // Skrateny text v hlavicke je iba nahlad; povodny XElement zostava v Tag nezmeneny.
        string text = e.Name.LocalName + (e.HasElements ? "" : "  =  " + (e.Value.Length > 2000 ? e.Value[..2000] + "…" : e.Value));
        var n = new TreeViewItem { Header = text, ToolTip = e.Name.ToString(), Tag = e };
        if (e.HasElements || e.HasAttributes)
        {
            n.Items.Add("…"); n.Expanded += (_, ev) => { if (ev.OriginalSource != n || n.Items.Count != 1 || n.Items[0] is not string) return; n.Items.Clear(); foreach (var a in e.Attributes()) n.Items.Add(new TreeViewItem { Header = "@" + a.Name + " = " + a.Value }); foreach (var child in e.Elements()) n.Items.Add(Node(child)); };
        }
        return n;
    }
    void Navigate(int delta) { if (files.Count <= 1) return; var index = files.FindIndex(x => string.Equals(x, currentPath, StringComparison.OrdinalIgnoreCase)); _ = OpenPath(files[(index + delta + files.Count) % files.Count]); }
    ContextMenu Menu()
    {
        var m = new ContextMenu { Background = dock.Background, Foreground = Foreground }; activeMenu = m;
        void Item(string text, Action action, bool enabled = true) { var i = new MenuItem { Header = text, IsEnabled = enabled }; i.Click += (_, _) => action(); m.Items.Add(i); }
        Item("Otvoriť XML…   Ctrl+O", OpenDialog);
        Item("Cieľové priečinky…", ConfigureWorkflows);
        Item("Premenuj", () => _ = RenameInvoices(), CanRenameInvoices);
        if (workflowState.Folders.Count > 0) Item("Presunúť faktúry", () => _ = MoveInvoices(), workflowDirectory != null && files.Count > 0 && directoryWarning.Length == 0);
        if (files.Count > 1) { Item("Predošlý XML", () => Navigate(-1)); Item("Ďalší XML", () => Navigate(1)); Item(preferences.ReverseSort ? "Zoradiť podľa názvu A → Z" : "Zoradiť podľa názvu Z → A", () => { preferences.ReverseSort = !preferences.ReverseSort; SaveSettings(); if (currentPath != null) _ = OpenPath(currentPath); }); }
        m.Items.Add(new Separator());
        if (invoice?.IsInvoice == true)
        {
            Item("Vygenerované PDF", () => _ = SelectSource(0));
            for (int i = 0; i < invoice.Attachments.Count; i++) { var index = i + 1; Item("Vložené PDF: " + invoice.Attachments[i].Name, () => _ = SelectSource(index)); }
            foreach (var file in invoice.Files) Item("Otvoriť vo Windows: " + file.Name, () => _ = OpenAttachment(file));
        }
        Item("Kontrola údajov…", ShowInvoiceCheck, brand.Report != null);
        Item((detailed ? "✓ " : "") + "Podrobnejšie zobrazenie položiek", () => _ = ToggleDetail());
        Item("XML štruktúra", () => { if (invoice != null) ShowTree(invoice.Root, invoice.IsInvoice ? "Údaje XML" : "Toto nie je eFaktúra."); }, invoice != null);
        Item("Uložiť zobrazené PDF…   Ctrl+S", () => _ = SavePdf(), pdfBytes != null);
        Item("Tlačiť…   Ctrl+P", () => _ = Print(), pdf != null);
        Item("Prispôsobiť výške", () => Fit(FitMode.Height));
        Item("Prispôsobiť šírke", () => Fit(FitMode.Width));
        Item(preferences.Light ? "Tmavý režim" : "Svetlý režim", ToggleTheme);
        m.Items.Add(new Separator());
        Item(update == null ? "Aktualizovať aplikáciu" : "Nainštalovať " + update.Version, () => _ = CheckUpdates(true));
        Item("Aktualizovať mapovanie EDITEL…", () => _ = ManageEditel(), !movingInvoices);
        Item((preferences.CheckUpdates ? "✓ " : "") + "Kontrolovať aktualizácie pri štarte", () => { preferences.CheckUpdates = !preferences.CheckUpdates; if (!preferences.CheckUpdates) { automaticCheck?.Cancel(); automaticOfferTimer.Stop(); } SaveSettings(); });
        Item("Otvárať XML v tejto aplikácii…", Associations);
        m.Items.Add(new Separator());
        foreach (var (title, url) in HelpTopics) Item("Video: " + title, () => OpenHelp(url));
        Item("O aplikácii", () => AppDialog.Info(this, "eFaktúra Viewer", "Verzia " + typeof(App).Assembly.GetName().Version!.ToString(3) + "\nLokálny prezerač a triedenie BIS3 a FMCG.\nObsah XML sa nemení. Presun sa vykoná iba na váš pokyn. Náhľad nepotvrdzuje súlad s BIS.\n\nPDFsharp / MigraDoc 6.2.0 (MIT)\nPDF zobrazuje Windows.\nZdrojový kód: github.com/enthilza/eFaktura-Viewer"));
        return m;
    }
    // Ulozenie a tlac nikdy nepouziju rychly nahlad; najprv pockaju na cely dokument.
    async Task<byte[]?> ExportBytes()
    {
        var path = currentPath; if (partial) await LoadFull();
        return partial || path != currentPath ? null : pdfBytes;
    }
    async Task SavePdf()
    {
        // Bajty zachytime pred modalnym dialogom. Export ma ulozit dokument, pre ktory ho pouzivatel otvoril.
        if (pdfBytes == null) return; var data = await ExportBytes(); if (data == null) return;
        var dialog = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = Path.GetFileNameWithoutExtension(currentPath) + ".pdf", OverwritePrompt = true };
        if (dialog.ShowDialog(this) == true) try { if (string.Equals(Path.GetFullPath(dialog.FileName), currentPath, StringComparison.OrdinalIgnoreCase)) throw new IOException("Zdrojový XML sa nesmie prepísať."); File.WriteAllBytes(dialog.FileName, data); } catch (Exception e) { AppDialog.Info(this, "Uloženie PDF", e.Message); }
    }
    async Task Print()
    {
        if (pdfBytes == null) return; var data = await ExportBytes(); if (data == null) return;
        var dialog = new PrintDialog(); if (dialog.ShowDialog() != true) return;
        try
        {
            using var view = await PdfView.Open(data);
            status.Text = "Pripravujem tlač…";
            dialog.PrintDocument(new PdfPrintPaginator(view, new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight)), Title); status.Text = "";
        }
        catch (Exception e) { status.Text = e.Message; }
    }
    void Associations()
    {
        // Registrujeme iba ponuku Otvorit v programe. Predvolbu .xml potvrdi pouzivatel vo Windows,
        // pretoze pripona patri aj konfiguraciam a inym dokumentom, nielen fakturam.
        if (!AppDialog.Confirm(this, "Otváranie XML", "Zaregistrovať eFaktúra Viewer do ponuky Otvoriť v programe pre XML? Potom sa otvorí výber predvolenej aplikácie priamo pre súbory .xml.", "Zaregistrovať")) return;
        try
        {
            var exe = Environment.ProcessPath!;
            using var app = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\eFakturaViewer.exe"); app.SetValue("FriendlyAppName", "eFaktúra Viewer");
            using (var command = app.CreateSubKey(@"shell\open\command")) command.SetValue("", "\"" + exe + "\" \"%1\"");
            using (var types = app.CreateSubKey("SupportedTypes")) types.SetValue(".xml", "");
            using (var list = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.xml\OpenWithList\eFakturaViewer.exe")) { }
            if (!FileAssociations.TryShowXmlPicker(new System.Windows.Interop.WindowInteropHelper(this).Handle))
            {
                AppDialog.Info(this, "Otváranie XML", "Windows neotvoril priamy výber aplikácie pre .xml. V nasledujúcich nastaveniach vyhľadajte .xml a vyberte eFaktúra Viewer.");
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true });
            }
        }
        catch (Exception e) { AppDialog.Info(this, "Otváranie XML", e.Message); }
    }
    internal async Task CheckUpdates(bool manual)
    {
        if (closed) return;
        if (!manual)
        {
            automaticCheck?.Cancel();
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15)); automaticCheck = cancellation;
            try
            {
                var offer = await updateChecker(cancellation.Token);
                if (!closed && !cancellation.IsCancellationRequested)
                {
                    update = offer; UpdateIndicator();
                    if (offer != null) automaticOfferTimer.Start(); else automaticOfferTimer.Stop();
                }
            }
            catch (Exception) { /* Kontrola na pozadi neblokuje otvorenie lokalnej faktury. */ }
            finally { if (automaticCheck == cancellation) automaticCheck = null; }
            return;
        }
        if (updating) return;
        updating = true; automaticCheck?.Cancel(); automaticOfferTimer.Stop();
        try
        {
            // Rucna kontrola ma vlastny viditelny priebeh a moznost zrusenia, aj ked siet pri starte visi.
            if (update == null && !AppDialog.Work(this, "Aktualizácia aplikácie", "Vyhľadávam novú verziu…", async (_, token) => update = await updateChecker(token))) return;
            if (closed) return; UpdateIndicator();
            if (update == null) { AppDialog.Info(this, "Všetko je aktuálne", "Máte aktuálnu verziu eFaktúra Viewer."); return; }
            if (!AppDialog.Confirm(this, "Nová verzia " + update.Version, "Stiahnuť a nainštalovať aktualizáciu? Po overení digitálneho podpisu sa aplikácia znova spustí s otvorenou faktúrou.", "Aktualizovať")) return;
            if (!AppDialog.Work(this, "Aktualizácia aplikácie", "Pripravujem sťahovanie…", (progress, token) => Updates.Install(update, currentPath, progress, token), UpdateTransport.ProgressText)) return;
            Close();
        }
        catch (Exception e)
        {
            // Po odstraneni starsieho release nesmieme donekonecna ponukat jeho ulozeny tag.
            if (e is System.Net.Http.HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound }) { update = null; UpdateIndicator(); }
            if (!closed) AppDialog.Info(this, "Aktualizáciu sa nepodarilo dokončiť", UpdateTransport.Message(e));
        }
        finally { updating = false; }
    }
    void UpdateIndicator()
    {
        // Oznamenie patri k aktualizacii, nie k stavu nacitavania konkretneho dokumentu.
        updateButton.ToolTip = update == null ? "Aktualizovať aplikáciu" : "Nainštalovať novú verziu " + update.Version;
        updateButton.BorderThickness = new Thickness(update == null ? 1 : 2);
        updateDot.Visibility = update == null ? Visibility.Collapsed : Visibility.Visible;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetLongPathName(string path, System.Text.StringBuilder buffer, uint size);
    internal static string CanonicalPath(string path)
    {
        var full = Path.GetFullPath(path); var buffer = new System.Text.StringBuilder(32768);
        var length = GetLongPathName(full, buffer, (uint)buffer.Capacity);
        return length > 0 && length < buffer.Capacity ? buffer.ToString() : full;
    }
    internal SemaphoreSlim RenderGateForTest => rendering;
    internal ScrollViewer ScrollForTest => scroll;
    internal bool FirstPageRendered => images.Count > 0 && images[0].Source != null;
    internal string StatusForTest => status.Text;
    internal bool UpdateAvailable => update != null && updateButton.ToolTip.ToString()!.Contains(update.Version);
    internal bool AutomaticOfferPending => automaticOfferTimer.IsEnabled;
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    internal async Task Capture(string path, bool light)
    {
        preferences.Light = light; Theme(); UpdateLayout(); await rendering.WaitAsync(); rendering.Release(); await RenderVisible();
        foreach (var image in images) image.InvalidateVisual(); pages.InvalidateVisual();
        // Dokoncene RenderVisible este neznamena prekresleny WPF obraz. Sonda potrebuje aj priechod
        // kompozitora; bez neho snimka po zmene temy niekedy obsahovala iba bielu plochu strany.
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render); await Task.Delay(120); UpdateLayout();
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32); bitmap.Render(this);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder(); png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap)); using var output = File.Create(path); png.Save(output);
    }
    internal bool NavigationVisible => dock.Visibility == Visibility.Visible;
    internal ProfileHeader ProfileForTest => brand;
    internal string EmptyTitle => emptyTitle.Text;
    internal string? OpenedNumber => invoice?.Number;
    internal bool HasPdf => pdfBytes != null;
    internal bool PartialForTest => partial;
    internal int PageFramesForTest => paper.Count;
    internal byte[]? PdfBytesForTest => pdfBytes;
    internal void ScrollToEndForTest() { scroll.ScrollToEnd(); scroll.UpdateLayout(); }
    internal Task? FullTaskForTest => fullTask;
    internal double ScrollOffsetForTest => scroll.VerticalOffset;
    internal Task TestSelectSource(int index) => SelectSource(index);
    internal bool HeaderToolsVisible => headerTools.IsVisible && headerTools.Children.OfType<Button>().All(x => x.IsVisible);
    internal void SetThemeForTest(bool light) { preferences.Light = light; Theme(); }
    internal byte BackgroundAlpha => ((SolidColorBrush)shell.Background).Color.A;
    internal bool CanDragHeader(DependencyObject? source, Point point)
    {
        // Klik moze trafit Path alebo TextBlock v tlacidle. Kontrolujeme aj predkov,
        // aby tahanie celeho zahlavia neprevzalo kliknutie na ovladaci prvok.
        if (point.Y < 0 || point.Y > shell.Margin.Top + shell.BorderThickness.Top + shell.Padding.Top + header.ActualHeight) return false;
        while (source != null)
        {
            if (source is ButtonBase or RangeBase or Thumb or ComboBox or TextBoxBase or MenuItem) return false;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return true;
    }
    internal Grid HeaderForTest => header;
    internal StackPanel HeaderToolsForTest => headerTools;
    internal ContextMenu MenuForTest() => Menu();
    internal FitMode CurrentFit => fitMode;
    internal bool PageFitsHeight => paper.Count > 0 && paper[0].Height + 20 <= scroll.ActualHeight + 1;
    internal double PageWidth => paper.Count > 0 ? paper[0].Width : 0;
    internal void TestFit(FitMode mode) => Fit(mode);
    internal void TestZoom(double factor) => Zoom(factor);
    internal bool EmbeddedSwitchChecked => embeddedSwitch.IsChecked == true;
    internal bool AttachmentPickerVisible => sources.Visibility == Visibility.Visible;
}
