using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project1.Effects;

namespace Project1
{
    /// <summary>
    /// 黑洞测试场景：黑洞 + 引力透镜吸积盘
    /// 吸积盘分为正面（扁平）和背面1+背面2（有体积，受引力弯曲）
    /// 当俯视时三个面扁平，平视时背面张开最多90度模拟光线弯曲
    /// </summary>
    public class BlackHoleScene
    {
        private GraphicsDeviceManager _graphics;

        private float _rotY = 0f;
        private float _rotX = 0.3f;
        private float _camDistance = 8f;
        private bool _dragging;
        private int _lastMouseX, _lastMouseY;
        private int _lastScrollWheelValue;

        // 黑洞 - 纯黑色球体
        private VertexPositionTexture[] _bhVertices;
        private short[] _bhIndices;
        private int _bhIndexCount;
        private VertexBuffer _bhVertexBuffer;
        private IndexBuffer _bhIndexBuffer;
        private BasicEffect _bhEffect;
        private Texture2D _bhTexture;

        // 吸积盘 - 正面半环（扁平，纯白色，空心）
        private VertexPositionColor[] _frontVertices;
        private short[] _frontIndices;
        private int _frontIndexCount;
        private VertexBuffer _frontVertexBuffer;
        private IndexBuffer _frontIndexBuffer;

        // 吸积盘 - 背面半环（有体积，带厚度，用于引力透镜弯曲效果）
        private VertexPositionColor[] _backVertices;
        private short[] _backIndices;
        private int _backIndexCount;
        private VertexBuffer _backVertexBuffer;
        private IndexBuffer _backIndexBuffer;

        private BasicEffect _diskEffect;
        private RasterizerState _rasterState;
        private float _diskRotation = 0f;

        // M键回退去抖
        private bool _mWasPressed;

        // 返回回调
        public Action OnBack;

        public BlackHoleScene(GraphicsDeviceManager graphics, Game game)
        {
            _graphics = graphics;
        }

        public void LoadContent(GraphicsDevice device)
        {
            _bhEffect = new BasicEffect(device) { TextureEnabled = true, LightingEnabled = false };
            _diskEffect = new BasicEffect(device) { VertexColorEnabled = true, LightingEnabled = false };
            _rasterState = new RasterizerState() { CullMode = CullMode.None };

            BuildBlackHole(device);
            BuildFrontDisk(device);
            BuildBackDisk(device);

        }

        public void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            var ms = Mouse.GetState();
            var ks = Keyboard.GetState();

            // 鼠标拖拽旋转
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

            // 滚轮缩放
            int scrollDelta = ms.ScrollWheelValue - _lastScrollWheelValue;
            if (scrollDelta != 0)
            {
                _camDistance -= scrollDelta * 0.05f;
                _camDistance = MathHelper.Clamp(_camDistance, 3f, 50f);
            }
            _lastScrollWheelValue = ms.ScrollWheelValue;

            // 吸积盘旋转已禁用（避免旋转产生的视觉错误）
            // _diskRotation += 0.005f;

            // R键重置
            if (ks.IsKeyDown(Keys.R))
            {
                _rotX = 0.3f;
                _rotY = 0f;
            }

            // M键返回星系地图
            if (ks.IsKeyDown(Keys.M) && !_mWasPressed)
            {
                OnBack?.Invoke();
            }
            _mWasPressed = ks.IsKeyDown(Keys.M);
        }

        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(Color.Black);

            // 相机位置
            Vector3 camPos = new Vector3(
                _camDistance * MathF.Cos(_rotX) * MathF.Sin(_rotY),
                _camDistance * MathF.Sin(_rotX),
                _camDistance * MathF.Cos(_rotX) * MathF.Cos(_rotY)
            );

            Matrix view = Matrix.CreateLookAt(camPos, Vector3.Zero, Vector3.UnitY);
            float aspectRatio = (float)device.PresentationParameters.BackBufferWidth /
                                (float)device.PresentationParameters.BackBufferHeight;
            float fov = MathF.PI / 4f;
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(fov, aspectRatio, 0.1f, 500f);

            device.DepthStencilState = DepthStencilState.Default;

            float radius = 3f;

            // 计算相机俯仰角与弯曲角度
            // _rotX 范围约 [-PI/2, PI/2]，0 表示平视，PI/2 表示俯视
            // 弯曲角度：俯视时=0度（平面），平视时=90度（背面完全张开）
            float absLat = MathF.Abs(_rotX);
            float bendAngle = MathHelper.Clamp((MathF.PI / 2f - absLat) / (MathF.PI / 2f), 0f, 1f) * MathF.PI / 2f;

            // 计算摄像头在吸积盘平面上的方位角（用于正面/背面分割）
            float camAzimuth = MathF.Atan2(camPos.X, camPos.Z);
            while (camAzimuth < 0) camAzimuth += MathF.PI * 2f;
            while (camAzimuth >= MathF.PI * 2f) camAzimuth -= MathF.PI * 2f;

            // 正面半环：朝向摄像头的半环（始终扁平）
            Matrix frontWorld = Matrix.CreateRotationY(camAzimuth) * Matrix.CreateScale(radius);

            // 1. 先画背面吸积盘（引力透镜效果）
            // 变换顺序：X旋转（弯曲）→ Y旋转（定位到背面）→ 缩放
            // 接缝在X轴上，绕X轴弯曲时接缝不动，弧向上/下弯曲
            // 弯曲后面朝方向始终向上/向下，不随方位角旋转

            // 弯曲方向：根据摄像机高度决定
            // 摄像机在上方时向上弯，在下方时向下弯
            float bendDir = _rotX >= 0f ? 1f : -1f;

            // 先弯曲（绕X轴），再定位（绕Y轴旋转到背面），最后缩放
            Matrix back1World = Matrix.CreateRotationX(bendDir * bendAngle) * Matrix.CreateRotationY(camAzimuth + MathF.PI) * Matrix.CreateScale(radius);
            DrawBackDisk(device, back1World, view, projection);

            Matrix back2World = Matrix.CreateRotationX(-bendDir * bendAngle) * Matrix.CreateRotationY(camAzimuth + MathF.PI) * Matrix.CreateScale(radius);
            DrawBackDisk(device, back2World, view, projection);

            // 2. 画正面吸积盘（保持扁平）
            DrawFrontDisk(device, frontWorld, view, projection);

            // 3. 黑洞球体（画在最前面，遮挡吸积盘中心）
            Matrix bhWorld = Matrix.CreateScale(radius * 0.5f);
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

        /// <summary>
        /// 创建正面吸积盘：扁平半环，纯白色，空心
        /// 与BuildBackDisk共享相同几何体结构：接缝在X轴，弧沿+Z方向
        /// </summary>
        private void BuildFrontDisk(GraphicsDevice device)
        {
            int segments = 64;
            int rings = 20;
            float innerRadius = 0.7f;
            float outerRadius = 3.5f;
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

                    // 接缝在X轴（angle=0 → +X, angle=PI → -X），弧沿+Z方向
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

            _frontVertices = verts.ToArray();
            _frontIndices = indices.ToArray();
            _frontIndexCount = indices.Count;

            _frontVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _frontVertices.Length, BufferUsage.None);
            _frontVertexBuffer.SetData(_frontVertices);
            _frontIndexBuffer = new IndexBuffer(device, typeof(short), _frontIndexCount, BufferUsage.None);
            _frontIndexBuffer.SetData(_frontIndices);
        }

        /// <summary>
        /// 创建背面吸积盘：半环带厚度，用于引力透镜弯曲效果
        /// 几何体：接缝在X轴（angle=0 → +X, angle=PI → -X），厚度居中
        /// 与正面盘共享相同几何体结构，确保接缝对齐
        /// </summary>
        private void BuildBackDisk(GraphicsDevice device)
        {
            int segments = 64;
            int rings = 20;
            float innerRadius = 0.7f;
            float outerRadius = 3.5f;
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

                    // 接缝在X轴（angle=0 → +X, angle=PI → -X），厚度居中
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

            _backVertices = verts.ToArray();
            _backIndices = indices.ToArray();
            _backIndexCount = indices.Count;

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

        public void UnloadContent()
        {
            _bhEffect?.Dispose();
            _diskEffect?.Dispose();
            _rasterState?.Dispose();
            if (_bhVertexBuffer != null) _bhVertexBuffer.Dispose();
            if (_bhIndexBuffer != null) _bhIndexBuffer.Dispose();
            if (_frontVertexBuffer != null) _frontVertexBuffer.Dispose();
            if (_frontIndexBuffer != null) _frontIndexBuffer.Dispose();
            if (_backVertexBuffer != null) _backVertexBuffer.Dispose();
            if (_backIndexBuffer != null) _backIndexBuffer.Dispose();
            _bhTexture?.Dispose();
        }
    }
}