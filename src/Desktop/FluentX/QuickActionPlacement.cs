#if FLUENTX_WINUI
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace FluentX.TitleBar.WinUI;
#else
using System.Windows;
using System.Windows.Controls;
namespace FluentX.TitleBar.Desktop;
#endif

public sealed partial class QuickActionButton : Button
{
    public QuickActionButton()
    {
        var metrics = new TitleBarMetrics();
        Width = Height = metrics.Control;
        Padding = new Thickness(0);
        VerticalAlignment = VerticalAlignment.Center;
        Content = new TextBlock
        {
            FontSize = metrics.Icon,
            Text = "\uE945",
#if FLUENTX_WINUI
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe Fluent Icons")
#else
            FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons")
#endif
        };
#if FLUENTX_WINUI
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, "Quick action");
        ToolTipService.SetToolTip(this, "Quick action");
#else
        System.Windows.Automation.AutomationProperties.SetName(this, "Quick action");
        ToolTip = "Quick action";
        SetResourceReference(StyleProperty, typeof(Button));
#endif
    }
}

public enum QuickActionPlacement
{
    BeforeMinimize,
    LeftOfSearch,
    RightOfSearch,
    Hidden
}

public sealed partial class CommandBar
{
    public static readonly DependencyProperty QuickActionPlacementProperty =
        DependencyProperty.Register(nameof(QuickActionPlacement), typeof(QuickActionPlacement), typeof(CommandBar),
            new PropertyMetadata(QuickActionPlacement.BeforeMinimize,
                (sender, _) => ((CommandBar)sender).PlaceQuickAction()));

    public QuickActionPlacement QuickActionPlacement
    {
        get => (QuickActionPlacement)GetValue(QuickActionPlacementProperty);
        set => SetValue(QuickActionPlacementProperty, value);
    }

    public static readonly DependencyProperty IsCommandBarVisibleProperty = RegisterVisibility(nameof(IsCommandBarVisible));
    public static readonly DependencyProperty IsQuickActionVisibleProperty = RegisterVisibility(nameof(IsQuickActionVisible));

    private static DependencyProperty RegisterVisibility(string name) =>
        DependencyProperty.Register(name, typeof(bool), typeof(CommandBar),
            new PropertyMetadata(true, (sender, _) => ((CommandBar)sender).UpdateComponents()));

    public bool IsCommandBarVisible
    {
        get => (bool)GetValue(IsCommandBarVisibleProperty);
        set => SetValue(IsCommandBarVisibleProperty, value);
    }

    public bool IsQuickActionVisible
    {
        get => (bool)GetValue(IsQuickActionVisibleProperty);
        set => SetValue(IsQuickActionVisibleProperty, value);
    }

    private QuickActionPlacement EffectivePlacement =>
        !IsQuickActionVisible || QuickActionPlacement == QuickActionPlacement.Hidden
            ? QuickActionPlacement.Hidden
            : IsCommandBarVisible ? QuickActionPlacement : QuickActionPlacement.BeforeMinimize;

    private void UpdateComponents()
    {
        if (!IsCommandBarVisible) CommandInput.Dismiss();
        CommandGroup.Visibility = IsCommandBarVisible ? Visibility.Visible : Visibility.Collapsed;
        PlaceQuickAction();
    }

    private void PlaceQuickAction()
    {
        var host = EffectivePlacement switch
        {
            QuickActionPlacement.LeftOfSearch => BeforeSearch,
            QuickActionPlacement.RightOfSearch => AfterSearch,
            QuickActionPlacement.Hidden => HiddenActionHost,
            _ => TrailingHost
        };
        if (ActionButton.Parent is Grid previous && previous != host)
        {
            previous.Children.Remove(ActionButton);
            host.Children.Add(ActionButton);
        }
        ActionButton.Margin = host == BeforeSearch ? new Thickness(0, 0, metrics.Gap, 0)
            : new Thickness(metrics.Gap, 0, host == TrailingHost ? metrics.Outer : 0, 0);

        ArrangeSearch();
    }
}
