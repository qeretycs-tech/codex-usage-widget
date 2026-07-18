using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using CodexUsageWidget.Models;

namespace CodexUsageWidget.Animations;

public sealed class EdgeTabAnimator
{
    private readonly FrameworkElement _surface;
    private readonly ScaleTransform _scale;
    private readonly TranslateTransform _translation;
    private readonly DropShadowEffect _shadow;
    private ScreenEdge _edge;

    public EdgeTabAnimator(
        FrameworkElement surface,
        ScaleTransform scale,
        TranslateTransform translation,
        DropShadowEffect shadow)
    {
        _surface = surface;
        _scale = scale;
        _translation = translation;
        _shadow = shadow;
    }

    public void SetEdge(ScreenEdge edge) => _edge = edge;

    public void SetHighlighted(bool highlighted)
    {
        var duration = TimeSpan.FromMilliseconds(highlighted ? 145 : 120);
        var easing = new QuadraticEase
        {
            EasingMode = highlighted ? EasingMode.EaseOut : EasingMode.EaseIn,
        };
        var scale = highlighted ? 1.08 : 1.0;
        var offset = highlighted ? InwardOffset(_edge) : new Vector(0, 0);

        Animate(_scale, ScaleTransform.ScaleXProperty, scale, duration, easing);
        Animate(_scale, ScaleTransform.ScaleYProperty, scale, duration, easing);
        Animate(_translation, TranslateTransform.XProperty, offset.X, duration, easing);
        Animate(_translation, TranslateTransform.YProperty, offset.Y, duration, easing);
        Animate(_shadow, DropShadowEffect.BlurRadiusProperty, highlighted ? 25 : 16, duration, easing);
        Animate(_shadow, DropShadowEffect.OpacityProperty, highlighted ? 0.82 : 0.42, duration, easing);

        if (_surface is System.Windows.Controls.Border border && border.Background is SolidColorBrush brush)
        {
            if (brush.IsFrozen)
            {
                brush = brush.Clone();
                border.Background = brush;
            }
            var target = highlighted
                ? Color.FromRgb(43, 61, 70)
                : Color.FromRgb(29, 37, 48);
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(target, duration));
        }
    }

    private static Vector InwardOffset(ScreenEdge edge)
        => edge switch
        {
            ScreenEdge.Left => new Vector(5, 0),
            ScreenEdge.Right => new Vector(-5, 0),
            ScreenEdge.Top => new Vector(0, 5),
            ScreenEdge.Bottom => new Vector(0, -5),
            _ => new Vector(0, 0),
        };

    private static void Animate(
        Animatable target,
        DependencyProperty property,
        double value,
        TimeSpan duration,
        IEasingFunction easing)
        => target.BeginAnimation(
            property,
            new DoubleAnimation(value, duration) { EasingFunction = easing },
            HandoffBehavior.SnapshotAndReplace);
}
