using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TrueLanguage.Map.Data;

namespace TrueLanguage.Map.Effects
{
    /// <summary>
    /// 天体渲染器
    /// 负责构建和绘制天体球体、光环、光束等效果
    /// </summary>
    public class CelestialRenderer : IDisposable
    {
        // 渲染资源
        private VertexBuffer _sphereVertexBuffer;
        private int _spherePrimitiveCount;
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
        /// 获取天体绘制半径
        /// </summary>
        public float GetCelestialBodyRadius(CelestialBodyType type)
        {
            if (type.IsStar()) return _hexSize * 0.55f;
            if (type.IsBlackHole()) return _hexSize * 0.8f;
            return _hexSize * 0.35f;
        }

        /// <summary>
        /// 绘制一个 3D 球体
        /// </summary>
        public void DrawSphere3D(GraphicsDevice device, BasicEffect effect, Vector3 center, float radius, Color color)
        {
            if (_sphereVertexBuffer == null) return;
            Matrix world = Matrix.CreateScale(radius) * Matrix.CreateTranslation(center);
            effect.World = world;
            effect.DiffuseColor = color.ToVector3();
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
        /// 绘制所有天体（球体 + 光环）
        /// </summary>
        public void DrawCelestialBodies3D(GraphicsDevice device, BasicEffect effect, Dictionary<(int, int), HexData> hexGrid)
        {
            foreach (var kvp in hexGrid)
            {
                var hex = kvp.Value;
                if (hex.Bodies.Count == 0) continue;
                CelestialBodyType type = hex.MainBody;
                Color color = CelestialColors.GetColor(type);
                float radius = GetCelestialBodyRadius(type);
                DrawSphere3D(device, effect, hex.Center, radius, color);

                // 恒星加光环
                if (type.IsStar() && _solarRingBuffer != null)
                {
                    DrawRingEffect(device, effect, hex.Center, _solarRingBuffer, _solarRingPrimitiveCount);
                }
                else if (type.IsBlackHole() && _blackHoleRingBuffer != null)
                {
                    DrawRingEffect(device, effect, hex.Center, _blackHoleRingBuffer, _blackHoleRingPrimitiveCount);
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
            _solarRingBuffer?.Dispose();
            _glowRingBuffer?.Dispose();
            _compactRingBuffer?.Dispose();
            _blackHoleRingBuffer?.Dispose();
            _beamBuffer?.Dispose();
            _disposed = true;
        }
    }
}