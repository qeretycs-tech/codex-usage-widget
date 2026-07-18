using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace CodexUsageWidget.Services;

public sealed class BackgroundMediaController : IDisposable
{
    private const string ImageKind = "image";
    private const string VideoKind = "video";

    private readonly Window _owner;
    private readonly FrameworkElement _backgroundLayer;
    private readonly BackgroundImageController _imageController;
    private readonly BackgroundVideoController _videoController;
    private readonly WidgetSettings _settings;
    private bool _hasBackground;
    private bool _privacyHidden;
    private bool _disposed;

    public BackgroundMediaController(
        Window owner,
        FrameworkElement backgroundLayer,
        BackgroundImageController imageController,
        BackgroundVideoController videoController,
        WidgetSettings settings)
    {
        _owner = owner;
        _backgroundLayer = backgroundLayer;
        _imageController = imageController;
        _videoController = videoController;
        _settings = settings;
        _videoController.PlaybackFailed += VideoController_PlaybackFailed;
    }

    public void ApplySavedBackground()
    {
        var path = _settings.BackgroundMediaPath ?? _settings.BackgroundImagePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            HideAll();
            return;
        }

        var kind = _settings.BackgroundMediaKind;
        if (string.IsNullOrWhiteSpace(kind))
            kind = BackgroundVideoService.IsSupportedPath(path) ? VideoKind : ImageKind;

        try
        {
            if (kind.Equals(VideoKind, StringComparison.OrdinalIgnoreCase))
                ShowVideo(path);
            else
                ShowImage(path);
        }
        catch
        {
            HideAll();
        }
    }

    public void ChooseBackground()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择图片或视频作为悬浮窗背景",
            Filter = "图片或视频|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mpg;*.mpeg|图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|视频|*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mpg;*.mpeg",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (dialog.ShowDialog(_owner) != true) return;

        try
        {
            if (BackgroundVideoService.IsSupportedPath(dialog.FileName))
            {
                var importedPath = _videoController.ImportAndShow(dialog.FileName);
                _imageController.Hide();
                SaveSelection(importedPath, VideoKind);
            }
            else
            {
                var importedPath = _imageController.ImportAndShow(dialog.FileName);
                _videoController.Hide();
                SaveSelection(importedPath, ImageKind);
            }

            _hasBackground = true;
            UpdateLayerVisibility();
        }
        catch (Exception exception)
        {
            ShowImportError(exception);
        }
    }

    public void DeactivateCustomMedia() => HideAll();

    public void SetPrivacyHidden(bool hidden)
    {
        _privacyHidden = hidden;
        _videoController.SetPrivacyHidden(hidden);
        UpdateLayerVisibility();
    }

    private void ShowImage(string path)
    {
        _videoController.Hide();
        _imageController.ShowExisting(path);
        _hasBackground = true;
        UpdateLayerVisibility();
    }

    private void ShowVideo(string path)
    {
        _imageController.Hide();
        _videoController.ShowExisting(path);
        _hasBackground = true;
        UpdateLayerVisibility();
    }

    private void HideAll()
    {
        _imageController.Hide();
        _videoController.Hide();
        _hasBackground = false;
        _backgroundLayer.Visibility = Visibility.Collapsed;
    }

    private void UpdateLayerVisibility()
        => _backgroundLayer.Visibility = _hasBackground && !_privacyHidden
            ? Visibility.Visible
            : Visibility.Collapsed;

    private void SaveSelection(string path, string kind)
    {
        _settings.BackgroundMediaPath = path;
        _settings.BackgroundMediaKind = kind;
        _settings.BackgroundImagePath = kind == ImageKind ? path : null;
        _settings.Save();
    }

    private void VideoController_PlaybackFailed(object? sender, Exception exception)
    {
        _settings.BackgroundMediaPath = null;
        _settings.BackgroundMediaKind = null;
        _settings.Save();
        _hasBackground = false;
        UpdateLayerVisibility();
        ShowImportError(exception);
    }

    private void ShowImportError(Exception exception)
    {
        MessageBox.Show(
            _owner,
            $"无法使用这个背景媒体：\n{exception.GetBaseException().Message}\n\n视频格式还需要 Windows 已安装对应解码器。",
            "背景媒体导入失败",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _videoController.PlaybackFailed -= VideoController_PlaybackFailed;
        _videoController.Dispose();
    }
}
