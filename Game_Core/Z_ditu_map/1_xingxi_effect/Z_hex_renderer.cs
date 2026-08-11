using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using TrueLanguage.Map.Data;

namespace TrueLanguage.Map.Effects
{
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
            var color = new Color(70, 110, 170, 120);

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
                    verts.Add(new VertexPositionColor(p1, color));
                    verts.Add(new VertexPositionColor(p2, color));
                }
            }

            _hexLineVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, verts.Count, BufferUsage.None);
            _hexLineVertexBuffer.SetData(verts.ToArray());
            _hexLinePrimitiveCount = verts.Count / 2;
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
                device.DrawPrimitives(PrimitiveType.LineList, 0, _hexLinePrimitiveCount);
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
}