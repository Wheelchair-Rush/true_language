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
                    indices.Add(a); indices.Add(b); indices.Add((short)(s + 1));
                    indices.Add((short)(s + 1)); indices.Add(b); indices.Add((short)(b + 1));
                }
            }

            _sphereVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            var coloredVerts = new VertexPositionColor[verts.Count];
            for (int i = 0; i < verts.Count; i++)
                coloredVerts[i] = new VertexPositionColor(verts[i], Color.White);
            _sphereVertexBuffer.SetData(coloredVerts);
            _spherePrimitiveCount = indices.Count / 3;

            var indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.None);
            indexBuffer.SetData(indices.ToArray());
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

        public void BuildOrbitLines(List<CelestialPlanet> planets)
        {
            var device = _graphics.GraphicsDevice;
            foreach (var planet in planets)
            {
                var verts = new List<VertexPositionColor>();
                int segments = 48;
                float radius = planet.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                var color = new Color(80, 80, 120, 100);
                for (int i = 0; i < segments; i++)
                {
                    float a1 = i * MathF.PI * 2f / segments;
                    float a2 = (i + 1) * MathF.PI * 2f / segments;
                    verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a1) * radius, 0f, MathF.Sin(a1) * radius), color));
                    verts.Add(new VertexPositionColor(new Vector3(MathF.Cos(a2) * radius, 0f, MathF.Sin(a2) * radius), color));
                }
                var buf = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
                buf.SetData(verts.ToArray());
                _orbitBuffers[planets.IndexOf(planet)] = buf;
                _orbitPrimitiveCounts[planets.IndexOf(planet)] = segments;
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
                device.RasterizerState = _rasterState;
                Effect.World = Matrix.Identity;
                foreach (var pass in Effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    device.SetVertexBuffer(kvp.Value);
                    device.DrawPrimitives(PrimitiveType.LineList, 0, _orbitPrimitiveCounts[kvp.Key]);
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

        public void DrawMoonOrbitLines(GraphicsDevice device, CelestialPlanet planet)
        {
            var verts = new List<VertexPositionColor>();
            int segments = 24;
            var color = new Color(60, 60, 100, 80);
            foreach (var moon in planet.Moons)
            {
                float radius = moon.OrbitRadiusSAU * CelestialConstants.SAU_TO_WORLD;
                for (int i = 0; i < segments; i++)
                {
                    float a1 = i * MathF.PI * 2f / segments;
                    float a2 = (i + 1) * MathF.PI * 2f / segments;
                    verts.Add(new VertexPositionColor(planet.Position + new Vector3(MathF.Cos(a1) * radius, 0f, MathF.Sin(a1) * radius), color));
                    verts.Add(new VertexPositionColor(planet.Position + new Vector3(MathF.Cos(a2) * radius, 0f, MathF.Sin(a2) * radius), color));
                }
            }
            if (verts.Count == 0) return;
            var buf = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            buf.SetData(verts.ToArray());
            device.RasterizerState = _rasterState;
            Effect.World = Matrix.Identity;
            foreach (var pass in Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.SetVertexBuffer(buf);
                device.DrawPrimitives(PrimitiveType.LineList, 0, verts.Count / 2);
            }
            buf.Dispose();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _sphereVertexBuffer?.Dispose();
            _focusRingBuffer?.Dispose();
            foreach (var buf in _orbitBuffers.Values) buf.Dispose();
            Effect?.Dispose();
            _disposed = true;
        }
    }
}
