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
        /// 根据常用 skel 和 atlas 文件后缀返回 skel 文件路径对应的 atlas 文件路径
        /// </summary>
        /// <exception cref="InvalidOperationException">未匹配到任何 skel 后缀时</exception>
        public static string GetPossibleAtlasPath(string skelPath)
        {
            var (skelSuffix, atlasSuffix) = PossibleSuffixMapping.First(kv => skelPath.EndsWith(kv.Key, StringComparison.OrdinalIgnoreCase));
            var basePath = skelPath.Substring(0, skelPath.Length - skelSuffix.Length);
            var atlasPath = basePath + atlasSuffix;
            return atlasPath;
        }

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
                        atlasPath = GetPossibleAtlasPath(skelPath);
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

            // 初始化皮肤加载情况, 不需要记录 default 的值
            _skinLoadStatus = _data.Skins.Select(it => it.Name).Where(it => it != "default").ToDictionary(it => it, it => false);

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
        public bool DebugMeshes { get; set; }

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
        public static SFML.Graphics.Color MeshLineColor { get; set; } = new(255, 163, 0, 128);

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
            _circlePointShape.Radius = radius;
            target.Draw(_circlePointShape);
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
                        uvs = regionAttachment.GetUVs(slot);
                        tintR *= regionAttachment.R;
                        tintG *= regionAttachment.G;
                        tintB *= regionAttachment.B;
                        tintA *= regionAttachment.A;

                        // NOTE: RenderObject 的获取要在 ComputeWorldVertices 发生之后, 否则可能存在某些 Region 尚未被赋值产生 null 引用报错
                        texture = regionAttachment.GetRendererObject(slot);
                        break;
                    case IMeshAttachment meshAttachment:
                        worldVerticesLength = meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                        worldVertices = _worldVertices;
                        triangles = meshAttachment.Triangles;
                        trianglesLength = triangles.Length;
                        uvs = meshAttachment.GetUVs(slot);
                        tintR *= meshAttachment.R;
                        tintG *= meshAttachment.G;
                        tintB *= meshAttachment.B;
                        tintA *= meshAttachment.A;
                        texture = meshAttachment.GetRendererObject(slot);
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

            if (DebugMeshes)
            {
                vt.Color = MeshLineColor;
                foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled))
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

                            vt.Position.X = _worldVertices[idx0];
                            vt.Position.Y = _worldVertices[idx0 + 1];
                            _lineVertices.AddVertex(vt);

                            vt.Position.X = _worldVertices[idx1];
                            vt.Position.Y = _worldVertices[idx1 + 1];
                            _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                            vt.Position.X = _worldVertices[idx2];
                            vt.Position.Y = _worldVertices[idx2 + 1];
                            _lineVertices.AddVertex(vt); _lineVertices.AddVertex(vt);

                            vt.Position.X = _worldVertices[idx0];
                            vt.Position.Y = _worldVertices[idx0 + 1];
                            _lineVertices.AddVertex(vt);
                        }
                    }
                }
            }

            if (DebugMeshHulls)
            {
                vt.Color = AttachmentLineColor;
                foreach (var slot in _skeleton.IterDrawOrder().Where(s => s.A > 0 && s.Bone.Active && !s.Disabled))
                {
                    if (slot.Attachment is IMeshAttachment meshAttachment)
                    {
                        meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);

                        var hullLength = meshAttachment.HullLength;
                        if (hullLength < 4) continue;

                        vt.Position.X = _worldVertices[0];
                        vt.Position.Y = _worldVertices[1];
                        _lineVertices.AddVertex(vt);

                        for (int i = 2; i < hullLength - 1; i += 2)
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
                        uvs = regionAttachment.GetUVs(slot);
                        tintR *= regionAttachment.R;
                        tintG *= regionAttachment.G;
                        tintB *= regionAttachment.B;
                        tintA *= regionAttachment.A;

                        // NOTE: RenderObject 的获取要在 ComputeWorldVertices 发生之后, 否则可能存在某些 Region 尚未被赋值产生 null 引用报错
                        states.Texture = regionAttachment.GetRendererObject(slot);
                        break;
                    case IMeshAttachment meshAttachment:
                        worldVerticesLength = meshAttachment.ComputeWorldVertices(slot, ref _worldVertices);
                        worldVertices = _worldVertices;
                        triangles = meshAttachment.Triangles;
                        trianglesLength = triangles.Length;
                        uvs = meshAttachment.GetUVs(slot);
                        tintR *= meshAttachment.R;
                        tintG *= meshAttachment.G;
                        tintB *= meshAttachment.B;
                        tintA *= meshAttachment.A;
                        states.Texture = meshAttachment.GetRendererObject(slot);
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
                // XXX: 快速预览模式下, 当列表快速切换预览对象时, 高频触发 SFMLVertexBuffer.Dispose 方法时
                // 有概率导致程序卡死后直接退出, 稳定复现, 但是经过测试此处不主动 Dispose 并未造成内存泄漏, 故注释掉
                _data.Dispose();
                //_triangleVertices.Dispose();
                //_lineVertices.Dispose();
                //_rectLineVertices.Dispose();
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
