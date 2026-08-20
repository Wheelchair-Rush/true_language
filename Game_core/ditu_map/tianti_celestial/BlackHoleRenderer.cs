// heidon_blackhole 黑洞渲染器（三吸积盘模拟引力透镜弯曲）
// 移植自 heidon_BlackHole.cs.txt，砍掉自带相机/输入，改为接收外部 view/projection/位置/半径。
// 原理：正面半环(扁平) + 背面两个半环(绕X轴弯曲) 模拟吸积盘光线弯曲；
//       弯曲角度随相机俯仰角变化：俯视=0°(扁平)，平视=90°(背面张开)。
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TrueLanguage.Map.Tiantixiton.Effect
{
    /// <summary>
    /// 黑洞渲染器：黑球 + 三吸积盘（引力透镜效果）。
    /// 调用方提供 view/projection、黑洞中心世界坐标、半径、相机俯仰角(tiltAngle)。
    /// </summary>
    public class BlackHoleRenderer : IDisposable
    {
        // 黑球
        private VertexPositionTexture[] _bhVertices;
        private short[] _bhIndices;
        private int _bhIndexCount;
        private VertexBuffer _bhVertexBuffer;
        private IndexBuffer _bhIndexBuffer;
        private BasicEffect _bhEffect;
        private Texture2D _bhTexture;

        // 正面吸积盘（扁平半环）
        private VertexPositionColor[] _frontVertices;
        private short[] _frontIndices;
        private int _frontIndexCount;
        private VertexBuffer _frontVertexBuffer;
        private IndexBuffer _frontIndexBuffer;

        // 背面吸积盘（带厚度，用于弯曲效果）
        private VertexPositionColor[] _backVertices;
        private short[] _backIndices;
        private int _backIndexCount;
        private VertexBuffer _backVertexBuffer;
        private IndexBuffer _backIndexBuffer;

        private BasicEffect _diskEffect;
        private RasterizerState _rasterState;
        private bool _built;

        /// <summary>
        /// 事件视界半径 / 吸积盘外半径 的比例（默认 0.5）。
        /// 星系地图规范：吸积盘外 1 SAU、事件视界 0.6 SAU → 0.6。
        /// </summary>
        public float EventHorizonRatio = 0.5f;

        /// <summary>
        /// 吸积盘内半径 / 外半径 的比例（默认 0.2 = 0.7/3.5）。
        /// 星系地图规范：吸积盘 1–0.4 SAU → 0.4。
        /// </summary>
        public float DiskInnerRatio = 0.2f;

        /// <summary>是否已构建</summary>
        public bool IsBuilt => _built;

        /// <summary>构建网格</summary>
        public void Build(GraphicsDevice device)
        {
            _bhEffect = new BasicEffect(device) { TextureEnabled = true, LightingEnabled = false };
            _diskEffect = new BasicEffect(device) { VertexColorEnabled = true, LightingEnabled = false };
            _rasterState = new RasterizerState() { CullMode = CullMode.None };

            BuildBlackHole(device);
            BuildFrontDisk(device);
            BuildBackDisk(device);
            _built = true;
        }

        /// <summary>
        /// 绘制黑洞。
        /// </summary>
        /// <param name="device">图形设备</param>
        /// <param name="view">视图矩阵</param>
        /// <param name="projection">投影矩阵</param>
        /// <param name="center">黑洞中心世界坐标</param>
        /// <param name="radius">黑洞半径（吸积盘缩放基准）</param>
        /// <param name="tiltAngle">相机俯仰角（弧度，0=平视，PI/2=俯视），决定背面弯曲程度</param>
        public void Draw(GraphicsDevice device, Matrix view, Matrix projection, Vector3 center, float radius, float tiltAngle)
        {
            if (!_built) return;
            device.DepthStencilState = DepthStencilState.Default;

            // 弯曲角度：俯视=0（平面），平视=90°（背面张开）
            float absTilt = MathF.Abs(tiltAngle);
            float bendAngle = MathHelper.Clamp((MathF.PI / 2f - absTilt) / (MathF.PI / 2f), 0f, 1f) * MathF.PI / 2f;
            float bendDir = tiltAngle >= 0f ? 1f : -1f;

            // 相机在吸积盘平面上的方位角（正面/背面分割）
            // 注意：相机世界位置 = 视图矩阵的逆矩阵的平移部分（view.M41 不是世界坐标！）
            Matrix invView = Matrix.Invert(view);
            Vector3 eye = invView.Translation;
            Vector3 rel = eye - center;
            float camAzimuth = MathF.Atan2(rel.X, rel.Z);
            while (camAzimuth < 0) camAzimuth += MathF.PI * 2f;
            while (camAzimuth >= MathF.PI * 2f) camAzimuth -= MathF.PI * 2f;

            // 1. 背面吸积盘 ×2（引力透镜弯曲）
            Matrix back1World = Matrix.CreateRotationX(bendDir * bendAngle) *
                                Matrix.CreateRotationY(camAzimuth + MathF.PI) *
                                Matrix.CreateScale(radius) * Matrix.CreateTranslation(center);
            DrawBackDisk(device, back1World, view, projection);

            Matrix back2World = Matrix.CreateRotationX(-bendDir * bendAngle) *
                                Matrix.CreateRotationY(camAzimuth + MathF.PI) *
                                Matrix.CreateScale(radius) * Matrix.CreateTranslation(center);
            DrawBackDisk(device, back2World, view, projection);

            // 2. 正面吸积盘（扁平，朝向相机）
            Matrix frontWorld = Matrix.CreateRotationY(camAzimuth) *
                                Matrix.CreateScale(radius) * Matrix.CreateTranslation(center);
            DrawFrontDisk(device, frontWorld, view, projection);

            // 3. 黑球（事件视界，遮挡中心）
            Matrix bhWorld = Matrix.CreateScale(radius * EventHorizonRatio) * Matrix.CreateTranslation(center);
            DrawBlackHole(device, bhWorld, view, projection);
        }

        private void BuildBlackHole(GraphicsDevice device)
        {
            int segments = 32;
            int rings = 16;
            var verts = new List<VertexPositionTexture>();
            var indices = new List<short>();

            for (int r = 0; r <= rings; r++)
            {
                float phi = (float)r / rings * MathF.PI;
                float v = (float)r / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float theta = (float)s / segments * MathF.PI * 2f;
                    float u = (float)s / segments;
                    float x = MathF.Cos(theta) * MathF.Sin(phi);
                    float y = MathF.Cos(phi);
                    float z = MathF.Sin(theta) * MathF.Sin(phi);
                    verts.Add(new VertexPositionTexture(new Vector3(x, y, z), new Vector2(u, v)));
                }
            }

            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    short a = (short)(r * (segments + 1) + s);
                    short b = (short)((r + 1) * (segments + 1) + s);
                    short c = (short)(r * (segments + 1) + s + 1);
                    short d = (short)((r + 1) * (segments + 1) + s + 1);
                    indices.Add(a); indices.Add(c); indices.Add(b);
                    indices.Add(b); indices.Add(c); indices.Add(d);
                }

            _bhVertices = verts.ToArray();
            _bhIndices = indices.ToArray();
            _bhIndexCount = indices.Count;

            _bhVertexBuffer = new VertexBuffer(device, VertexPositionTexture.VertexDeclaration, _bhVertices.Length, BufferUsage.None);
            _bhVertexBuffer.SetData(_bhVertices);
            _bhIndexBuffer = new IndexBuffer(device, typeof(short), _bhIndexCount, BufferUsage.None);
            _bhIndexBuffer.SetData(_bhIndices);

            _bhTexture = new Texture2D(device, 1, 1);
            _bhTexture.SetData(new Color[] { Color.Black });
        }

        /// <summary>创建半环吸积盘几何（正面/背面共用结构；接缝在X轴，弧沿+Z）</summary>
        private void BuildDiskGeometry(GraphicsDevice device, out VertexPositionColor[] vertsOut, out short[] indicesOut, out int indexCountOut)
        {
            int segments = 64;
            int rings = 20;
            // 单位几何：外半径 1，内半径 = DiskInnerRatio（默认 0.2），绘制时按 radius 缩放。
            // 星系地图规范：吸积盘 1–0.4 SAU → DiskInnerRatio = 0.4。
            float innerRadius = DiskInnerRatio;
            float outerRadius = 1f;
            float thickness = 0.25f;
            Color white = Color.White;

            var verts = new List<VertexPositionColor>();
            var indices = new List<short>();

            for (int r = 0; r <= rings; r++)
            {
                float rad = innerRadius + (float)r / rings * (outerRadius - innerRadius);
                for (int s = 0; s <= segments; s++)
                {
                    float angle = (float)s / segments * MathF.PI;
                    float cos = MathF.Cos(angle);
                    float sin = MathF.Sin(angle);
                    Vector3 posTop = new Vector3(cos * rad, thickness / 2f, sin * rad);
                    Vector3 posBot = new Vector3(cos * rad, -thickness / 2f, sin * rad);
                    verts.Add(new VertexPositionColor(posTop, white));
                    verts.Add(new VertexPositionColor(posBot, white));
                }
            }

            int vertsPerRow = segments + 1;
            // 前表面
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    short a = (short)((r * vertsPerRow + s) * 2);
                    short b = (short)(((r + 1) * vertsPerRow + s) * 2);
                    short c = (short)((r * vertsPerRow + s + 1) * 2);
                    short d = (short)(((r + 1) * vertsPerRow + s + 1) * 2);
                    indices.Add(a); indices.Add(c); indices.Add(b);
                    indices.Add(b); indices.Add(c); indices.Add(d);
                }
            // 后表面
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    short a = (short)((r * vertsPerRow + s) * 2 + 1);
                    short b = (short)(((r + 1) * vertsPerRow + s) * 2 + 1);
                    short c = (short)((r * vertsPerRow + s + 1) * 2 + 1);
                    short d = (short)(((r + 1) * vertsPerRow + s + 1) * 2 + 1);
                    indices.Add(a); indices.Add(b); indices.Add(c);
                    indices.Add(c); indices.Add(b); indices.Add(d);
                }
            // 内边缘
            for (int s = 0; s < segments; s++)
            {
                short top = (short)(s * 2); short bot = (short)(s * 2 + 1);
                short topNext = (short)((s + 1) * 2); short botNext = (short)((s + 1) * 2 + 1);
                indices.Add(top); indices.Add(bot); indices.Add(topNext);
                indices.Add(topNext); indices.Add(bot); indices.Add(botNext);
            }
            // 外边缘
            int outerOffset = rings * vertsPerRow;
            for (int s = 0; s < segments; s++)
            {
                short top = (short)((outerOffset + s) * 2); short bot = (short)((outerOffset + s) * 2 + 1);
                short topNext = (short)((outerOffset + s + 1) * 2); short botNext = (short)((outerOffset + s + 1) * 2 + 1);
                indices.Add(top); indices.Add(topNext); indices.Add(bot);
                indices.Add(bot); indices.Add(topNext); indices.Add(botNext);
            }
            // 端面 angle=0
            for (int r = 0; r < rings; r++)
            {
                short top = (short)((r * vertsPerRow) * 2); short bot = (short)(top + 1);
                short topNext = (short)(((r + 1) * vertsPerRow) * 2); short botNext = (short)(topNext + 1);
                indices.Add(top); indices.Add(topNext); indices.Add(bot);
                indices.Add(bot); indices.Add(topNext); indices.Add(botNext);
            }
            // 端面 angle=PI
            for (int r = 0; r < rings; r++)
            {
                short i = (short)((r * vertsPerRow + segments) * 2);
                short i2 = (short)(i + 1);
                short iN = (short)(((r + 1) * vertsPerRow + segments) * 2);
                short iN2 = (short)(iN + 1);
                indices.Add(i); indices.Add(iN); indices.Add(i2);
                indices.Add(i2); indices.Add(iN); indices.Add(iN2);
            }

            vertsOut = verts.ToArray();
            indicesOut = indices.ToArray();
            indexCountOut = indices.Count;
        }

        private void BuildFrontDisk(GraphicsDevice device)
        {
            BuildDiskGeometry(device, out _frontVertices, out _frontIndices, out _frontIndexCount);
            _frontVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _frontVertices.Length, BufferUsage.None);
            _frontVertexBuffer.SetData(_frontVertices);
            _frontIndexBuffer = new IndexBuffer(device, typeof(short), _frontIndexCount, BufferUsage.None);
            _frontIndexBuffer.SetData(_frontIndices);
        }

        private void BuildBackDisk(GraphicsDevice device)
        {
            BuildDiskGeometry(device, out _backVertices, out _backIndices, out _backIndexCount);
            _backVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _backVertices.Length, BufferUsage.None);
            _backVertexBuffer.SetData(_backVertices);
            _backIndexBuffer = new IndexBuffer(device, typeof(short), _backIndexCount, BufferUsage.None);
            _backIndexBuffer.SetData(_backIndices);
        }

        private void DrawBlackHole(GraphicsDevice device, Matrix world, Matrix view, Matrix projection)
        {
            _bhEffect.World = world;
            _bhEffect.View = view;
            _bhEffect.Projection = projection;
            _bhEffect.Texture = _bhTexture;

            device.SetVertexBuffer(_bhVertexBuffer);
            device.Indices = _bhIndexBuffer;
            device.RasterizerState = _rasterState;

            foreach (EffectPass pass in _bhEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _bhVertices.Length, 0, _bhIndexCount / 3);
            }
        }

        private void DrawFrontDisk(GraphicsDevice device, Matrix world, Matrix view, Matrix projection)
        {
            _diskEffect.World = world;
            _diskEffect.View = view;
            _diskEffect.Projection = projection;

            device.SetVertexBuffer(_frontVertexBuffer);
            device.Indices = _frontIndexBuffer;
            device.RasterizerState = _rasterState;

            foreach (EffectPass pass in _diskEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _frontVertices.Length, 0, _frontIndexCount / 3);
            }
        }

        private void DrawBackDisk(GraphicsDevice device, Matrix world, Matrix view, Matrix projection)
        {
            _diskEffect.World = world;
            _diskEffect.View = view;
            _diskEffect.Projection = projection;

            device.SetVertexBuffer(_backVertexBuffer);
            device.Indices = _backIndexBuffer;
            device.RasterizerState = _rasterState;

            foreach (EffectPass pass in _diskEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _backVertices.Length, 0, _backIndexCount / 3);
            }
        }

        public void Dispose()
        {
            _bhEffect?.Dispose();
            _diskEffect?.Dispose();
            _rasterState?.Dispose();
            _bhVertexBuffer?.Dispose();
            _bhIndexBuffer?.Dispose();
            _frontVertexBuffer?.Dispose();
            _frontIndexBuffer?.Dispose();
            _backVertexBuffer?.Dispose();
            _backIndexBuffer?.Dispose();
            _bhTexture?.Dispose();
            _built = false;
        }
    }
}
