using System;
#if FLUENTX_WINUI
using Microsoft.UI.Xaml;
using LogoPopup = Microsoft.UI.Xaml.Controls.MenuFlyout;
namespace FluentX.TitleBar.WinUI;
#else
using System.Windows;
using LogoPopup = System.Windows.Controls.ContextMenu;
namespace FluentX.TitleBar.Desktop;
#endif

public enum LogoBehavior { None, Menu, Action }

public sealed partial class CommandBar
{
    public static readonly DependencyProperty LogoProperty =
        DependencyProperty.Register(nameof(Logo), typeof(UIElement), typeof(CommandBar),
            new PropertyMetadata(null, (sender, _) => ((CommandBar)sender).UpdateLogo()));

    public UIElement? Logo
    {
        get => (UIElement?)GetValue(LogoProperty);
        set => SetValue(LogoProperty, value);
    }

    public static readonly DependencyProperty LogoLeftClickProperty = RegisterBehavior(nameof(LogoLeftClick));
    public static readonly DependencyProperty LogoRightClickProperty = RegisterBehavior(nameof(LogoRightClick));

    private static DependencyProperty RegisterBehavior(string name) =>
        DependencyProperty.Register(name, typeof(LogoBehavior), typeof(CommandBar),
            new PropertyMetadata(LogoBehavior.None, (sender, _) => ((CommandBar)sender).UpdateLogo()));

    public LogoBehavior LogoLeftClick
    {
        get => (LogoBehavior)GetValue(LogoLeftClickProperty);
        set => SetValue(LogoLeftClickProperty, value);
    }

    public LogoBehavior LogoRightClick
    {
        get => (LogoBehavior)GetValue(LogoRightClickProperty);
        set => SetValue(LogoRightClickProperty, value);
    }

    public LogoPopup? LogoMenu { get; set; }
    public event EventHandler? LogoInvoked;
    public event EventHandler? LogoRightInvoked;

    private void InitializeLogo()
    {
#if FLUENTX_WINUI
        LogoButton.ContextRequested += (_, args) =>
        {
            args.Handled = InvokeLogo(LogoRightClick, LogoRightInvoked);
        };
#else
        LogoButton.PreviewMouseRightButtonUp += (_, args) =>
        {
            args.Handled = InvokeLogo(LogoRightClick, LogoRightInvoked);
        };
        LogoButton.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == System.Windows.Input.Key.Apps ||
                (args.Key == System.Windows.Input.Key.F10 &&
                 System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Shift))
                args.Handled = InvokeLogo(LogoRightClick, LogoRightInvoked);
        };
#endif
    }

    private void UpdateLogo()
    {
        LogoHost.Content = Logo;
        LogoArea.Visibility = Logo is null ? Visibility.Collapsed : Visibility.Visible;
        bool interactive = LogoLeftClick != LogoBehavior.None || LogoRightClick != LogoBehavior.None;
        LogoButton.Visibility = interactive ? Visibility.Visible : Visibility.Collapsed;
        LogoArea.MinHeight = metrics.Control;
        LogoChevron.Visibility = LogoLeftClick == LogoBehavior.Menu ? Visibility.Visible : Visibility.Collapsed;
        bool menu = LogoLeftClick == LogoBehavior.Menu || LogoRightClick == LogoBehavior.Menu;
#if FLUENTX_WINUI
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(LogoButton, menu ? "Application menu" : "Application logo");
#else
        System.Windows.Automation.AutomationProperties.SetName(LogoButton, menu ? "Application menu" : "Application logo");
#endif
    }

    private void OnLogoClick(object sender, RoutedEventArgs args) => InvokeLogo(LogoLeftClick, LogoInvoked);

    private bool InvokeLogo(LogoBehavior behavior, EventHandler? action)
    {
        if (behavior == LogoBehavior.Action)
        {
            action?.Invoke(this, EventArgs.Empty);
            return true;
        }
        if (behavior != LogoBehavior.Menu || LogoMenu is not { } menu) return false;
#if FLUENTX_WINUI
        menu.ShowAt(LogoButton, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions
        {
            Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedLeft
        });
#else
        menu.PlacementTarget = LogoButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
#endif
        return true;
    }
}
