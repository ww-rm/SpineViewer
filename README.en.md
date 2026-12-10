# [SpineViewer](https://github.com/ww-rm/SpineViewer)

[![Build and Release](https://github.com/ww-rm/SpineViewer/actions/workflows/dotnet-release.yml/badge.svg)](https://github.com/ww-rm/SpineViewer/actions/workflows/dotnet-release.yml)
[![GitHub Release](https://img.shields.io/github/v/release/ww-rm/SpineViewer?logo=github&logoColor=959da5&label=Release&labelColor=3f4850)](https://github.com/ww-rm/SpineViewer/releases)
[![Downloads](https://img.shields.io/github/downloads/ww-rm/SpineViewer/total?logo=github&logoColor=959da5&label=Downloads&labelColor=3f4850)](https://github.com/ww-rm/SpineViewer/releases)

![Languages](https://img.shields.io/badge/Languages-中文%20%7C%20English%20%7C%20日本語-blue)

[中文](README.md) | [English](README.en.md)

SpineViewer is a desktop viewing, previewing, and exporting tool for Spine skeleton animations. It can also project the live preview to the desktop as a dynamic wallpaper.

The interface supports Chinese, English, and Japanese, and a `SpineViewerCLI` command-line tool is available for Windows and Linux.

![SpineViewer application preview](https://github.com/user-attachments/assets/bc5941f1-3ea9-465d-8f43-8afb1d4f7179)

## Core Features

- Supports Spine `2.1.x`, `3.4.x` through `4.2.x` skeleton files
- Supports importing multiple models and batch selection, animation tracks, skins, slot visibility, and render settings
- Supports canvas zooming, panning, rotation, debug rendering, and model centering or focusing
- Supports local asset directories and GitHub asset repository browsing, downloading, and preview-image management
- Supports saving and restoring workspaces, and optionally loading a workspace automatically at startup
- Supports desktop projection, tray-mode operation, theme switching, and language switching
- Supports exporting a single frame, frame sequences, GIF, APNG, WebP, MP4, WebM, MKV, MOV, PSD, and more
- Supports custom FFmpeg parameters, physics effects, premultiplied alpha, mipmaps, and other rendering options

## Installation

Download the archive from [GitHub Releases](https://github.com/ww-rm/SpineViewer/releases):

- `SpineViewer-vX.Y.Z.zip`: Windows desktop application and CLI; requires `.NET 8 Desktop Runtime`
- `SpineViewer-vX.Y.Z-SelfContained.zip`: Windows desktop application and CLI; can run independently
- `SpineViewerCLI-vX.Y.Z-Linux-SelfContained.zip`: Linux x64 command-line tool; can run independently

Extract the archive and run:

- Windows: `SpineViewer.exe`
- Linux: `SpineViewerCLI` in the extracted directory

The Windows desktop application requires [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0). Exporting GIF, MP4, and other formats also requires FFmpeg to be installed and available in the system `PATH`:

- [FFmpeg official download page](https://ffmpeg.org/download.html#build-windows)
- [FFmpeg Windows full build](https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-full.7z)

## Basic Usage

1. Drag `.skel`, `.json`, or a directory containing skeleton assets into the **Models** panel on the left, or use the context menu to add them.
2. Adjust skins, animation tracks, slots, scale, and other rendering parameters in the Models panel.
3. Play animations and adjust the view in the preview area on the right.
4. Right-click a model and select an export format.

### Interface Controls

- Left-click to select or drag models; hold `Ctrl` for multiple selection.
- Right-click and drag to move the entire canvas; use the mouse wheel to zoom.
- Hold `Ctrl` to scale selected models; hold `Shift` to switch zoom increments.
- Double-click a model in the list to focus it.
- Use the status bar controls to play, stop, restart, advance frame by frame, or enter fullscreen.
- Press `Ctrl+0` to reset the preview view.

### Assets and Workspaces

The **Local Assets** panel manages local asset directories, browses models, generates preview images, and imports models directly. The **GitHub Assets** panel browses and downloads online asset repositories. A proxy or GitHub token can be configured in Preferences.

Use **File → Save Workspace** to save the current canvas and model configuration, and **File → Open Workspace** to restore it. Preferences can also enable startup launch and automatically load a specified workspace.

### Desktop Dynamic Wallpaper

After adjusting the models and canvas, enable **Desktop Projection** through the tray menu or Preferences. An independent projection frame-rate limit can be set. The window can also be minimized to the tray instead of closed.

## Exporting Content

Right-click the model list and select **Export** to use:

| Type | Formats |
| --- | --- |
| Single frame | PNG, JPG, WebP |
| Frame sequence | PNG |
| Animation | GIF, WebP, APNG |
| Video | MP4, WebM, MKV, MOV |
| Layered file | PSD |
| Custom | FFmpeg format, encoder, pixel format, bitrate, and filters |

Available settings include background, margins, resolution, fixed view, animation duration, frame rate, playback speed, skins, slots, and physics warm-up. Selected models can be combined into one export or exported individually.

## Command-Line Tool

`SpineViewerCLI` supports querying, terminal preview, and exporting:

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

## Building from Source

Requirements:

- Windows 10/11 x64
- Visual Studio 2022 with the `.NET desktop development` workload
- .NET 8 SDK

See [CONTRIBUTING.md](CONTRIBUTING.md) for contribution guidelines and [CHANGELOG.md](CHANGELOG.md) for update history.

## Help and Feedback

- Detailed documentation: [Wiki](https://github.com/ww-rm/SpineViewer/wiki)
- Usage issues or feedback: [Submit an Issue](https://github.com/ww-rm/SpineViewer/issues)
- Most controls show tooltip when hovered

## Acknowledgements

- [spine-runtimes](https://github.com/EsotericSoftware/spine-runtimes)
- [SFML.Net](https://github.com/SFML/SFML.Net)
- [FFMpegCore](https://github.com/rosenbjerg/FFMpegCore)
- [HandyControl](https://github.com/HandyOrg/HandyControl)
- [NLog](https://github.com/NLog/NLog)
- [SkiaSharp](https://github.com/mono/SkiaSharp)
- [Spectre.Console](https://github.com/spectreconsole/spectre.console)

---

*If you like this project, please give it a :star: and share it with more people! :\)*

[![Star History Chart](https://api.star-history.com/chart?repos=ww-rm/spineviewer&type=date&legend=bottom-right)](https://www.star-history.com/?repos=ww-rm%2Fspineviewer&type=date&legend=bottom-right)
