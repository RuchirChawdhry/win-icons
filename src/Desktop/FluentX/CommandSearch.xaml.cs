using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SearchControl = Microsoft.UI.Xaml.Controls.AutoSuggestBox;

namespace FluentX.TitleBar.WinUI;

public sealed partial class CommandSearch : UserControl
{
    private readonly TitleBarMetrics metrics = new();
    private bool isCompact;

    public CommandSearch()
    {
        InitializeComponent();
        SearchBox.Height = Compact.Width = Compact.Height = metrics.Control;
        Compact.Click += (_, _) => FocusSearch(HostWidth);
    }

    internal double? HostWidth { get; set; }
    public SearchControl Search => SearchBox;

    internal void Dismiss() { activePopup?.Hide(); }

    internal void SetCompact(bool compact)
    {
        isCompact = compact;
        if (activePopup != null) return;
        Compact.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        SearchBox.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        SearchBox.Width = double.NaN;
    }

    private Flyout? activePopup;

    public void FocusSearch() => FocusSearch(null);

    internal void FocusSearch(double? availableWidth)
    {
        if (Compact.Visibility != Visibility.Visible || activePopup != null)
        {
            SearchBox.Focus(FocusState.Programmatic);
            return;
        }

        SearchHost.Children.Remove(SearchBox);
        SearchBox.Width = metrics.PopupWidth(availableWidth ?? ActualWidth);
        SearchBox.Visibility = Visibility.Visible;
        var flyout = activePopup = new Flyout { Content = SearchBox };
        flyout.Closed += (_, _) =>
        {
            flyout.Content = null;
            RestoreSearch();
        };
        flyout.ShowAt(Compact);
    }

    private void RestoreSearch()
    {
        activePopup = null;
        SearchHost.Children.Add(SearchBox);
        SetCompact(isCompact);
    }
}
