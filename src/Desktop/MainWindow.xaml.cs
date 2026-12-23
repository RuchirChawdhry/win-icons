using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinIcons.Catalog;
using WinIcons.Core;
using Windows.Graphics;

namespace WinIcons;

public sealed partial class MainWindow : Window
{
    private const int PageSize = 240;
    private static readonly string[] Titles = ["All icons", "Curated", "Nostalgia", "Favorites",
        "Windows symbols", "Installed fonts", "System modules", "Language files", "Legacy icons"];
    private static readonly string[] CuratedTitles = ["All curated", "Essential UI", "Classic"];
    private static readonly int[] Sizes = [32, 64, 128, 256, 512, 1024];
    private Preferences preferences = new();
    private Exception? storageError;
    private HashSet<string> favorites = new(StringComparer.Ordinal);
    private readonly Task<Preferences> settingsLoad;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? scan, search;
    private Group[] catalog = [], filtered = [];
    private CuratedFilter Choice => (CuratedFilter)Math.Max(0, CuratedChoice.SelectedIndex);
    private Results results = new([]);
    private Hit[] displayed = [];
    private int page;
    private string? sourceId;
    private string libraryQuery = "";
    private bool changingSources, scanning, exporting;
    private string indexStatus = "Opening library…";
    private Scope CurrentScope => (Scope)Math.Max(0, Scopes.SelectedIndex);
    private Hit? Selected => Tiles.SelectedItem as Hit;

    public MainWindow()
    {
        settingsLoad = Task.Run(LocalData.Initialize);
        InitializeComponent();
        SetInitialBounds();
        Bar.Attach(this);
        Status.Text = indexStatus;
        SetLibraryEnabled(false);
        Root.Loaded += Start;
        Closed += (_, _) =>
        {
            lifetime.Cancel();
            search?.Cancel();
            scan?.Cancel();
        };
    }

    private void SetLibraryEnabled(bool enabled)
    {
        Bar.IsEnabled = SettingsView.IsEnabled = enabled;
        foreach (var control in LibraryToolbar.Children.OfType<Control>())
            control.IsEnabled = enabled;
    }

    private sealed record SettingsControls(ToggleSwitch Theme, ListView Folders, TextBlock Diagnostics);
    private SettingsControls? settings;
    private string diagnosticsText = "";

    private void EnsureSettings()
    {
        if (settings != null) return;
        // The template owns its namescope. Resolve children on the new pane before attaching it.
        var pane = (FrameworkElement)((DataTemplate)Root.Resources["SettingsTemplate"]).LoadContent();
        T ControlFor<T>(string name) where T : FrameworkElement =>
            pane.FindName(name) as T ?? throw new InvalidOperationException($"Missing Settings control: {name}");

        var theme = ControlFor<ToggleSwitch>("ThemeSwitch");
        var ink = ControlFor<ToggleSwitch>("Ink");
        var pixels = ControlFor<ComboBox>("PixelSize");
        var folders = ControlFor<ListView>("Folders");
        var diagnostics = ControlFor<TextBlock>("Diagnostics");
        theme.IsOn = preferences.Light;
        ink.IsOn = preferences.WhiteInk;
        pixels.ItemsSource = Sizes.Select(s => $"{s} × {s} px").ToArray();
        pixels.SelectedIndex = Array.IndexOf(Sizes, preferences.Size);
        folders.ItemsSource = preferences.Folders;
        diagnostics.Text = diagnosticsText;

        theme.Toggled += (_, _) => { preferences.Light = theme.IsOn; ApplyTheme(); Persist(); };
        ink.Toggled += (_, _) => { preferences.WhiteInk = ink.IsOn; Persist(); };
        pixels.SelectionChanged += (_, _) =>
        {
            if (pixels.SelectedIndex < 0) return;
            preferences.Size = Sizes[pixels.SelectedIndex];
            Persist();
        };
        SettingsView.PaneOpened += (_, _) => theme.Focus(FocusState.Programmatic);
        SettingsView.PaneClosed += (_, _) => Bar.SettingsButton.Focus(FocusState.Programmatic);
        SettingsView.Pane = pane;
        settings = new(theme, folders, diagnostics);
    }

    private void ToggleTheme()
    {
        if (settings != null)
        {
            settings.Theme.IsOn = !settings.Theme.IsOn;
            return;
        }
        preferences.Light = !preferences.Light;
        ApplyTheme();
        Persist();
    }

    private void ConfigureLibrary()
    {
        favorites = new(preferences.Favorites ?? [], StringComparer.Ordinal);
        preferences.Folders ??= [];
        Bar.LogoInvoked += (_, _) => ResetFilters();
        ConfigureSearch();
        Bar.SettingsButton.Click += Settings;
        Bar.QuickAction.Click += QuickActions;
        ToolTipService.SetToolTip(Bar.QuickAction, "Quick Actions   Ctrl+P");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Bar.QuickAction, "Quick Actions");
        Scopes.SelectedIndex = 0;
        Scopes.SelectionChanged += (_, _) => ChangeCollection();
        CuratedChoice.SelectionChanged += (_, _) => ChangeCollection();
        SourceFilter.TextChanged += (_, _) => UpdateSources();
        Sources.SelectionChanged += (_, _) =>
        {
            if (changingSources) return;
            sourceId = (Sources.SelectedItem as Source)?.Id;
            Search();
        };
        Tiles.ContainerContentChanging += (_, args) =>
        {
            if (args.InRecycleQueue || args.Item is not Hit hit) return;
            AutomationProperties.SetAutomationId(args.ItemContainer, $"Icon-{hit.Key}");
            AutomationProperties.SetName(args.ItemContainer, $"{hit.Mark.Name}, {hit.Caption}, {hit.Source.Display}");
            AutomationProperties.SetHelpText(args.ItemContainer, "Press Ctrl+C to copy or Ctrl+D to toggle favorite.");
        };
        Sources.ContainerContentChanging += (_, args) =>
        {
            if (args.InRecycleQueue || args.Item is not Source source) return;
            AutomationProperties.SetName(args.ItemContainer, source.Display);
            AutomationProperties.SetAutomationId(args.ItemContainer, $"Source-{source.Id}");
        };
        Tiles.SelectionChanged += (_, _) => UpdateSelection();
        if (!Sizes.Contains(preferences.Size)) preferences.Size = 256;
        if (preferences.Light) ApplyTheme();
        Sidebar.IsPaneOpen = preferences.Wide;
        RegisterKeys();
        Root.SizeChanged += (_, args) => Layout(args.NewSize.Width);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint hwnd);

    private void SetInitialBounds()
    {
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id,
            Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        // The window exists before activation, but XamlRoot may not be attached yet.
        uint dpi = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        double scale = dpi == 0 ? 1.0 : dpi / 96.0;
        int w = Math.Min((int)(1360 * scale), (int)(area.Width * .94));
        int h = Math.Min((int)(880 * scale), (int)(area.Height * .93));
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
    }

    private async void Start(object sender, RoutedEventArgs args)
    {
        Root.Loaded -= Start;
        try { preferences = await settingsLoad; }
        catch (Exception e) { storageError = e; }
        if (lifetime.IsCancellationRequested) return;

        ConfigureLibrary();
        SetLibraryEnabled(true);
        Layout(Root.ActualWidth);
        UpdateSelection();
        ApplyLaunchTask();
        if (storageError != null)
        {
            indexStatus = "Library unavailable";
            StatusLine();
            Warn("Could not open the library", storageError);
        }
        else StartIndex(false);
        // Shell links use COM. Keep their creation and publication on one STA.
        var publisher = new Thread(() =>
        {
            try { ShellTasks.Publish(); }
            catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }
        }) { IsBackground = true, Name = "Win Icons Jump List" };
        publisher.SetApartmentState(ApartmentState.STA);
        publisher.Start();
    }

    private void ApplyTheme()
    {
        Root.RequestedTheme = preferences.Light ? ElementTheme.Light : ElementTheme.Dark;
        Bar.Background = new SolidColorBrush(preferences.Light
            ? Windows.UI.Color.FromArgb(255, 193, 221, 255) : Windows.UI.Color.FromArgb(255, 16, 69, 132));
    }

    private void Layout(double width)
    {
        bool narrow = width < 1020;
        if (narrow != (Sidebar.DisplayMode == SplitViewDisplayMode.Overlay))
        {
            Sidebar.DisplayMode = narrow ? SplitViewDisplayMode.Overlay : SplitViewDisplayMode.Inline;
            Sidebar.IsPaneOpen = !narrow && preferences.Wide;
        }
        bool compact = width < 760;
        if (compact != (Details.DisplayMode == SplitViewDisplayMode.Overlay))
        {
            Details.DisplayMode = compact ? SplitViewDisplayMode.Overlay : SplitViewDisplayMode.Inline;
            Details.IsPaneOpen = !compact;
        }
        Hint.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        Scopes.MaxHeight = Math.Clamp(Root.ActualHeight - (CurrentScope == Scope.Curated ? 380 : 340), 120, 392);
        SettingsView.OpenPaneLength = Math.Clamp(width, 1, 344);
    }

    private void Persist()
    {
        if (storageError != null) { Warn("Could not save preferences", storageError); return; }
        try { LocalData.SaveSettings(preferences); }
        catch (Exception e) { Warn("Could not save preferences", e); }
    }

    private async void StartIndex(bool refresh)
    {
        if (scanning || storageError != null) return;
        var current = scan = new CancellationTokenSource();
        var token = current.Token;
        var folders = preferences.Folders;
        scanning = true;
        indexStatus = refresh ? "Rebuilding index…" : "Opening library…";
        Notice.IsOpen = false;
        StatusLine();
        try
        {
            var progress = new Progress<Snapshot>(s =>
            {
                if (scan == current && !token.IsCancellationRequested && !refresh) Accept(s, false);
            });
            var final = await Task.Run(() => Indexer.Open(folders, refresh, progress, token), token);
            if (!token.IsCancellationRequested)
            {
                if (refresh)
                {
                    thumbnails.Clear();
                    insertionOrder.Clear();
                    displayed = [];
                    Tiles.ItemsSource = null;
                }
                Accept(final, true);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (scan == current) { indexStatus = "Index interrupted"; Warn("Indexing failed", e); } }
        finally
        {
            if (scan == current)
            {
                scan = null;
                scanning = false;
                if (!lifetime.IsCancellationRequested) StatusLine();
            }
            current.Dispose();
        }
    }

    private void Accept(Snapshot snapshot, bool done)
    {
        catalog = snapshot.Groups;
        filtered = IconCollections.SelectGroups(catalog, CurrentScope, Choice);
        if (done && sourceId != null && !filtered.Any(g => g.Source.Id == sourceId)) sourceId = null;
        indexStatus = $"{(done ? "Ready" : "Indexing…")}   ·   {catalog.Length:N0} sources   ·   {snapshot.Checked:N0} files";
        if (snapshot.Skipped > 0) indexStatus += $"   ·   {snapshot.Skipped:N0} skipped";
        diagnosticsText = $"{indexStatus}\n{(snapshot.FromDisk ? "Loaded from SQLite" : done ? "Saved to SQLite" : "Scanning sources")}\n{snapshot.LastError}";
        if (settings != null) settings.Diagnostics.Text = diagnosticsText;
        StatusLine();
        UpdateSources();
        Search(preserve: true);
    }

    private void ChangeCollection()
    {
        sourceId = null;
        CuratedChoice.Visibility = CurrentScope == Scope.Curated ? Visibility.Visible : Visibility.Collapsed;
        filtered = IconCollections.SelectGroups(catalog, CurrentScope, Choice);
        Layout(Root.ActualWidth);
        UpdateSources();
        Search();
    }

    private void UpdateSources()
    {
        changingSources = true;
        try
        {
            var scope = CurrentScope;
            var filter = SourceFilter.Text.Trim();
            var options = filtered.Select(g => g.Source)
                .Where(s => s.Includes(scope) && s.Display.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    && (scope != Scope.Favorites || favorites.Any(f => f.StartsWith(s.Id + "|", StringComparison.Ordinal))))
                .OrderBy(s => s.Display, StringComparer.CurrentCultureIgnoreCase).ToArray();
            Sources.ItemsSource = options;
            Sources.SelectedItem = options.FirstOrDefault(s => s.Id == sourceId);
        }
        finally { changingSources = false; }
    }

    private async void Search(bool delay = false, bool preserve = false)
    {
        search?.Cancel();
        var current = search = new CancellationTokenSource();
        var token = current.Token;
        var query = libraryQuery;
        var scope = CurrentScope;
        var id = sourceId;
        var snapshot = filtered;
        var title = scope == Scope.Curated ? CuratedTitles[(int)Choice] : Titles[(int)scope];
        var saved = new HashSet<string>(favorites);
        if (!preserve) page = 0;
        try
        {
            if (delay) await Task.Delay(130, token);
            var found = await Task.Run(() => Results.Find(snapshot, scope, id, query, saved, token), token);
            if (token.IsCancellationRequested) return;
            results = found;
            Heading.Text = snapshot.FirstOrDefault(g => g.Source.Id == id)?.Source.Display ?? title;
            Subtitle.Text = $"{found.Count:N0} items   ·   {found.Groups.Length:N0} sources";
            if (!scanning) Announce(Subtitle);
            ResetButton.Visibility = id != null || query.Length > 0 || scope != Scope.All
                ? Visibility.Visible : Visibility.Collapsed;
            ShowPage(preserve ? Selected?.Key : null);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Warn("Search failed", e); }
        finally
        {
            if (search == current) search = null;
            current.Dispose();
        }
    }

    private void ShowPage(string? keep = null)
    {
        int pages = Math.Max(1, (results.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);
        Previous.IsEnabled = page > 0;
        Next.IsEnabled = page + 1 < pages;
        PageLabel.Text = $"Page {page + 1:N0} of {pages:N0}";
        var items = results.Read(page * PageSize).Take(PageSize).ToArray();
        Empty.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = scanning ? "Looking for matching icons…" : CurrentScope == Scope.Favorites && favorites.Count == 0
            ? "Select an icon and press Ctrl+D to save it here." : "No matches. Try another source or clear filters.";
        if (keep != null && displayed.SequenceEqual(items)) return;
        displayed = items;
        Tiles.ItemsSource = items;
        Tiles.SelectedItem = items.FirstOrDefault(h => h.Key == keep) ?? items.FirstOrDefault();
        if (Selected != null) Tiles.ScrollIntoView(Selected);
        else UpdateSelection();
    }

    private static void Announce(FrameworkElement element)
    {
        if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)) return;
        var peer = FrameworkElementAutomationPeer.FromElement(element)
            ?? FrameworkElementAutomationPeer.CreatePeerForElement(element);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void StatusLine()
    {
        Working.IsActive = scanning || exporting;
        Working.Visibility = Working.IsActive ? Visibility.Visible : Visibility.Collapsed;
        var message = exporting ? "Exporting…" : indexStatus;
        if (Status.Text == message) return;
        Status.Text = message;
        if (!scanning) Announce(Status);
    }

    private void Warn(string title, Exception error)
    {
        Notice.Severity = InfoBarSeverity.Warning;
        Notice.Title = title;
        Notice.Message = error.Message;
        Notice.IsOpen = true;
    }
}
