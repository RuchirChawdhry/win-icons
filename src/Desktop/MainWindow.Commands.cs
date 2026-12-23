using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using WinIcons.Catalog;
using WinIcons.Core;
using WinIcons.Imaging;

namespace WinIcons;

public sealed partial class MainWindow
{
    private void ConfigureSearch()
    {
        Dictionary<string, Action> commands = new(StringComparer.OrdinalIgnoreCase)
        {
            ["> All icons"] = () => ResetFilters(),
            ["> Windows symbols"] = () => ResetFilters(Scope.Symbols),
            ["> Curated"] = () => ResetFilters(Scope.Curated),
            ["> Essential UI"] = () => ResetFilters(Scope.Curated, CuratedFilter.EssentialUI),
            ["> Classic"] = () => ResetFilters(Scope.Curated, CuratedFilter.Classic),
            ["> Nostalgia"] = () => ResetFilters(Scope.Nostalgia),
            ["> Favorites"] = () => ResetFilters(Scope.Favorites),
            ["> Add folder"] = ChooseFolder,
            ["> Rebuild index"] = Rebuild,
            ["> Settings"] = ChangeSettings,
            ["> Toggle sidebar"] = ChangeSidebar,
            ["> Toggle theme"] = ToggleTheme,
            ["> Copy reference"] = () => Copy(true),
            ["> Export PNG"] = () => Export("png"),
            ["> Export JPG"] = () => Export("jpg"),
            ["> Export ICO"] = () => Export("ico"),
            ["> Export results as JSON"] = () => Export("json")
        };
        ToolTipService.SetToolTip(Bar.Search, "Search   Ctrl+K");
        Bar.Search.PlaceholderText = "Search fonts, icons or > commands   ·   Ctrl+K";
        Bar.Search.TextChanged += (box, args) =>
        {
            if (args.Reason == AutoSuggestionBoxTextChangeReason.SuggestionChosen) return;
            var text = box.Text.Trim();
            if (text.StartsWith('>'))
            {
                box.ItemsSource = commands.Keys.Where(c => c.Contains(text[1..].Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
                return;
            }
            box.ItemsSource = null;
            if (libraryQuery == text) return;
            libraryQuery = text;
            Search(delay: true);
        };
        Bar.Search.QuerySubmitted += (box, args) =>
        {
            string text = (args.ChosenSuggestion as string ?? args.QueryText).Trim();
            if (!text.StartsWith('>')) { libraryQuery = text; Search(); return; }
            string command = "> " + text[1..].Trim();
            if (!commands.TryGetValue(command, out var run))
            {
                var possible = commands.Where(c => c.Key.Contains(text[1..].Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
                if (possible.Length != 1) { box.IsSuggestionListOpen = true; return; }
                run = possible[0].Value;
            }
            box.ItemsSource = null;
            box.Text = libraryQuery;
            run();
        };
    }

    private void RegisterKeys()
    {
        const VirtualKeyModifiers ctrl = VirtualKeyModifiers.Control;
        void Add(VirtualKey key, Action action, VirtualKeyModifiers modifiers = ctrl, bool editing = true)
        {
            var shortcut = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
            shortcut.Invoked += (_, args) =>
            {
                if (!editing && FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox or RichEditBox) return;
                args.Handled = true;
                action();
            };
            Root.KeyboardAccelerators.Add(shortcut);
        }
        Add(VirtualKey.K, Bar.FocusSearch);
        Add(VirtualKey.F, Bar.FocusSearch);
        Add(VirtualKey.B, ChangeSidebar);
        Add(VirtualKey.I, () => Details.IsPaneOpen = !Details.IsPaneOpen);
        Add(VirtualKey.P, ShowQuickActions);
        Add((VirtualKey)188, ChangeSettings); // VK_OEM_COMMA
        Add(VirtualKey.C, () => Copy(false), editing: false);
        Add(VirtualKey.C, () => Copy(true), ctrl | VirtualKeyModifiers.Shift);
        Add(VirtualKey.S, () => Export("png"));
        Add(VirtualKey.S, () => Export("json"), ctrl | VirtualKeyModifiers.Shift);
        Add(VirtualKey.D, Favorite);
        Add(VirtualKey.O, ChooseFolder);
        Add(VirtualKey.Left, () => MovePage(-1), editing: false);
        Add(VirtualKey.Right, () => MovePage(1), editing: false);
        Add(VirtualKey.F5, Rebuild, VirtualKeyModifiers.None);
        Add(VirtualKey.Escape, () =>
        {
            if (SettingsView.IsPaneOpen) SettingsView.IsPaneOpen = false;
            else if (Sidebar.IsPaneOpen && Sidebar.DisplayMode == SplitViewDisplayMode.Overlay) Sidebar.IsPaneOpen = false;
            else if (Details.IsPaneOpen && Details.DisplayMode == SplitViewDisplayMode.Overlay) Details.IsPaneOpen = false;
            else Bar.Search.Text = Bar.Search.Text.TrimStart().StartsWith('>') ? libraryQuery : "";
        }, VirtualKeyModifiers.None);
    }

    private void TileMenu(UIElement sender, ContextRequestedEventArgs args)
    {
        var element = args.OriginalSource as DependencyObject;
        while (element != null && element != Tiles && element is not GridViewItem)
            element = VisualTreeHelper.GetParent(element);
        bool pointer = args.TryGetPosition(Tiles, out var position);
        if (element is GridViewItem container) Tiles.SelectedItem = Tiles.ItemFromContainer(container);
        else if (pointer) return;
        if (Selected is not { } item) return;
        args.Handled = true;
        var menu = new MenuFlyout();
        Include(menu, item.Source.IsFont ? "Copy character" : "Copy resource reference", () => Copy(false), "Ctrl+C");
        Include(menu, "Copy code", () => Put(item.Mark.Code));
        Include(menu, "Copy source", () => Put(item.Source.Location));
        Include(menu, favorites.Contains(item.Key) ? "Remove favorite" : "Add favorite", Favorite, "Ctrl+D");
        Include(menu, "Show only this source", () =>
        {
            sourceId = item.Source.Id;
            SourceFilter.Text = "";
            UpdateSources();
            Search();
        });
        menu.Items.Add(new MenuFlyoutSeparator());
        Include(menu, "Export PNG…", () => Export("png"), "Ctrl+S");
        Include(menu, "Export JPG…", () => Export("jpg"));
        Include(menu, "Export ICO…", () => Export("ico"));
        if (pointer) menu.ShowAt(Tiles, position);
        else menu.ShowAt(Tiles.ContainerFromItem(item) as FrameworkElement ?? Tiles);
    }

    private static void Include(MenuFlyout menu, string text, Action action, string keys = "")
    {
        var entry = new MenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = keys };
        entry.Click += (_, _) => action();
        menu.Items.Add(entry);
    }

    private void ShowQuickActions()
    {
        var menu = new MenuFlyout();
        Include(menu, "Search library", Bar.FocusSearch, "Ctrl+K");
        Include(menu, "Windows symbols", () => ResetFilters(Scope.Symbols));
        Include(menu, "Open favorites", () => ResetFilters(Scope.Favorites));
        Include(menu, "Add resource folder…", ChooseFolder, "Ctrl+O");
        menu.Items.Add(new MenuFlyoutSeparator());
        Include(menu, "Export all results as JSON…", () => Export("json"), "Ctrl+Shift+S");
        Include(menu, "Rebuild index", Rebuild, "F5");
        Include(menu, "Settings", ChangeSettings, "Ctrl+,");
        menu.ShowAt(Bar.QuickAction);
    }

    private void Favorite()
    {
        if (Selected is not { } item) return;
        bool save = !favorites.Contains(item.Key);
        try { LocalData.SetFavorite(item.Key, save); }
        catch (Exception e) { Warn("Could not update favorites", e); return; }
        if (save) favorites.Add(item.Key);
        else favorites.Remove(item.Key);
        UpdateSelection();
        if (CurrentScope == Scope.Favorites) { UpdateSources(); Search(preserve: true); }
    }

    private void Copy(bool reference)
    {
        if (Selected is { } hit)
            Put(reference || !hit.Source.IsFont ? hit.Reference : hit.Mark.Character);
    }

    private void Put(string value)
    {
        try
        {
            var data = new DataPackage();
            data.SetText(value);
            Clipboard.SetContent(data);
            Clipboard.Flush();
            Status.Text = $"Copied   ·   {Selected?.Reference}";
        }
        catch (Exception e) { Warn("Clipboard unavailable", e); }
    }

    private async void Export(string extension)
    {
        if (exporting) return;
        if (search != null)
        {
            Status.Text = "Updating results. Export when the selection is ready.";
            return;
        }
        var item = Selected;
        var snapshot = results;
        bool json = extension == "json";
        if (!json && item == null) { Status.Text = "Select an icon to export."; return; }
        exporting = true;
        StatusLine();
        string? saved = null;
        try
        {
            var name = json ? "WinIcons-results" : item!.Mark.Name;
            var safe = string.Concat(name.Take(80).Where(c => !Path.GetInvalidFileNameChars().Contains(c)));
            var picker = new FileSavePicker(AppWindow.Id)
            {
                SuggestedFileName = json ? safe : "Icon-" + safe,
                DefaultFileExtension = "." + extension
            };
            picker.FileTypeChoices.Add(extension.ToUpperInvariant(), new List<string> { "." + extension });
            var file = await picker.PickSaveFileAsync();
            if (file == null || lifetime.IsCancellationRequested) return;
            if (!Path.GetExtension(file.Path).Equals("." + extension, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Use the .{extension} extension.");
            if (item != null && string.Equals(file.Path, item.Source.Location, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose a different file to preserve the original.");
            int size = preferences.Size;
            bool white = preferences.WhiteInk;
            await Task.Run(() => Exporter.Save(file.Path, extension, item, snapshot, size, white, lifetime.Token));
            saved = file.Path;
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!lifetime.IsCancellationRequested) Warn("Export failed", e); }
        finally
        {
            exporting = false;
            if (!lifetime.IsCancellationRequested)
            {
                StatusLine();
                if (saved != null) Status.Text = "Saved   ·   " + saved;
            }
        }
    }

    private async void ChooseFolder()
    {
        try
        {
            var result = await new FolderPicker(AppWindow.Id).PickSingleFolderAsync();
            if (result == null || lifetime.IsCancellationRequested) return;
            if (preferences.Folders.Contains(result.Path, StringComparer.OrdinalIgnoreCase)) return;
            SetFolders([.. preferences.Folders, result.Path]);
        }
        catch (Exception e) { Warn("Could not add folder", e); }
    }

    private void SetFolders(string[] paths)
    {
        try { LocalData.SaveFolders(paths); }
        catch (Exception e) { Warn("Could not save folders", e); return; }
        preferences.Folders = paths;
        if (settings != null) settings.Folders.ItemsSource = paths;
        Status.Text = "Folder changes saved. Rebuild the index (F5) to apply them.";
    }

    private void RemoveFolder(object sender, RoutedEventArgs e)
    {
        if (settings?.Folders.SelectedItem is string path)
            SetFolders(preferences.Folders.Where(f => f != path).ToArray());
    }

    private void ChangeSidebar()
    {
        Sidebar.IsPaneOpen = !Sidebar.IsPaneOpen;
        if (Sidebar.DisplayMode == SplitViewDisplayMode.Inline)
        {
            preferences.Wide = Sidebar.IsPaneOpen;
            Persist();
        }
    }

    private void ChangeSettings()
    {
        try
        {
            EnsureSettings();
            SettingsView.IsPaneOpen = !SettingsView.IsPaneOpen;
        }
        catch (Exception e) { Warn("Could not open Settings", e); }
    }

    private void ApplyLaunchTask()
    {
        switch (Environment.GetCommandLineArgs().ElementAtOrDefault(1))
        {
            case "--favorites": ResetFilters(Scope.Favorites); break;
            case "--essential-ui": ResetFilters(Scope.Curated, CuratedFilter.EssentialUI); break;
            case "--segoe":
                ResetFilters(Scope.Fonts);
                Bar.Search.Text = libraryQuery = "Segoe";
                break;
            case "--curated": ResetFilters(Scope.Curated); break;
            case "--classic": ResetFilters(Scope.Curated, CuratedFilter.Classic); break;
            case "--search": DispatcherQueue.TryEnqueue(Bar.FocusSearch); break;
        }
    }

    private void ResetFilters(Scope scope = Scope.All, CuratedFilter choice = CuratedFilter.All)
    {
        sourceId = null;
        libraryQuery = "";
        Bar.Search.Text = "";
        SourceFilter.Text = "";
        CuratedChoice.SelectedIndex = (int)choice;
        Scopes.SelectedIndex = (int)scope;
        UpdateSources();
        Search();
    }

    private void MovePage(int delta)
    {
        if (delta < 0 ? Previous.IsEnabled : Next.IsEnabled) { page += delta; ShowPage(); }
    }

    private void Rebuild() => StartIndex(true);

    private void Inspect(object sender, DoubleTappedRoutedEventArgs e) => Details.IsPaneOpen = true;
    private void QuickActions(object sender, RoutedEventArgs e) => ShowQuickActions();
    private void CopyCode(object sender, RoutedEventArgs e) { if (Selected != null) Put(Selected.Mark.Code); }
    private void CopyValue(object sender, RoutedEventArgs e) => Copy(false);
    private void CopyReference(object sender, RoutedEventArgs e) => Copy(true);
    private void ToggleFavorite(object sender, RoutedEventArgs e) => Favorite();
    private void FocusSearch(object sender, RoutedEventArgs e) => Bar.FocusSearch();
    private void ToggleSidebar(object sender, RoutedEventArgs e) => ChangeSidebar();
    private void ToggleDetails(object sender, RoutedEventArgs e) => Details.IsPaneOpen = !Details.IsPaneOpen;
    private void Settings(object sender, RoutedEventArgs e) => ChangeSettings();
    private void AddFolder(object sender, RoutedEventArgs e) => ChooseFolder();
    private void ExitApp(object sender, RoutedEventArgs e) => Close();
    private void Refresh(object sender, RoutedEventArgs e) => Rebuild();
    private void Reset(object sender, RoutedEventArgs e) => ResetFilters();
    private void BackPage(object sender, RoutedEventArgs e) => MovePage(-1);
    private void ForwardPage(object sender, RoutedEventArgs e) => MovePage(1);
    private void Save(object sender, RoutedEventArgs e) => Export((string)((FrameworkElement)sender).Tag);
}
