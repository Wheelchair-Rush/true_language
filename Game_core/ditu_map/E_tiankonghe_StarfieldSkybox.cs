// tiankonghe 天空盒（程序生成星空球 + 星座连线，无需贴图/程序生图）
// 用法：任何 3D 场景 Draw 开头调用 Draw(device, view, projection, cameraPos)：
//   - 星空球：半径固定的大球面，随机散布恒星点（象征性点光源），随相机平移（像真实星空无限远）
//   - 星座连线：把相邻的亮星用细线连起来，形成星座图案
// 生成：纯几何（PointList 点 + LineList 线），不加载任何图片，不依赖 GPU 纹理。
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TrueLanguage.Map.Effects
{
    /// <summary>
    /// 程序生成天空盒：星空球（随机恒星点）+ 星座连线。
    /// 星星作为点渲染（PointList），点大小固定（不受透视缩放影响，始终可见）。
    /// 星座线用相邻亮星连接（LineList）。
    /// </summary>
    public class StarfieldSkybox : IDisposable
    {
        // ===== 星空球参数 =====
        private const float SkyRadius = 50000f;   // 星空球半径（远大于场景尺度，像无限远）
        private const int StarCount = 600;        // 恒星点数
        private const int BrightStarCount = 40;   // 亮星（用于星座连线）

        // ===== GPU 资源 =====
        private VertexBuffer _starBuffer;         // 恒星点（PointList）
        private int _starCount;
        private VertexBuffer _constellationBuffer; // 星座线（LineList）
        private int _constellationLineCount;
        private BasicEffect _effect;
        private RasterizerState _rasterState;
        private BlendState _blendState;

        private bool _disposed;

        /// <summary>构建星空（随机种子可固定，保证每次进入同一星空）</summary>
        public void Build(GraphicsDevice device, int seed = 20260821)
        {
            var rng = new Random(seed);

            // ---- 生成随机恒星点（单位球面上均匀分布 → 缩放 SkyRadius）----
            var starPts = new Vector3[StarCount];
            var starColors = new Color[StarCount];
            var stars = new List<(Vector3 Dir, float Brightness)>();   // 亮星记录（用于星座）

            for (int i = 0; i < StarCount; i++)
            {
                // 均匀球面分布：用归一化高斯或（u,v）等面积映射
                float u = (float)rng.NextDouble() * 2f - 1f;
                float phi = (float)(rng.NextDouble() * MathHelper.TwoPi);
                float s = MathF.Sqrt(1f - u * u);
                Vector3 dir = new Vector3(s * MathF.Cos(phi), u, s * MathF.Sin(phi));
                dir = Vector3.Normalize(dir);

                // 亮度随机（大小/颜色随亮度）
                float brightness = 0.3f + (float)rng.NextDouble() * 0.7f;
                Color col = PickStarColor(rng, brightness);
                starPts[i] = dir * SkyRadius;
                starColors[i] = col;

                if (i < BrightStarCount)
                    stars.Add((dir, brightness));   // 前 BrightStarCount 颗作为亮星（星座）
            }

            // ---- 星座连线：把亮星按"角距离最近"连成线（模拟星座）----
            var lineVerts = new List<VertexPositionColor>();
            var used = new HashSet<(int, int)>();
            for (int i = 0; i < stars.Count; i++)
            {
                // 每颗亮星连到最近的 2 颗未连接亮星
                var nearest = new List<int>();
                var candidates = new List<(float Dist, int Idx)>();
                for (int j = 0; j < stars.Count; j++)
                {
                    if (i == j) continue;
                    float ang = MathF.Acos(MathHelper.Clamp(Vector3.Dot(stars[i].Dir, stars[j].Dir), -1f, 1f));
                    candidates.Add((ang, j));
                }
                candidates.Sort((a, b) => a.Dist.CompareTo(b.Dist));
                for (int k = 0; k < candidates.Count && nearest.Count < 2; k++)
                {
                    int j = candidates[k].Idx;
                    int keyA = Math.Min(i, j), keyB = Math.Max(i, j);
                    if (used.Contains((keyA, keyB))) continue;
                    used.Add((keyA, keyB));
                    nearest.Add(j);
                    var col = new Color(160, 190, 255, 90);
                    lineVerts.Add(new VertexPositionColor(stars[i].Dir * SkyRadius, col));
                    lineVerts.Add(new VertexPositionColor(stars[j].Dir * SkyRadius, col));
                }
            }
            _constellationLineCount = lineVerts.Count / 2;

            // ---- 构建 GPU 缓冲 ----
            _starCount = StarCount;
            _starBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, StarCount, BufferUsage.None);
            _starBuffer.SetData(CreateStarVertices(starPts, starColors));

            if (lineVerts.Count > 0)
            {
                _constellationBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, lineVerts.Count, BufferUsage.None);
                _constellationBuffer.SetData(lineVerts.ToArray());
            }

            _effect = new BasicEffect(device) { VertexColorEnabled = true, LightingEnabled = false };
            _rasterState = new RasterizerState { CullMode = CullMode.None };
            _blendState = BlendState.Additive;
        }

        private static VertexPositionColor[] CreateStarVertices(Vector3[] pts, Color[] cols)
        {
            var v = new VertexPositionColor[pts.Length];
            for (int i = 0; i < pts.Length; i++)
                v[i] = new VertexPositionColor(pts[i], cols[i]);
            return v;
        }

        /// <summary>恒星颜色（按亮度/温度随机：蓝白→黄→红）</summary>
        private static Color PickStarColor(Random rng, float brightness)
        {
            float t = (float)rng.NextDouble();
            Color baseCol = t switch
            {
                < 0.3f => new Color(180, 200, 255),   // 蓝白
                < 0.6f => new Color(255, 250, 230),   // 黄白
                < 0.85f => new Color(255, 220, 150),  // 橙黄
                _ => new Color(255, 160, 120),        // 红
            };
            return new Color((int)(baseCol.R * brightness), (int)(baseCol.G * brightness), (int)(baseCol.B * brightness));
        }

        /// <summary>
        /// 绘制星空（在场景 Draw 开头调用，画完星空再画场景物体）。
        /// 星空球固定在世界原点（天球不随相机平移），用"只读深度不写"：
        /// 前景天体（恒星/行星）正确遮挡星空，星空不会画到天体上面。
        /// </summary>
        public void Draw(GraphicsDevice device, Matrix view, Matrix projection, Vector3 cameraPos)
        {
            if (_starBuffer == null || _effect == null) return;

            // 星空球固定在世界原点（天球）：半径 50000 远大于场景尺度，
            // 相机在场景内移动时星空看起来无限远，且不会跟着相机跑到前景天体上
            Matrix world = Matrix.Identity;

            _effect.View = view;
            _effect.Projection = projection;
            _effect.World = world;
            _effect.VertexColorEnabled = true;
            _effect.LightingEnabled = false;
            _effect.DiffuseColor = Vector3.One;
            _effect.Alpha = 1f;

            // 只读深度不写：星空被前景遮挡，但不污染深度缓冲（后续物体正常深度测试）
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = _rasterState;
            device.BlendState = _blendState;                      // 加法混合（亮星更亮）

            // 星座线（先画，线在半透明背景）
            if (_constellationBuffer != null && _constellationLineCount > 0)
            {
                device.SetVertexBuffer(_constellationBuffer);
                foreach (var pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    device.DrawPrimitives(PrimitiveType.LineList, 0, _constellationLineCount);
                }
            }

            // 恒星点（后画，点盖在线上面）
            device.SetVertexBuffer(_starBuffer);
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.PointList, 0, _starCount);
            }

            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _starBuffer?.Dispose();
            _constellationBuffer?.Dispose();
            _effect?.Dispose();
            _rasterState?.Dispose();
            _blendState?.Dispose();
            _disposed = true;
        }
    }
}
