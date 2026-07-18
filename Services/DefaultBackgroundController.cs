using System.Windows;

namespace CodexUsageWidget.Services;

public sealed class DefaultBackgroundController
{
    private readonly Window _owner;
    private readonly BackgroundMediaController _mediaController;
    private readonly WidgetSettings _settings;
    private readonly BackgroundMediaStorage _storage = new();

    public DefaultBackgroundController(
        Window owner,
        BackgroundMediaController mediaController,
        WidgetSettings settings)
    {
        _owner = owner;
        _mediaController = mediaController;
        _settings = settings;
    }

    public bool IsActive => string.IsNullOrWhiteSpace(
        _settings.BackgroundMediaPath ?? _settings.BackgroundImagePath);

    public void Activate()
    {
        var selectedPath = _settings.BackgroundMediaPath ?? _settings.BackgroundImagePath;
        var deleteManagedCopy = false;

        if (_storage.IsManagedCopy(selectedPath))
        {
            var result = MessageBox.Show(
                _owner,
                "是否同时删除应用保存的媒体副本？\n\n“是”：恢复默认背景并删除应用副本\n“否”：恢复默认背景但保留应用副本\n“取消”：不作更改\n\n你的原始图片或视频永远不会被删除。",
                "恢复默认背景",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);
            if (result == MessageBoxResult.Cancel) return;
            deleteManagedCopy = result == MessageBoxResult.Yes;
        }

        _mediaController.DeactivateCustomMedia();
        _settings.BackgroundMediaPath = null;
        _settings.BackgroundMediaKind = null;
        _settings.BackgroundImagePath = null;
        _settings.Save();

        if (deleteManagedCopy && !_storage.TryDeleteManagedCopy(selectedPath, out var error))
        {
            MessageBox.Show(
                _owner,
                $"默认背景已经恢复，但应用副本删除失败：\n{error}",
                "无法删除媒体副本",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
