using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;
using SFMLRenderer;
using SpineViewer.Extensions;
using SpineViewer.Models;
using SpineViewer.Services;
using SpineViewer.Utils;
using SpineViewer.ViewModels.Assets;
using SpineViewer.ViewModels.Assets.GitHub;
using SpineViewer.ViewModels.Assets.Local;
using SpineViewer.ViewModels.Main;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace SpineViewer.ViewModels
{
    /// <summary>
    /// MainWindow 上下文对象
    /// </summary>
    public class MainWindowViewModel : ObservableObject
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        public MainWindowViewModel(ISFMLRenderer sfmlRenderer, ISFMLRenderer wallpaperRenderer)
        {
            _sfmlRenderer = sfmlRenderer;
            _wallpaperRenderer = wallpaperRenderer;
            _spineObjectListViewModel = new(this);
            _assetsPreviewViewModel = new(this);
            _localAssetsViewModel = new(this);
            _gitHubAssetsViewModel = new(this);
            _sfmlRendererViewModel = new(this);
            _preferenceViewModel = new(this);

            _memoryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _memoryTimer.Tick += (_, _) => UpdateMemoryUsage();
            _memoryTimer.Start();
            UpdateMemoryUsage();
        }

        private readonly DispatcherTimer _memoryTimer;

        private void UpdateMemoryUsage()
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                MemoryUsageText = $"{process.WorkingSet64 / 1024.0 / 1024.0:F1} MB";
            }
            catch { }
        }

        public string MemoryUsageText
        {
            get => _memoryUsageText;
            private set => SetProperty(ref _memoryUsageText, value);
        }
        private string _memoryUsageText = "0.0 MB";

        public bool IsFpsOverlayVisible
        {
            get => _isFpsOverlayVisible;
            set
            {
                if (SetProperty(ref _isFpsOverlayVisible, value))
                    OnPropertyChanged(nameof(IsPerfOverlayVisible));
            }
        }
        private bool _isFpsOverlayVisible = false;

        public bool IsMemoryOverlayVisible
        {
            get => _isMemoryOverlayVisible;
            set
            {
                if (SetProperty(ref _isMemoryOverlayVisible, value))
                    OnPropertyChanged(nameof(IsPerfOverlayVisible));
            }
        }
        private bool _isMemoryOverlayVisible = false;

        public bool IsPerfOverlayVisible => _isFpsOverlayVisible || _isMemoryOverlayVisible;

        public bool IsHudOverlayVisible
        {
            get => _isHudOverlayVisible;
            set => SetProperty(ref _isHudOverlayVisible, value);
        }
        private bool _isHudOverlayVisible = true;

        public bool IsLogOverlayVisible
        {
            get => _isLogOverlayVisible;
            set => SetProperty(ref _isLogOverlayVisible, value);
        }
        private bool _isLogOverlayVisible = false;

        public RelayCommand Cmd_ToggleFpsOverlay => _cmd_ToggleFpsOverlay ??= new(() => IsFpsOverlayVisible = !IsFpsOverlayVisible);
        private RelayCommand? _cmd_ToggleFpsOverlay;

        public RelayCommand Cmd_ToggleMemoryOverlay => _cmd_ToggleMemoryOverlay ??= new(() => IsMemoryOverlayVisible = !IsMemoryOverlayVisible);
        private RelayCommand? _cmd_ToggleMemoryOverlay;

        public RelayCommand Cmd_ToggleHudOverlay => _cmd_ToggleHudOverlay ??= new(() => IsHudOverlayVisible = !IsHudOverlayVisible);
        private RelayCommand? _cmd_ToggleHudOverlay;

        public bool IsLangZh => _preferenceViewModel.AppLanguage == AppLanguage.ZH;
        public bool IsLangZhTw => _preferenceViewModel.AppLanguage == AppLanguage.ZH_TW;
        public bool IsLangEn => _preferenceViewModel.AppLanguage == AppLanguage.EN;

        public RelayCommand<string> Cmd_SetLanguage => _cmd_SetLanguage ??= new(lang =>
        {
            if (Enum.TryParse<AppLanguage>(lang, true, out var parsed))
            {
                _preferenceViewModel.AppLanguage = parsed;
                _preferenceViewModel.SavePreference();
                OnPropertyChanged(nameof(IsLangZh));
                OnPropertyChanged(nameof(IsLangZhTw));
                OnPropertyChanged(nameof(IsLangEn));
            }
        });
        private RelayCommand<string>? _cmd_SetLanguage;

        public void RefreshLanguageFlags()
        {
            OnPropertyChanged(nameof(IsLangZh));
            OnPropertyChanged(nameof(IsLangZhTw));
            OnPropertyChanged(nameof(IsLangEn));
        }

        public RelayCommand Cmd_ToggleLogOverlay => _cmd_ToggleLogOverlay ??= new(() => IsLogOverlayVisible = !IsLogOverlayVisible);
        private RelayCommand? _cmd_ToggleLogOverlay;

        public bool IsDebug => App.IsDebug;

        public string Title => $"{App.AppName} - {App.VersionTag}";

        public Visibility Visibility
        {
            get => _visibility;
            set
            {
                if (SetProperty(ref _visibility, value))
                {
                    OnPropertyChanged(nameof(IsVisible));
                }
            }
        }
        private Visibility _visibility = Visibility.Visible;

        public bool IsVisible => _visibility == Visibility.Visible;

        /// <summary>
        /// 指示是否通过托盘图标进行退出
        /// </summary>
        public bool IsShuttingDownFromTray
        {
            get => _isShuttingDownFromTray;
            private set => SetProperty(ref _isShuttingDownFromTray, value);
        }
        private bool _isShuttingDownFromTray;

        public bool CloseToTray
        {
            get => _closeToTray;
            set => SetProperty(ref _closeToTray, value);
        }
        private bool _closeToTray;

        public string? AutoRunWorkspaceConfigPath
        {
            get => _autoRunWorkspaceConfigPath;
            set => SetProperty(ref _autoRunWorkspaceConfigPath, value);
        }
        private string? _autoRunWorkspaceConfigPath;

        /// <summary>
        /// SFML 渲染对象
        /// </summary>
        public ISFMLRenderer SFMLRenderer => _sfmlRenderer;
        private readonly ISFMLRenderer _sfmlRenderer;

        public ISFMLRenderer WallpaperRenderer => _wallpaperRenderer;
        private readonly ISFMLRenderer _wallpaperRenderer;

        public TaskbarItemProgressState ProgressState { get => _progressState; set => SetProperty(ref _progressState, value); }
        private TaskbarItemProgressState _progressState = TaskbarItemProgressState.None;

        public float ProgressValue { get => _progressValue; set => SetProperty(ref _progressValue, value); }
        private float _progressValue = 0;

        /// <summary>
        /// 已加载的 Spine 对象
        /// </summary>
        public ObservableCollectionWithLock<SpineObjectModel> SpineObjects => _spineObjectModels;
        private readonly ObservableCollectionWithLock<SpineObjectModel> _spineObjectModels = [];

        /// <summary>
        /// 首选项 ViewModel
        /// </summary>
        public PreferenceViewModel PreferenceViewModel => _preferenceViewModel;
        private readonly PreferenceViewModel _preferenceViewModel;

        /// <summary>
        /// 模型列表 ViewModel
        /// </summary>
        public SpineObjectListViewModel SpineObjectListViewModel => _spineObjectListViewModel;
        private readonly SpineObjectListViewModel _spineObjectListViewModel;

        /// <summary>
        /// 模型属性页 ViewModel
        /// </summary>
        public SpineObjectTabViewModel SpineObjectTabViewModel => _spineObjectTabViewModel;
        private readonly SpineObjectTabViewModel _spineObjectTabViewModel = new();

        /// <summary>
        /// 预览图管理 ViewModel
        /// </summary>
        public AssetsPreviewViewModel AssetsPreviewViewModel => _assetsPreviewViewModel;
        private readonly AssetsPreviewViewModel _assetsPreviewViewModel;

        /// <summary>
        /// 本地资源 ViewModel
        /// </summary>
        public LocalAssetsViewModel LocalAssetsViewModel => _localAssetsViewModel;
        private readonly LocalAssetsViewModel _localAssetsViewModel;

        /// <summary>
        /// GitHub 在线资源 ViewModel
        /// </summary>
        public GitHubAssetsViewModel GitHubAssetsViewModel => _gitHubAssetsViewModel;
        private readonly GitHubAssetsViewModel _gitHubAssetsViewModel;

        /// <summary>
        /// SFML 渲染 ViewModel
        /// </summary>
        public SFMLRendererViewModel SFMLRendererViewModel => _sfmlRendererViewModel;
        private readonly SFMLRendererViewModel _sfmlRendererViewModel;

        /// <summary>
        /// 视觉与配色设置 ViewModel
        /// </summary>
        public VisualSettingsViewModel VisualSettingsViewModel => _visualSettingsViewModel;
        private readonly VisualSettingsViewModel _visualSettingsViewModel = new();

        public RelayCommand Cmd_SwitchWallpaperView => _cmd_SwitchWallpaperView ??= new(() =>
        {
            _preferenceViewModel.WallpaperView = !_preferenceViewModel.WallpaperView;
            _preferenceViewModel.SavePreference();
        });
        private RelayCommand? _cmd_SwitchWallpaperView;

        public RelayCommand Cmd_ExitFromTray => _cmd_ExitFromTray ??= new(() =>
        {
            IsShuttingDownFromTray = true;
            Application.Current.Shutdown();
        });
        private RelayCommand? _cmd_ExitFromTray;

        /// <summary>
        /// 打开工作区
        /// </summary>
        public RelayCommand Cmd_OpenWorkspace => _cmd_OpenWorkspace ??= new(OpenWorkspace_Execute);
        private RelayCommand? _cmd_OpenWorkspace;

        private void OpenWorkspace_Execute()
        {
            if (!DialogService.ShowOpenJsonDialog(out var fileName)) return;
            if (JsonHelper.Deserialize<WorkspaceModel>(fileName, out var obj))
            {
                Workspace = obj;
            }
        }

        /// <summary>
        /// 保存工作区
        /// </summary>
        public RelayCommand Cmd_SaveWorkspace => _cmd_SaveWorkspace ??= new(SaveWorkspace_Execute);
        private RelayCommand? _cmd_SaveWorkspace;

        private void SaveWorkspace_Execute()
        {
            string fileName = "workspace.jcfg";
            if (!DialogService.ShowSaveJsonDialog(ref fileName)) return;
            JsonHelper.Serialize(Workspace, fileName);
        }

        /// <summary>
        /// 打开 Wiki 页面
        /// </summary>
        public RelayCommand Cmd_GotoWiki => _cmd_GotoWiki ??= new(() => Process.Start(new ProcessStartInfo("https://github.com/ww-rm/SpineViewer/wiki") { UseShellExecute = true }));
        private RelayCommand? _cmd_GotoWiki;

        /// <summary>
        /// 打开 FFmpeg 下载页面
        /// </summary>
        public RelayCommand Cmd_DownloadFFmpeg => _cmd_DownloadFFmpeg ??= new(() => Process.Start(new ProcessStartInfo("https://ffmpeg.org/download.html") { UseShellExecute = true }));
        private RelayCommand? _cmd_DownloadFFmpeg;

        /// <summary>
        /// 显示诊断信息对话框
        /// </summary>
        public RelayCommand Cmd_ShowSystemInfoDialog => _cmd_ShowSystemInfoDialog ??= new(() => { DialogService.ShowSystemInfoDialog(); });
        private RelayCommand? _cmd_ShowSystemInfoDialog;

        public RelayCommand Cmd_OutputWorkerWDebugInfo => _cmd_OutputWorkerWDebugInfo ??= new(() =>
        {
            WorkerWDebugger.LogWorkerWWindowTree();
            WorkerWDebugger.LogWorkerWSearchInfo();
            WorkerWDebugger.LogWorkerWWindowTree();
        });
        private RelayCommand? _cmd_OutputWorkerWDebugInfo;

        public RelayCommand Cmd_OutputGitHubAPIRateLimit => _cmd_OutputGitHubAPIRateLimit ??= new(() =>
        {
            GitHubService.GetClient().LogRateLimit();
        });
        private RelayCommand? _cmd_OutputGitHubAPIRateLimit;

        /// <summary>
        /// 显示关于对话框
        /// </summary>
        public RelayCommand Cmd_ShowAboutDialog => _cmd_ShowAboutDialog ??= new(() => { DialogService.ShowAboutDialog(); });
        private RelayCommand? _cmd_ShowAboutDialog;

        public WorkspaceModel Workspace
        {
            get
            {
                return new()
                {
                    RendererConfig = _sfmlRendererViewModel.WorkspaceConfig,
                    LoadedSpineObjects = _spineObjectListViewModel.LoadedSpineObjects
                };
            }
            set
            {
                _sfmlRendererViewModel.WorkspaceConfig = value.RendererConfig;
                _spineObjectListViewModel.LoadedSpineObjects = value.LoadedSpineObjects;
            }
        }
    }
}