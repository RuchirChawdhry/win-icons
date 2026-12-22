using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("FluentX.TitleBar.Wpf.Tests")]
[assembly: InternalsVisibleTo("FluentX.TitleBar.WinUI.Tests")]

namespace FluentX.TitleBar;

internal static class CommandLayout
{
    public static double Width(double window, double left, double right,
        double clearance = 12, double maximum = 440) =>
        Math.Clamp(window - 2 * (Math.Max(left, right) + clearance), 0, maximum);
}

// Resolve app-level XAML overrides when a control is constructed.
internal sealed class TitleBarMetrics
{
    private static double Read(string key, double fallback, bool allowZero = false)
    {
#if FLUENTX_WINUI
        var resources = Microsoft.UI.Xaml.Application.Current?.Resources;
        object? value = resources?.ContainsKey(key) == true ? resources[key] : null;
#else
        object? value = System.Windows.Application.Current?.TryFindResource(key);
#endif
        return value is double d && double.IsFinite(d) && (d > 0 || (allowZero && d == 0)) ? d : fallback;
    }

    public double Height { get; } = Read("FluentXTitleBarHeight", 56);
    public double Control { get; } = Read("FluentXTitleBarControlHeight", 36);
    public double Icon { get; } = Read("FluentXTitleBarIconSize", 16);
    public double Outer { get; } = Read("FluentXTitleBarOuterPadding", 12, true);
    public double Gap { get; } = Read("FluentXTitleBarControlSpacing", 8, true);
    public double CompactGap { get; } = Read("FluentXTitleBarCompactSpacing", 4, true);
    public double Section { get; } = Read("FluentXTitleBarSectionSpacing", 16, true);
    public double Minimum { get; } = Read("FluentXCommandBarMinWidth", 160);
    public double Maximum { get; } = Read("FluentXCommandBarMaxWidth", 440);

    public double PopupWidth(double available) =>
        Math.Clamp(available - 2 * Section, Math.Min(Minimum, Maximum), Maximum);
}
