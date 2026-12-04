using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HandyControl.Expression.Shapes;
using NLog;
using SFMLRenderer;
using SpineViewer.Extensions;
using SpineViewer.Models;
using SpineViewer.Resources;
using SpineViewer.Services;
using SpineViewer.Utils;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace SpineViewer.ViewModels.Main
{
    public class SFMLRendererViewModel : ObservableObject
    {
        /// <summary>
        /// 日志器
        /// </summary>
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        private readonly MainWindowViewModel _vmMain;
        private readonly ObservableCollectionWithLock<SpineObjectModel> _models;
        private readonly ISFMLRenderer _renderer;
        private readonly ISFMLRenderer _wallpaperRenderer;

        /// <summary>
        /// 被选中对象的背景颜色
        /// </summary>
        private static readonly SFML.Graphics.Color _selectedBackgroundColor = new(255, 255, 255, 50);

        /// <summary>
        /// 被选中对象背景顶点缓冲区
        /// </summary>
        private readonly SFML.Graphics.VertexArray _selectedBackgroundVertices = new(SFML.Graphics.PrimitiveType.Quads, 4); // XXX: 暂时未使用 Dispose 释放

        /// <summary>
        /// 坐标轴顶点缓冲区
        /// </summary>
        private readonly SFML.Graphics.VertexArray _axisVertices = new(SFML.Graphics.PrimitiveType.Lines, 4); // XXX: 暂时未使用 Dispose 释放

        /// <summary>
        /// 帧间隔计时器
        /// </summary>
        private readonly SFML.System.Clock _clock = new();

        /// <summary>
        /// 渲染任务
        /// </summary>
        private Task? _renderTask = null;
        private Task? _wallpaperRenderTask = null;
        private CancellationTokenSource? _cancelToken = null;

        /// <summary>
        /// 快进时间量
        /// </summary>
        private float _forwardDelta = 0;
        private readonly object _forwardDeltaLock = new();

        /// <summary>
        /// 背景图片
        /// </summary>
        private SFML.Graphics.Sprite? _backgroundImageSprite; // XXX: 暂时未使用 Dispose 释放
        private SFML.Graphics.Texture? _backgroundImageTexture; // XXX: 暂时未使用 Dispose 释放
        private readonly object _bgLock = new();

        /// <summary>
        /// 棋盘格背景纹理与精灵
        /// </summary>
        private readonly SFML.Graphics.Texture _checkerTexture;
        private readonly SFML.Graphics.Sprite _checkerSprite;

        /// <summary>
        /// 用于导出时可选包含背景, 不可长期持有或释放该对象
        /// </summary>
        internal SFML.Graphics.Sprite? BackgroundImageSprite { get => _backgroundImageSprite; }

        /// <summary>
        /// 临时变量, 记录拖放世界源点
        /// </summary>
        private SFML.System.Vector2f? _draggingSrc = null;
        private SFML.System.Vector2i? _rightClickStartPixel = null;

        /// <summary>
        /// 在画布上无拖动右键点击时请求弹出上下文菜单
        /// </summary>
        public event Action? RequestCanvasContextMenu;

        public SFMLRendererViewModel(MainWindowViewModel vmMain)
        {
            _vmMain = vmMain;
            _models = _vmMain.SpineObjects;
            _renderer = _vmMain.SFMLRenderer;
            _wallpaperRenderer = _vmMain.WallpaperRenderer;

            // 画一个很长的坐标轴, 用 1e9 比较合适
            _axisVertices[0] = new(new(-1e9f, 0), _axisColor);
            _axisVertices[1] = new(new(1e9f, 0), _axisColor);
            _axisVertices[2] = new(new(0, -1e9f), _axisColor);
            _axisVertices[3] = new(new(0, 1e9f), _axisColor);

            // 生成 32x32 棋盘格纹理（16x16 亮灰/纯白交替）
            using var checkerImg = new SFML.Graphics.Image(32, 32);
            var lightSq = new SFML.Graphics.Color(255, 255, 255);
            var darkSq = new SFML.Graphics.Color(220, 220, 220);
            for (uint y = 0; y < 32; y++)
            {
                for (uint x = 0; x < 32; x++)
                {
                    bool isLight = ((x / 16) + (y / 16)) % 2 == 0;
                    checkerImg.SetPixel(x, y, isLight ? lightSq : darkSq);
                }
            }
            _checkerTexture = new SFML.Graphics.Texture(checkerImg) { Repeated = true };
            _checkerSprite = new SFML.Graphics.Sprite(_checkerTexture);
            UpdateAxisColor();
        }

        /// <summary>
        /// 请求选中项发生变化
        /// </summary>
        public event NotifyCollectionChangedEventHandler? RequestSelectionChanging;

        public void SetResolution(uint x, uint y)
        {
            var lastRes = _renderer.Resolution;
            _renderer.Resolution = new(x, y);
            if (lastRes.X != x) OnPropertyChanged(nameof(ResolutionX));
            if (lastRes.Y != y) OnPropertyChanged(nameof(ResolutionY));
        }

        public uint ResolutionX
        {
            get => _renderer.Resolution.X;
            set => SetProperty(_renderer.Resolution.X, value, v => _renderer.Resolution = new(v, _renderer.Resolution.Y));
        }

        public uint ResolutionY
        {
            get => _renderer.Resolution.Y;
            set => SetProperty(_renderer.Resolution.Y, value, v => _renderer.Resolution = new(_renderer.Resolution.X, v));
        }

        public float CenterX
        {
            get => _renderer.Center.X;
            set => SetProperty(_renderer.Center.X, value, v => _renderer.Center = new(v, _renderer.Center.Y));
        }

        public float CenterY
        {
            get => _renderer.Center.Y;
            set => SetProperty(_renderer.Center.Y, value, v => _renderer.Center = new(_renderer.Center.X, v));
        }

        public float Zoom
        {
            get => _renderer.Zoom;
            set
            {
                if (SetProperty(_renderer.Zoom, value, v => _renderer.Zoom = v))
                {
                    OnPropertyChanged(nameof(ZoomPercentText));
                }
            }
        }

        public string ZoomPercentText => $"{Zoom * 100f:F0}%";

        public float Rotation
        {
            get => _renderer.Rotation;
            set => SetProperty(_renderer.Rotation, value, v => _renderer.Rotation = value);
        }

        public bool FlipX
        {
            get => _renderer.FlipX;
            set => SetProperty(_renderer.FlipX, value, v => _renderer.FlipX = value);
        }

        public bool FlipY
        {
            get => _renderer.FlipY;
            set => SetProperty(_renderer.FlipY, value, v => _renderer.FlipY = value);
        }

        public uint MaxFps
        {
            get => _renderer.MaxFps;
            set => SetProperty(_renderer.MaxFps, value, v => _renderer.MaxFps = value);
        }

        public uint WallpaperMaxFps
        {
            get => _wallpaperRenderer.MaxFps;
            set => SetProperty(_wallpaperRenderer.MaxFps, value, v => _wallpaperRenderer.MaxFps = value);
        }

        /// <summary>
        /// 逻辑帧内最大并行计算度, -1 使用 <see cref="Environment.ProcessorCount"/> - 1, 0 关闭并行.
        /// </summary>
        public int MaxParallelism
        {
            get => _maxParallelism;
            set
            {
                if (value < 0) value = -1;
                if (SetProperty(ref _maxParallelism, value))
                    _maxDegreeOfParallelism = _maxParallelism < 0 ? Environment.ProcessorCount - 1 : _maxParallelism;
            }
        }
        private int _maxParallelism = 0;
        private int _maxDegreeOfParallelism = 0;

        public float RealTimeFps => _realTimeFps;
        private float _realTimeFps;

        private float _accumFpsTime;
        private int _accumFpsCount;

        public float WallpaperRealTimeFps => _wallpaperRealTimeFps;
        private float _wallpaperRealTimeFps;

        private int _accumWallpaperFpsCount;
        private readonly object _accumWallpaperFpsCountLock = new();

        public float Speed
        {
            get => _speed;
            set => SetProperty(ref _speed, Math.Clamp(value, 0.01f, 100f));
        }
        private float _speed = 1f;

        public bool ShowAxis
        {
            get => _showAxis;
            set => SetProperty(ref _showAxis, value);
        }
        private bool _showAxis = true;

        public bool ShowCheckerboard
        {
            get => _showCheckerboard;
            set
            {
                if (SetProperty(ref _showCheckerboard, value))
                    UpdateAxisColor();
            }
        }
        private bool _showCheckerboard = true;

        private void UpdateAxisColor()
        {
            if (_showCheckerboard)
            {
                _axisColor = new SFML.Graphics.Color(120, 120, 120, 180);
            }
            else
            {
                var b = (0.299 * _backgroundColor.R + 0.587 * _backgroundColor.G + 0.114 * _backgroundColor.B) / 255.0;
                _axisColor = b < 0.5 ? SFML.Graphics.Color.White : SFML.Graphics.Color.Black;
            }
            for (uint i = 0; i < 4; i++)
            {
                var v = _axisVertices[i];
                v.Color = _axisColor;
                _axisVertices[i] = v;
            }
        }

        public Color BackgroundColor
        {
            get => Color.FromRgb(_backgroundColor.R, _backgroundColor.G, _backgroundColor.B);
            set
            {
                if (!SetProperty(BackgroundColor, value, v => _backgroundColor = new(value.R, value.G, value.B)))
                    return;
                UpdateAxisColor();
            }
        }
        private SFML.Graphics.Color _backgroundColor = new(105, 105, 105);

        /// <summary>
        /// 预览画面坐标轴颜色
        /// </summary>
        private SFML.Graphics.Color _axisColor = SFML.Graphics.Color.White;

        public string? BackgroundImagePath
        {
            get => _backgroundImagePath;
            set => SetProperty(_backgroundImagePath, value, v =>
            {
                if (string.IsNullOrWhiteSpace(v))
                {
                    lock (_bgLock)
                    {
                        _backgroundImageSprite?.Dispose();
                        _backgroundImageTexture?.Dispose();
                        _backgroundImageTexture = null;
                        _backgroundImageSprite = null;
                    }
                    _backgroundImagePath = v;
                }
                else
                {
                    if (!File.Exists(v))
                    {
                        _logger.Warn("Omit non-existed background image path, {0}", v);
                        return;
                    }
                    SFML.Graphics.Texture tex = null;
                    SFML.Graphics.Sprite sprite = null;
                    try
                    {
                        tex = new(v);
                        sprite = new(tex) { Origin = new(tex.Size.X / 2f, tex.Size.Y / 2f) };
                        lock (_bgLock)
                        {
                            _backgroundImageSprite?.Dispose();
                            _backgroundImageTexture?.Dispose();
                            _backgroundImageTexture = tex;
                            _backgroundImageSprite = sprite;
                        }
                        _backgroundImagePath = v;
                        _logger.Info("Load background image from {0}", v);
                        _logger.LogCurrentProcessMemoryUsage();
                    }
                    catch (Exception ex)
                    {
                        sprite?.Dispose();
                        tex?.Dispose();
                        _logger.Error("Failed to load background image from path: {0}, {1}", v, ex.Message);
                    }
                }
            });
        }
        private string? _backgroundImagePath;

        public Stretch BackgroundImageMode
        {
            get => _backgroundImageMode;
            set => SetProperty(ref _backgroundImageMode, value);
        }
        private Stretch _backgroundImageMode = Stretch.Uniform;

        /// <summary>
        /// 仅渲染选中对象
        /// </summary>
        public bool RenderSelectedOnly
        {
            get => _renderSelectedOnly;
            set => SetProperty(ref _renderSelectedOnly, value);
        }
        private bool _renderSelectedOnly;

        /// <summary>
        /// 是否高亮选中的模型 (绘制一个半透明背景框)
        /// </summary>
        public bool HighlightSelectedModel
        {
            get => _highlightSelectedModel;
            set => SetProperty(ref _highlightSelectedModel, value);
        }
        private bool _highlightSelectedModel = true;

        /// <summary>
        /// 启用桌面投影
        /// </summary>
        public bool WallpaperView
        {
            get => _wallpaperView;
            set => SetProperty(ref _wallpaperView, value);
        }
        private bool _wallpaperView;

        public bool IsUpdating
        {
            get => _isUpdating;
            private set
            {
                if (!SetProperty(ref _isUpdating, value)) return;
                OnPropertyChanged(nameof(Geo_PlayPause));
            }
        }
        private bool _isUpdating = true;

        public RelayCommand Cmd_SelectBackgroundImage => _cmd_SelectBackgroundImage ??= new(() =>
        {
            if (!DialogService.ShowOpenSFMLImageDialog(out var fileName))
                return;
            BackgroundImagePath = fileName;
        });
        private RelayCommand? _cmd_SelectBackgroundImage;

        public RelayCommand Cmd_Stop => _cmd_Stop ??= new(() =>
        {
            IsUpdating = false;
            lock (_models) foreach (var sp in _models) sp.ResetAnimationsTime();
        });
        private RelayCommand? _cmd_Stop;

        public RelayCommand Cmd_PlayPause => _cmd_PlayPause ??= new(() => IsUpdating = !IsUpdating);
        private RelayCommand? _cmd_PlayPause;

        public Geometry Geo_PlayPause => _isUpdating ? AppResource.Geo_Pause : AppResource.Geo_Play;

        public RelayCommand Cmd_Restart => _cmd_Restart ??= new(() =>
        {
            lock (_models) foreach (var sp in _models) sp.ResetAnimationsTime();
            IsUpdating = true;
        });
        private RelayCommand? _cmd_Restart;

        public RelayCommand Cmd_ForwardStep => _cmd_ForwardStep ??= new(() =>
        {
            lock (_forwardDeltaLock) _forwardDelta += _renderer.MaxFps > 0 ? 1f / _renderer.MaxFps : 0.001f;
        });
        private RelayCommand? _cmd_ForwardStep;

        public RelayCommand Cmd_ForwardFast => _cmd_ForwardFast ??= new(() =>
        {
            lock (_forwardDeltaLock) _forwardDelta += _renderer.MaxFps > 0 ? 10f / _renderer.MaxFps : 0.01f;
        });
        private RelayCommand? _cmd_ForwardFast;

        public RelayCommand Cmd_ResetView => _cmd_ResetView ??= new(() =>
        {
            CenterX = CenterY = 0;
            Zoom = 0.75f;
            Rotation = 0f;
            FlipX = false;
            FlipY = true;
        });
        private RelayCommand? _cmd_ResetView;

        public RelayCommand Cmd_ResetSpeed => _cmd_ResetSpeed ??= new(() => Speed = 1f);
        private RelayCommand? _cmd_ResetSpeed;

        public void CanvasMouseWheelScrolled(object? s, SFML.Window.MouseWheelScrollEventArgs e)
        {
            float delta = (Keyboard.Modifiers & ModifierKeys.Shift) == 0 ? 0.1f : 0.01f;
            var factor = e.Delta > 0 ? 1f + delta : 1f - delta;
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
            {
                Zoom = Math.Clamp(Zoom * factor, 0.001f, 1000f); // 滚轮缩放限制一下缩放范围
            }
            else
            {
                lock (_models.Lock)
                {
                    foreach (var sp in _models.Where(it => it.IsShown && it.IsSelected))
                    {
                        sp.Scale = Math.Clamp(sp.Scale * factor, 0.001f, 1000f); // 滚轮缩放限制一下缩放范围
                    }
                }
            }
        }

        public void CanvasMouseButtonPressed(object? s, SFML.Window.MouseButtonEventArgs e)
        {
            if (e.Button == SFML.Window.Mouse.Button.Right)
            {
                _draggingSrc = _renderer.MapPixelToCoords(new(e.X, e.Y));
                _rightClickStartPixel = new(e.X, e.Y);
            }
            else if (e.Button == SFML.Window.Mouse.Button.Left && !SFML.Window.Mouse.IsButtonPressed(SFML.Window.Mouse.Button.Right))
            {
                var src = _renderer.MapPixelToCoords(new(e.X, e.Y));
                _draggingSrc = src;

                lock (_models.Lock)
                {
                    // 仅渲染选中模式禁止在画面里选择对象
                    if (_renderSelectedOnly)
                    {
                        bool hit = false;

                        // 只在被选中的对象里判断是否有效命中
                        hit = _models.Any(m => m.IsSelected && m.HitTest(src.X, src.Y));

                        // 如果没点到被选中的模型, 则不允许拖动
                        if (!hit) _draggingSrc = null;
                    }
                    else
                    {
                        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
                        {
                            // 没按 Ctrl 的情况下, 如果命中了已选中对象, 则就算普通命中
                            bool hit = false;

                            foreach (var sp in _models.Where(m => m.IsShown))
                            {
                                if (!sp.HitTest(src.X, src.Y)) continue;

                                hit = true;

                                // 如果点到了没被选中的东西, 则清空原先选中的, 改为只选中这一次点的
                                if (!sp.IsSelected)
                                {
                                    RequestSelectionChanging?.Invoke(this, new(NotifyCollectionChangedAction.Reset));
                                    RequestSelectionChanging?.Invoke(this, new(NotifyCollectionChangedAction.Add, sp));
                                }
                                var hitSlot = sp.HitTestSlot(src.X, src.Y);
                                Application.Current.Dispatcher.BeginInvoke(() => _vmMain.SpineObjectTabViewModel.SelectSlotByName(hitSlot, false));
                                break;
                            }

                            // 点空白处时保持当前模型选中（避免右侧/左侧面板消失），仅清空插槽选中
                            if (!hit)
                            {
                                Application.Current.Dispatcher.BeginInvoke(() => _vmMain.SpineObjectTabViewModel.ClearSlotSelection());
                            }
                        }
                        else
                        {
                            // 按下 Ctrl 时优先执行插槽（Texture）多选
                            if (_models.FirstOrDefault(m => m.IsShown && m.HitTest(src.X, src.Y), null) is SpineObjectModel sp)
                            {
                                if (!sp.IsSelected)
                                    RequestSelectionChanging?.Invoke(this, new(NotifyCollectionChangedAction.Add, sp));
                                var hitSlot = sp.HitTestSlot(src.X, src.Y);
                                if (hitSlot is not null)
                                    Application.Current.Dispatcher.BeginInvoke(() => _vmMain.SpineObjectTabViewModel.SelectSlotByName(hitSlot, true));
                            }
                        }
                    }
                }
            }
        }

        public void CanvasMouseMove(object? s, SFML.Window.MouseMoveEventArgs e)
        {
            if (_draggingSrc is null)
            {
                var worldPt = _renderer.MapPixelToCoords(new(e.X, e.Y));
                lock (_models.Lock)
                {
                    bool found = false;
                    foreach (var sp in _models)
                    {
                        if (!found && sp.IsShown && (!_renderSelectedOnly || sp.IsSelected))
                        {
                            var hitSlot = sp.HitTestSlot(worldPt.X, worldPt.Y);
                            sp.HoveredSlotName = hitSlot;
                            if (hitSlot is not null) found = true;
                        }
                        else if (sp.HoveredSlotName is not null)
                        {
                            sp.HoveredSlotName = null;
                        }
                    }
                }
                return;
            }

            var src = (SFML.System.Vector2f)_draggingSrc;
            var dst = _renderer.MapPixelToCoords(new(e.X, e.Y));
            var delta = dst - src;

            if (SFML.Window.Mouse.IsButtonPressed(SFML.Window.Mouse.Button.Right))
            {
                _renderer.Center -= delta;
                OnPropertyChanged(nameof(CenterX));
                OnPropertyChanged(nameof(CenterY));
            }
            else if (SFML.Window.Mouse.IsButtonPressed(SFML.Window.Mouse.Button.Left))
            {
                lock (_models.Lock)
                {
                    foreach (var sp in _models.Where(it => it.IsShown && it.IsSelected))
                    {
                        sp.X += delta.X;
                        sp.Y += delta.Y;
                    }
                }
                _draggingSrc = dst;
            }
        }

        public void CanvasMouseButtonReleased(object? s, SFML.Window.MouseButtonEventArgs e)
        {
            if (e.Button == SFML.Window.Mouse.Button.Right)
            {
                _draggingSrc = null;
                if (_rightClickStartPixel is SFML.System.Vector2i startPx)
                {
                    _rightClickStartPixel = null;
                    int dx = e.X - startPx.X;
                    int dy = e.Y - startPx.Y;
                    if (dx * dx + dy * dy <= 25)
                    {
                        var worldPt = _renderer.MapPixelToCoords(new(e.X, e.Y));
                        Application.Current.Dispatcher.BeginInvoke(() =>
                        {
                            var tabVm = _vmMain.SpineObjectTabViewModel;
                            if (tabVm.GetSelectedSlots().Count == 0)
                            {
                                lock (_models.Lock)
                                {
                                    foreach (var sp in _models.Where(m => m.IsShown && (!_renderSelectedOnly || m.IsSelected)))
                                    {
                                        var hitSlot = sp.HitTestSlot(worldPt.X, worldPt.Y);
                                        if (hitSlot is not null)
                                        {
                                            tabVm.SelectSlotByName(hitSlot, false);
                                            break;
                                        }
                                    }
                                }
                            }
                            if (tabVm.GetSelectedSlots().Count > 0)
                                RequestCanvasContextMenu?.Invoke();
                        });
                    }
                }
            }
            else if (e.Button == SFML.Window.Mouse.Button.Left && !SFML.Window.Mouse.IsButtonPressed(SFML.Window.Mouse.Button.Right))
            {
                _draggingSrc = null;
            }
        }

        public void StartRender()
        {
            if (_renderTask is not null) return;
            _cancelToken = new();
            _renderTask = new(RenderTask, _cancelToken.Token, TaskCreationOptions.LongRunning);
            _wallpaperRenderTask = new(WallpaperRenderTask, _cancelToken.Token, TaskCreationOptions.LongRunning);
            _renderTask.Start();
            _wallpaperRenderTask.Start();
            IsUpdating = true;
        }

        public void StopRender()
        {
            IsUpdating = false;
            if (_cancelToken is null || _renderTask is null || _wallpaperRenderTask is null) return;
            _cancelToken.Cancel();
            _wallpaperRenderTask.Wait();
            _renderTask.Wait();
            _wallpaperRenderTask = null;
            _renderTask = null;
            _cancelToken = null;
        }

        private void RenderTask()
        {
            try
            {
                _renderer.SetActive(true);

                float delta;
                while (!_cancelToken?.IsCancellationRequested ?? false)
                {
                    delta = _clock.ElapsedTime.AsSeconds();
                    _clock.Restart();

                    UpdateLogicFrame(delta);
                    UpdateRenderFrame();
                }
            }
            catch (Exception ex)
            {
                _logger.Debug(ex.ToString());
                _logger.Fatal("Render task stopped, {0}", ex.Message);
                MessagePopupService.Error(ex.ToString());
            }
            finally
            {
                _renderer.SetActive(false);
            }
        }

        private void UpdateLogicFrame(float delta)
        {
            // 计算实时帧率, 1 秒刷新一次
            _accumFpsTime += delta;
            if (_accumFpsTime > 1f)
            {
                _realTimeFps = _accumFpsCount / _accumFpsTime;
                _accumFpsCount = 0;

                lock (_accumWallpaperFpsCountLock)
                {
                    _wallpaperRealTimeFps = _accumWallpaperFpsCount / _accumFpsTime;
                    _accumWallpaperFpsCount = 0;
                }

                _accumFpsTime = 0f;
                OnPropertyChanged(nameof(RealTimeFps));
                OnPropertyChanged(nameof(WallpaperRealTimeFps));
            }

            // 停止更新的时候只是时间不前进, 但是坐标变换还是要更新, 否则无法移动对象
            if (!_isUpdating) delta = 0;

            // 加上要快进的量
            lock (_forwardDeltaLock)
            {
                delta += _forwardDelta;
                _forwardDelta = 0;
            }

            // 乘上速度因子
            delta *= _speed;

            // 更新模型对象时间
            lock (_models.Lock)
            {
                if (_maxDegreeOfParallelism > 0)
                {
                    try
                    {
                        Parallel.ForEach(
                            _models,
                            new()
                            {
                                MaxDegreeOfParallelism = _maxDegreeOfParallelism,
                                CancellationToken = _cancelToken?.Token ?? CancellationToken.None
                            },
                            sp =>
                            {
                                sp.Update(0);
                                sp.Update(delta);
                            }
                        );
                    }
                    catch (OperationCanceledException) { }
                }
                else
                {
                    foreach (var sp in _models)
                    {
                        if (_cancelToken?.IsCancellationRequested ?? true) break; // 提前中止
                        sp.Update(0); // 避免物理效果出现问题
                        sp.Update(delta);
                    }
                }
            }

            // 更新背景图位置和缩放
            lock (_bgLock)
            {
                if (_backgroundImageSprite is not null)
                {
                    using var view = _renderer.GetView();
                    var bg = _backgroundImageSprite;
                    var viewSize = view.Size;
                    var bgSize = bg.Texture.Size;
                    var scaleX = Math.Abs(viewSize.X / bgSize.X);
                    var scaleY = Math.Abs(viewSize.Y / bgSize.Y);
                    var signX = Math.Sign(viewSize.X);
                    var signY = Math.Sign(viewSize.Y);
                    if (_backgroundImageMode == Stretch.None)
                    {
                        scaleX = scaleY = 1f / _renderer.Zoom;
                    }
                    else if (_backgroundImageMode == Stretch.Uniform)
                    {
                        scaleX = scaleY = Math.Min(scaleX, scaleY);
                    }
                    else if (_backgroundImageMode == Stretch.UniformToFill)
                    {
                        scaleX = scaleY = Math.Max(scaleX, scaleY);
                    }
                    bg.Scale = new(signX * scaleX, signY * scaleY);
                    bg.Position = view.Center;
                    bg.Rotation = view.Rotation;
                }
            }
        }

        private void UpdateRenderFrame()
        {
            if (!_vmMain.IsVisible)
            {
                // 必须休眠一会, 否则会空转影响整体渲染循环
                Thread.Sleep(1);
                return;
            }

            // 清除背景
            _renderer.Clear(_backgroundColor);

            // 渲染棋盘格背景（对齐当前视口坐标，不调用 SetView 避免干扰相机视图）
            if (_showCheckerboard)
            {
                using var view = _renderer.GetView();
                var res = _renderer.Resolution;
                if (res.X > 0 && res.Y > 0)
                {
                    var viewSize = view.Size;
                    _checkerSprite.Origin = new(res.X / 2f, res.Y / 2f);
                    _checkerSprite.TextureRect = new SFML.Graphics.IntRect(0, 0, (int)res.X, (int)res.Y);
                    _checkerSprite.Position = view.Center;
                    _checkerSprite.Rotation = view.Rotation;
                    _checkerSprite.Scale = new(viewSize.X / res.X, viewSize.Y / res.Y);
                    _renderer.Draw(_checkerSprite);
                }
            }

            // 渲染背景
            lock (_bgLock)
            {
                if (_backgroundImageSprite is not null)
                {
                    _renderer.Draw(_backgroundImageSprite);
                }
            }

            // 渲染坐标轴
            if (_showAxis)
            {
                _renderer.Draw(_axisVertices);
            }

            Spine.SpineObject.DebugDisplayScale = _vmMain.VisualSettingsViewModel.UseAbsoluteDebugSize
                ? 1f / Math.Max(_renderer.Zoom, 0.001f)
                : 1f;

            var rendererBounds = _renderer.GetAbsBounds();

            // 渲染 Spine
            lock (_models.Lock)
            {
                for (int i = _models.Count - 1; i >= 0; i--)
                {
                    if (_cancelToken?.IsCancellationRequested ?? true) break; // 提前中止

                    var sp = _models[i];
                    if (!sp.IsShown || _renderSelectedOnly && !sp.IsSelected)
                        continue;

                    // 判断是否可视, 不可视则跳过渲染
                    var bounds = sp.GetCurrentBounds();
                    if (!bounds.IntersectsWith(rendererBounds))
                        continue;

                    // 高亮选中对象, 绘制一个半透明背景
                    if (_highlightSelectedModel && sp.IsSelected)
                    {
                        var rc = sp.GetCurrentBounds().ToFloatRect();
                        _selectedBackgroundVertices[0] = new(new(rc.Left, rc.Top), _selectedBackgroundColor);
                        _selectedBackgroundVertices[1] = new(new(rc.Left + rc.Width, rc.Top), _selectedBackgroundColor);
                        _selectedBackgroundVertices[2] = new(new(rc.Left + rc.Width, rc.Top + rc.Height), _selectedBackgroundColor);
                        _selectedBackgroundVertices[3] = new(new(rc.Left, rc.Top + rc.Height), _selectedBackgroundColor);
                        _renderer.Draw(_selectedBackgroundVertices);
                    }

                    // 仅在预览画面临时启用调试模式
                    sp.EnableDebug = true;
                    _renderer.Draw(sp);
                    sp.EnableDebug = false;
                }
            }

            // 显示内容
            _renderer.Display();

            // 帧数加一
            _accumFpsCount++;
        }

        private void WallpaperRenderTask()
        {
            try
            {
                _wallpaperRenderer.SetActive(true);
                while (!_cancelToken?.IsCancellationRequested ?? false)
                {
                    if (!_wallpaperView)
                    {
                        Thread.Sleep(10);
                        continue;
                    }

                    // 同步视图
                    using var view = _renderer.GetView();
                    _wallpaperRenderer.SetView(view);

                    // 清除背景
                    _wallpaperRenderer.Clear(_backgroundColor);

                    // 渲染背景
                    lock (_bgLock)
                    {
                        if (_backgroundImageSprite is not null)
                        {
                            _wallpaperRenderer.Draw(_backgroundImageSprite);
                        }
                    }

                    var rendererBounds = _wallpaperRenderer.GetAbsBounds();

                    // 渲染 Spine
                    lock (_models.Lock)
                    {
                        for (int i = _models.Count - 1; i >= 0; i--)
                        {
                            if (_cancelToken?.IsCancellationRequested ?? true)
                                break; // 提前中止

                            var sp = _models[i];
                            if (!sp.IsShown || _renderSelectedOnly && !sp.IsSelected)
                                continue;

                            // 判断是否可视, 不可视则跳过渲染
                            var bounds = sp.GetCurrentBounds();
                            if (!bounds.IntersectsWith(rendererBounds))
                                continue;

                            _wallpaperRenderer.Draw(sp);
                        }
                    }

                    // 显示渲染
                    _wallpaperRenderer.Display();

                    // 帧数加一
                    lock (_accumWallpaperFpsCountLock) _accumWallpaperFpsCount++;
                }
            }
            catch (Exception ex)
            {
                _logger.Debug(ex.ToString());
                _logger.Fatal("Wallpaper render task stopped, {0}", ex.Message);
                MessagePopupService.Error(ex.ToString());
            }
            finally
            {
                _wallpaperRenderer.SetActive(false);
            }
        }

        public RendererWorkspaceConfigModel WorkspaceConfig
        {
            get
            {
                return new()
                {
                    ResolutionX = ResolutionX,
                    ResolutionY = ResolutionY,
                    CenterX = CenterX,
                    CenterY = CenterY,
                    Zoom = Zoom,
                    Rotation = Rotation,
                    FlipX = FlipX,
                    FlipY = FlipY,
                    Speed = Speed,
                    ShowAxis = ShowAxis,
                    BackgroundColor = BackgroundColor,
                    BackgroundImagePath = BackgroundImagePath,
                    BackgroundImageMode = BackgroundImageMode,
                };
            }
            set
            {
                SetResolution(value.ResolutionX, value.ResolutionY);
                CenterX = value.CenterX;
                CenterY = value.CenterY;
                Zoom = value.Zoom;
                Rotation = value.Rotation;
                FlipX = value.FlipX;
                FlipY = value.FlipY;
                Speed = value.Speed;
                ShowAxis = value.ShowAxis;
                BackgroundColor = value.BackgroundColor;
                BackgroundImagePath = value.BackgroundImagePath;
                BackgroundImageMode = value.BackgroundImageMode;
            }
        }
    }
}
