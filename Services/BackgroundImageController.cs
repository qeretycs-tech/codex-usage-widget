using System.Windows;
using System.Windows.Media;

namespace CodexUsageWidget.Services;

public sealed class BackgroundImageController
{
    private readonly FrameworkElement _imageSurface;
    private readonly ImageBrush _imageBrush;
    private readonly BackgroundImageService _imageService = new();

    public BackgroundImageController(FrameworkElement imageSurface, ImageBrush imageBrush)
    {
        _imageSurface = imageSurface;
        _imageBrush = imageBrush;
    }

    public string ImportAndShow(string sourcePath)
    {
        var importedPath = _imageService.ImportOriginal(sourcePath);
        ShowExisting(importedPath);
        return importedPath;
    }

    public void ShowExisting(string path)
    {
        _imageBrush.ImageSource = _imageService.LoadAtNativeResolution(path);
        _imageSurface.Visibility = Visibility.Visible;
    }

    public void Hide()
    {
        _imageSurface.Visibility = Visibility.Collapsed;
        _imageBrush.ImageSource = null;
    }
}
