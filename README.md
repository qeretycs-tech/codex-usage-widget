# Codex Usage Widget

[English](README.en.md) · Windows 10/11 · .NET 8 · MIT

一个轻量的 Windows 桌面悬浮窗，用于查看 Codex 当前额度、重置时间和 Token 使用趋势。

开发者：[九应](https://github.com/qeretycs-tech)

![Codex Usage Widget 界面](docs/screenshot.png)

## 功能

- 展示主要和次要额度窗口的剩余百分比、已用百分比与重置时间。
- 展示可用额度重置次数（账号提供时）。
- 展示累计 Token、最近一天、近 7 天和最近 14 天趋势。
- 每日图表带数值坐标轴；鼠标悬停任意日期可查看当天 Token，今日柱会单独高亮并每分钟更新。
- 每分钟自动刷新，也可手动刷新。
- 支持拖动窗口四边和四角调整大小、最大化/还原，并记住上次窗口尺寸与位置。
- 内置深空、海洋、紫罗兰和暖金配色；背景不透明度可在 0–100% 间实时调节，背景模糊也提供实时预览，并支持系统毛玻璃效果。
- 支持选择本机 PNG、JPG、JPEG 或 BMP 图片作为 DIY 背景；图片仅缓存在本机。
- 自动查找 Microsoft Store / PATH 中的 `codex.exe`，也支持手动选择。
- 单文件、自包含发行版；普通用户无需另外安装 .NET。
- 全程在本机通过 Codex App Server 通信，不直接读取、保存或上传登录令牌。

## 使用条件

- Windows 10 或 Windows 11（x64 / ARM64）。
- 已安装较新的 Codex，并已使用 ChatGPT 账号登录。
- 能正常使用 Codex。API Key 登录不一定提供 ChatGPT 套餐额度数据。

## 下载与安装

1. 打开 GitHub Releases，下载与电脑架构匹配的压缩包：
   - 大多数 Windows 电脑选择 `CodexUsageWidget-win-x64.zip`。
   - Windows on ARM 设备选择 `CodexUsageWidget-win-arm64.zip`。
2. 解压到任意目录。
3. 便携使用：直接运行 `CodexUsageWidget.exe`。
4. 安装到当前用户：双击 `Install.cmd`，程序会复制到 `%LOCALAPPDATA%\Programs\CodexUsageWidget` 并创建快捷方式，不需要管理员权限。

> 未签名的个人开源软件可能触发 Windows SmartScreen 提示。你可以先核对 Release 中的 SHA-256，或按照下方步骤自行构建。

在启用了企业应用控制策略（WDAC / AppLocker）的电脑上，未签名 EXE 可能被组织策略直接阻止。这种情况下需要由管理员放行、使用可信证书签名，或由用户在本机从源码构建。

## 常见问题

### 提示找不到 Codex

先确认 Codex 已安装并能正常打开，然后点击悬浮窗里的“设置路径”，选择 Codex 安装目录中的 `codex.exe`。

### 提示需要登录

先在 Codex 中使用 ChatGPT 账号完成登录，再回到悬浮窗点击“刷新”。

### 只有额度，没有历史 Token

部分 Codex 版本或账号不会返回历史 Token 汇总。应用会继续显示额度，不会因此整体失败。建议先更新 Codex。

### 今天的柱子数值很小

今日柱始终使用主题强调色并保留最小可见高度。鼠标移动到今天所在的整列即可查看精确 Token 数；应用每分钟重新读取 Codex 数据，柱高会随返回值更新。若 Codex 暂未返回每日明细，图表会明确显示不可用状态，不会估算或虚构数值。

### DIY 背景图片保存在哪里

应用会把所选图片复制到 `%LOCALAPPDATA%\CodexUsageWidget`，避免原图移动后主题失效。支持 PNG、JPG、JPEG、BMP，文件上限为 25 MB；可在“外观与主题”中随时清除。

### 更新 Codex 后突然无法读取

Codex App Server 面向深度集成，但其协议可能随版本调整。请先安装本项目的最新版；如问题仍存在，请提交 Issue，并附上 Codex 版本和错误文字，不要上传 `auth.json`、Token 或账号截图。

## 隐私与安全

- 应用启动本机 `codex app-server --stdio`，使用当前电脑上已有的 Codex 登录状态。
- 应用不会读取、复制或上传 `~/.codex/auth.json`。
- 应用不会启动公网监听端口，也不会把 App Server 暴露到局域网。
- 本地设置保存用户手动选择的 `codex.exe` 路径、窗口尺寸与位置、置顶偏好和主题参数。
- 用户选择的 DIY 背景图片仅复制到 `%LOCALAPPDATA%\CodexUsageWidget` 并由本机渲染，不会上传到网络或打包进 Release。
- 不要在 Issue 中粘贴凭据、访问令牌、Cookie 或完整的 Codex 日志。

更多安全说明见 [SECURITY.md](SECURITY.md)。

## 从源码构建

安装 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)，然后运行：

```powershell
dotnet build .\CodexUsageWidget.sln -c Release
```

生成自包含发行包：

```powershell
.\scripts\Build-Release.ps1 -Version 1.0.0 -Runtime win-x64
```

产物位于 `artifacts/`。构建脚本不会下载或打包 `codex.exe`。

如果本机已登录 Codex，可运行协议烟雾测试：

```powershell
dotnet run --project .\tests\CodexUsageWidget.SmokeTests\CodexUsageWidget.SmokeTests.csproj -c Release
```

## 发布到自己的 GitHub

解压源码包并进入目录，然后执行：

```powershell
git init
git add .
git commit -m "Initial open-source release"
git branch -M main
git remote add origin https://github.com/qeretycs-tech/codex-usage-widget.git
git push -u origin main
```

也可以先在 GitHub 网页创建空仓库，再按照网页给出的命令推送。建议仓库设置为 Public，并在首次发布前将 README 截图替换为你愿意公开的脱敏截图。

## 自动发布

- 推送和 Pull Request 会在 `windows-latest` 上执行 Release 构建。
- 推送形如 `v1.0.0` 的标签后，GitHub Actions 会生成 x64 与 ARM64 压缩包、SHA-256 校验文件，并创建 GitHub Release。

## 技术实现

- C# / WPF / .NET 8
- JSON-RPC over stdio
- Codex App Server：`account/read`、`account/rateLimits/read`、`account/usage/read`
- 纯 WPF 自绘交互图表、主题系统与 Windows 毛玻璃降级策略
- 无第三方运行时 NuGet 依赖

## 项目状态与免责声明

本项目是非官方社区工具，与 OpenAI 无隶属或背书关系。“Codex”和“OpenAI”是其各自权利人的商标。

Codex App Server 的实现是开源的，但 App Server 及其协议可能发生变化。本项目会尽量保持兼容；使用者仍应自行评估适用性。

## 许可证

[MIT](LICENSE) · Copyright © 2026 [九应](https://github.com/qeretycs-tech)
