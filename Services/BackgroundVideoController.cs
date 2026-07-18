using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CodexUsageWidget.Services;

public sealed class BackgroundVideoController : IDisposable
{
    private readonly Window _owner;
    private readonly Border _videoSurface;
    private readonly BackgroundVideoService _videoService = new();
    private readonly MediaPlayer _player = new();
    private readonly VideoDrawing _videoDrawing = new();
    private readonly DrawingBrush _videoBrush;
    private bool _hasVideo;
    private bool _privacyHidden;
    private bool _disposed;

    public BackgroundVideoController(Window owner, Border videoSurface)
    {
        _owner = owner;
        _videoSurface = videoSurface;
        _videoBrush = new DrawingBrush(_videoDrawing)
        {
            Stretch = Stretch.Uniform,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center,
        };

        _videoSurface.Background = _videoBrush;
        _videoDrawing.Player = _player;
        _player.IsMuted = true;
        _player.MediaOpened += Player_MediaOpened;
        _player.MediaEnded += Player_MediaEnded;
        _player.MediaFailed += Player_MediaFailed;
        _owner.IsVisibleChanged += Owner_IsVisibleChanged;
        _owner.StateChanged += Owner_StateChanged;
    }

    public event EventHandler<Exception>? PlaybackFailed;

    public string ImportAndShow(string sourcePath)
    {
        var importedPath = _videoService.ImportOriginal(sourcePath);
        ShowExisting(importedPath);
        return importedPath;
    }

    public void ShowExisting(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("已保存的背景视频不存在。", path);

        _hasVideo = true;
        _videoSurface.Visibility = Visibility.Visible;
        _player.Open(new Uri(path, UriKind.Absolute));
    }

    public void Hide()
    {
        _hasVideo = false;
        _player.Close();
        _videoSurface.Visibility = Visibility.Collapsed;
    }

    public void SetPrivacyHidden(bool hidden)
    {
        _privacyHidden = hidden;
        UpdatePlaybackState();
    }

    private void Player_MediaOpened(object? sender, EventArgs e)
    {
        if (!_hasVideo) return;

        var width = Math.Max(1, _player.NaturalVideoWidth);
        var height = Math.Max(1, _player.NaturalVideoHeight);
        _videoDrawing.Rect = new Rect(0, 0, width, height);
        if (ShouldPlay()) _player.Play();
    }

    private void Player_MediaEnded(object? sender, EventArgs e)
    {
        if (!_hasVideo) return;
        _player.Position = TimeSpan.Zero;
        if (ShouldPlay()) _player.Play();
    }

    private void Player_MediaFailed(object? sender, ExceptionEventArgs e)
    {
        if (!_hasVideo) return;
        Hide();
        PlaybackFailed?.Invoke(this, e.ErrorException);
    }

    private void Owner_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        => UpdatePlaybackState();

    private void Owner_StateChanged(object? sender, EventArgs e)
        => UpdatePlaybackState();

    private bool ShouldPlay()
        => !_privacyHidden && _owner.IsVisible && _owner.WindowState != WindowState.Minimized;

    private void UpdatePlaybackState()
    {
        if (!_hasVideo) return;
        if (ShouldPlay()) _player.Play();
        else _player.Pause();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _owner.IsVisibleChanged -= Owner_IsVisibleChanged;
        _owner.StateChanged -= Owner_StateChanged;
        _player.MediaOpened -= Player_MediaOpened;
        _player.MediaEnded -= Player_MediaEnded;
        _player.MediaFailed -= Player_MediaFailed;
        _player.Close();
        _videoDrawing.Player = null;
    }
}
