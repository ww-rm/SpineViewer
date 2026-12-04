using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using NLog;
using Spine;
using Spine.Interfaces;
using SpineViewer.Extensions;

namespace SpineViewer.Models
{
    /// <summary>
    /// 线程安全的模型对象类
    /// </summary>
    public class SpineObjectModel : ObservableObject, SFML.Graphics.Drawable, IDisposable
    {
        /// <summary>
        /// 一些加载默认选项
        /// </summary>
        public static SpineObjectLoadOptions LoadOptions => _loadOptions;
        private static readonly SpineObjectLoadOptions _loadOptions = new();

        /// <summary>
        /// 日志器
        /// </summary>
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        private readonly object _lock = new();
        private readonly SpineObject _spineObject;

        private readonly ImmutableArray<string> _skins;
        private readonly ImmutableArray<string> _slots;
        private readonly ImmutableArray<string> _animations;

        /// <summary>
        /// 构造函数, 可能会抛出异常
        /// </summary>
        public SpineObjectModel(string skelPath, string? atlasPath = "")
        {
            _spineObject = new(skelPath, atlasPath)
            {
                UsePma = _loadOptions.UsePma,
                DebugTexture = _loadOptions.DebugTexture,
                DebugBounds = _loadOptions.DebugBounds,
                DebugRegions = _loadOptions.DebugRegions,
                DebugMeshHulls = _loadOptions.DebugMeshHulls,
                DebugMeshes = _loadOptions.DebugMeshes,
                DebugBoundingBoxes = _loadOptions.DebugBoundingBoxes,
                DebugPaths = _loadOptions.DebugPaths,
                DebugPoints = _loadOptions.DebugPoints,
                DebugClippings = _loadOptions.DebugClippings
            };

            // 如果纹理加载未被禁用且未能加载, 则覆盖首选项, 强制开启调试输出
            if (!SpineObjectData.DisableAtlasLoading && !_spineObject.IsAtlasLoaded)
            {
                _spineObject.DebugTexture = false;
                _spineObject.DebugBounds = true;
                _spineObject.DebugRegions = true;
                _spineObject.DebugMeshes = true;
            }

            _skins = _spineObject.Data.Skins.Select(v => v.Name).ToImmutableArray();
            _slots = _spineObject.Skeleton.Slots.Select(v => v.Name).ToImmutableArray();
            _animations = _spineObject.Data.Animations.Select(v => v.Name).ToImmutableArray();

            // 默认自带一个动画
            if (_spineObject.Data.Animations.Length > 0)
                _spineObject.AnimationState.SetAnimation(0, _spineObject.Data.Animations[0], true);
        }

        /// <summary>
        /// 从工作区配置进行构造
        /// </summary>
        public SpineObjectModel(SpineObjectWorkspaceConfigModel cfg)
        {
            _spineObject = new(cfg.SkelPath, cfg.AtlasPath);
            _skins = _spineObject.Data.Skins.Select(v => v.Name).ToImmutableArray();
            _slots = _spineObject.Skeleton.Slots.Select(v => v.Name).ToImmutableArray();
            _animations = _spineObject.Data.Animations.Select(v => v.Name).ToImmutableArray();
            ObjectConfig = cfg.ObjectConfig;
            _isShown = cfg.IsShown;
        }

        #region 参数面板实现

        public SpineVersion Version => _spineObject.Version;

        public string AssetsDir => _spineObject.AssetsDir;

        public string SkelPath => _spineObject.SkelPath;

        public string? AtlasPath => _spineObject.AtlasPath;

        public string Name => _spineObject.Name;

        public string FileVersion => _spineObject.Data.SkeletonVersion;

        public bool IsSelected
        {
            get { lock (_lock) return _isSelected; }
            set { lock (_lock) SetProperty(ref _isSelected, value); }
        }
        private bool _isSelected = false;

        public bool IsShown
        {
            get { lock (_lock) return _isShown; }
            set { lock (_lock) SetProperty(ref _isShown, value); }
        }
        private bool _isShown = _loadOptions.IsShown;

        public bool UsePma
        {
            get { lock (_lock) return _spineObject.UsePma; }
            set { lock (_lock) SetProperty(_spineObject.UsePma, value, v => _spineObject.UsePma = v); }
        }

        public ISkeleton.Physics Physics
        {
            get { lock (_lock) return _spineObject.Physics; }
            set { lock (_lock) SetProperty(_spineObject.Physics, value, v => _spineObject.Physics = v); }
        }

        public float TimeScale
        {
            get { lock (_lock) return _spineObject.AnimationState.TimeScale; }
            set { lock (_lock) SetProperty(_spineObject.AnimationState.TimeScale, Math.Clamp(value, 0.01f, 100f), v => _spineObject.AnimationState.TimeScale = v); }
        }

        /// <summary>
        /// 缩放倍数, 绝对值大小, 两个方向大小不一致时返回 -1, 设置时不会影响正负号
        /// </summary>
        public float Scale
        {
            get
            {
                lock (_lock)
                {
                    var x = Math.Abs(_spineObject.Skeleton.ScaleX);
                    var y = Math.Abs(_spineObject.Skeleton.ScaleY);
                    return Math.Abs(x - y) < 1e-6 ? x : -1;
                }
            }
            set
            {
                lock (_lock)
                {
                    value = Math.Clamp(value, 0.001f, 1000f);
                    _spineObject.Skeleton.ScaleX = value * Math.Sign(_spineObject.Skeleton.ScaleX);
                    _spineObject.Skeleton.ScaleY = value * Math.Sign(_spineObject.Skeleton.ScaleY);
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// 水平翻转
        /// </summary>
        public bool FlipX
        {
            get { lock (_lock) return _spineObject.Skeleton.ScaleX < 0; }
            set { lock (_lock) SetProperty(_spineObject.Skeleton.ScaleX < 0, value, v => _spineObject.Skeleton.ScaleX *= -1); }
        }

        /// <summary>
        /// 垂直翻转
        /// </summary>
        public bool FlipY
        {
            get { lock (_lock) return _spineObject.Skeleton.ScaleY < 0; }
            set { lock (_lock) SetProperty(_spineObject.Skeleton.ScaleY < 0, value, v => _spineObject.Skeleton.ScaleY *= -1); }
        }

        public float X
        {
            get { lock (_lock) return _spineObject.Skeleton.X; }
            set { lock (_lock) SetProperty(_spineObject.Skeleton.X, value, v => _spineObject.Skeleton.X = v); }
        }

        public float Y
        {
            get { lock (_lock) return _spineObject.Skeleton.Y; }
            set { lock (_lock) SetProperty(_spineObject.Skeleton.Y, value, v => _spineObject.Skeleton.Y = v); }
        }

        public ImmutableArray<string> Skins => _skins;

        public bool GetSkinStatus(string skinName)
        {
            lock (_lock) return _spineObject.GetSkinStatus(skinName);
        }

        public bool SetSkinStatus(string skinName, bool status)
        {
            lock (_lock) return _spineObject.SetSkinStatus(skinName, status);
        }

        public ImmutableArray<string> Slots => _slots;

        public bool GetSlotVisible(string slotName)
        {
            lock (_lock) return _spineObject.GetSlotVisible(slotName);
        }

        public bool SetSlotVisible(string slotName, bool visible)
        {
            lock (_lock) return _spineObject.SetSlotVisible(slotName, visible);
        }

        public ImmutableArray<string> Animations => _animations;

        public float GetAnimationDuration(string name)
        {
            if (_spineObject.Data.AnimationsByName.TryGetValue(name, out var ani))
                return ani.Duration;
            return 0f;
        }

        public string? GetAnimation(int index)
        {
            lock (_lock) return _spineObject.AnimationState.GetCurrent(index)?.Animation.Name;
        }

        /// <summary>
        /// 在指定轨道上设置循环动画, 会忽略不存在的动画
        /// </summary>
        public void SetAnimation(int index, string name)
        {
            float lastTimeScale = 1f;
            float lastAlpha = 1f;
            lock (_lock)
            {
                if (_spineObject.Data.AnimationsByName.ContainsKey(name))
                {
                    // 需要记录之前的轨道属性值并还原
                    if (_spineObject.AnimationState.GetCurrent(index) is ITrackEntry entry)
                    {
                        lastTimeScale = entry.TimeScale;
                        lastAlpha = entry.Alpha;
                    }
                    entry = _spineObject.AnimationState.SetAnimation(index, name, true);
                    entry.TimeScale = lastTimeScale;
                    entry.Alpha = lastAlpha;

                    if (_spineObject.Version == SpineVersion.V34)
                    {
                        _spineObject.Skeleton.SetSlotsToSetupPose();
                    }
                    _spineObject.Update(0);
                }
            }
        }

        public float GetTrackTimeScale(int index)
        {
            lock (_lock) return _spineObject.AnimationState.GetCurrent(index)?.TimeScale ?? 1;
        }

        public void SetTrackTimeScale(int index, float scale)
        {
            lock (_lock)
            {
                if (_spineObject.AnimationState.GetCurrent(index) is ITrackEntry entry)
                {
                    entry.TimeScale = Math.Clamp(scale, 0.01f, 100f);
                }
            }
        }

        public float GetTrackAlpha(int index)
        {
            lock (_lock) return _spineObject.AnimationState.GetCurrent(index)?.Alpha ?? 1;
        }

        public void SetTrackAlpha(int index, float alpha)
        {
            lock (_lock)
            {
                if (_spineObject.AnimationState.GetCurrent(index) is ITrackEntry entry)
                {
                    entry.Alpha = Math.Clamp(alpha, 0f, 1f);
                }
            }
        }

        public int[] GetTrackIndices()
        {
            lock (_lock)
            {
                List<int> indices = [];
                int idx = 0;
                foreach (var e in _spineObject.AnimationState.IterTracks())
                {
                    if (e is not null) indices.Add(idx);
                    idx++;
                }
                return indices.ToArray();
            }
        }

        public void ClearTrack(int index)
        {
            lock (_lock) _spineObject.AnimationState.ClearTrack(index);
        }

        public void ResetAnimationsTime()
        {
            lock (_lock) _spineObject.ResetAnimationsTime();
        }

        public bool EnableDebug
        {
            get { lock (_lock) return _spineObject.EnableDebug; }
            set { lock (_lock) SetProperty(_spineObject.EnableDebug, value, v => _spineObject.EnableDebug = v); }
        }

        public bool DebugTexture
        {
            get { lock (_lock) return _spineObject.DebugTexture; }
            set { lock (_lock) SetProperty(_spineObject.DebugTexture, value, v => _spineObject.DebugTexture = v); }
        }

        public bool DebugBounds
        {
            get { lock (_lock) return _spineObject.DebugBounds; }
            set { lock (_lock) SetProperty(_spineObject.DebugBounds, value, v => _spineObject.DebugBounds = v); }
        }

        public bool DebugBones
        {
            get { lock (_lock) return _spineObject.DebugBones; }
            set { lock (_lock) SetProperty(_spineObject.DebugBones, value, v => _spineObject.DebugBones = v); }
        }

        public bool DebugRegions
        {
            get { lock (_lock) return _spineObject.DebugRegions; }
            set { lock (_lock) SetProperty(_spineObject.DebugRegions, value, v => _spineObject.DebugRegions = v); }
        }

        public bool DebugMeshHulls
        {
            get { lock (_lock) return _spineObject.DebugMeshHulls; }
            set { lock (_lock) SetProperty(_spineObject.DebugMeshHulls, value, v => _spineObject.DebugMeshHulls = v); }
        }

        public bool DebugMeshes
        {
            get { lock (_lock) return _spineObject.DebugMeshes; }
            set { lock (_lock) SetProperty(_spineObject.DebugMeshes, value, v => _spineObject.DebugMeshes = v); }
        }

        public bool DebugBoundingBoxes
        {
            get { lock (_lock) return _spineObject.DebugBoundingBoxes; }
            set { lock (_lock) SetProperty(_spineObject.DebugBoundingBoxes, value, v => _spineObject.DebugBoundingBoxes = v); }
        }

        public bool DebugPaths
        {
            get { lock (_lock) return _spineObject.DebugPaths; }
            set { lock (_lock) SetProperty(_spineObject.DebugPaths, value, v => _spineObject.DebugPaths = v); }
        }

        public bool DebugPoints
        {
            get { lock (_lock) return _spineObject.DebugPoints; }
            set { lock (_lock) SetProperty(_spineObject.DebugPoints, value, v => _spineObject.DebugPoints = v); }
        }

        public bool DebugClippings
        {
            get { lock (_lock) return _spineObject.DebugClippings; }
            set { lock (_lock) SetProperty(_spineObject.DebugClippings, value, v => _spineObject.DebugClippings = v); }
        }

        #endregion

        public void SetTextureSmooth(bool smooth)
        {
            lock (_lock) _spineObject.SetTextureSmooth(smooth);
        }

        public void Update(float delta)
        {
            lock (_lock) _spineObject.Update(delta);
        }

        /// <summary>
        /// 获取一个独立的内部对象, 继承所有状态
        /// </summary>
        public SpineObject GetSpineObject(bool keepTrackTime = false)
        {
            lock (_lock) return _spineObject.Copy(keepTrackTime);
        }

        /// <summary>
        /// 获取当前状态包围盒
        /// </summary>
        public Rect GetCurrentBounds()
        {
            lock (_lock) return _spineObject.GetCurrentBounds();
        }

        /// <summary>
        /// 当前悬停高亮的插槽名称
        /// </summary>
        public string? HoveredSlotName
        {
            get { lock (_lock) return _spineObject.HoveredSlotName; }
            set { lock (_lock) _spineObject.HoveredSlotName = value; }
        }

        /// <summary>
        /// 当前选中高亮的插槽名称集合
        /// </summary>
        public string[] SelectedSlotNames
        {
            get { lock (_lock) return _spineObject.SelectedSlotNames; }
            set { lock (_lock) _spineObject.SelectedSlotNames = value ?? []; }
        }

        /// <summary>
        /// 命中检测
        /// </summary>
        public bool HitTest(float x, float y)
        {
            lock (_lock) return _spineObject.Skeleton.HitTest(x, y);
        }

        /// <summary>
        /// 快速命中检测，返回最顶层命中的插槽名称
        /// </summary>
        public string? HitTestSlot(float x, float y)
        {
            lock (_lock) return _spineObject.Skeleton.HitTestSlot(x, y);
        }

        public SpineObjectConfigModel ObjectConfig
        {
            get
            {
                lock (_lock)
                {
                    SpineObjectConfigModel config = new()
                    {
                        Scale = Math.Abs(_spineObject.Skeleton.ScaleX),
                        FlipX = _spineObject.Skeleton.ScaleX < 0,
                        FlipY = _spineObject.Skeleton.ScaleY < 0,
                        X = _spineObject.Skeleton.X,
                        Y = _spineObject.Skeleton.Y,

                        UsePma = _spineObject.UsePma,
                        Physics = _spineObject.Physics.ToString(),
                        TimeScale = _spineObject.AnimationState.TimeScale,

                        DebugTexture = _spineObject.DebugTexture,
                        DebugBounds = _spineObject.DebugBounds,
                        DebugBones = _spineObject.DebugBones,
                        DebugRegions = _spineObject.DebugRegions,
                        DebugMeshHulls = _spineObject.DebugMeshHulls,
                        DebugMeshes = _spineObject.DebugMeshes,
                        DebugBoundingBoxes = _spineObject.DebugBoundingBoxes,
                        DebugPaths = _spineObject.DebugPaths,
                        DebugPoints = _spineObject.DebugPoints,
                        DebugClippings = _spineObject.DebugClippings
                    };

                    config.LoadedSkins.AddRange(_spineObject.Data.Skins.Select(it => it.Name).Where(_spineObject.GetSkinStatus));

                    config.DisabledSlots = _spineObject.Skeleton.Slots.Where(it => it.Disabled).Select(it => it.Name).ToList();

                    // XXX: 处理空动画
                    foreach (var tr in _spineObject.AnimationState.IterTracks())
                    {
                        if (tr is not null)
                        {
                            config.Animations.Add(new()
                            {
                                AnimationName = tr.Animation.Name,
                                TimeScale = tr.TimeScale,
                                Alpha = tr.Alpha
                            });
                        }
                        else
                        {
                            config.Animations.Add(null);
                        }
                    }

                    return config;
                }
            }
            set => ApplyObjectConfig(value);
        }

        public void ApplyObjectConfig(SpineObjectConfigModel m, SpineObjectConfigApplyFlag flag = SpineObjectConfigApplyFlag.All)
        {
            lock (_lock)
            {
                if (flag == SpineObjectConfigApplyFlag.All)
                {
                    _spineObject.Skeleton.ScaleX = m.Scale;
                    _spineObject.Skeleton.ScaleY = m.Scale;
                    OnPropertyChanged(nameof(Scale));
                    SetProperty(_spineObject.Skeleton.ScaleX < 0, m.FlipX, v => _spineObject.Skeleton.ScaleX *= -1, nameof(FlipX));
                    SetProperty(_spineObject.Skeleton.ScaleY < 0, m.FlipY, v => _spineObject.Skeleton.ScaleY *= -1, nameof(FlipY));
                    SetProperty(_spineObject.Skeleton.X, m.X, v => _spineObject.Skeleton.X = v, nameof(X));
                    SetProperty(_spineObject.Skeleton.Y, m.Y, v => _spineObject.Skeleton.Y = v, nameof(Y));
                    SetProperty(_spineObject.UsePma, m.UsePma, v => _spineObject.UsePma = v, nameof(UsePma));
                    SetProperty(_spineObject.Physics, Enum.Parse<ISkeleton.Physics>(m.Physics ?? "Update", true), v => _spineObject.Physics = v, nameof(Physics));
                    SetProperty(_spineObject.AnimationState.TimeScale, m.TimeScale, v => _spineObject.AnimationState.TimeScale = v, nameof(TimeScale));
                }

                if (flag.HasFlag(SpineObjectConfigApplyFlag.Skin))
                {
                    foreach (var name in _spineObject.Data.Skins.Select(v => v.Name).Except(m.LoadedSkins))
                        _spineObject.SetSkinStatus(name, false);
                    foreach (var name in m.LoadedSkins)
                        _spineObject.SetSkinStatus(name, true);
                }

                if (flag.HasFlag(SpineObjectConfigApplyFlag.SlotVisibility))
                {
                    foreach (var slotName in m.DisabledSlots)
                        _spineObject.SetSlotVisible(slotName, false);
                }

                if (flag == SpineObjectConfigApplyFlag.All)
                {
                    // XXX: 处理空动画
                    _spineObject.AnimationState.ClearTracks();
                    int trackIndex = 0;
                    foreach (var trConfig in m.Animations)
                    {
                        if (trConfig is not null && !string.IsNullOrEmpty(trConfig.AnimationName))
                        {
                            var tr = _spineObject.AnimationState.SetAnimation(trackIndex, trConfig.AnimationName, true);
                            tr.TimeScale = trConfig.TimeScale;
                            tr.Alpha = trConfig.Alpha;
                        }
                        trackIndex++;
                    }

                    // XXX(#105): 部分 3.4.02 版本模型在设置动画后出现附件残留, 因此强制进行一次 Setup
                    if (_spineObject.Version == SpineVersion.V34)
                    {
                        _spineObject.Skeleton.SetSlotsToSetupPose();
                    }

                    SetProperty(_spineObject.DebugTexture, m.DebugTexture, v => _spineObject.DebugTexture = v, nameof(DebugTexture));
                    SetProperty(_spineObject.DebugBounds, m.DebugBounds, v => _spineObject.DebugBounds = v, nameof(DebugBounds));
                    SetProperty(_spineObject.DebugBones, m.DebugBones, v => _spineObject.DebugBones = v, nameof(DebugBones));
                    SetProperty(_spineObject.DebugRegions, m.DebugRegions, v => _spineObject.DebugRegions = v, nameof(DebugRegions));
                    SetProperty(_spineObject.DebugMeshHulls, m.DebugMeshHulls, v => _spineObject.DebugMeshHulls = v, nameof(DebugMeshHulls));
                    SetProperty(_spineObject.DebugMeshes, m.DebugMeshes, v => _spineObject.DebugMeshes = v, nameof(DebugMeshes));
                    SetProperty(_spineObject.DebugBoundingBoxes, m.DebugBoundingBoxes, v => _spineObject.DebugBoundingBoxes = v, nameof(DebugBoundingBoxes));
                    SetProperty(_spineObject.DebugPaths, m.DebugPaths, v => _spineObject.DebugPaths = v, nameof(DebugPaths));
                    SetProperty(_spineObject.DebugPoints, m.DebugPoints, v => _spineObject.DebugPoints = v, nameof(DebugPoints));
                    SetProperty(_spineObject.DebugClippings, m.DebugClippings, v => _spineObject.DebugClippings = v, nameof(DebugClippings));
                }
            }
        }

        public SpineObjectWorkspaceConfigModel WorkspaceConfig
        {
            get
            {
                return new()
                {
                    SkelPath = SkelPath,
                    AtlasPath = AtlasPath,
                    IsShown = IsShown,
                    ObjectConfig = ObjectConfig
                };
            }
        }

        #region SFML.Graphics.Drawable 接口实现

        public void Draw(SFML.Graphics.RenderTarget target, SFML.Graphics.RenderStates states)
        {
            lock (_lock) _spineObject.Draw(target, states);
        }

        #endregion

        #region IDisposable 接口实现

        private bool _disposed = false;

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            if (disposing)
            {
                _spineObject.Dispose();
            }
            _disposed = true;
        }

        ~SpineObjectModel()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            if (_disposed)
            {
                GC.SuppressFinalize(this);
            }
        }

        #endregion
    }

    /// <summary>
    /// 可选的应用部分模型参数项
    /// </summary>
    [Flags]
    public enum SpineObjectConfigApplyFlag
    {
        Skin = 1,
        SlotVisibility = 2,
        All = Skin | SlotVisibility,
    }

    public class SpineObjectLoadOptions
    {
        public bool IsShown { get; set; } = true;
        public bool UsePma { get; set; }
        public bool DebugTexture { get; set; } = true;
        public bool DebugBounds { get; set; }
        public bool DebugBones { get; set; }
        public bool DebugRegions { get; set; }
        public bool DebugMeshHulls { get; set; }
        public bool DebugMeshes { get; set; } = true;
        public bool DebugBoundingBoxes { get; set; }
        public bool DebugPaths { get; set; }
        public bool DebugPoints { get; set; }
        public bool DebugClippings { get; set; }
    }
}
