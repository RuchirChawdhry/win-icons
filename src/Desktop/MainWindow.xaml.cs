using Microsoft.UI.Xaml;
using WinIcons.Core;

namespace WinIcons;

public sealed partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void Greet(object sender, RoutedEventArgs args) =>
        Message.Text = Greeting.For(NameInput.Text);
}
