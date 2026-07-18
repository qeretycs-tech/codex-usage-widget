using System.Windows;
using System.Windows.Controls;
using CodexUsageWidget.Animations;
using CodexUsageWidget.Models;

namespace CodexUsageWidget.Views;

public partial class EdgeTabWindow : Window
{
    private readonly EdgeTabAnimator _animator;

    public EdgeTabWindow()
    {
        InitializeComponent();
        _animator = new EdgeTabAnimator(TabSurface, HoverScale, HoverTranslation, TabShadow);
    }

    public event EventHandler? RevealRequested;
    public event EventHandler? HoverStarted;
    public event EventHandler? HoverEnded;

    public void Configure(ScreenEdge edge, bool topmost)
    {
        Topmost = topmost;
        _animator.SetEdge(edge);

        var vertical = edge is ScreenEdge.Left or ScreenEdge.Right;
        Width = vertical ? 56 : 82;
        Height = vertical ? 82 : 56;
        ContentStack.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        ArrowText.Margin = vertical ? new Thickness(0, -1, 0, 0) : new Thickness(5, 0, 0, 0);

        (TabSurface.CornerRadius, ArrowText.Text) = edge switch
        {
            ScreenEdge.Left => (new CornerRadius(0, 18, 18, 0), "›"),
            ScreenEdge.Right => (new CornerRadius(18, 0, 0, 18), "‹"),
            ScreenEdge.Top => (new CornerRadius(0, 0, 18, 18), "⌄"),
            ScreenEdge.Bottom => (new CornerRadius(18, 18, 0, 0), "⌃"),
            _ => (new CornerRadius(18), "›"),
        };
    }

    public void SetTopmost(bool topmost) => Topmost = topmost;

    private void Window_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _animator.SetHighlighted(true);
        HoverStarted?.Invoke(this, EventArgs.Empty);
    }

    private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _animator.SetHighlighted(false);
        HoverEnded?.Invoke(this, EventArgs.Empty);
    }

    private void RevealButton_Click(object sender, RoutedEventArgs e)
        => RevealRequested?.Invoke(this, EventArgs.Empty);
}
