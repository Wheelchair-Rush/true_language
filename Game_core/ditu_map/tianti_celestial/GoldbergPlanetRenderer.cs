// goldberg_planet 多面体行星（Goldberg 多面体球面 + 经纬纹理球 + 线框 + 悬停面）
// 移植自 diqiu_earth.cs.txt，砍掉经济/舰队/造舰 UI，仅保留：
//   多面体生成、摄像头逻辑(拖拽/缩放/R重置)、经纬地图投影(纹理球+线框)、[ / ] 调整 T 频率
// 用途：天体系统场景中点击行星进入"凝视状态"时的行星渲染器。
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace TrueLanguage.Map.Tiantixiton.Effect
{
    /// <summary>
    /// Goldberg 多面体行星渲染器。
    /// 自包含相机（拖拽旋转/滚轮缩放/R重置）与 T 频率调整（[ 降低, ] 升高）。
    /// 调用方每帧传入行星中心世界坐标，渲染器负责把行星画在凝视视角下。
    /// </summary>
    public class GoldbergPlanetRenderer : IDisposable
    {
        // ==== 相机 ====
        private float _rotY = 0f;
        private float _rotX = 0.3f;
        private bool _dragging;
        private int _lastMouseX, _lastMouseY;
        private float _camDistance = 25f;   // 初始较远（普通球），拉近到 15 以内切换多面体
        private int _lastScrollWheelValue;

        // ==== 渲染资源 ====
        private GoldbergPolyhedron _polyhedron;
        private BasicEffect _effect;            // 线框/悬停面（顶点色）
        private BasicEffect _sphereEffect;      // 经纬纹理球
        private RasterizerState _rasterState;
        private RasterizerState _wireRasterState;
        private Matrix _alignmentRotation = Matrix.Identity;

        // 线框（索引化共享顶点：T=148 时 262 万独立顶点 → 22 万共享顶点 + 索引，传输量大降）
        private VertexBuffer _lineVertexBuffer;
        private IndexBuffer _lineIndexBuffer;
        private int _lineVertexCount;
        private int _lineIndexCount;

        private VertexPositionTexture[] _sphereVertices;
        private short[] _sphereIndices;
        private int _sphereIndexCount;
        private VertexBuffer _sphereVertexBuffer;
        private IndexBuffer _sphereIndexBuffer;
        private Texture2D _earthTexture;

        // ==== 静态缓存（优化进出天体系统的卡顿：地球纹理 8.4MB 解码 + 多面体网格生成很慢，只做一次） ====
        private static Texture2D _cachedEarthTexture;
        private static readonly Dictionary<int, GoldbergPolyhedron> _polyhedronCache = new();

        /// <summary>
        /// 按频率缓存的 GPU mesh（顶点/索引缓冲 + 悬停数据 + 极轴对齐）。
        /// 多面体几何生成 + 线框构建是纯 CPU 大开销（T=148 约 22 万顶点），
        /// 换频率时直接从缓存取，避免每次 Rebuild 卡顿。
        /// </summary>
        private class CachedMesh
        {
            public GoldbergPolyhedron Poly;
            public VertexBuffer LineVB;
            public IndexBuffer LineIB;
            public int LineVertexCount;
            public int LineIndexCount;
            public Vector3[] FaceCentroids;
            public int[] FaceTypes;
            public Matrix AlignmentRotation;
        }
        private static readonly Dictionary<int, CachedMesh> _meshCache = new();

        private Vector3[] _faceCentroids;
        private int[] _faceTypes;
        private int _hoveredFaceIndex = -1;

        // ==== T 频率 ====
        private int _frequency = 7;
        private bool[] _keyStates = new bool[2];

        /// <summary>
        /// LOD：相机距离 ≤ 该值时显示多面体地表（贴地模式），否则只显示普通球。
        /// 15 ≈ 行星半径(1.5)的10倍，接近时即切换。
        /// </summary>
        public float SurfaceLodDistance = 15f;

        /// <summary>
        /// 是否处于"贴地"状态（多面体地表已渲染，地表功能可激活）。
        /// 由 Draw 根据相机距离自动更新。
        /// </summary>
        public bool ShowSurface { get; private set; }

        /// <summary>
        /// 当前相机距离（凝视退出判定用：拉太远自动退出）
        /// </summary>
        public float CameraDistance => _camDistance;

        // ==== 世界位置/半径（由场景设置） ====
        public Vector3 WorldPosition { get; set; } = Vector3.Zero;
        public float WorldRadius { get; set; } = 3f;

        // 前次用于悬停的面列表
        public int HoveredFaceIndex => _hoveredFaceIndex;
        public int Frequency => _frequency;

        /// <summary>当前 T 值（T = 频率²）</summary>
        public int TValue => _frequency * _frequency;

        /// <summary>当前多面体总面数（Goldberg: 10T + 2）</summary>
        public int FaceCount => _polyhedron != null ? _polyhedron.Faces.Count : 0;

        /// <summary>当前多面体顶点数（Goldberg: 10T + 4）</summary>
        public int VertexCount => _polyhedron != null ? _polyhedron.Vertices.Count : 0;

        /// <summary>平均边长（单位球大圆弧长，弧度；× 行星半径 = 实际边长）</summary>
        public double AvgEdgeArc => _polyhedron != null ? _polyhedron.AvgEdgeArc : 0;

        /// <summary>平均面面积（单位球立体角 sr；× 行星半径² = 实际面积）</summary>
        public double AvgFaceArea => _polyhedron != null ? _polyhedron.AvgFaceArea : 0;

        /// <summary>重建（T 频率变化时）——从静态缓存取 mesh，无缓存才构建</summary>
        private void RebuildPolyhedron(GraphicsDevice device)
        {
            ApplyCachedMesh(GetCachedMesh(device, _frequency));
        }

        /// <summary>
        /// 获取指定频率的缓存 mesh（静态缓存：同一频率只构建一次，换频率秒切不卡顿）。
        /// 首次构建会生成多面体几何 + 索引化线框 + 悬停数据，T=148 约需几百 ms（一次性）。
        /// </summary>
        private static CachedMesh GetCachedMesh(GraphicsDevice device, int frequency)
        {
            if (_meshCache.TryGetValue(frequency, out var cached)) return cached;

            var poly = GetPolyhedron(frequency);
            var mesh = new CachedMesh { Poly = poly, AlignmentRotation = ComputePoleAlignment(poly) };

            // ---- 索引化线框：所有面共享顶点（每条边 2 个索引），顶点数 = 多面体顶点数 ----
            var verts = poly.Vertices;
            var faces = poly.Faces;
            int vertCount = verts.Count;
            var lineIndices = new List<int>(vertCount * 3);
            foreach (var face in faces)
            {
                for (int i = 0; i < face.Length; i++)
                {
                    int a = face[i], b = face[(i + 1) % face.Length];
                    lineIndices.Add(a);
                    lineIndices.Add(b);
                }
            }

            // 顶点缓冲（白色；线框色由索引后的顶点色表达——全部白色，悬停面另行着色）
            var lineVerts = new VertexPositionColor[vertCount];
            for (int i = 0; i < vertCount; i++)
                lineVerts[i] = new VertexPositionColor(verts[i], new Color(70, 140, 120));
            mesh.LineVertexCount = vertCount;
            mesh.LineVB = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, vertCount, BufferUsage.None);
            mesh.LineVB.SetData(lineVerts);

            // 索引缓冲（顶点数可能 > 65535 → 用 int）
            mesh.LineIndexCount = lineIndices.Count;
            mesh.LineIB = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, lineIndices.Count, BufferUsage.None);
            mesh.LineIB.SetData(lineIndices.ToArray());

            // 悬停数据：面心（归一化）+ 面类型（五边形=1）
            mesh.FaceCentroids = new Vector3[faces.Count];
            mesh.FaceTypes = new int[faces.Count];
            for (int i = 0; i < faces.Count; i++)
            {
                Vector3 centroid = Vector3.Zero;
                foreach (int vi in faces[i]) centroid += verts[vi];
                mesh.FaceCentroids[i] = Vector3.Normalize(centroid);
                mesh.FaceTypes[i] = faces[i].Length == 5 ? 1 : 0;
            }

            _meshCache[frequency] = mesh;
            return mesh;
        }

        /// <summary>把缓存 mesh 应用到实例字段</summary>
        private void ApplyCachedMesh(CachedMesh mesh)
        {
            _polyhedron = mesh.Poly;
            _lineVertexBuffer = mesh.LineVB;
            _lineIndexBuffer = mesh.LineIB;
            _lineVertexCount = mesh.LineVertexCount;
            _lineIndexCount = mesh.LineIndexCount;
            _faceCentroids = mesh.FaceCentroids;
            _faceTypes = mesh.FaceTypes;
            _alignmentRotation = mesh.AlignmentRotation;
        }

        /// <summary>
        /// 设置 T 频率并重建（1 ≤ freq ≤ MaxFrequency）。
        /// 供场景固定行星/卫星频率用（如行星 148、卫星 40）。
        /// </summary>
        public void SetFrequency(int frequency, GraphicsDevice device)
        {
            frequency = MathHelper.Clamp(frequency, 1, MaxFrequency);
            if (frequency == _frequency && _polyhedron != null) return;
            _frequency = frequency;
            RebuildPolyhedron(device);
        }

        /// <summary>T 频率上限（面数 = 10×freq²+2；freq=148 → 219,042 面）</summary>
        public const int MaxFrequency = 200;

        /// <summary>加载内容（生成多面体、构建网格、加载地球纹理）</summary>
        public void LoadContent(GraphicsDevice device)
        {
            _lastScrollWheelValue = Mouse.GetState().ScrollWheelValue;

            _effect = new BasicEffect(device)
            {
                VertexColorEnabled = true,
                LightingEnabled = false
            };
            _rasterState = new RasterizerState() { CullMode = CullMode.None };
            _wireRasterState = new RasterizerState() { CullMode = CullMode.None };

            ApplyCachedMesh(GetCachedMesh(device, _frequency));
            BuildEarthSphere(device);
        }

        /// <summary>
        /// 获取多面体（静态缓存：同一频率只生成一次，避免每次进入天体系统重新计算）
        /// </summary>
        private static GoldbergPolyhedron GetPolyhedron(int frequency)
        {
            if (!_polyhedronCache.TryGetValue(frequency, out var poly))
            {
                poly = GoldbergPolyhedron.Generate(frequency);
                _polyhedronCache[frequency] = poly;
            }
            return poly;
        }

        /// <summary>
        /// 更新（拖拽旋转 / 滚轮缩放 / R重置 / [ ]调T / 悬停面检测）
        /// </summary>
        public void Update(GameTime gameTime, GraphicsDevice device)
        {
            var ms = Mouse.GetState();
            var ks = Keyboard.GetState();

            // 拖拽旋转
            if (ms.LeftButton == ButtonState.Pressed && !_dragging)
            {
                _dragging = true;
                _lastMouseX = ms.X;
                _lastMouseY = ms.Y;
            }
            if (_dragging)
            {
                _rotY -= (ms.X - _lastMouseX) * 0.005f;
                _rotX += (ms.Y - _lastMouseY) * 0.005f;
                float maxLat = MathF.PI / 2 - 0.01f;
                _rotX = MathHelper.Clamp(_rotX, -maxLat, maxLat);
                _lastMouseX = ms.X;
                _lastMouseY = ms.Y;
            }
            if (ms.LeftButton == ButtonState.Released)
                _dragging = false;

            // R 重置视角
            if (ks.IsKeyDown(Keys.R))
            {
                _rotX = 0.3f;
                _rotY = 0f;
                _camDistance = 25f;
            }

            // [ ] 调整 T 频率
            if (ks.IsKeyDown(Keys.OemOpenBrackets) && !_keyStates[0])
            {
                if (_frequency > 1) { _frequency--; RebuildPolyhedron(device); }
                _keyStates[0] = true;
            }
            else if (!ks.IsKeyDown(Keys.OemOpenBrackets)) { _keyStates[0] = false; }

            if (ks.IsKeyDown(Keys.OemCloseBrackets) && !_keyStates[1])
            {
                if (_frequency < MaxFrequency) { _frequency++; RebuildPolyhedron(device); }
                _keyStates[1] = true;
            }
            else if (!ks.IsKeyDown(Keys.OemCloseBrackets)) { _keyStates[1] = false; }

            // 滚轮缩放
            int scrollDelta = ms.ScrollWheelValue - _lastScrollWheelValue;
            if (scrollDelta != 0)
            {
                _camDistance -= scrollDelta * 0.01f;
                _camDistance = MathHelper.Clamp(_camDistance, 3f, 60f);
            }
            _lastScrollWheelValue = ms.ScrollWheelValue;
        }

        /// <summary>
        /// 更新地表控制（[ / ] 调整 T 频率）。
        /// 统一世界模式下，相机由场景控制，这里只保留 T 频率调整（无需每帧调用的拖拽/缩放）。
        /// </summary>
        public void UpdateSurfaceControls(GraphicsDevice device)
        {
            var ks = Keyboard.GetState();

            if (ks.IsKeyDown(Keys.OemOpenBrackets) && !_keyStates[0])
            {
                if (_frequency > 1) { _frequency--; RebuildPolyhedron(device); }
                _keyStates[0] = true;
            }
            else if (!ks.IsKeyDown(Keys.OemOpenBrackets)) { _keyStates[0] = false; }

            if (ks.IsKeyDown(Keys.OemCloseBrackets) && !_keyStates[1])
            {
                if (_frequency < MaxFrequency) { _frequency++; RebuildPolyhedron(device); }
                _keyStates[1] = true;
            }
            else if (!ks.IsKeyDown(Keys.OemCloseBrackets)) { _keyStates[1] = false; }
        }

        /// <summary>
        /// 绘制行星（LOD：远距离=普通纹理球，贴地=多面体+悬停面+线框）。
        /// 相机围绕 WorldPosition，半径为 WorldRadius。
        /// </summary>
        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            if (_polyhedron == null) return;

            float radius = WorldRadius;
            float sphereRadius = radius * 0.99f;
            float camDistance = _camDistance;
            float longitude = _rotY;
            float latitude = _rotX;

            // LOD：相机距离 ≤ 阈值 → 显示多面体地表；否则只显示普通球
            ShowSurface = camDistance <= SurfaceLodDistance;

            // 相机围绕行星中心
            Vector3 camPos = WorldPosition + new Vector3(
                camDistance * MathF.Cos(latitude) * MathF.Sin(longitude),
                camDistance * MathF.Sin(latitude),
                camDistance * MathF.Cos(latitude) * MathF.Cos(longitude)
            );
            Matrix view = Matrix.CreateLookAt(camPos, WorldPosition, Vector3.UnitY);
            float aspectRatio = (float)device.PresentationParameters.BackBufferWidth /
                                (float)device.PresentationParameters.BackBufferHeight;
            float fov = MathF.PI / 4f;
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(fov, aspectRatio, 0.1f, 200f);

            device.DepthStencilState = DepthStencilState.Default;

            // 线框/多面体：先缩放局部 → 对齐旋转 → 平移到行星世界位置
            Matrix world = Matrix.CreateScale(radius) * _alignmentRotation * Matrix.CreateTranslation(WorldPosition);
            // 纹理球：先缩放局部 → 平移到行星世界位置（顺序不能反，否则 WorldPosition 也会被缩放）
            Matrix sphereWorld = Matrix.CreateScale(sphereRadius) * Matrix.CreateTranslation(WorldPosition);

            // 经纬纹理球（打底，远近距离都画）
            if (_sphereVertexBuffer != null)
            {
                _sphereEffect.World = sphereWorld;
                _sphereEffect.View = view;
                _sphereEffect.Projection = projection;
                _sphereEffect.TextureEnabled = true;
                _sphereEffect.Texture = _earthTexture;
                device.SetVertexBuffer(_sphereVertexBuffer);
                device.Indices = _sphereIndexBuffer;
                foreach (EffectPass pass in _sphereEffect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    device.RasterizerState = _rasterState;
                    device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _sphereVertices.Length, 0, _sphereIndexCount / 3);
                }
            }

            // 贴地（LOD 近距离）：才检测悬停面并绘制多面体地表
            if (!ShowSurface) return;

            DetectHoveredFace(camPos, view, projection, radius, device);

            // 悬停面高亮
            if (_hoveredFaceIndex >= 0 && _hoveredFaceIndex < _faceCentroids.Length)
                DrawHoveredFace(_hoveredFaceIndex, view, projection, world, device);

            // 多面体线框
            device.RasterizerState = _wireRasterState;
            device.DepthStencilState = DepthStencilState.DepthRead;
            _effect.World = world;
            _effect.View = view;
            _effect.Projection = projection;
            _effect.VertexColorEnabled = true;
            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.RasterizerState = _wireRasterState;
                if (_lineVertexBuffer != null && _lineIndexBuffer != null && _lineIndexCount > 0)
                {
                    device.SetVertexBuffer(_lineVertexBuffer);
                    device.Indices = _lineIndexBuffer;
                    device.DrawIndexedPrimitives(PrimitiveType.LineList, 0, 0, _lineVertexCount, 0, _lineIndexCount / 2);
                }
            }
        }

        /// <summary>
        /// 用外部相机矩阵绘制行星（无缝 LOD 用：天体系统总览里相机接近行星时调用）。
        /// 纹理球始终画；相机距离 ≤ SurfaceLodDistance 时叠加多面体线框 + 悬停面。
        /// </summary>
        public void DrawWithView(GraphicsDevice device, Matrix view, Matrix projection, Vector3 worldPos, float radius)
        {
            if (_polyhedron == null) return;

            float sphereRadius = radius * 0.99f;

            // 相机到行星的距离（决定 LOD）
            Vector3 eye = Matrix.Invert(view).Translation;
            float camDist = Vector3.Distance(eye, worldPos);
            ShowSurface = camDist <= SurfaceLodDistance;

            // 线框/多面体：先缩放局部 → 对齐旋转 → 平移到行星世界位置
            Matrix world = Matrix.CreateScale(radius) * _alignmentRotation * Matrix.CreateTranslation(worldPos);
            // 纹理球：先缩放局部 → 平移到行星世界位置
            Matrix sphereWorld = Matrix.CreateScale(sphereRadius) * Matrix.CreateTranslation(worldPos);

            device.DepthStencilState = DepthStencilState.Default;

            // 经纬纹理球（打底，远近距离都画）
            if (_sphereVertexBuffer != null)
            {
                _sphereEffect.World = sphereWorld;
                _sphereEffect.View = view;
                _sphereEffect.Projection = projection;
                _sphereEffect.TextureEnabled = true;
                _sphereEffect.Texture = _earthTexture;
                device.SetVertexBuffer(_sphereVertexBuffer);
                device.Indices = _sphereIndexBuffer;
                foreach (EffectPass pass in _sphereEffect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    device.RasterizerState = _rasterState;
                    device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _sphereVertices.Length, 0, _sphereIndexCount / 3);
                }
            }

            // 贴地（相机接近）才显示多面体地表
            if (!ShowSurface) return;

            DetectHoveredFace(eye, view, projection, radius, device);

            if (_hoveredFaceIndex >= 0 && _hoveredFaceIndex < _faceCentroids.Length)
                DrawHoveredFace(_hoveredFaceIndex, view, projection, world, device);

            device.RasterizerState = _wireRasterState;
            device.DepthStencilState = DepthStencilState.DepthRead;
            _effect.World = world;
            _effect.View = view;
            _effect.Projection = projection;
            _effect.VertexColorEnabled = true;
            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.RasterizerState = _wireRasterState;
                if (_lineVertexBuffer != null && _lineIndexBuffer != null && _lineIndexCount > 0)
                {
                    device.SetVertexBuffer(_lineVertexBuffer);
                    device.Indices = _lineIndexBuffer;
                    device.DrawIndexedPrimitives(PrimitiveType.LineList, 0, 0, _lineVertexCount, 0, _lineIndexCount / 2);
                }
            }
        }

        // ==== 网格构建（移植自 diqiu_earth） ====

        private void BuildEarthSphere(GraphicsDevice device)
        {
            int segments = 36;
            int rings = 18;
            var verts = new List<VertexPositionTexture>();
            var indices = new List<short>();
            for (int r = 0; r <= rings; r++)
            {
                float phi = (float)r / rings * MathF.PI;
                float v = (float)r / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float theta = (float)s / segments * MathF.PI * 2f;
                    float u = 1f - (float)s / segments;
                    float x = MathF.Cos(theta) * MathF.Sin(phi);
                    float y = MathF.Cos(phi);
                    float z = MathF.Sin(theta) * MathF.Sin(phi);
                    verts.Add(new VertexPositionTexture(new Vector3(x, y, z), new Vector2(u, v)));
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    short a = (short)(r * (segments + 1) + s);
                    short b = (short)((r + 1) * (segments + 1) + s);
                    short c = (short)(r * (segments + 1) + s + 1);
                    short d = (short)((r + 1) * (segments + 1) + s + 1);
                    indices.Add(a); indices.Add(c); indices.Add(b);
                    indices.Add(b); indices.Add(c); indices.Add(d);
                }
            }
            _sphereVertices = verts.ToArray();
            _sphereIndices = indices.ToArray();
            _sphereIndexCount = indices.Count;
            _sphereVertexBuffer = new VertexBuffer(device, VertexPositionTexture.VertexDeclaration, _sphereVertices.Length, BufferUsage.None);
            _sphereVertexBuffer.SetData(_sphereVertices);
            _sphereIndexBuffer = new IndexBuffer(device, typeof(short), _sphereIndexCount, BufferUsage.None);
            _sphereIndexBuffer.SetData(_sphereIndices);
            _sphereEffect = new BasicEffect(device) { TextureEnabled = true, LightingEnabled = false };

            // 尝试加载地球纹理（静态缓存：8.4MB 解码只做一次，避免每次进出卡顿）
            if (_cachedEarthTexture == null)
                _cachedEarthTexture = TryLoadEarthTexture(device) ?? CreateFallbackTexture(device);
            _earthTexture = _cachedEarthTexture;
        }

        private Texture2D TryLoadEarthTexture(GraphicsDevice device)
        {
            string[] candidates =
            {
                // Content_Game/earth.png 已配置复制到输出目录根下
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "earth.png"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content_Game", "earth.png"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content", "earth.png"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Content_Game", "earth.png"),
            };
            foreach (var path in candidates)
            {
                try { if (System.IO.File.Exists(path)) return Texture2D.FromFile(device, path); } catch { }
            }
            return null;
        }

        private Texture2D CreateFallbackTexture(GraphicsDevice device)
        {
            var tex = new Texture2D(device, 64, 32);
            var data = new Color[64 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                    data[y * 64 + x] = ((x / 8 + y / 8) % 2 == 0) ? new Color(40, 90, 160) : new Color(30, 70, 130);
            tex.SetData(data);
            return tex;
        }

        private static Matrix ComputePoleAlignment(GoldbergPolyhedron poly)
        {
            Vector3 pentCentroid = Vector3.Zero;
            foreach (var face in poly.Faces)
            {
                if (face.Length == 5)
                {
                    foreach (int vi in face)
                        pentCentroid += poly.Vertices[vi];
                    pentCentroid = Vector3.Normalize(pentCentroid);
                    break;
                }
            }
            Vector3 target = Vector3.UnitY;
            Vector3 axis = Vector3.Cross(pentCentroid, target);
            float axisLen = axis.Length();
            if (axisLen < 0.0001f) return Matrix.Identity;
            axis = Vector3.Normalize(axis);
            float dot = Vector3.Dot(pentCentroid, target);
            float angle = MathF.Acos(MathHelper.Clamp(dot, -1f, 1f));
            return Matrix.CreateFromAxisAngle(axis, angle);
        }

        // 悬停检测降频：T=148 时面心多达 22 万个，每帧全遍历会拖慢帧率。
        // 改为：鼠标移动时才检测，且同一频率下每 80ms 至多检测一次。
        private long _hoverLastTicks = 0;
        private long _hoverLastMouseMove = 0;

        private void DetectHoveredFace(Vector3 camPos, Matrix view, Matrix projection, float radius, GraphicsDevice device)
        {
            var ms = Mouse.GetState();
            _hoveredFaceIndex = -1;
            if (_faceCentroids == null || _faceCentroids.Length == 0) return;

            long now = DateTime.UtcNow.Ticks;
            long mouseMoveKey = ((long)ms.X << 16) ^ (long)ms.Y;
            if (mouseMoveKey == _hoverLastMouseMove && now - _hoverLastTicks < TimeSpan.TicksPerMillisecond * 80)
                return;   // 鼠标没动 + 刚检测过 → 跳过（保留上一次结果不变即可，无需重算）
            _hoverLastMouseMove = mouseMoveKey;
            _hoverLastTicks = now;

            float ndcX = (2f * ms.X / (float)device.PresentationParameters.BackBufferWidth - 1f);
            float ndcY = -(2f * ms.Y / (float)device.PresentationParameters.BackBufferHeight - 1f);
            Vector3 forward = new Vector3(view.M13, view.M23, view.M33);
            Vector3 right = new Vector3(view.M11, view.M21, view.M31);
            Vector3 up = new Vector3(view.M12, view.M22, view.M32);
            Vector3 rayDir = Vector3.Normalize(forward + ndcX * right - ndcY * up);
            // 射线起点是相机，终点在行星球面上（世界坐标）
            Vector3 toCam = camPos - WorldPosition;
            float b = Vector3.Dot(rayDir, toCam);
            float c = Vector3.Dot(toCam, toCam) - radius * radius;
            float discriminant = b * b - c;
            if (discriminant < 0) return;
            float t = -b - MathF.Sqrt(discriminant);
            if (t < 0) t = -b + MathF.Sqrt(discriminant);
            if (t < 0) return;
            Vector3 hitPoint = camPos + t * rayDir;
            hitPoint = (hitPoint - WorldPosition);
            hitPoint.Normalize();
            Matrix invWorld = Matrix.Invert(_alignmentRotation);
            Vector3 localHit = Vector3.Transform(hitPoint, invWorld);
            float maxDot = -1f;
            for (int i = 0; i < _faceCentroids.Length; i++)
            { float dot = Vector3.Dot(localHit, _faceCentroids[i]); if (dot > maxDot) { maxDot = dot; _hoveredFaceIndex = i; } }
        }

        private void DrawHoveredFace(int faceIndex, Matrix view, Matrix projection, Matrix world, GraphicsDevice device)
        {
            var face = _polyhedron.Faces[faceIndex];
            var verts = _polyhedron.Vertices;
            int faceVertCount = face.Length;
            Color faceColor = _faceTypes[faceIndex] == 1 ? Color.Orange : Color.LawnGreen;
            var tempVerts = new VertexPositionColor[faceVertCount];
            for (int i = 0; i < faceVertCount; i++) tempVerts[i] = new VertexPositionColor(verts[face[i]], faceColor);
            var tempIndices = new short[(faceVertCount - 2) * 3];
            int idx = 0;
            for (int i = 1; i < faceVertCount - 1; i++) { tempIndices[idx++] = 0; tempIndices[idx++] = (short)i; tempIndices[idx++] = (short)(i + 1); }
            using (var vb = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, faceVertCount, BufferUsage.None))
            using (var ib = new IndexBuffer(device, typeof(short), tempIndices.Length, BufferUsage.None))
            {
                vb.SetData(tempVerts); ib.SetData(tempIndices);
                device.SetVertexBuffer(vb); device.Indices = ib;
                _effect.World = world; _effect.View = view; _effect.Projection = projection; _effect.VertexColorEnabled = true;
                foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply(); device.RasterizerState = _rasterState;
                    device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, faceVertCount, 0, faceVertCount - 2);
                }
            }
        }

        public void Dispose()
        {
            _effect?.Dispose(); _sphereEffect?.Dispose(); _rasterState?.Dispose(); _wireRasterState?.Dispose();
            // 注意：顶点/索引缓冲是静态缓存（_meshCache 共享），不在此处释放，
            // 避免多实例（行星 148 / 卫星 40）互相释放导致 GPU 资源失效。
            // 静态缓存随进程退出由系统回收。
            _lineVertexBuffer = null;
            _lineIndexBuffer = null;
            _sphereVertexBuffer?.Dispose();
            _sphereIndexBuffer?.Dispose();
            // 注意：不释放 _earthTexture（静态缓存，供下次进入天体系统复用）
            _earthTexture = null;
        }
    }

    /// <summary>
    /// Goldberg polyhedron generator.
    /// Frequency = n means each icosahedron edge is divided into n segments.
    /// T = n² (for k=0), Faces = 10T + 2, Vertices = 10T + 4
    /// </summary>
    public class GoldbergPolyhedron
    {
        public List<Vector3> Vertices { get; private set; }
        public List<int[]> Faces { get; private set; }
        public int PentagonCount { get; private set; }
        public int HexagonCount { get; private set; }

        // ==== 几何统计（单位球面，半径 = 1）====
        /// <summary>平均边长：单位球面上相邻顶点的大圆弧长（弧度；×半径 = 实际长度）</summary>
        public double AvgEdgeArc { get; private set; }

        /// <summary>平均面面积：单位球面上的球面面积（立体角 sr；×半径² = 实际面积）</summary>
        public double AvgFaceArea { get; private set; }

        private static readonly Vector3[] IcosVerts = CreateIcosahedronVertices();
        private static readonly int[][] IcosFaces = CreateIcosahedronFaces();

        private static Vector3[] CreateIcosahedronVertices()
        {
            float phi = (1f + MathF.Sqrt(5f)) / 2f;
            var verts = new Vector3[]
            {
                new Vector3(-1f,  phi,  0f), new Vector3( 1f,  phi,  0f),
                new Vector3(-1f, -phi,  0f), new Vector3( 1f, -phi,  0f),
                new Vector3( 0f, -1f,  phi), new Vector3( 0f,  1f,  phi),
                new Vector3( 0f, -1f, -phi), new Vector3( 0f,  1f, -phi),
                new Vector3( phi,  0f, -1f), new Vector3( phi,  0f,  1f),
                new Vector3(-phi,  0f, -1f), new Vector3(-phi,  0f,  1f),
            };
            for (int i = 0; i < verts.Length; i++) verts[i] = Vector3.Normalize(verts[i]);
            return verts;
        }

        private static int[][] CreateIcosahedronFaces()
        {
            return new int[][]
            {
                new int[]{0,11,5}, new int[]{0,5,1},  new int[]{0,1,7},
                new int[]{0,7,10}, new int[]{0,10,11},
                new int[]{1,5,9},  new int[]{5,11,4}, new int[]{11,10,2},
                new int[]{10,7,6}, new int[]{7,1,8},
                new int[]{3,9,4},  new int[]{3,4,2},  new int[]{3,2,6},
                new int[]{3,6,8},  new int[]{3,8,9},
                new int[]{4,9,5},  new int[]{2,4,11},
                new int[]{6,2,10}, new int[]{8,6,7},
                new int[]{9,8,1},
            };
        }

        public static GoldbergPolyhedron Generate(int Frequency)
        {
            if (Frequency < 1) throw new ArgumentException("Frequency must be >= 1");
            int T = Frequency * Frequency;
            var gridPointToIndex = new Dictionary<string, int>();
            int nextIndex = 0;

            int GetIndex(int faceId, int ii, int jj, int kk, int freq)
            {
                int va = IcosFaces[faceId][0], vb = IcosFaces[faceId][1], vc = IcosFaces[faceId][2];
                if (ii > 0 && jj > 0 && kk > 0)
                { string kI = $"I{faceId},{ii},{jj}"; if (!gridPointToIndex.ContainsKey(kI)) gridPointToIndex[kI] = nextIndex++; return gridPointToIndex[kI]; }
                if ((ii == 0 || jj == 0 || kk == 0) && !(ii == 0 && jj == 0) && !(ii == 0 && kk == 0) && !(jj == 0 && kk == 0))
                {
                    int edgeV1, edgeV2, pos;
                    if (kk == 0) { edgeV1 = vb; edgeV2 = vc; pos = freq - ii; }
                    else if (jj == 0) { edgeV1 = va; edgeV2 = vb; pos = ii; }
                    else { edgeV1 = va; edgeV2 = vc; pos = jj; }
                    if (edgeV1 > edgeV2) { int tmp = edgeV1; edgeV1 = edgeV2; edgeV2 = tmp; pos = freq - pos; }
                    string kE = $"E{edgeV1},{edgeV2},{pos}"; if (!gridPointToIndex.ContainsKey(kE)) gridPointToIndex[kE] = nextIndex++; return gridPointToIndex[kE];
                }
                int vertIdx;
                if (ii == freq && jj == 0 && kk == 0) vertIdx = vb;
                else if (ii == 0 && jj == freq && kk == 0) vertIdx = vc;
                else if (ii == 0 && jj == 0 && kk == freq) vertIdx = va;
                else return -1;
                string kV = $"V{vertIdx}"; if (!gridPointToIndex.ContainsKey(kV)) gridPointToIndex[kV] = nextIndex++; return gridPointToIndex[kV];
            }

            int freq = Frequency;
            int[,,] gridIndex = new int[20, freq + 1, freq + 1];
            for (int f = 0; f < 20; f++)
                for (int i = 0; i <= freq; i++)
                    for (int jg = 0; i + jg <= freq; jg++)
                    { int kg = freq - i - jg; gridIndex[f, i, jg] = GetIndex(f, i, jg, kg, freq); }

            int totalGridPoints = nextIndex;
            var gridPositions = new Vector3[totalGridPoints];
            for (int f = 0; f < 20; f++)
            {
                Vector3 pa = IcosVerts[IcosFaces[f][0]], pb = IcosVerts[IcosFaces[f][1]], pc = IcosVerts[IcosFaces[f][2]];
                for (int i = 0; i <= freq; i++)
                    for (int jg = 0; i + jg <= freq; jg++)
                    {
                        int kg = freq - i - jg; int idx = gridIndex[f, i, jg];
                        if (gridPositions[idx].LengthSquared() > 0) continue;
                        float wa = kg / (float)freq, wb = i / (float)freq, wc = jg / (float)freq;
                        gridPositions[idx] = Vector3.Normalize(wa * pa + wb * pb + wc * pc);
                    }
            }

            var triangles = new List<(int, int, int)>();
            for (int f = 0; f < 20; f++)
                for (int i = 0; i < freq; i++)
                    for (int jg = 0; i + jg < freq; jg++)
                    {
                        int a = gridIndex[f, i, jg], b = gridIndex[f, i + 1, jg], c = gridIndex[f, i, jg + 1];
                        triangles.Add((a, b, c));
                        if (i + jg < freq - 1) { int d = gridIndex[f, i + 1, jg + 1]; triangles.Add((b, c, d)); }
                    }

            for (int t = 0; t < triangles.Count; t++)
            {
                var tri = triangles[t];
                Vector3 va = gridPositions[tri.Item1], vb = gridPositions[tri.Item2], vc = gridPositions[tri.Item3];
                Vector3 normal = Vector3.Cross(vb - va, vc - va);
                Vector3 center = Vector3.Normalize(va + vb + vc);
                if (Vector3.Dot(normal, center) < 0) triangles[t] = (tri.Item1, tri.Item3, tri.Item2);
            }
            int totalTriangles = triangles.Count;

            var goldbergVerts = new Vector3[totalTriangles];
            for (int t = 0; t < totalTriangles; t++)
            {
                var tri = triangles[t];
                Vector3 cent = gridPositions[tri.Item1] + gridPositions[tri.Item2] + gridPositions[tri.Item3];
                goldbergVerts[t] = Vector3.Normalize(cent);
            }

            var trianglesPerPoint = new Dictionary<int, List<int>>();
            for (int t = 0; t < totalTriangles; t++)
            { var tri = triangles[t]; foreach (int v in new int[] { tri.Item1, tri.Item2, tri.Item3 }) { if (!trianglesPerPoint.ContainsKey(v)) trianglesPerPoint[v] = new List<int>(); trianglesPerPoint[v].Add(t); } }

            var faces = new List<int[]>();
            int pentCount = 0, hexCount = 0;
            foreach (var kvp in trianglesPerPoint)
            {
                int pivot = kvp.Key;
                List<int> triList = kvp.Value;
                var uniqueTriList = triList.Distinct().ToList();
                if (uniqueTriList.Count < 3) continue;
                var pivotDir = gridPositions[pivot];
                var radial = Vector3.Normalize(pivotDir);
                Vector3 tangent = MathF.Abs(radial.X) < 0.9f ? Vector3.Normalize(Vector3.Cross(radial, new Vector3(1f, 0f, 0f))) : Vector3.Normalize(Vector3.Cross(radial, new Vector3(0f, 1f, 0f)));
                Vector3 bitangent = Vector3.Cross(radial, tangent);
                var angles = new float[uniqueTriList.Count];
                for (int i = 0; i < uniqueTriList.Count; i++)
                {
                    var tri = triangles[uniqueTriList[i]];
                    Vector3 cent = goldbergVerts[uniqueTriList[i]];
                    Vector3 toCent = Vector3.Normalize(cent - Vector3.Dot(cent, radial) * radial);
                    angles[i] = MathF.Atan2(Vector3.Dot(toCent, bitangent), Vector3.Dot(toCent, tangent));
                }
                var sortedIndices = Enumerable.Range(0, uniqueTriList.Count).OrderBy(i => angles[i]).ToArray();
                int[] face = new int[sortedIndices.Length];
                for (int i = 0; i < sortedIndices.Length; i++) face[i] = uniqueTriList[sortedIndices[i]];
                faces.Add(face);
                if (face.Length == 5) pentCount++;
                else if (face.Length == 6) hexCount++;
            }
            var poly = new GoldbergPolyhedron { Vertices = goldbergVerts.ToList(), Faces = faces, PentagonCount = pentCount, HexagonCount = hexCount };
            poly.ComputeGeometryStats();
            return poly;
        }

        /// <summary>
        /// 计算单位球面上的几何统计（半径 = 1）：
        /// AvgEdgeArc = 平均边长的大圆弧长（弧度；× 实际半径 = 实际边长）
        /// AvgFaceArea = 平均面面积（立体角 sr；× 实际半径² = 实际面积）
        /// 用球面角盈（spherical excess）求多边形面积：E = Σ内角 − (n−2)π。
        /// </summary>
        public void ComputeGeometryStats()
        {
            if (Faces == null || Faces.Count == 0) return;
            double totalEdge = 0, totalArea = 0;
            int edgeCount = 0, faceCount = 0;
            foreach (var face in Faces)
            {
                int n = face.Length;
                if (n < 3) continue;
                // ---- 面面积：球面角盈 ----
                double angleSum = 0;
                for (int i = 0; i < n; i++)
                {
                    Vector3 vi = Vertices[face[i]];
                    Vector3 va = Vertices[face[(i + n - 1) % n]];
                    Vector3 vb = Vertices[face[(i + 1) % n]];
                    // vi 处两条边的大圆弧切线方向（vi 切平面上的投影）
                    Vector3 ua = Vector3.Normalize(va - vi * Vector3.Dot(va, vi));
                    Vector3 ub = Vector3.Normalize(vb - vi * Vector3.Dot(vb, vi));
                    double cosA = MathHelper.Clamp(Vector3.Dot(ua, ub), -1f, 1f);
                    angleSum += Math.Acos(cosA);
                }
                double excess = angleSum - (n - 2) * Math.PI;
                if (excess > 0) totalArea += excess;
                faceCount++;
                // ---- 边长：相邻顶点大圆弧长 ----
                for (int i = 0; i < n; i++)
                {
                    Vector3 v1 = Vertices[face[i]];
                    Vector3 v2 = Vertices[face[(i + 1) % n]];
                    double cosA = MathHelper.Clamp(Vector3.Dot(v1, v2), -1f, 1f);
                    totalEdge += Math.Acos(cosA);
                    edgeCount++;
                }
            }
            AvgEdgeArc = edgeCount > 0 ? totalEdge / edgeCount : 0;
            AvgFaceArea = faceCount > 0 ? totalArea / faceCount : 0;
        }
    }
}
