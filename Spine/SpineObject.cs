using NLog;
using Spine.Implementations;
using Spine.Interfaces;
using Spine.Interfaces.Attachments;
using Spine.Utils;
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;


namespace Spine
{
    public class SpineObject : SFML.Graphics.Drawable, IDisposable
    {
        /// <summary>
        /// 可能的 skel 和 atlas 文件后缀, key 是 skel 后缀, value 是对应的可能的 atlas 后缀
        /// </summary>
        public static readonly FrozenDictionary<string, string> PossibleSuffixMapping = new Dictionary<string, string>()
        {
            [".skel"] = ".atlas",
            [".skel.bytes"] = ".atlas.txt",
            [".json"] = ".atlas",
        }.ToFrozenDictionary();

        /// <summary>
        /// 日志器
        /// </summary>
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        protected readonly SpineObjectData _data;
        protected readonly ISkeleton _skeleton;
        protected readonly IAnimationState _animationState;
        protected readonly ISkeletonClipping _clippingForTexDraw;
        protected readonly ISkeletonClipping _clippingForIterDraw;

        /// <summary>
        /// 皮肤加载情况, 不含 default 皮肤
        /// </summary>
        protected readonly Dictionary<string, bool> _skinLoadStatus;

        /// <summary>
        /// 构造 Spine 对象实例, 构造失败会抛出异常
        /// </summary>
        /// <param name="skelPath">skel 文件路径</param>
        /// <param name="atlasPath">atlas 文件路径, 为空字符串时会根据 <paramref name="skelPath"/> 进行自动检测, 为 <c>null</c> 则不加载纹理</param>
        /// <param name="version">要使用的运行时版本, 为空时会自动检测</param>
        public SpineObject(string skelPath, string? atlasPath = "", SpineVersion? version = null, TextureLoader? textureLoader = null)
        {
            if (string.IsNullOrWhiteSpace(skelPath)) throw new ArgumentException(skelPath, nameof(skelPath));
            if (!File.Exists(skelPath)) throw new FileNotFoundException($"{nameof(skelPath)} not found", skelPath);
            textureLoader ??= TextureLoader.DefaultLoader;

            SkelPath = Path.GetFullPath(skelPath);
            AssetsDir = Directory.GetParent(skelPath).FullName;
            Name = Path.GetFileNameWithoutExtension(skelPath);

            if (atlasPath is not null)
            {
                if (string.IsNullOrWhiteSpace(atlasPath))
                {
                    try
                    {
                        var (skelSuffix, atlasSuffix) = PossibleSuffixMapping.First(kv => skelPath.EndsWith(kv.Key, StringComparison.OrdinalIgnoreCase));
                        var basePath = skelPath.Substring(0, skelPath.Length - skelSuffix.Length);
                        atlasPath = basePath + atlasSuffix;
                    }
                    catch (InvalidOperationException)
                    {
                        throw new KeyNotFoundException($"Unrecognized skel file suffix");
                    }
                }
                AtlasPath = Path.GetFullPath(atlasPath);
            }

            // 自动检测版本, 可能会抛出异常
            if (version is null)
            {
                try
                {
                    version = SpineVersion.GetVersion(skelPath);
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex.ToString());
                    _logger.Warn("Failed to detect version for skel {0}, try all available versions", skelPath);
                }
            }

            if (version is null)
            {
                // 从高版本向低版本逐一尝试
                foreach (var v in SpineVersion.RegisteredVersions.OrderDescending())
                {
                    try
                    {
                        _data = SpineObjectData.New(v, skelPath, atlasPath, textureLoader);
                        Version = v;
                        break;
                    }
                    catch
                    {
                        continue;
                    }
                }

                // 依然加载不成功就只能报错
                if (_data is null || Version is null)
                    throw new InvalidDataException($"Failed to load spine by existed versions");
            }
            else
            {
                // 根据版本实例化对象
                Version = version;
                try
                {
                    _data = SpineObjectData.New(Version, skelPath, atlasPath, textureLoader);
                }
                catch (Exception ex)
                {
                    // 此处要跳过 New 反射的那一层报错
                    var innerEx = ex.InnerException;
                    throw new InvalidDataException($"Failed to load spine with version '{version}' --> {innerEx?.Message}", innerEx);
                }
            }

            // 创建状态实例
            _skeleton = _data.CreateSkeleton();
            _animationState = _data.CreateAnimationState();
            _clippingForTexDraw = _data.CreateSkeletonClipping();
            _clippingForIterDraw = _data.CreateSkeletonClipping();

            // 挂载一个空皮肤
            _skeleton.Skin = _data.CreateSkin(Guid.NewGuid().ToString());

            // 初始化皮肤加载情况, 不需要记录 default 的值；若有皮肤则默认打开第一个
            _skinLoadStatus = _data.Skins.Select(it => it.Name).Where(it => it != "default").ToDictionary(it => it, it => false);
            if (_skinLoadStatus.Count > 0)
            {
                var firstSkin = _skinLoadStatus.Keys.First();
                _skinLoadStatus[firstSkin] = true;
                ReloadSkins();
            }

            // 必须更新一次, 否则部分内部参数还未生成
            Update(0);
        }

        /// <summary>
        /// 拷贝构造函数, 共用同一份资源数据, 可选是否保留除动画以外的实例属性状态, 与原对象拥有不同的 <c><see cref="ID"/></c>
        /// </summary>
        public SpineObject(SpineObject other, bool keepStates = false)
        {
            // 拷贝基本信息
            SkelPath = other.SkelPath;
            AssetsDir = other.AssetsDir;
            Name = other.Name;
            AtlasPath = other.AtlasPath;
            Version = other.Version;

            // 拷贝数据并且增加引用计数
            _data = other._data;
            _data.IncRef();

            // 新的实例
            _skeleton = _data.CreateSkeleton();
            _animationState = _data.CreateAnimationState();
            _clippingForTexDraw = _data.CreateSkeletonClipping();
            _clippingForIterDraw = _data.CreateSkeletonClipping();

            // 挂载一个空皮肤
            _skeleton.Skin = _data.CreateSkin(Guid.NewGuid().ToString());

            // 初始化皮肤加载情况, 不需要记录 default 的值
            _skinLoadStatus = _data.Skins.Select(it => it.Name).Where(it => it != "default").ToDictionary(it => it, it => false);

            if (keepStates)
            {
                // 拷贝骨骼状态
                _skeleton.X = other._skeleton.X;
                _skeleton.Y = other._skeleton.Y;
                _skeleton.ScaleX = other._skeleton.ScaleX;
                _skeleton.ScaleY = other._skeleton.ScaleY;

                // 拷贝渲染设置
                UsePma = other.UsePma;
                Physics = other.Physics;
                _animationState.TimeScale = other._animationState.TimeScale;

                // 拷贝皮肤加载情况
                _skinLoadStatus = other._skinLoadStatus.ToDictionary();
                ReloadSkins();

                // XXX(#105): 已去除插槽附件拷贝
                // 拷贝插槽属性值
                for (int i = 0; i < other._skeleton.Slots.Length; i++)
                {
                    _skeleton.Slots[i].Disabled = other._skeleton.Slots[i].Disabled;
                }

                // 拷贝调试属性
                EnableDebug = other.EnableDebug;
                DebugTexture = other.DebugTexture;
                DebugBounds = other.DebugBounds;
                DebugBones = other.DebugBones;
                DebugRegions = other.DebugRegions;
                DebugMeshHulls = other.DebugMeshHulls;
                DebugMeshes = other.DebugMeshes;
                DebugBoundingBoxes = other.DebugBoundingBoxes;
                DebugPaths = other.DebugPaths;
                DebugPoints = other.DebugPoints;
                DebugClippings = other.DebugClippings;
            }

            // 必须更新一次, 否则部分内部参数还未生成
            Update(0);
        }

        /// <summary>
        /// 数据对象
        /// </summary>
        public ISpineObjectData Data => _data;

        /// <summary>
        /// Skeleton 对象
        /// </summary>
        public ISkeleton Skeleton => _skeleton;

        /// <summary>
        /// AnimationState 对象
        /// </summary>
        public IAnimationState AnimationState => _animationState;

        /// <summary>
        /// 获取加载时用的版本
        /// </summary>
        public SpineVersion Version { get; }

        /// <summary>
        /// 资源所在完整目录
        /// </summary>
        public string AssetsDir { get; }

        /// <summary>
        /// skel 文件完整路径
        /// </summary>
        public string SkelPath { get; }

        /// <summary>
        /// atlas 文件完整路径
        /// </summary>
        public string? AtlasPath { get; }

        /// <summary>
        /// 名称
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// atlas 是否成功加载
        /// </summary>
        public bool IsAtlasLoaded { get => _data.IsAtlasLoaded; }

        /// <summary>
        /// 是否使用预乘 Alpha
        /// </summary>
        public bool UsePma { get; set; }

        /// <summary>
        /// 物理约束更新方式
        /// </summary>
        public ISkeleton.Physics Physics { get; set; } = ISkeleton.Physics.Update;

        /// <summary>
        /// 启用渲染调试, 将会使所有 <c>DebugXXX</c> 属性生效
        /// </summary>
        public bool EnableDebug { get; set; }

        /// <summary>
        /// 显示纹理
        /// </summary>
        public bool DebugTexture { get; set; } = true;

        /// <summary>
        /// 显示包围盒
        /// </summary>
        public bool DebugBounds { get; set; }

        /// <summary>
        /// 显示骨骼
        /// </summary>
        public bool DebugBones { get; set; }

        /// <summary>
        /// 显示区域附件边框
        /// </summary>
        public bool DebugRegions { get; set; }

        /// <summary>
        /// 显示网格附件边框线
        /// </summary>
        public bool DebugMeshHulls { get; set; }

        /// <summary>
        /// 显示网格附件网格线
        /// </summary>
        public bool DebugMeshes { get; set; } = true;

        /// <summary>
        /// 显示碰撞盒附件边框线
        /// </summary>
        public bool DebugBoundingBoxes { get; set; }

        /// <summary>
        /// 显示路径附件网格线
        /// </summary>
        public bool DebugPaths { get; set; }

        /// <summary>
        /// 显示点附件
        /// </summary>
        public bool DebugPoints { get; set; }

        /// <summary>
        /// 显示剪裁附件网格线
        /// </summary>
        public bool DebugClippings { get; set; }

        /// <summary>
        /// 获取插槽可见性, 如果不存在则默认返回 false
        /// </summary>
        public bool GetSlotVisible(string slotName)
        {
            if (_skeleton.SlotsByName.TryGetValue(slotName, out var slot))
                return !slot.Disabled;
            return false;
        }

        /// <summary>
        /// 设置插槽可见性, 插槽不可见后将不会在任何渲染中出现, 插槽不存在则忽略操作
        /// </summary>
        /// <returns>操作是否成功, 插槽不存在则返回 false</returns>
        public bool SetSlotVisible(string slotName, bool visible)
        {
            if (_skeleton.SlotsByName.TryGetValue(slotName, out var slot))
            {
                slot.Disabled = !visible;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 查询皮肤加载状态, 皮肤不存在时返回 false
        /// </summary>
        public bool GetSkinStatus(string name) => name == "default" || _skinLoadStatus.TryGetValue(name, out var status) && status;

        /// <summary>
        /// 设置皮肤加载状态, 忽略不存在的皮肤
        /// </summary>
        /// <returns>是否操作成功</returns>
        public bool SetSkinStatus(string name, bool status)
        {
            if (!_skinLoadStatus.ContainsKey(name)) return false;
            _skinLoadStatus[name] = status;
            ReloadSkins();
            return true;
        }

        /// <summary>
        /// 刷新已加载皮肤
        /// </summary>
        /// <summary>
        /// 即时切换当前模型所有已加载纹理的平滑采样（true=Bilinear，false=Nearest 像素风）
        /// </summary>
        public void SetTextureSmooth(bool smooth)
        {
            foreach (var slot in _skeleton.Slots)
            {
                switch (slot.Attachment)
                {
                    case IRegionAttachment ra when ra.RendererObject is SFML.Graphics.Texture rt:
                        rt.Smooth = smooth;
                        break;
                    case IMeshAttachment ma when ma.RendererObject is SFML.Graphics.Texture mt:
                        mt.Smooth = smooth;
                        break;
                }
            }
        }

        public void ReloadSkins()
        {
            var skin = _skeleton.Skin ??= _data.CreateSkin(Guid.NewGuid().ToString());
            skin.Clear();
            foreach (var (name, _) in _skinLoadStatus.Where(e => e.Value)) 
                skin.AddSkin(_data.SkinsByName[name]);
            _skeleton.SetSlotsToSetupPose();
            _skeleton.UpdateCache();
        }

        /// <summary>
        /// 更新状态, 按顺序调用动画状态更新并应用到骨骼上更新
        /// </summary>
        public void Update(float delta)
        {
            _animationState.Update(delta);
            _animationState.Apply(_skeleton);
            _skeleton.Update(delta);
            _skeleton.UpdateWorldTransform(Physics);
        }

        #region SFML.Graphics.Drawable 接口实现

        /// <summary>
        /// 包围盒颜色
        /// </summary>
        public static SFML.Graphics.Color BoundsColor { get; set; } = new(120, 200, 0);

        /// <summary>
        /// 骨骼点颜色
        /// </summary>
        public static SFML.Graphics.Color BonePointColor { get; set; } = new(0, 255, 0);

        /// <summary>
        /// 骨骼线颜色
        /// </summary>
        public static SFML.Graphics.Color BoneLineColor { get; set; } = new(255, 0, 0);

        /// <summary>
        /// 网格线颜色
        /// </summary>
        public static SFML.Graphics.Color MeshLineColor { get; set; } = new(255, 163, 0, 200);

        /// <summary>
        /// 调试线与节点缩放倍率（用于屏幕绝对大小模式，1.0 表示跟随世界缩放）
        /// </summary>
        public static float DebugDisplayScale { get; set; } = 1.0f;

        /// <summary>
        /// 网格线粗度
        /// </summary>
        public static float MeshLineThickness { get; set; } = 1.5f;

        /// <summary>
        /// 是否显示网格节点圆
        /// </summary>
        public static bool ShowMeshNodes { get; set; } = true;

        /// <summary>
        /// 网格节点圆直径
        /// </summary>
        public static float MeshNodeDiameter { get; set; } = 6.0f;

        /// <summary>
        /// 网格节点描边厚度
        /// </summary>
        public static float MeshNodeOutlineThickness { get; set; } = 1.5f;

        /// <summary>
        /// 网格节点描边颜色（支持透明度）
        /// </summary>
        public static SFML.Graphics.Color MeshNodeOutlineColor { get; set; } = new(255, 255, 255, 220);

        /// <summary>
        /// 网格节点填充颜色（支持透明度）
        /// </summary>
        public static SFML.Graphics.Color MeshNodeFillColor { get; set; } = new(0, 180, 255, 180);

        /// <summary>
        /// MeshHull 轮廓线颜色（渲染层级高于 Meshes）
        /// </summary>
        public static SFML.Graphics.Color MeshHullLineColor { get; set; } = new(0, 220, 255, 220);

        /// <summary>
        /// MeshHull 轮廓线粗度
        /// </summary>
        public static float MeshHullLineThickness { get; set; } = 2.0f;

        /// <summary>
        /// 鼠标悬停插槽描边颜色
        /// </summary>
        public static SFML.Graphics.Color HoverSlotOutlineColor { get; set; } = new(0, 255, 0, 230);

        /// <summary>
        /// 鼠标悬停插槽描边粗度
        /// </summary>
        public static float HoverSlotOutlineThickness { get; set; } = 3.0f;

        /// <summary>
        /// 选中插槽填充颜色（支持透明度）
        /// </summary>
        public static SFML.Graphics.Color SelectedSlotFillColor { get; set; } = new(0, 160, 255, 90);

        /// <summary>
        /// 选中插槽描边颜色（支持透明度）
        /// </summary>
        public static SFML.Graphics.Color SelectedSlotOutlineColor { get; set; } = new(0, 160, 255, 240);

        /// <summary>
        /// 选中插槽描边粗度
        /// </summary>
        public static float SelectedSlotOutlineThickness { get; set; } = 2.5f;

        /// <summary>
        /// 选中图层的网格线颜色
        /// </summary>
        public static SFML.Graphics.Color SelectedMeshLineColor { get; set; } = new(255, 80, 120, 230);

        /// <summary>
        /// 选中图层的网格线粗度
        /// </summary>
        public static float SelectedMeshLineThickness { get; set; } = 2.0f;

        /// <summary>
        /// 选中图层的网格节点圆直径
        /// </summary>
        public static float SelectedMeshNodeDiameter { get; set; } = 7.0f;

        /// <summary>
        /// 选中图层的网格节点描边厚度
        /// </summary>
        public static float SelectedMeshNodeOutlineThickness { get; set; } = 1.5f;

        /// <summary>
        /// 选中图层的网格节点描边颜色
        /// </summary>
        public static SFML.Graphics.Color SelectedMeshNodeOutlineColor { get; set; } = new(255, 255, 255, 240);

        /// <summary>
        /// 选中图层的网格节点填充颜色
        /// </summary>
        public static SFML.Graphics.Color SelectedMeshNodeFillColor { get; set; } = new(255, 60, 100, 220);

        /// <summary>
        /// 当前悬停高亮的插槽名称
        /// </summary>
        public string? HoveredSlotName { get; set; }

        /// <summary>
        /// 当前选中的插槽名称集合
        /// </summary>
        public string[] SelectedSlotNames { get; set; } = [];

        /// <summary>
        /// 附件边框线颜色
        /// </summary>
        public static SFML.Graphics.Color AttachmentLineColor { get; set; } = new(0, 0, 255, 128);

        /// <summary>
        /// 剪裁附件边框线颜色
        /// </summary>
        public static SFML.Graphics.Color ClippingLineColor { get; set; } = new(204, 0, 0);

        /// <summary>
        /// spine 顶点坐标缓冲区
        /// </summary>
        protected float[] _worldVertices = new float[1024];

        /// <summary>
        /// 三角形顶点缓冲区
        /// </summary>
        protected readonly SFMLVertexBuffer _triangleVertices = new(
            1024, 
            SFML.Graphics.PrimitiveType.Triangles, 
            SFML.Graphics.VertexBuffer.UsageSpecifier.Dynamic
        );

        /// <summary>
        /// 无面积线条缓冲区
        /// </summary>
        protected readonly SFMLVertexBuffer _lineVertices = new(
            1024, 
            SFML.Graphics.PrimitiveType.Lines,
            SFML.Graphics.VertexBuffer.UsageSpecifier.Dynamic
        );

        /// <summary>
        /// 有宽度线条缓冲区, 需要通过 <see cref="AddRectLine"/> 添加顶点
        /// </summary>
        protected readonly SFMLVertexBuffer _rectLineVertices = new(
            1024, 
            SFML.Graphics.PrimitiveType.Quads,
            SFML.Graphics.VertexBuffer.UsageSpecifier.Dynamic
        );

        /// <summary>
        /// 选中插槽填充三角形缓冲区
        /// </summary>
        protected readonly SFMLVertexBuffer _highlightFillVertices = new(
            512,
            SFML.Graphics.PrimitiveType.Triangles,
            SFML.Graphics.VertexBuffer.UsageSpecifier.Dynamic
        );

        /// <summary>
        /// 有半径圆点临时缓存对象
        /// </summary>
        private readonly SFML.Graphics.CircleShape _circlePointShape = new();

        /// <summary>
        /// 绘制有半径的实心圆点, 随模型一起缩放大小
        /// </summary>
        protected void DrawCirclePoint(SFML.Graphics.RenderTarget target, SFML.System.Vector2f p, SFML.Graphics.Color color, float radius = 1)
        {
            _circlePointShape.Origin = new(radius, radius);
            _circlePointShape.Position = p;
            _circlePointShape.FillColor = color;
            _circlePointShape.OutlineThickness = 0;
            _circlePointShape.Radius = radius;
            target.Draw(_circlePointShape);
        }

        protected void DrawStyledCircleNode(SFML.Graphics.RenderTarget target, SFML.System.Vector2f p, float diameter, SFML.Graphics.Color fillColor, SFML.Graphics.Color outlineColor, float outlineThickness)
        {
            float radius = Math.Max(0.5f, diameter / 2f);
            _circlePointShape.Origin = new(radius, radius);
            _circlePointShape.Position = p;
            _circlePointShape.Radius = radius;
            _circlePointShape.FillColor = fillColor;
            _circlePointShape.OutlineColor = outlineColor;
            _circlePointShape.OutlineThickness = Math.Max(0f, outlineThickness);
            target.Draw(_circlePointShape);
        }

        protected void AddStyledSegment(SFML.System.Vector2f p1, SFML.System.Vector2f p2, SFML.Graphics.Color color, float thickness)
        {
            if (thickness <= 1.05f)
            {
                _lineVertices.AddVertex(new SFML.Graphics.Vertex(p1, color));
                _lineVertices.AddVertex(new SFML.Graphics.Vertex(p2, color));
            }
            else
            {
                AddRectLine(p1, p2, color, thickness);
            }
        }

        protected void DrawSlotHighlight(SFML.Graphics.RenderTarget target, ISlot slot, SFML.Graphics.Color? fillColor, SFML.Graphics.Color outlineColor, float outlineThickness)
        {
            if (slot.Disabled || slot.A <= 0 || !slot.Bone.Active) return;

            // 优先使用基于纹理透明度的精细轮廓着色器（贴合非透明像素边缘，不遮挡背后图层）
            var shader = SFMLShader.SlotHighlight;
            if (shader is not null)
            {
                float[]? uvs = null;
                int[]? tris = null;
                SFML.Graphics.Texture? tex = null;

                switch (slot.Attachment)
                {
                    case IRegionAttachment ra:
                        ra.ComputeWorldVertices(slot, ref _worldVertices);
                        tris = ra.Triangles;
                        uvs = ra.UVs;
                        tex = ra.RendererObject;
                        break;
                    case IMeshAttachment ma:
                        ma.ComputeWorldVertices(slot, ref _worldVertices);
                        tris = ma.Triangles;
                        uvs = ma.UVs;
                        tex = ma.RendererObject;
                        break;
                }

                if (tex is not null && tris is not null && uvs is not null)
                {
                    uint texW = tex.Size.X;
                    uint texH = tex.Size.Y;
                    _highlightFillVertices.Clear();
                    SFML.Graphics.Vertex v = new() { Color = SFML.Graphics.Color.White };
                    for (int i = 0; i < tris.Length; i++)
                    {
                        int idx = tris[i] << 1;
                        v.Position.X = _worldVertices[idx];
                        v.Position.Y = _worldVertices[idx + 1];
                        v.TexCoords.X = uvs[idx] * texW;
                        v.TexCoords.Y = uvs[idx + 1] * texH;
                        _highlightFillVertices.AddVertex(v);
                    }

                    var fc = fillColor ?? SFML.Graphics.Color.Transparent;
                    shader.SetUniform("t", SFML.Graphics.Shader.CurrentTexture);
                    shader.SetUniform("texSize", new SFML.Graphics.Glsl.Vec2(texW, texH));
                    shader.SetUniform("outlinePx", Math.Max(0f, outlineThickness));
                    shader.SetUniform("outlineColor", new SFML.Graphics.Glsl.Vec4(outlineColor.R / 255f, outlineColor.G / 255f, outlineColor.B / 255f, outlineColor.A / 255f));
                    shader.SetUniform("fillColor", new SFML.Graphics.Glsl.Vec4(fc.R / 255f, fc.G / 255f, fc.B / 255f, fc.A / 255f));
                    shader.SetUniform("alphaThreshold", 0.08f);

                    var st = new SFML.Graphics.RenderStates(SFMLBlendMode.NormalPma, SFML.Graphics.Transform.Identity, tex, shader);
                    target.Draw(_highlightFillVertices, st);
                    return;
                }
            }

            // 无纹理或着色器不可用时回退至多边形轮廓绘制
            _highlightFillVertices.Clear();
            _lineVertices.Clear();
            _rectLineVertices.Clear();

            switch (slot.Attachment)
            {
                case IRegionAttachment regionAttachment:
                    regionAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                    if (fillColor is SFML.Graphics.Color fc)
                    {
                        var tris = regionAttachment.Triangles;
                        for (int i = 0; i < tris.Length; i++)
                        {
                            int idx = tris[i] << 1;
                            _highlightFillVertices.AddVertex(new SFML.Graphics.Vertex(new(_worldVertices[idx], _worldVertices[idx + 1]), fc));
                        }
                    }
                    AddStyledSegment(new(_worldVertices[0], _worldVertices[1]), new(_worldVertices[2], _worldVertices[3]), outlineColor, outlineThickness);
                    AddStyledSegment(new(_worldVertices[2], _worldVertices[3]), new(_worldVertices[4], _worldVertices[5]), outlineColor, outlineThickness);
                    AddStyledSegment(new(_worldVertices[4], _worldVertices[5]), new(_worldVertices[6], _worldVertices[7]), outlineColor, outlineThickness);
                    AddStyledSegment(new(_worldVertices[6], _worldVertices[7]), new(_worldVertices[0], _worldVertices[1]), outlineColor, outlineThickness);
                    break;

                case IMeshAttachment meshAttachment:
                    int vLen = meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                    if (fillColor is SFML.Graphics.Color mfc)
                    {
                        var tris = meshAttachment.Triangles;
                        for (int i = 0; i < tris.Length; i++)
                        {
                            int idx = tris[i] << 1;
                            _highlightFillVertices.AddVertex(new SFML.Graphics.Vertex(new(_worldVertices[idx], _worldVertices[idx + 1]), mfc));
                        }
                    }
                    int hullLen = meshAttachment.HullLength;
                    if (hullLen >= 4)
                    {
                        for (int i = 0; i < hullLen - 2; i += 2)
                        {
                            AddStyledSegment(
                                new(_worldVertices[i], _worldVertices[i + 1]),
                                new(_worldVertices[i + 2], _worldVertices[i + 3]),
                                outlineColor,
                                outlineThickness);
                        }
                        AddStyledSegment(
                            new(_worldVertices[hullLen - 2], _worldVertices[hullLen - 1]),
                            new(_worldVertices[0], _worldVertices[1]),
                            outlineColor,
                            outlineThickness);
                    }
                    else if (vLen >= 4)
                    {
                        var tris = meshAttachment.Triangles;
                        for (int i = 0; i + 2 < tris.Length; i += 3)
                        {
                            int idx0 = tris[i] << 1;
                            int idx1 = tris[i + 1] << 1;
                            int idx2 = tris[i + 2] << 1;
                            AddStyledSegment(new(_worldVertices[idx0], _worldVertices[idx0 + 1]), new(_worldVertices[idx1], _worldVertices[idx1 + 1]), outlineColor, outlineThickness);
                            AddStyledSegment(new(_worldVertices[idx1], _worldVertices[idx1 + 1]), new(_worldVertices[idx2], _worldVertices[idx2 + 1]), outlineColor, outlineThickness);
                            AddStyledSegment(new(_worldVertices[idx2], _worldVertices[idx2 + 1]), new(_worldVertices[idx0], _worldVertices[idx0 + 1]), outlineColor, outlineThickness);
                        }
                    }
                    break;
            }

            if (fillColor.HasValue)
                target.Draw(_highlightFillVertices);
            target.Draw(_lineVertices);
            target.Draw(_rectLineVertices);
        }

        /// <summary>
        /// 绘制有宽度的实心线, 会随模型一起缩放粗细, 顶点被存储在 <see cref="_rectLineVertices"/> 数组内
        /// </summary>
        protected void AddRectLine(SFML.System.Vector2f p1, SFML.System.Vector2f p2, SFML.Graphics.Color color, float width = 1)
        {
            var dx = p2.X - p1.X;
            var dy = p2.Y - p1.Y;
            var dt = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dt == 0) return;

            var cosTheta = -dy / dt;
            var sinTheta = dx / dt;
            var halfWidth = width / 2;
            var t = new SFML.System.Vector2f(halfWidth * cosTheta, halfWidth * sinTheta);
            var v = new SFML.Graphics.Vertex() { Color = color };

            v.Position = p1 + t; _rectLineVertices.AddVertex(v);
            v.Position = p2 + t; _rectLineVertices.AddVertex(v);
            v.Position = p2 - t; _rectLineVertices.AddVertex(v);
            v.Position = p1 - t; _rectLineVertices.AddVertex(v);
        }

        /// <summary>
        /// 渲染纹理 (正常渲染)
        /// </summary>
        protected void DrawTexture(SFML.Graphics.RenderTarget target, SFML.Graphics.RenderStates states)
        {
            states.Texture = null;
            states.Shader = UsePma ? SFMLShader.VertexAlphaPma : SFMLShader.VertexAlpha;

            _triangleVertices.Clear();
            _clippingForTexDraw.ClipEnd();
            foreach (var slot in _skeleton.IterDrawOrder())
            {
                if (slot.A <= 0 || !slot.Bone.Active || slot.Disabled)
                {
                    _clippingForTexDraw.ClipEnd(slot);
                    continue;
                }

                var attachment = slot.Attachment;

                float[] worldVertices;                          // 顶点世界坐标数组, 连续的 [x0, y0, x1, y1, ...] 坐标值
                int worldVerticesLength;                        // 顶点数组的长度
                int[] triangles;                                // 三角形索引, 从顶点坐标数组取的时候要乘以 2, 最大值是 worldVerticesCount - 1
                int trianglesLength;                            // 三角形索引数组长度
                float[] uvs;                                    // 纹理坐标数组, 连续的 [u0, v0, u1, v1, ...] 坐标值, 长度和顶点数组相同

                float tintR = _skeleton.R * slot.R;
                float tintG = _skeleton.G * slot.G;
                float tintB = _skeleton.B * slot.B;
                float tintA = _skeleton.A * slot.A;

                SFML.Graphics.Texture? texture;

                switch (attachment)
                {
                    case IRegionAttachment regionAttachment:
                        worldVerticesLength = regionAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                        worldVertices = _worldVertices;
                        triangles = regionAttachment.Triangles;
                        trianglesLength = triangles.Length;
                        uvs = regionAttachment.UVs;
                        tintR *= regionAttachment.R;
                        tintG *= regionAttachment.G;
                        tintB *= regionAttachment.B;
                        tintA *= regionAttachment.A;

                        // NOTE: RenderObject 的获取要在 ComputeWorldVertices 发生之后, 否则可能存在某些 Region 尚未被赋值产生 null 引用报错
                        texture = regionAttachment.RendererObject;
                        break;
                    case IMeshAttachment meshAttachment:
                        worldVerticesLength = meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                        worldVertices = _worldVertices;
                        triangles = meshAttachment.Triangles;
                        trianglesLength = triangles.Length;
                        uvs = meshAttachment.UVs;
                        tintR *= meshAttachment.R;
                        tintG *= meshAttachment.G;
                        tintB *= meshAttachment.B;
                        tintA *= meshAttachment.A;
                        texture = meshAttachment.RendererObject;
                        break;
                    case IClippingAttachment clippingAttachment:
                        _clippingForTexDraw.ClipStart(slot, clippingAttachment);
                        continue;
                    default:
                        _clippingForTexDraw.ClipEnd(slot);
                        continue;
                }

                // 纹理或者混合模式发生变化则记录状态
                var blendMode = slot.Blend;
                states.Texture ??= texture;
                if (states.BlendMode != blendMode || states.Texture != texture)
                {
                    _triangleVertices.AddStates(states);
                    states.BlendMode = blendMode;
                    states.Texture = texture;
                }

                if (_clippingForTexDraw.IsClipping)
                {
                    _clippingForTexDraw.ClipTriangles(worldVertices, worldVerticesLength, triangles, trianglesLength, uvs);
                    worldVertices = _clippingForTexDraw.ClippedVertices;
                    worldVerticesLength = _clippingForTexDraw.ClippedVerticesLength;
                    triangles = _clippingForTexDraw.ClippedTriangles;
                    trianglesLength = _clippingForTexDraw.ClippedTrianglesLength;
                    uvs = _clippingForTexDraw.ClippedUVs;
                }

                SFML.Graphics.Vertex vt = new()
                {
                    Color = new(
                        (byte)(tintR * 255),
                        (byte)(tintG * 255),
                        (byte)(tintB * 255),
                        (byte)(tintA * 255)
                    )
                };

                if (texture?.Size is SFML.System.Vector2u texSize)
                {
                    uint texW = texSize.X;
                    uint texH = texSize.Y;

                    for (uint i = 0; i < trianglesLength; i++)
                    {
                        var index = triangles[i] << 1;
                        vt.Position.X = worldVertices[index];
                        vt.Position.Y = worldVertices[index + 1];
                        vt.TexCoords.X = uvs[index] * texW;
                        vt.TexCoords.Y = uvs[index + 1] * texH;
                        _triangleVertices.AddVertex(vt);
                    }
                }
                else
                {
                    for (uint i = 0; i < trianglesLength; i++)
                    {
                        var index = triangles[i] << 1;
                        vt.Position.X = worldVertices[index];
                        vt.Position.Y = worldVertices[index + 1];
                        _triangleVertices.AddVertex(vt);
                    }
                }

                _clippingForTexDraw.ClipEnd(slot);
            }

            target.Draw(_triangleVertices, states);
        }

        /// <summary>
        /// 渲染调试内容
        /// </summary>
        protected void DrawNonTexture(SFML.Graphics.RenderTarget target)
        {
            _lineVertices.Clear();
            _rectLineVertices.Clear();
            SFML.Graphics.Vertex vt = new();

            if (DebugRegions)
            {
                vt.Color = AttachmentLineColor;
                foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled))
                {
                    if (slot.Attachment is IRegionAttachment regionAttachment)
                    {
                        regionAttachment.ComputeWorldVertices(slot, ref _worldVertices);

                        vt.Position.X = _worldVertices[0];
                        vt.Position.Y = _worldVertices[1];
                        _lineVertices.AddVertex(vt);

                        vt.Position.X = _worldVertices[2];
                        vt.Position.Y = _worldVertices[3];
                        _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                        vt.Position.X = _worldVertices[4];
                        vt.Position.Y = _worldVertices[5];
                        _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                        vt.Position.X = _worldVertices[6];
                        vt.Position.Y = _worldVertices[7];
                        _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                        vt.Position.X = _worldVertices[0];
                        vt.Position.Y = _worldVertices[1];
                        _lineVertices.AddVertex(vt);
                    }
                }
            }

            // 先输出 DebugRegions
            target.Draw(_lineVertices);
            target.Draw(_rectLineVertices);
            _lineVertices.Clear();
            _rectLineVertices.Clear();

            var selectedSlotSet = SelectedSlotNames is { Length: > 0 }
                ? new HashSet<string>(SelectedSlotNames)
                : null;

            // 1) Meshes 线条 + 节点圆（渲染在 MeshHulls 之下；被隐藏的插槽不渲染；选中插槽使用独立配色且置顶）
            if (DebugMeshes)
            {
                var dScale = Math.Max(0.01f, DebugDisplayScale);
                var meshLineColor = MeshLineColor;
                var meshLineThickness = MeshLineThickness * dScale;
                var showNodes = ShowMeshNodes;
                var nodeDiameter = MeshNodeDiameter * dScale;
                var nodeFill = MeshNodeFillColor;
                var nodeOutline = MeshNodeOutlineColor;
                var nodeOutlineThick = MeshNodeOutlineThickness * dScale;

                // 1a) 未选中可见插槽的网格线
                if (meshLineThickness > 0f)
                {
                    foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled))
                    {
                        if (selectedSlotSet is not null && selectedSlotSet.Contains(slot.Name)) continue;
                        if (slot.Attachment is IMeshAttachment meshAttachment)
                        {
                            meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                            var triangles = meshAttachment.Triangles;
                            for (int i = 0; i < triangles.Length - 2; i += 3)
                            {
                                var idx0 = triangles[i] << 1;
                                var idx1 = triangles[i + 1] << 1;
                                var idx2 = triangles[i + 2] << 1;
                                var p0 = new SFML.System.Vector2f(_worldVertices[idx0], _worldVertices[idx0 + 1]);
                                var p1 = new SFML.System.Vector2f(_worldVertices[idx1], _worldVertices[idx1 + 1]);
                                var p2 = new SFML.System.Vector2f(_worldVertices[idx2], _worldVertices[idx2 + 1]);
                                AddStyledSegment(p0, p1, meshLineColor, meshLineThickness);
                                AddStyledSegment(p1, p2, meshLineColor, meshLineThickness);
                                AddStyledSegment(p2, p0, meshLineColor, meshLineThickness);
                            }
                        }
                    }

                    target.Draw(_lineVertices);
                    target.Draw(_rectLineVertices);
                    _lineVertices.Clear();
                    _rectLineVertices.Clear();
                }

                // 1b) 未选中可见插槽的节点圆
                if (showNodes && nodeDiameter > 0f)
                {
                    foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled))
                    {
                        if (selectedSlotSet is not null && selectedSlotSet.Contains(slot.Name)) continue;
                        if (slot.Attachment is IMeshAttachment meshAttachment)
                        {
                            int vLen = meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                            for (int i = 0; i + 1 < vLen; i += 2)
                            {
                                DrawStyledCircleNode(
                                    target,
                                    new(_worldVertices[i], _worldVertices[i + 1]),
                                    nodeDiameter,
                                    nodeFill,
                                    nodeOutline,
                                    nodeOutlineThick);
                            }
                        }
                    }
                }

                // 1c) 选中可见插槽的网格线与节点圆（独立配色，渲染在未选中网格之上）
                if (selectedSlotSet is not null)
                {
                    var selLineColor = SelectedMeshLineColor;
                    var selLineThick = SelectedMeshLineThickness * dScale;
                    if (selLineThick > 0f)
                    {
                        foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled && selectedSlotSet.Contains(s.Name)))
                        {
                            if (slot.Attachment is IMeshAttachment meshAttachment)
                            {
                                meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                                var triangles = meshAttachment.Triangles;
                                for (int i = 0; i < triangles.Length - 2; i += 3)
                                {
                                    var idx0 = triangles[i] << 1;
                                    var idx1 = triangles[i + 1] << 1;
                                    var idx2 = triangles[i + 2] << 1;
                                    var p0 = new SFML.System.Vector2f(_worldVertices[idx0], _worldVertices[idx0 + 1]);
                                    var p1 = new SFML.System.Vector2f(_worldVertices[idx1], _worldVertices[idx1 + 1]);
                                    var p2 = new SFML.System.Vector2f(_worldVertices[idx2], _worldVertices[idx2 + 1]);
                                    AddStyledSegment(p0, p1, selLineColor, selLineThick);
                                    AddStyledSegment(p1, p2, selLineColor, selLineThick);
                                    AddStyledSegment(p2, p0, selLineColor, selLineThick);
                                }
                            }
                        }

                        target.Draw(_lineVertices);
                        target.Draw(_rectLineVertices);
                        _lineVertices.Clear();
                        _rectLineVertices.Clear();
                    }

                    if (showNodes && SelectedMeshNodeDiameter > 0f)
                    {
                        var selNodeDiam = SelectedMeshNodeDiameter * dScale;
                        var selNodeFill = SelectedMeshNodeFillColor;
                        var selNodeOutline = SelectedMeshNodeOutlineColor;
                        var selNodeOutlineThick = SelectedMeshNodeOutlineThickness * dScale;
                        foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled && selectedSlotSet.Contains(s.Name)))
                        {
                            if (slot.Attachment is IMeshAttachment meshAttachment)
                            {
                                int vLen = meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                                for (int i = 0; i + 1 < vLen; i += 2)
                                {
                                    DrawStyledCircleNode(
                                        target,
                                        new(_worldVertices[i], _worldVertices[i + 1]),
                                        selNodeDiam,
                                        selNodeFill,
                                        selNodeOutline,
                                        selNodeOutlineThick);
                                }
                            }
                        }
                    }
                }
            }

            // 2) MeshHulls 轮廓线（渲染层级高于 Meshes 线条与节点圆）
            if (DebugMeshHulls && MeshHullLineThickness > 0f)
            {
                var hullColor = MeshHullLineColor;
                var hullThickness = MeshHullLineThickness * Math.Max(0.01f, DebugDisplayScale);
                foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled))
                {
                    if (slot.Attachment is IMeshAttachment meshAttachment)
                    {
                        meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);

                        var hullLength = meshAttachment.HullLength;
                        if (hullLength < 4) continue;

                        for (int i = 0; i < hullLength - 2; i += 2)
                        {
                            AddStyledSegment(
                                new(_worldVertices[i], _worldVertices[i + 1]),
                                new(_worldVertices[i + 2], _worldVertices[i + 3]),
                                hullColor,
                                hullThickness);
                        }
                        AddStyledSegment(
                            new(_worldVertices[hullLength - 2], _worldVertices[hullLength - 1]),
                            new(_worldVertices[0], _worldVertices[1]),
                            hullColor,
                            hullThickness);
                    }
                }

                target.Draw(_lineVertices);
                target.Draw(_rectLineVertices);
                _lineVertices.Clear();
                _rectLineVertices.Clear();
            }

            if (DebugBoundingBoxes)
            {
                //throw new NotImplementedException();
            }

            if (DebugPaths)
            {
                //throw new NotImplementedException();
            }

            if (DebugPoints)
            {
                //throw new NotImplementedException();
            }

            if (DebugClippings)
            {
                vt.Color = ClippingLineColor;
                foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled))
                {
                    if (slot.Attachment is IClippingAttachment clippingAttachment)
                    {
                        int length = clippingAttachment.ComputeWorldVertices(slot, ref _worldVertices);

                        vt.Position.X = _worldVertices[0];
                        vt.Position.Y = _worldVertices[1];
                        _lineVertices.AddVertex(vt);

                        for (int i = 2; i < length - 1; i += 2)
                        {
                            vt.Position.X = _worldVertices[i];
                            vt.Position.Y = _worldVertices[i + 1];
                            _lineVertices.AddVertex(vt);
                            _lineVertices.AddVertex(vt);
                        }

                        vt.Position.X = _worldVertices[0];
                        vt.Position.Y = _worldVertices[1];
                        _lineVertices.AddVertex(vt);
                    }
                }
            }

            if (DebugBounds)
            {
                vt.Color = BoundsColor;
                _skeleton.GetBounds(out var x1, out var y1, out var w, out var h);
                var x2 = x1 + w;
                var y2 = y1 + h;

                vt.Position.X = x1;
                vt.Position.Y = y1;
                _lineVertices.AddVertex(vt);

                vt.Position.X = x2;
                vt.Position.Y = y1;
                _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                vt.Position.X = x2;
                vt.Position.Y = y2;
                _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                vt.Position.X = x1;
                vt.Position.Y = y2;
                _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                vt.Position.X = x1;
                vt.Position.Y = y1;
                _lineVertices.AddVertex(vt);
            }

            // 骨骼线放最后画
            if (DebugBones)
            {
                var width = Math.Max(Math.Abs(_skeleton.ScaleX), Math.Abs(_skeleton.ScaleY));
                foreach (var bone in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled).Select(st => st.Bone))
                {
                    var boneLength = bone.Length;
                    var p1 = new SFML.System.Vector2f(bone.WorldX, bone.WorldY);
                    var p2 = new SFML.System.Vector2f(bone.WorldX + boneLength * bone.A, bone.WorldY + boneLength * bone.C);
                    AddRectLine(p1, p2, BoneLineColor, width);
                }
            }

            target.Draw(_lineVertices);
            target.Draw(_rectLineVertices);

            // 骨骼的点最后画, 层级处于骨骼线上面
            if (DebugBones)
            {
                var radius = Math.Max(Math.Abs(_skeleton.ScaleX), Math.Abs(_skeleton.ScaleY));
                foreach (var bone in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled).Select(st => st.Bone))
                {
                    DrawCirclePoint(target, new(bone.WorldX, bone.WorldY), BonePointColor, radius);
                }
            }

            // 选中插槽高亮（填充 + 描边）
            var selectedSlots = SelectedSlotNames;
            if (selectedSlots is { Length: > 0 })
            {
                foreach (var name in selectedSlots)
                {
                    if (_skeleton.SlotsByName.TryGetValue(name, out var slot))
                    {
                        DrawSlotHighlight(target, slot, SelectedSlotFillColor, SelectedSlotOutlineColor, SelectedSlotOutlineThickness);
                    }
                }
            }

            // 鼠标悬停插槽高亮（描边）
            var hoveredName = HoveredSlotName;
            if (!string.IsNullOrEmpty(hoveredName) && _skeleton.SlotsByName.TryGetValue(hoveredName, out var hoveredSlot))
            {
                DrawSlotHighlight(target, hoveredSlot, null, HoverSlotOutlineColor, HoverSlotOutlineThickness);
            }
        }

        /// <summary>
        /// SFML.Graphics.Drawable 接口实现
        /// <para>这个渲染实现绘制出来的像素将是预乘的, 当渲染的背景透明度是 1 时, 则等价于非预乘的结果, 即正常画面, 否则画面偏暗</para>
        /// <para>可以用于 <see cref="SFML.Graphics.RenderWindow"/> 的渲染, 因为直接在窗口上绘制时窗口始终是不透明的</para>
        /// </summary>
        public virtual void Draw(SFML.Graphics.RenderTarget target, SFML.Graphics.RenderStates states)
        {
            if (_disposed) return;

            if (!EnableDebug)
            {
                DrawTexture(target, states);
            }
            else
            {
                if (DebugTexture) DrawTexture(target, states);
                DrawNonTexture(target);
            }
        }

        /// <summary>
        /// <see cref="IterDraw(SFML.Graphics.RenderTexture)"/> 的数量
        /// </summary>
        public virtual int IterDrawCount
        {
            get
            {
                int count = 0;
                foreach (var slot in _skeleton.IterDrawOrder())
                {
                    if (slot.A <= 0 || !slot.Bone.Active || slot.Disabled)
                        continue;
                    switch (slot.Attachment)
                    {
                        case IRegionAttachment:
                        case IMeshAttachment:
                            break;
                        case IClippingAttachment:
                            continue;
                        default:
                            continue;
                    }
                    count++;
                }
                return count;
            }
        }

        /// <summary>
        /// 迭代逐 Slot 渲染, 每个层的结果是预乘的, 且无混合设置, 需要调用方自行管理层混合方式
        /// </summary>
        /// <returns>(Slot, Image) 二元组, 调用方管理 Image 对象生命周期</returns>
        public virtual IEnumerable<(ISlot Slot, SFML.Graphics.Image Image)> IterDraw(SFML.Graphics.RenderTexture target)
        {
            var states = SFML.Graphics.RenderStates.Default;
            states.BlendMode = SFMLBlendMode.NormalPma; // 此处固定使用 Normal 混合, 将像素原样渲染
            states.Texture = null;
            states.Shader = UsePma ? SFMLShader.VertexAlphaPma : SFMLShader.VertexAlpha;

            _clippingForIterDraw.ClipEnd();
            foreach (var slot in _skeleton.IterDrawOrder())
            {
                if (slot.A <= 0 || !slot.Bone.Active || slot.Disabled)
                {
                    _clippingForIterDraw.ClipEnd(slot);
                    continue;
                }

                var attachment = slot.Attachment;

                float[] worldVertices;                          // 顶点世界坐标数组, 连续的 [x0, y0, x1, y1, ...] 坐标值
                int worldVerticesLength;                        // 顶点数组的长度
                int[] triangles;                                // 三角形索引, 从顶点坐标数组取的时候要乘以 2, 最大值是 worldVerticesCount - 1
                int trianglesLength;                            // 三角形索引数组长度
                float[] uvs;                                    // 纹理坐标数组, 连续的 [u0, v0, u1, v1, ...] 坐标值, 长度和顶点数组相同

                float tintR = _skeleton.R * slot.R;
                float tintG = _skeleton.G * slot.G;
                float tintB = _skeleton.B * slot.B;
                float tintA = _skeleton.A * slot.A;

                switch (attachment)
                {
                    case IRegionAttachment regionAttachment:
                        worldVerticesLength = regionAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                        worldVertices = _worldVertices;
                        triangles = regionAttachment.Triangles;
                        trianglesLength = triangles.Length;
                        uvs = regionAttachment.UVs;
                        tintR *= regionAttachment.R;
                        tintG *= regionAttachment.G;
                        tintB *= regionAttachment.B;
                        tintA *= regionAttachment.A;

                        // NOTE: RenderObject 的获取要在 ComputeWorldVertices 发生之后, 否则可能存在某些 Region 尚未被赋值产生 null 引用报错
                        states.Texture = regionAttachment.RendererObject;
                        break;
                    case IMeshAttachment meshAttachment:
                        worldVerticesLength = meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                        worldVertices = _worldVertices;
                        triangles = meshAttachment.Triangles;
                        trianglesLength = triangles.Length;
                        uvs = meshAttachment.UVs;
                        tintR *= meshAttachment.R;
                        tintG *= meshAttachment.G;
                        tintB *= meshAttachment.B;
                        tintA *= meshAttachment.A;
                        states.Texture = meshAttachment.RendererObject;
                        break;
                    case IClippingAttachment clippingAttachment:
                        _clippingForIterDraw.ClipStart(slot, clippingAttachment);
                        continue;
                    default:
                        _clippingForIterDraw.ClipEnd(slot);
                        continue;
                }

                if (_clippingForIterDraw.IsClipping)
                {
                    _clippingForIterDraw.ClipTriangles(worldVertices, worldVerticesLength, triangles, trianglesLength, uvs);
                    worldVertices = _clippingForIterDraw.ClippedVertices;
                    worldVerticesLength = _clippingForIterDraw.ClippedVerticesLength;
                    triangles = _clippingForIterDraw.ClippedTriangles;
                    trianglesLength = _clippingForIterDraw.ClippedTrianglesLength;
                    uvs = _clippingForIterDraw.ClippedUVs;
                }

                // 清空之前的内容
                target.Clear(SFML.Graphics.Color.Transparent);
                _triangleVertices.Clear();

                SFML.Graphics.Vertex vt = new()
                {
                    Color = new(
                        (byte)(tintR * 255),
                        (byte)(tintG * 255),
                        (byte)(tintB * 255),
                        (byte)(tintA * 255)
                    )
                };

                if (states.Texture?.Size is SFML.System.Vector2u texSize)
                {
                    uint texW = texSize.X;
                    uint texH = texSize.Y;

                    for (int i = 0; i < trianglesLength; i++)
                    {
                        var index = triangles[i] << 1;
                        vt.Position.X = worldVertices[index];
                        vt.Position.Y = worldVertices[index + 1];
                        vt.TexCoords.X = uvs[index] * texW;
                        vt.TexCoords.Y = uvs[index + 1] * texH;
                        _triangleVertices.AddVertex(vt);
                    }
                }
                else
                {
                    for (int i = 0; i < trianglesLength; i++)
                    {
                        var index = triangles[i] << 1;
                        vt.Position.X = worldVertices[index];
                        vt.Position.Y = worldVertices[index + 1];
                        _triangleVertices.AddVertex(vt);
                    }
                }

                _clippingForIterDraw.ClipEnd(slot);

                target.Draw(_triangleVertices, states);
                target.Display();
                var img = target.Texture.CopyToImage();
                yield return (slot, img);
            }

        }

        #endregion

        #region IDisposable 接口实现

        private bool _disposed = false;

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            if (disposing)
            {
                _data.Dispose();
                _triangleVertices.Dispose();
                _lineVertices.Dispose();
                _rectLineVertices.Dispose();
                _highlightFillVertices.Dispose();
                _circlePointShape.Dispose();
            }
            _disposed = true;
        }

        ~SpineObject()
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
}
