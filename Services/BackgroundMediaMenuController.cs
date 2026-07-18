using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace CodexUsageWidget.Services;

public sealed class BackgroundMediaMenuController : IDisposable
{
    private readonly Button _anchorButton;
    private readonly DefaultBackgroundController _defaultBackground;
    private readonly Action _chooseMedia;
    private readonly Popup _popup;
    private readonly Button _defaultButton;
    private bool _disposed;

    public BackgroundMediaMenuController(
        Button anchorButton,
        DefaultBackgroundController defaultBackground,
        Action chooseMedia)
    {
        _anchorButton = anchorButton;
        _defaultBackground = defaultBackground;
        _chooseMedia = chooseMedia;

        _defaultButton = CreateMenuButton(DefaultButton_Click);
        var chooseButton = CreateMenuButton(ChooseButton_Click);
        chooseButton.Content = "选择图片或视频…";

        var menuContent = new StackPanel { Width = 205 };
        menuContent.Children.Add(_defaultButton);
        menuContent.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(12, 3, 12, 3),
            Background = new SolidColorBrush(Color.FromRgb(74, 88, 108)),
        });
        menuContent.Children.Add(chooseButton);

        _popup = new Popup
        {
            Placement = PlacementMode.Top,
            PlacementTarget = anchorButton,
            VerticalOffset = -7,
            AllowsTransparency = true,
            StaysOpen = false,
            PopupAnimation = PopupAnimation.Fade,
            Child = new Border
            {
                Padding = new Thickness(5),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(250, 27, 35, 47)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(74, 88, 108)),
                BorderThickness = new Thickness(1),
                Child = menuContent,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 4,
                    Opacity = 0.38,
                    Color = Colors.Black,
                },
            },
        };
        _popup.Opened += Popup_Opened;

        _anchorButton.Click += AnchorButton_Click;
        _anchorButton.PreviewMouseRightButtonUp += AnchorButton_PreviewMouseRightButtonUp;
    }

    private static Button CreateMenuButton(RoutedEventHandler handler)
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 9, 12, 9)));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 12d));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        var hoverTrigger = new Trigger
        {
            Property = UIElement.IsMouseOverProperty,
            Value = true,
        };
        hoverTrigger.Setters.Add(new Setter(
            Control.BackgroundProperty,
            new SolidColorBrush(Color.FromRgb(49, 63, 82))));
        style.Triggers.Add(hoverTrigger);

        var button = new Button { Style = style };
        button.Click += handler;
        return button;
    }

    private void AnchorButton_Click(object sender, RoutedEventArgs e) => Show();

    private void AnchorButton_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Show();
    }

    private void Show()
    {
        _popup.PlacementTarget = _anchorButton;
        _popup.IsOpen = true;
    }

    private void Popup_Opened(object? sender, EventArgs e)
    {
        _defaultButton.Content = _defaultBackground.IsActive
            ? "✓  默认背景（当前）"
            : "默认背景";
    }

    private void DefaultButton_Click(object sender, RoutedEventArgs e)
    {
        _popup.IsOpen = false;
        _defaultBackground.Activate();
    }

    private void ChooseButton_Click(object sender, RoutedEventArgs e)
    {
        _popup.IsOpen = false;
        _chooseMedia();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _anchorButton.Click -= AnchorButton_Click;
        _anchorButton.PreviewMouseRightButtonUp -= AnchorButton_PreviewMouseRightButtonUp;
        _popup.Opened -= Popup_Opened;
        _popup.IsOpen = false;
    }
}
