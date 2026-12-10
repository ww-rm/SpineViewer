# [SpineViewer](https://github.com/ww-rm/SpineViewer)

[![Build and Release](https://github.com/ww-rm/SpineViewer/actions/workflows/dotnet-release.yml/badge.svg)](https://github.com/ww-rm/SpineViewer/actions/workflows/dotnet-release.yml)
[![GitHub Release](https://img.shields.io/github/v/release/ww-rm/SpineViewer?logo=github&logoColor=959da5&label=Release&labelColor=3f4850)](https://github.com/ww-rm/SpineViewer/releases)
[![Downloads](https://img.shields.io/github/downloads/ww-rm/SpineViewer/total?logo=github&logoColor=959da5&label=Downloads&labelColor=3f4850)](https://github.com/ww-rm/SpineViewer/releases)

![Languages](https://img.shields.io/badge/Languages-中文%20%7C%20English%20%7C%20日本語-blue)

[中文](README.md) | [English](README.en.md)

SpineViewer 是一款面向 Spine 骨骼动画的桌面查看、预览和导出工具，也支持将实时画面投影到桌面作为动态壁纸。

界面支持中文、English 和日本語，并提供 Windows 与 Linux 命令行工具 `SpineViewerCLI`。

![SpineViewer 软件预览](https://github.com/user-attachments/assets/bc5941f1-3ea9-465d-8f43-8afb1d4f7179)

## 核心功能

- 支持 Spine `2.1.x`、`3.4.x` 至 `4.2.x` 骨骼文件
- 支持多模型导入、批量选择、动画轨道、皮肤、插槽可见性和渲染参数调整
- 支持画面缩放、平移、旋转、调试渲染和模型居中或聚焦
- 支持本地资源目录和 GitHub 资源库浏览、下载及预览图管理
- 支持工作区保存与恢复，也可设置开机后自动加载
- 支持桌面投影动态壁纸、托盘常驻和主题、语言切换
- 支持导出单帧、帧序列、GIF、APNG、WebP、MP4、WebM、MKV、MOV、PSD 等格式
- 支持自定义 FFmpeg 参数和物理效果、预乘 Alpha、Mipmap 等渲染选项

## 安装

前往 [GitHub Releases](https://github.com/ww-rm/SpineViewer/releases) 下载压缩包：

- `SpineViewer-vX.Y.Z.zip`：Windows 桌面程序与 CLI，需要 `.NET 8 Desktop Runtime`
- `SpineViewer-vX.Y.Z-SelfContained.zip`：Windows 桌面程序与 CLI，可独立运行
- `SpineViewerCLI-vX.Y.Z-Linux-SelfContained.zip`：Linux x64 命令行工具，可独立运行

解压后运行：

- Windows：`SpineViewer.exe`
- Linux：解压目录中的 `SpineViewerCLI`

Windows 桌面版需要安装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0)。导出 GIF、MP4 等格式时，还需要安装 FFmpeg 并加入系统 `PATH`：

- [FFmpeg 官方下载页面](https://ffmpeg.org/download.html#build-windows)
- [FFmpeg Windows Full Build](https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-full.7z)

## 基本使用

1. 将 `.skel`、`.json` 或包含骨骼资源的目录拖入左侧模型面板，或使用右键菜单添加。
2. 在模型面板调整皮肤、动画轨道、插槽、缩放和其他渲染参数。
3. 在右侧预览画面播放动画并调整视图。
4. 在模型右键菜单中选择导出格式。

### 界面操作

- 左键选择或拖拽模型；按住 `Ctrl` 可多选。
- 右键拖动整个画面；滚轮缩放画面。
- 按住 `Ctrl` 缩放选中模型；按住 `Shift` 切换缩放步长。
- 双击模型列表项可聚焦模型。
- 可通过状态栏控制播放、停止、重启、逐帧和全屏。
- `Ctrl+0` 可重置预览视图。

### 资源与工作区

**本地资源**面板用于管理本地资源目录、浏览模型、生成预览图和直接导入模型。**GitHub 资源**面板用于浏览和下载在线资源库，可在首选项中配置代理和 GitHub 令牌。

通过 **文件 → 保存工作区** 可保存当前画面和模型配置，通过 **文件 → 打开工作区** 可恢复。首选项也可以设置开机自启并自动加载指定工作区。

### 桌面动态壁纸

调整好模型与画面参数后，可通过托盘菜单或首选项启用 **桌面投影**。启用后可独立设置投影帧率；关闭窗口时也可选择最小化到托盘。

## 内容导出

在模型列表中右键选择 **导出**，支持：

| 类型 | 格式 |
| --- | --- |
| 静态画面 | PNG、JPG、WebP |
| 帧序列 | PNG |
| 动图 | GIF、WebP、APNG |
| 视频 | MP4、WebM、MKV、MOV |
| 图层文件 | PSD |
| 自定义 | FFmpeg 格式、编码器、像素格式、码率和滤镜 |

可配置背景、边距、分辨率、固定视区、动画时长、帧率、播放速度、皮肤、插槽和物理预热等参数。可选择合并选中模型单独导出，或逐个导出。

## 命令行工具

`SpineViewerCLI` 支持查询、终端预览和导出：

```bash
$ SpineViewerCLI -h
Description:
  Root Command

Usage:
  SpineViewerCLI [command] [options]

Options:
  -q, --quiet     Suppress console logging (quiet mode).
  -?, -h, --help  Show help and usage information
  --version       Show version information

Commands:
  query <skel>    Query information of single model
  preview <skel>  Preview a model
  export <skel>   Export single model
```

## 从源码构建

要求：

- Windows 10/11 x64
- Visual Studio 2022，包含 `.NET 桌面开发` 工作负载
- .NET 8 SDK

贡献指南请阅读 [CONTRIBUTING.md](CONTRIBUTING.md)，更新记录请阅读 [CHANGELOG.md](CHANGELOG.md)。

## 帮助与反馈

- 详细说明：[Wiki](https://github.com/ww-rm/SpineViewer/wiki)
- 使用问题或反馈：[提交 Issue](https://github.com/ww-rm/SpineViewer/issues)
- 大多数控件悬停时可查看提示信息

## Acknowledgements

- [spine-runtimes](https://github.com/EsotericSoftware/spine-runtimes)
- [SFML.Net](https://github.com/SFML/SFML.Net)
- [FFMpegCore](https://github.com/rosenbjerg/FFMpegCore)
- [HandyControl](https://github.com/HandyOrg/HandyControl)
- [NLog](https://github.com/NLog/NLog)
- [SkiaSharp](https://github.com/mono/SkiaSharp)
- [Spectre.Console](https://github.com/spectreconsole/spectre.console)

---

*如果你觉得这个项目不错请给个 :star:, 并分享给更多人知道! :\)*

[![Star History Chart](https://api.star-history.com/chart?repos=ww-rm/spineviewer&type=date&legend=bottom-right)](https://www.star-history.com/?repos=ww-rm%2Fspineviewer&type=date&legend=bottom-right)
