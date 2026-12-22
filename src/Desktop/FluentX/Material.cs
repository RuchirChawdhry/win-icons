#if FLUENTX_WINUI
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Color = Windows.UI.Color;
namespace FluentX.TitleBar.WinUI;
#else
using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;
namespace FluentX.TitleBar.Desktop;
#endif

public enum TitleBarMaterial { Standard, Aero }

public sealed partial class CommandBar
{
    public static readonly DependencyProperty MaterialProperty =
        DependencyProperty.Register(nameof(Material), typeof(TitleBarMaterial), typeof(CommandBar),
            new PropertyMetadata(TitleBarMaterial.Standard, (sender, _) => ((CommandBar)sender).UpdateMaterial()));

    public TitleBarMaterial Material
    {
        get => (TitleBarMaterial)GetValue(MaterialProperty);
        set => SetValue(MaterialProperty, value);
    }

    private void InitializeMaterial()
    {
        Glass.SizeChanged += (_, _) => UpdateGlassGeometry();
#if FLUENTX_WINUI
        ActualThemeChanged += (_, _) => UpdateMaterial();
#else
        Loaded += (_, _) =>
        {
            ApplicationThemeManager.Changed += OnThemeChanged;
            UpdateMaterial();
        };
        Unloaded += (_, _) => ApplicationThemeManager.Changed -= OnThemeChanged;
#endif
    }

#if !FLUENTX_WINUI
    private void OnThemeChanged(ApplicationTheme theme, Color accent) => UpdateMaterial();
#endif

    private void UpdateMaterial()
    {
        if (Material != TitleBarMaterial.Aero)
        {
            Glass.Visibility = Visibility.Collapsed;
            return;
        }
#if FLUENTX_WINUI
        bool dark = ActualTheme == ElementTheme.Dark;
#else
        bool dark = ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;
#endif
        Glass.Background = Gradient(
            (0, dark ? 0xAF385675 : 0xAAC8E2F5),
            (0.09, dark ? 0x98203B58 : 0x80A2CEEE),
            (0.72, dark ? 0xAC0E253F : 0x669CCFF1),
            (1, dark ? 0x99446C88 : 0x99DEFAFF));
        CaptionGlass.Background = Gradient(
            (0, 0x95FFFFFF), (0.48, 0x34FFFFFF), (0.5, 0x46002346), (1, 0x553FA8F0));
        CloseGlass.Background = Gradient(
            (0, 0xFFFDAE93), (0.45, 0xFFDE654D), (0.49, 0xFFAF2517), (1, 0xFFE76737));
        Glass.Visibility = Visibility.Visible;
        UpdateGlassGeometry();
    }

    private static LinearGradientBrush Gradient(params (double Offset, uint Argb)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
        foreach (var (offset, argb) in stops)
            brush.GradientStops.Add(new GradientStop
            {
                Offset = offset,
                Color = Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb)
            });
        return brush;
    }

    private void UpdateGlassGeometry()
    {
        if (Material != TitleBarMaterial.Aero || Glass.ActualWidth <= 0) return;
        // Absolute coordinates keep the angle of the light streaks stable on resize.
        var shine = Gradient(
            (0, 0x08FFFFFF), (0.12, 0x12FFFFFF), (0.121, 0x50FFFFFF),
            (0.18, 0x1AFFFFFF), (0.181, 0x04FFFFFF), (0.201, 0x04FFFFFF),
            (0.202, 0x34FFFFFF), (0.219, 0x16FFFFFF), (0.22, 0x00FFFFFF),
            (0.63, 0x00FFFFFF), (0.631, 0x28FFFFFF), (0.745, 0x57FFFFFF),
            (0.746, 0x00FFFFFF), (0.759, 0x00FFFFFF), (0.76, 0x38FFFFFF),
            (0.797, 0x1AFFFFFF), (0.798, 0x00FFFFFF), (1, 0x09FFFFFF));
        shine.MappingMode = BrushMappingMode.Absolute;
        shine.EndPoint = new(Glass.ActualWidth * 0.64, Glass.ActualWidth * 0.48);
        Reflections.Background = shine;
#if FLUENTX_WINUI
        if (caption is null || XamlRoot is null) return;
        double width = caption.RightInset / XamlRoot.RasterizationScale;
        double height = caption.Height / XamlRoot.RasterizationScale;
        double close = width / 3;
#else
        var buttons = new System.Collections.Generic.List<System.Windows.Controls.Button>();
        void Collect(DependencyObject node)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is System.Windows.Controls.Button b && b.IsVisible &&
                    (b.Name.Contains("Minimize") || b.Name.Contains("Maximize") ||
                     b.Name.Contains("Restore") || b.Name.Contains("Close")))
                    buttons.Add(b);
                else if (child != LeadingGroup && child != CommandGroup && child != TrailingHost)
                    Collect(child);
            }
        }
        Collect(Chrome);
        var closeButton = buttons.Find(b => b.Name.Contains("Close"));
        if (closeButton == null) return;
        double width = 0;
        foreach (var button in buttons) width += button.ActualWidth;
        double height = closeButton.ActualHeight;
        double close = closeButton.ActualWidth;
#endif
        CaptionGlass.Width = width;
        CaptionGlass.Height = height;
        CloseGlass.Width = System.Math.Max(0, close - 1);
        CaptionDivider.Margin = new Thickness((width - close) / 2, 0, 0, 0);
    }
}
