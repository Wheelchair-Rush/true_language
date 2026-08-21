// E_xingxi 星系效果（六边形渲染/天体渲染）
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TrueLanguage.Map.Data;

namespace TrueLanguage.Map.Effects
{
    // ==== 六边形渲染 ====
    /// <summary>
    /// 六边形网格渲染器
    /// 负责构建和绘制六边形线框、悬停高亮等
    /// </summary>
    public class HexRenderer : IDisposable
    {
        // 渲染资源
        private VertexBuffer _hexLineVertexBuffer;
        private int _hexLinePrimitiveCount;
        private VertexBuffer _hoverHexVertexBuffer;
        private const int HoverHexLineCount = 6;
        private VertexBuffer _focusRingBuffer;
        private int _focusRingPrimitiveCount;
        private const float FocusRingRadius = 6.5f;
        private bool _disposed = false;

        private readonly float _hexSize;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="hexSize">六边形尺寸</param>
        public HexRenderer(float hexSize = 4f)
        {
            _hexSize = hexSize;
        }

        /// <summary>
        /// 构建六边形线框顶点缓冲
        /// </summary>
        public void BuildHexLineBuffer(GraphicsDevice device, Dictionary<(int, int), HexData> hexGrid)
        {
            var verts = new List<VertexPositionColor>();
            var color = Color.White;   // 六边形边框：白色
            // 线宽 0.25 SAU：1 SAU = 2/3 * _hexSize → 0.25 SAU = _hexSize / 6
            float halfWidth = _hexSize / 12f;

            foreach (var kvp in hexGrid)
            {
                var hex = kvp.Value;
                Vector3 c = hex.Center;
                for (int i = 0; i < 6; i++)
                {
                    float a1 = MathF.PI / 6f + i * MathF.PI / 3f;
                    float a2 = MathF.PI / 6f + (i + 1) * MathF.PI / 3f;
                    Vector3 p1 = c + new Vector3(MathF.Cos(a1) * _hexSize, 0f, MathF.Sin(a1) * _hexSize);
                    Vector3 p2 = c + new Vector3(MathF.Cos(a2) * _hexSize, 0f, MathF.Sin(a2) * _hexSize);
                    // 宽线：边 p1→p2 展开成矩形条（2 三角形）
                    AddThickLine(verts, p1, p2, halfWidth, color);
                }
            }

            _hexLineVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _hexLineVertexBuffer.SetData(verts.ToArray());
            _hexLinePrimitiveCount = verts.Count / 3;
        }

        /// <summary>宽线辅助：把线段 p1→p2 展开成矩形条（6 顶点 / 2 三角形）</summary>
        private static void AddThickLine(List<VertexPositionColor> verts, Vector3 p1, Vector3 p2, float halfWidth, Color color)
        {
            Vector3 dir = p2 - p1;
            float len = dir.Length();
            if (len < 0.0001f) return;
            dir /= len;
            Vector3 normal = Vector3.Normalize(Vector3.Cross(dir, Vector3.Up));
            Vector3 off = normal * halfWidth;
            Vector3 a = p1 - off, b = p1 + off, c2 = p2 + off, d = p2 - off;
            verts.Add(new VertexPositionColor(a, color));
            verts.Add(new VertexPositionColor(b, color));
            verts.Add(new VertexPositionColor(c2, color));
            verts.Add(new VertexPositionColor(a, color));
            verts.Add(new VertexPositionColor(c2, color));
            verts.Add(new VertexPositionColor(d, color));
        }

        /// <summary>
        /// 构建悬停高亮六边形顶点缓冲
        /// </summary>
        public void BuildHoverHexBuffer(GraphicsDevice device)
        {
            var verts = new List<VertexPositionColor>();
            var color = Color.Cyan;
            for (int i = 0; i < 6; i++)
            {
                float a1 = MathF.PI / 6f + i * MathF.PI / 3f;
                float a2 = MathF.PI / 6f + (i + 1) * MathF.PI / 3f;
                Vector3 p1 = new Vector3(MathF.Cos(a1) * _hexSize, 0.2f, MathF.Sin(a1) * _hexSize);
                Vector3 p2 = new Vector3(MathF.Cos(a2) * _hexSize, 0.2f, MathF.Sin(a2) * _hexSize);
                verts.Add(new VertexPositionColor(p1, color));
                verts.Add(new VertexPositionColor(p2, color));
            }
            _hoverHexVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _hoverHexVertexBuffer.SetData(verts.ToArray());
        }

        /// <summary>
        /// 构建聚焦环（悬浮高亮环）
        /// </summary>
        public void BuildFocusRing(GraphicsDevice device)
        {
            var verts = new List<VertexPositionColor>();
            var color = Color.Gold;
            for (int i = 0; i < 40; i++)
            {
                float a1 = i * MathF.PI * 2f / 40f;
                float a2 = (i + 1) * MathF.PI * 2f / 40f;
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a1) * FocusRingRadius, 0.4f, MathF.Sin(a1) * FocusRingRadius), color));
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a2) * FocusRingRadius, 0.4f, MathF.Sin(a2) * FocusRingRadius), color));
            }
            _focusRingBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _focusRingBuffer.SetData(verts.ToArray());
            _focusRingPrimitiveCount = verts.Count / 2;
        }

        /// <summary>
        /// 绘制六边形网格线框
        /// </summary>
        public void DrawHexGrid3D(GraphicsDevice device, BasicEffect effect, Matrix viewMatrix, Matrix projectionMatrix)
        {
            if (_hexLineVertexBuffer == null) return;
            effect.View = viewMatrix;
            effect.Projection = projectionMatrix;
            effect.World = Matrix.Identity;
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_hexLineVertexBuffer);
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _hexLinePrimitiveCount);
            }
        }

        /// <summary>
        /// 绘制聚焦环（当前悬停地块）
        /// </summary>
        public void DrawFocusRing(GraphicsDevice device, BasicEffect effect, HexData hoveredHex)
        {
            if (_focusRingBuffer == null || hoveredHex == null) return;
            Matrix world = Matrix.CreateTranslation(hoveredHex.Center);
            effect.World = world;
            effect.DiffuseColor = Color.Gold.ToVector3();
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_focusRingBuffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, _focusRingPrimitiveCount);
            }
        }

        /// <summary>
        /// 绘制悬停高亮
        /// </summary>
        public void DrawHoverHighlight(GraphicsDevice device, BasicEffect effect, HexData hoveredHex)
        {
            if (_hoverHexVertexBuffer == null || hoveredHex == null) return;
            Matrix world = Matrix.CreateTranslation(hoveredHex.Center);
            effect.World = world;
            effect.DiffuseColor = Color.Cyan.ToVector3();
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_hoverHexVertexBuffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, HoverHexLineCount);
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _hexLineVertexBuffer?.Dispose();
            _hoverHexVertexBuffer?.Dispose();
            _focusRingBuffer?.Dispose();
            _disposed = true;
        }
    }

    // ==== 天体渲染 ====
    /// <summary>
    /// 天体渲染器
    /// 负责构建和绘制天体球体、光环、光束等效果
    /// </summary>
    public class CelestialRenderer : IDisposable
    {
        // 渲染资源
        private VertexBuffer _sphereVertexBuffer;
        private int _spherePrimitiveCount;
        // 纹理球（柏林噪声恒星表面）：UV 球体 + 2 张噪声纹理（红黄/黄白）
        private VertexBuffer _texturedSphereBuffer;
        private int _texturedSpherePrimitiveCount;
        private Texture2D _starTexRedYellow;
        private Texture2D _starTexYellowWhite;
        private VertexBuffer _solarRingBuffer;
        private int _solarRingPrimitiveCount;
        private VertexBuffer _glowRingBuffer;
        private int _glowRingPrimitiveCount;
        private VertexBuffer _compactRingBuffer;
        private int _compactRingPrimitiveCount;
        private VertexBuffer _blackHoleRingBuffer;
        private int _blackHoleRingPrimitiveCount;
        private VertexBuffer _beamBuffer;
        private int _beamPrimitiveCount;
        private bool _disposed = false;

        private readonly float _hexSize;
        private readonly float _mapMaxExtent;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="hexSize">六边形尺寸</param>
        /// <param name="mapMaxExtent">地图最大范围（用于光束线）</param>
        public CelestialRenderer(float hexSize = 4f, float mapMaxExtent = 100f)
        {
            _hexSize = hexSize;
            _mapMaxExtent = mapMaxExtent;
        }

        /// <summary>
        /// 构建单位球体网格（细分二十面体）
        /// </summary>
        public void BuildSphereMesh(GraphicsDevice device)
        {
            float t = (1f + MathF.Sqrt(5f)) / 2f;
            var icoVerts = new List<Vector3>
            {
                Vector3.Normalize(new Vector3(-1f, t, 0f)), Vector3.Normalize(new Vector3(1f, t, 0f)),
                Vector3.Normalize(new Vector3(-1f, -t, 0f)), Vector3.Normalize(new Vector3(1f, -t, 0f)),
                Vector3.Normalize(new Vector3(0f, -1f, t)), Vector3.Normalize(new Vector3(0f, 1f, t)),
                Vector3.Normalize(new Vector3(0f, -1f, -t)), Vector3.Normalize(new Vector3(0f, 1f, -t)),
                Vector3.Normalize(new Vector3(t, 0f, -1f)), Vector3.Normalize(new Vector3(t, 0f, 1f)),
                Vector3.Normalize(new Vector3(-t, 0f, -1f)), Vector3.Normalize(new Vector3(-t, 0f, 1f)),
            };

            var faces = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            var midCache = new Dictionary<(int, int), int>();
            for (int sub = 0; sub < 2; sub++)
            {
                var nextFaces = new List<int>();
                for (int f = 0; f < faces.Count / 3; f++)
                {
                    int a = faces[f * 3], b = faces[f * 3 + 1], c = faces[f * 3 + 2];
                    int ab = GetMidpoint(midCache, icoVerts, a, b);
                    int bc = GetMidpoint(midCache, icoVerts, b, c);
                    int ca = GetMidpoint(midCache, icoVerts, c, a);
                    nextFaces.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = nextFaces;
            }

            var verts = new VertexPositionColor[faces.Count];
            var white = Color.White;
            for (int i = 0; i < faces.Count; i++)
            {
                verts[i] = new VertexPositionColor(icoVerts[faces[i]], white);
            }
            _sphereVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Length, BufferUsage.None);
            _sphereVertexBuffer.SetData(verts);
            _spherePrimitiveCount = faces.Count / 3;
        }

        /// <summary>
        /// 构建纹理球（UV 经纬球）——用于柏林噪声恒星表面渲染。
        /// 同时生成两张恒星表面噪声纹理：红黄（太阳色）、黄白（高温星）。
        /// </summary>
        public void BuildTexturedSphere(GraphicsDevice device)
        {
            // ---- UV 经纬球（36 段 × 18 环）----
            const int segs = 36, rings = 18;
            var verts = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            for (int r = 0; r <= rings; r++)
            {
                float phi = (float)r / rings * MathF.PI;
                float v = (float)r / rings;
                for (int s = 0; s <= segs; s++)
                {
                    float theta = (float)s / segs * MathF.PI * 2f;
                    float u = (float)s / segs;
                    float x = MathF.Sin(phi) * MathF.Cos(theta);
                    float y = MathF.Cos(phi);
                    float z = MathF.Sin(phi) * MathF.Sin(theta);
                    var n = new Vector3(x, y, z);
                    verts.Add(new VertexPositionNormalTexture(n, n, new Vector2(u, v)));
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * (segs + 1) + s;
                    int b = a + segs + 1;
                    idx.Add((short)a); idx.Add((short)b); idx.Add((short)(a + 1));
                    idx.Add((short)(a + 1)); idx.Add((short)b); idx.Add((short)(b + 1));
                }
            }
            var expanded = new VertexPositionNormalTexture[idx.Count];
            for (int i = 0; i < idx.Count; i++)
                expanded[i] = verts[idx[i]];
            _texturedSphereBuffer = new VertexBuffer(device, VertexPositionNormalTexture.VertexDeclaration, expanded.Length, BufferUsage.None);
            _texturedSphereBuffer.SetData(expanded);
            _texturedSpherePrimitiveCount = expanded.Length / 3;

            // ---- 柏林噪声恒星表面纹理 ----
            _starTexRedYellow = TrueLanguage.General.PerlinNoise.GenerateStarTexture(device, 256, 0, 20260821);
            _starTexYellowWhite = TrueLanguage.General.PerlinNoise.GenerateStarTexture(device, 256, 1, 20260822);
        }

        /// <summary>
        /// 绘制柏林噪声纹理球（恒星表面）。
        /// </summary>
        public void DrawTexturedSphere3D(GraphicsDevice device, BasicEffect effect, Vector3 center, float radius,
            Texture2D texture, bool additiveGlow = false)
        {
            if (_texturedSphereBuffer == null || texture == null) return;
            // 保存状态（纹理球用 VertexPositionNormalTexture 管线）
            var oldTex = effect.Texture;
            var oldTexEnabled = effect.TextureEnabled;
            var oldWorld = effect.World;
            var oldVertexColor = effect.VertexColorEnabled;
            var oldLighting = effect.LightingEnabled;
            var oldDiffuse = effect.DiffuseColor;

            // 纹理球管线：VertexPositionNormalTexture → 需要关闭顶点色、开启光照（提供法线）
            effect.VertexColorEnabled = false;
            effect.LightingEnabled = true;
            effect.TextureEnabled = true;
            effect.Texture = texture;
            effect.DiffuseColor = Vector3.One;
            effect.AmbientLightColor = Vector3.One;   // 全亮度（噪声纹理自带颜色）
            effect.World = Microsoft.Xna.Framework.Matrix.CreateScale(radius) * Microsoft.Xna.Framework.Matrix.CreateTranslation(center);
            if (additiveGlow)
                device.BlendState = BlendState.Additive;
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_texturedSphereBuffer);
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _texturedSpherePrimitiveCount);
            }
            if (additiveGlow)
                device.BlendState = BlendState.Opaque;

            // 恢复状态
            effect.Texture = oldTex;
            effect.TextureEnabled = oldTexEnabled;
            effect.World = oldWorld;
            effect.VertexColorEnabled = oldVertexColor;
            effect.LightingEnabled = oldLighting;
            effect.DiffuseColor = oldDiffuse;
        }

        /// <summary>
        /// 中点辅助（球体细分）
        /// </summary>
        private int GetMidpoint(Dictionary<(int, int), int> cache, List<Vector3> verts, int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            if (cache.TryGetValue(key, out int mid)) return mid;
            mid = verts.Count;
            verts.Add(Vector3.Normalize((verts[a] + verts[b]) * 0.5f));
            cache[key] = mid;
            return mid;
        }

        /// <summary>
        /// 构建太阳光环（线段环）
        /// </summary>
        public void BuildSolarRing(GraphicsDevice device)
        {
            _solarRingBuffer = BuildCircleBuffer(device, _hexSize * 1.4f, 32, new Color(255, 200, 100));
            _solarRingPrimitiveCount = 32;
        }

        /// <summary>
        /// 构建光晕环
        /// </summary>
        public void BuildGlowRing(GraphicsDevice device)
        {
            _glowRingBuffer = BuildCircleBuffer(device, _hexSize * 1.2f, 24, new Color(150, 200, 255));
            _glowRingPrimitiveCount = 24;
        }

        /// <summary>
        /// 构建紧凑环
        /// </summary>
        public void BuildCompactRing(GraphicsDevice device)
        {
            _compactRingBuffer = BuildCircleBuffer(device, _hexSize * 0.9f, 20, new Color(200, 180, 255));
            _compactRingPrimitiveCount = 20;
        }

        /// <summary>
        /// 构建黑洞环
        /// </summary>
        public void BuildBlackHoleRing(GraphicsDevice device)
        {
            _blackHoleRingBuffer = BuildCircleBuffer(device, _hexSize * 1.6f, 36, new Color(255, 120, 80));
            _blackHoleRingPrimitiveCount = 36;
        }

        /// <summary>
        /// 构建光束（星系中心向外辐射的装饰线）
        /// </summary>
        public void BuildBeamLines(GraphicsDevice device)
        {
            var verts = new List<VertexPositionColor>();
            var color = new Color(60, 120, 200, 60);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * MathF.PI * 2f / 12f;
                Vector3 start = new Vector3(MathF.Cos(angle) * _mapMaxExtent * 0.2f, 0f, MathF.Sin(angle) * _mapMaxExtent * 0.2f);
                Vector3 end = new Vector3(MathF.Cos(angle) * _mapMaxExtent, 0f, MathF.Sin(angle) * _mapMaxExtent);
                verts.Add(new VertexPositionColor(start, color));
                verts.Add(new VertexPositionColor(end, color));
            }
            _beamBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _beamBuffer.SetData(verts.ToArray());
            _beamPrimitiveCount = verts.Count / 2;
        }

        /// <summary>
        /// 构建圆环线段缓冲（辅助）
        /// </summary>
        private VertexBuffer BuildCircleBuffer(GraphicsDevice device, float radius, int segments, Color color)
        {
            var verts = new List<VertexPositionColor>();
            for (int i = 0; i < segments; i++)
            {
                float a1 = i * MathF.PI * 2f / segments;
                float a2 = (i + 1) * MathF.PI * 2f / segments;
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a1) * radius, 0.3f, MathF.Sin(a1) * radius), color));
                verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a2) * radius, 0.3f, MathF.Sin(a2) * radius), color));
            }
            var vb = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            vb.SetData(verts.ToArray());
            return vb;
        }

        /// <summary>
        /// 获取天体绘制半径。
        /// 设计规范：六边形顶点到顶点距离 = 3 SAU（即 _hexHeight = 2*_hexSize = 3 SAU），
        /// 恒星 = 1 SAU 直径（半径 0.5 SAU = _hexSize/3），黑洞(含事件视界) = 1 SAU 直径。
        /// </summary>
        public float GetCelestialBodyRadius(CelestialBodyType type)
        {
            // 1 SAU 对应的世界单位 = 2*_hexSize / 3（因 3 SAU = 2*_hexSize）
            float oneSau = _hexSize * 2f / 3f;
            return oneSau * 0.5f;   // 半径 = 0.5 SAU（恒星/黑洞统一）
        }

        /// <summary>
        /// 绘制一个 3D 球体
        /// </summary>
        public void DrawSphere3D(GraphicsDevice device, BasicEffect effect, Vector3 center, float radius, Color color)
        {
            if (_sphereVertexBuffer == null) return;
            // 显式状态：普通球用 VertexPositionColor 顶点 → 顶点色管线（关闭光照/纹理）
            effect.VertexColorEnabled = true;
            effect.LightingEnabled = false;
            effect.TextureEnabled = false;
            effect.DiffuseColor = color.ToVector3();
            effect.World = Matrix.CreateScale(radius) * Matrix.CreateTranslation(center);
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_sphereVertexBuffer);
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, _spherePrimitiveCount);
            }
        }

        /// <summary>
        /// 绘制光环效果
        /// </summary>
        public void DrawRingEffect(GraphicsDevice device, BasicEffect effect, Vector3 center, VertexBuffer buffer, int primitiveCount)
        {
            if (buffer == null) return;
            Matrix world = Matrix.CreateTranslation(center);
            effect.World = world;
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(buffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, primitiveCount);
            }
        }

        /// <summary>
        /// 绘制所有天体（球体 + 光环 + 恒星光晕）
        /// </summary>
        public void DrawCelestialBodies3D(GraphicsDevice device, BasicEffect effect, Dictionary<(int, int), HexData> hexGrid)
        {
            foreach (var kvp in hexGrid)
            {
                var hex = kvp.Value;
                if (hex.Bodies.Count == 0) continue;
                CelestialBodyType type = hex.MainBody;
                Color color = CelestialColors.GetColor(type);

                // 黑洞由 BlackHoleRenderer（三吸积盘）单独绘制，这里跳过基础球避免双重绘制
                if (type.IsBlackHole())
                    continue;

                float radius = GetCelestialBodyRadius(type);

                // 恒星/致密星：柏林噪声表面纹理（红黄/黄白配色）+ 加法光晕
                if (type.IsStar() || type.IsCompactStar())
                {
                    // 配色：红/橙星 → 红黄纹理；黄/白/蓝星 → 黄白纹理
                    Texture2D starTex = (type == CelestialBodyType.RedStar || type == CelestialBodyType.RedGiant ||
                                         type == CelestialBodyType.BrownDwarf || type == CelestialBodyType.NeutronStar)
                        ? _starTexRedYellow : _starTexYellowWhite;

                    // 外层加法光晕（发光感）
                    DrawTexturedSphere3D(device, effect, hex.Center, radius * 1.35f, starTex, additiveGlow: true);
                    // 主体纹理球
                    DrawTexturedSphere3D(device, effect, hex.Center, radius, starTex);
                }
                else
                {
                    DrawSphere3D(device, effect, hex.Center, radius, color);
                }
            }
        }

        /// <summary>
        /// 绘制光束线
        /// </summary>
        public void DrawBeamLines(GraphicsDevice device, BasicEffect effect, Matrix viewMatrix, Matrix projectionMatrix)
        {
            if (_beamBuffer == null) return;
            effect.View = viewMatrix;
            effect.Projection = projectionMatrix;
            effect.World = Matrix.Identity;
            foreach (var pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(_beamBuffer);
                device.DrawPrimitives(PrimitiveType.LineList, 0, _beamPrimitiveCount);
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _sphereVertexBuffer?.Dispose();
            _texturedSphereBuffer?.Dispose();
            _starTexRedYellow?.Dispose();
            _starTexYellowWhite?.Dispose();
            _solarRingBuffer?.Dispose();
            _glowRingBuffer?.Dispose();
            _compactRingBuffer?.Dispose();
            _blackHoleRingBuffer?.Dispose();
            _beamBuffer?.Dispose();
            _disposed = true;
        }
    }
}
