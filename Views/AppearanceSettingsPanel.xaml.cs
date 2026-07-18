using System.Windows;
using System.Windows.Controls;

namespace CodexUsageWidget.Views;

public partial class AppearanceSettingsPanel : UserControl
{
    public AppearanceSettingsPanel()
    {
        InitializeComponent();
    }

    public event EventHandler? CloseRequested;
    public event EventHandler? ResetRequested;
    public event EventHandler? CodexPathRequested;

    public UIElement DragSurface => DragHandle;

    private void CloseButton_Click(object sender, RoutedEventArgs e)
        => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void ResetButton_Click(object sender, RoutedEventArgs e)
        => ResetRequested?.Invoke(this, EventArgs.Empty);

    private void CodexPathButton_Click(object sender, RoutedEventArgs e)
        => CodexPathRequested?.Invoke(this, EventArgs.Empty);
}
