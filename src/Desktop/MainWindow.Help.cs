using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace WinIcons;

public sealed partial class MainWindow
{
    private async void OpenWiki(object sender, RoutedEventArgs args)
    {
        var wiki = new Uri("https://github.com/RuchirChawdhry/win-icons/wiki");
        try
        {
            if (!await Launcher.LaunchUriAsync(wiki))
                Warn("Could not open the wiki", new InvalidOperationException(wiki.AbsoluteUri));
        }
        catch (Exception e) { Warn("Could not open the wiki", e); }
    }

    private async void ShowAbout(object sender, RoutedEventArgs args)
    {
        var version = typeof(App).Assembly.GetName().Version;
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme,
            ContentTemplate = (DataTemplate)Root.Resources["AboutContent"],
            Content = $"Version {version?.ToString(3)}",
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(dialog, "AboutDialog");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(dialog, "About Win Icons");
        try { await dialog.ShowAsync(); }
        catch (Exception e) when (lifetime.IsCancellationRequested) { System.Diagnostics.Debug.WriteLine(e); }
    }
}
