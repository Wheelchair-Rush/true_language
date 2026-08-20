// E_tianti 天体效果（天体渲染）
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TrueLanguage.Map.Tiantixiton.Data;

namespace TrueLanguage.Map.Tiantixiton.Effect
{
    /// <summary>
    /// 天体系统渲染器
    /// 负责球体、轨道线、聚焦环的绘制
    /// </summary>
    public class CelestialRenderer : IDisposable
    {
        private readonly GraphicsDeviceManager _graphics;
        public BasicEffect Effect { get; private set; }

        private VertexBuffer _sphereVertexBuffer;
        private int _spherePrimitiveCount;
        private VertexBuffer _shipVertexBuffer;
        private int _shipPrimitiveCount;
        private VertexBuffer _focusRingBuffer;
        private int _focusRingPrimitiveCount;
        private Dictionary<int, VertexBuffer> _orbitBuffers = new Dictionary<int, VertexBuffer>();
        private Dictionary<int, int> _orbitPrimitiveCounts = new Dictionary<int, int>();
        private RasterizerState _rasterState;
        private DepthStencilState _depthState;

        public float CurrentScale { get; set; } = 1.0f;
        private bool _disposed;

        public CelestialRenderer(GraphicsDeviceManager graphics)
        {
            _graphics = graphics;
        }

        public void InitializeEffect()
        {
            var device = _graphics.GraphicsDevice;
            Effect = new BasicEffect(device)
            {
                VertexColorEnabled = true,
                LightingEnabled = false,
                TextureEnabled = false,
                FogEnabled = false,
            };
            _rasterState = new RasterizerState { CullMode = CullMode.None };
            // 启用深度缓冲，实现球体正确的前后遮挡
            _depthState = new DepthStencilState { DepthBufferEnable = true, DepthBufferWriteEnable = true };
        }

        public void BuildSphereMesh()
        {
            var device = _graphics.GraphicsDevice;
            var verts = new List<Vector3>();
            var indices = new List<short>();

            int rings = 16;
            int segments = 24;
            for (int r = 0; r <= rings; r++)
            {
                float phi = (float)r / rings * MathF.PI;
                for (int s = 0; s <= segments; s++)
                {
                    float theta = (float)s / segments * MathF.PI * 2f;
                    verts.Add(new Vector3(
                        MathF.Cos(theta) * MathF.Sin(phi),
                        MathF.Cos(phi),
                        MathF.Sin(theta) * MathF.Sin(phi)
                    ));
                }
            }

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    short a = (short)(r * (segments + 1) + s);
                    short b = (short)(a + segments + 1);
                    // 右/上三角
                    indices.Add(a); indices.Add(b); indices.Add((short)(a + 1));
                    // 左/下三角
                    indices.Add((short)(a + 1)); indices.Add(b); indices.Add((short)(b + 1));
                }
            }

            // 关键修复：把三角形索引展开成独立顶点序列，存入 VertexBuffer，
            // 这样 DrawSphere 才能用 DrawPrimitives(TriangleList) 画出正确的实体球。
            // 原来的代码只填了 verts + indices，却没把索引展开进 _sphereVertexBuffer，
            // DrawPrimitives 每3个连续顶点画一个三角形 → 画成一堆交叉乱三角形（“线框感”）。
            var expanded = new VertexPositionColor[indices.Count];
            for (int t = 0; t < indices.Count; t++)
                expanded[t] = new VertexPositionColor(verts[indices[t]], Color.White);

            _sphereVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, expanded.Length, BufferUsage.None);
            _sphereVertexBuffer.SetData(expanded);
            _spherePrimitiveCount = expanded.Length / 3;
        }

        public void BuildFocusRing()
        {
            var device = _graphics.GraphicsDevice;
            var verts = new List<VertexPositionColor>();
            int segments = 48;
            float radius = 8f;
            for (int i = 0; i < segments; i++)
            {
                float a1 = i * MathF.PI * 2f / segments;
                float a2 = (i + 1) * MathF.PI * 2f / segments;
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a1) * radius, 0.3f, MathF.Sin(a1) * radius), Color.Gold));
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a2) * radius, 0.3f, MathF.Sin(a2) * radius), Color.Gold));
            }
            _focusRingBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _focusRingBuffer.SetData(verts.ToArray());
            _focusRingPrimitiveCount = segments;
        }

        /// <summary>
        /// 构建战舰船体网格（细长盒体，窄头朝 +Z 前向）。
        /// 仅用顶点颜色渲染，无需贴图/模型文件。颜色由 DrawShip 传入。
        /// </summary>
        public void BuildShipMesh()
        {
            var device = _graphics.GraphicsDevice;

            // 星舰规格：200SM × 30SM × 30SM（长:宽:高 = 200:30:30 ≈ 6.7:1:1）。
            // 绝对尺寸：长度 = 2.0 世界单位（行星半径 4 的一半，适配轨道尺度），
            // 宽/高按 30/200 比例 = 0.3。
            float l = 2.0f;   // 长（前向 Z，船头在 +Z）
            float w = 0.3f;   // 宽（= l × 30/200）
            float h = 0.3f;   // 高（= l × 30/200）

            // 8 个顶点（三个方向 "±"），立方体中心在原点
            // 约定: X 右, Y 上, Z 前(船头)
            var v = new[]
            {
                new Vector3(-w/2f, -h/2f, -l/2f), // 0 后下左
                new Vector3( w/2f, -h/2f, -l/2f), // 1 后下右
                new Vector3( w/2f,  h/2f, -l/2f), // 2 后上右
                new Vector3(-w/2f,  h/2f, -l/2f), // 3 后上左
                new Vector3(-w/2f, -h/2f,  l/2f), // 4 前下左
                new Vector3( w/2f, -h/2f,  l/2f), // 5 前下右
                new Vector3( w/2f,  h/2f,  l/2f), // 6 前上右
                new Vector3(-w/2f,  h/2f,  l/2f), // 7 前上左
            };

            // 12 个三角形（6 个面，每面 2 个）。索引直接写死，清楚易懂。
            // 面序: 后面,前面,左面,右面,底面,顶面 （法线朝外）
            int[] idx =
            {
                // 后面 (z=-l/2)
                0,2,1,  0,3,2,
                // 前面 (z=+l/2)
                4,5,6,  4,6,7,
                // 左面 (x=-w/2)
                0,7,3,  0,4,7,
                // 右面 (x=+w/2)
                1,2,6,  1,6,5,
                // 底面 (y=-h/2)
                0,1,5,  0,5,4,
                // 顶面 (y=+h/2)
                3,7,6,  3,6,2,
            };

            // 顶点容器
            var verts = new VertexPositionColor[v.Length];
            for (int i = 0; i < v.Length; i++)
                verts[i] = new VertexPositionColor(v[i], Color.White);

            // 将索引展开为独立三角形序列，便于 DrawPrimitives(TriangleList) 直接画
            // （与现有 DrawSphere 的绘制方式一致，无需另建 IndexBuffer）
            var expanded = new VertexPositionColor[idx.Length];
            for (int t = 0; t < idx.Length; t++)
                expanded[t] = verts[idx[t]];
            _shipVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, expanded.Length, BufferUsage.None);
            _shipVertexBuffer.SetData(expanded);
            _shipPrimitiveCount = expanded.Length / 3;
        }

        /// <summary>
        /// 绘制一艘战舰。
        /// 顶点已在 BuildShipMesh 里按真实尺寸建好，这里世界矩阵只做平移——
        /// 避免“缩放×平移”顺序在不同矩阵约定下的歧义，保证船精确画在 position。
        /// （本阶段先不处理朝向；如需船头朝运动方向，后面再加旋转矩阵。）
        /// </summary>
        public void DrawShip(GraphicsDevice device, Vector3 position, float size, Color color)
        {
            if (_shipVertexBuffer == null) return;
            // 世界矩阵只平移：无论列/行向量约定，顶点 + position 都精确落在 position。
            // 缩放(size)已由调用方合并进顶点尺寸，这里不再做矩阵缩放。
            Matrix world = Matrix.CreateTranslation(position);
            Effect.World = world;
            Effect.View = Effect.View;
            Effect.Projection = Effect.Projection;
            device.RasterizerState = _rasterState;
            device.DepthStencilState = _depthState;
            foreach (var pass in Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_shipVertexBuffer);
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _shipPrimitiveCount);
            }
        }

        /// <summary>
        /// 绘制一个贴纹理的矩形面（用于旗帜/贴图测试）。
        /// 局部顶点：宽沿 X、高沿 Y（竖直方向），底边中心在原点。
        /// 不做任何旋转——顶点本身就是"竖着"的（高沿 Y=垂直于轨道平面），
        /// 世界矩阵只平移到底边中心，旗帜就"站起来"了。
        /// </summary>
        /// <param name="device">图形设备</param>
        /// <param name="texture">要贴的纹理</param>
        /// <param name="centerBottom">旗帜底边中心的世界坐标（插在船上的点）</param>
        /// <param name="width">旗帜宽度（世界单位，沿 X）</param>
        /// <param name="height">旗帜高度（世界单位，沿 Y 向上）</param>
        public void DrawTexturedQuad(GraphicsDevice device, Texture2D texture, Vector3 centerBottom, float width, float height)
        {
            if (texture == null) return;

            // 局部坐标：矩形以底边中心为原点，宽沿 X、高沿 Y（向上）。
            // 高沿 Y = 垂直于地面(XZ 轨道平面) → 旗帜"站起来"。
            var verts = new VertexPositionTexture[]
            {
                new VertexPositionTexture(new Vector3(-width/2f, 0f, 0f), new Vector2(0f, 1f)),
                new VertexPositionTexture(new Vector3( width/2f, 0f, 0f), new Vector2(1f, 1f)),
                new VertexPositionTexture(new Vector3(-width/2f, height, 0f), new Vector2(0f, 0f)),
                new VertexPositionTexture(new Vector3( width/2f, height, 0f), new Vector2(1f, 0f)),
            };
            // 索引展开成三角形序列
            var expanded = new VertexPositionTexture[]
            {
                verts[0], verts[1], verts[2],
                verts[2], verts[1], verts[3],
            };

            // 世界矩阵只做平移：顶点已是竖直矩形，平移到旗杆顶即可。
            Matrix world = Matrix.CreateTranslation(centerBottom);

            var oldTexture = Effect.Texture;
            var oldTextureEnabled = Effect.TextureEnabled;
            var oldVertexColor = Effect.VertexColorEnabled;

            Effect.TextureEnabled = true;
            Effect.Texture = texture;
            Effect.VertexColorEnabled = false;
            Effect.World = world;
            Effect.View = Effect.View;
            Effect.Projection = Effect.Projection;
            device.RasterizerState = _rasterState;
            device.DepthStencilState = _depthState;

            var buf = new VertexBuffer(device, VertexPositionTexture.VertexDeclaration, expanded.Length, BufferUsage.None);
            buf.SetData(expanded);
            device.SetVertexBuffer(buf);
            foreach (var pass in Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, 2);
            }
            buf.Dispose();

            // 恢复效果状态，避免影响后续绘制
            Effect.Texture = oldTexture;
            Effect.TextureEnabled = oldTextureEnabled;
            Effect.VertexColorEnabled = oldVertexColor;
        }

        public void BuildOrbitLines(List<CelestialPlanet> planets)
        {
            var device = _graphics.GraphicsDevice;
            foreach (var planet in planets)
            {
                var verts = new List<VertexPositionColor>();
                int segments = 48;
                float radius = planet.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                // 实心圆环带（TriangleList 四边形）：1 SAU 宽 + 填充颜色，与网格宽线同一技术
                // 亮蓝色区别于白色网格，可见
                float halfW = CelestialConstants.SAU_TO_WORLD * 0.5f;
                var color = new Color(140, 200, 255);
                for (int i = 0; i < segments; i++)
                {
                    float a1 = i * MathF.PI * 2f / segments;
                    float a2 = (i + 1) * MathF.PI * 2f / segments;
                    Vector3 i0 = new Vector3(MathF.Cos(a1) * (radius - halfW), 0f, MathF.Sin(a1) * (radius - halfW));
                    Vector3 i1 = new Vector3(MathF.Cos(a2) * (radius - halfW), 0f, MathF.Sin(a2) * (radius - halfW));
                    Vector3 o0 = new Vector3(MathF.Cos(a1) * (radius + halfW), 0f, MathF.Sin(a1) * (radius + halfW));
                    Vector3 o1 = new Vector3(MathF.Cos(a2) * (radius + halfW), 0f, MathF.Sin(a2) * (radius + halfW));
                    // 两三角形拼成一段圆环四边形（CullNone 下绕序无碍）
                    verts.Add(new VertexPositionColor(i0, color));
                    verts.Add(new VertexPositionColor(i1, color));
                    verts.Add(new VertexPositionColor(o1, color));
                    verts.Add(new VertexPositionColor(i0, color));
                    verts.Add(new VertexPositionColor(o1, color));
                    verts.Add(new VertexPositionColor(o0, color));
                }
                var buf = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
                buf.SetData(verts.ToArray());
                _orbitBuffers[planets.IndexOf(planet)] = buf;
                _orbitPrimitiveCounts[planets.IndexOf(planet)] = verts.Count / 3;   // TriangleList
            }
        }

        public void DrawSphere(GraphicsDevice device, Vector3 position, float radius, Color color)
        {
            if (_sphereVertexBuffer == null) return;
            Matrix world = Matrix.CreateScale(radius * CurrentScale) * Matrix.CreateTranslation(position);
            Effect.World = world;
            Effect.View = Effect.View;
            Effect.Projection = Effect.Projection;
            device.RasterizerState = _rasterState;
            device.DepthStencilState = _depthState;
            foreach (var pass in Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_sphereVertexBuffer);
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _spherePrimitiveCount);
            }
        }

        public void DrawOrbitLines(GraphicsDevice device)
        {
            foreach (var kvp in _orbitBuffers)
            {
                device.RasterizerState = _rasterState;   // CullNone：实心圆环带全显示
                Effect.World = Matrix.Identity;
                foreach (var pass in Effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    device.SetVertexBuffer(kvp.Value);
                    device.DrawPrimitives(PrimitiveType.TriangleList, 0, _orbitPrimitiveCounts[kvp.Key]);
                }
            }
        }

        public void DrawFocusRing(GraphicsDevice device, Vector3 center)
        {
            if (_focusRingBuffer == null) return;
            device.RasterizerState = _rasterState;
            Effect.World = Matrix.CreateTranslation(center);
            foreach (var pass in Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_focusRingBuffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, _focusRingPrimitiveCount);
            }
        }

        // 卫星轨道线复用 buffer（避免每帧新建，且与网格/轨道线状态冲突）
        private VertexBuffer _moonOrbitBuffer;
        private int _moonOrbitBufferCapacity;
        private int _moonOrbitLineCount;

        public void DrawMoonOrbitLines(GraphicsDevice device, CelestialPlanet planet)
        {
            var verts = new List<VertexPositionColor>();
            int segments = 24;
            // 与行星轨道线同规格：实心圆环带，1 SAU 宽，可见颜色（淡紫）
            float halfW = CelestialConstants.SAU_TO_WORLD * 0.5f;
            var color = new Color(200, 170, 255);
            foreach (var moon in planet.Moons)
            {
                float radius = moon.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                for (int i = 0; i < segments; i++)
                {
                    float a1 = i * MathF.PI * 2f / segments;
                    float a2 = (i + 1) * MathF.PI * 2f / segments;
                    Vector3 i0 = planet.Position + new Vector3(MathF.Cos(a1) * (radius - halfW), 0f, MathF.Sin(a1) * (radius - halfW));
                    Vector3 i1 = planet.Position + new Vector3(MathF.Cos(a2) * (radius - halfW), 0f, MathF.Sin(a2) * (radius - halfW));
                    Vector3 o0 = planet.Position + new Vector3(MathF.Cos(a1) * (radius + halfW), 0f, MathF.Sin(a1) * (radius + halfW));
                    Vector3 o1 = planet.Position + new Vector3(MathF.Cos(a2) * (radius + halfW), 0f, MathF.Sin(a2) * (radius + halfW));
                    verts.Add(new VertexPositionColor(i0, color));
                    verts.Add(new VertexPositionColor(i1, color));
                    verts.Add(new VertexPositionColor(o1, color));
                    verts.Add(new VertexPositionColor(i0, color));
                    verts.Add(new VertexPositionColor(o1, color));
                    verts.Add(new VertexPositionColor(o0, color));
                }
            }
            if (verts.Count == 0) return;

            // 复用 buffer（容量不足才重建）
            if (_moonOrbitBuffer == null || _moonOrbitBufferCapacity < verts.Count)
            {
                _moonOrbitBuffer?.Dispose();
                _moonOrbitBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
                _moonOrbitBufferCapacity = verts.Count;
            }
            _moonOrbitBuffer.SetData(verts.ToArray());
            _moonOrbitLineCount = verts.Count / 3;   // TriangleList

            // 明确状态，避免与网格/轨道线的状态冲突
            device.RasterizerState = RasterizerState.CullNone;
            Effect.World = Matrix.Identity;
            device.SetVertexBuffer(_moonOrbitBuffer);
            foreach (var pass in Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _moonOrbitLineCount);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _sphereVertexBuffer?.Dispose();
            _focusRingBuffer?.Dispose();
            _moonOrbitBuffer?.Dispose();
            foreach (var buf in _orbitBuffers.Values) buf.Dispose();
            Effect?.Dispose();
            _disposed = true;
        }
    }
}
