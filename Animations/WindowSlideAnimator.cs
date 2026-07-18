using System.Windows;
using System.Windows.Media.Animation;

namespace CodexUsageWidget.Animations;

public sealed class WindowSlideAnimator
{
    public Task SlideToAsync(Window window, Point destination, TimeSpan duration)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var leftAnimation = new DoubleAnimation(window.Left, destination.X, duration) { EasingFunction = easing };
        var topAnimation = new DoubleAnimation(window.Top, destination.Y, duration) { EasingFunction = easing };

        topAnimation.Completed += (_, _) =>
        {
            window.BeginAnimation(Window.LeftProperty, null);
            window.BeginAnimation(Window.TopProperty, null);
            window.Left = destination.X;
            window.Top = destination.Y;
            completion.TrySetResult();
        };

        window.BeginAnimation(Window.LeftProperty, leftAnimation, HandoffBehavior.SnapshotAndReplace);
        window.BeginAnimation(Window.TopProperty, topAnimation, HandoffBehavior.SnapshotAndReplace);
        return completion.Task;
    }
}
