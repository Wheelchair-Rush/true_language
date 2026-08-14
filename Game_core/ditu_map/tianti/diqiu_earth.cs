using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Project1.Common;
using Project1.Effects;

namespace Project1
{
    /// <summary>
    /// 3D游戏世界：Goldberg多面体地球
    /// </summary>
    public class GameWorld
    {
        private GraphicsDeviceManager _graphics;
        private GoldbergPolyhedron _polyhedron;
        private float _rotY = 0f;
        private float _rotX = 0.3f;
        private bool _dragging;
        private int _lastMouseX, _lastMouseY;
        private BasicEffect _effect;
        private BasicEffect _sphereEffect;
        private RasterizerState _rasterState;
        private RasterizerState _wireRasterState;
        private Matrix _alignmentRotation = Matrix.Identity;
        private VertexPositionColor[] _pentagonVertices;
        private VertexPositionColor[] _hexagonVertices;
        private int _pentagonIndexCount;
        private int _hexagonIndexCount;
        private IndexBuffer _pentagonIndexBuffer;
        private IndexBuffer _hexagonIndexBuffer;
        private VertexBuffer _pentagonVertexBuffer;
        private VertexBuffer _hexagonVertexBuffer;
        private VertexPositionColor[] _pentagonLineVerts;
        private VertexPositionColor[] _hexagonLineVerts;
        private VertexBuffer _pentagonLineVertexBuffer;
        private VertexBuffer _hexagonLineVertexBuffer;
        private int _hoveredFaceIndex = -1;
        private VertexPositionTexture[] _sphereVertices;
        private short[] _sphereIndices;
        private int _sphereIndexCount;
        private VertexBuffer _sphereVertexBuffer;
        private IndexBuffer _sphereIndexBuffer;
        private Texture2D _earthTexture;
        private Vector3[] _faceCentroids;
        private int[] _faceTypes;

        // T 频率动态调整
        private int _frequency = 7;
        private bool[] _keyStates = new bool[2];
        private SpriteBatch _spriteBatch;
        private Texture2D _pixelTexture;
        private Texture2D _hudTexture;
        private string _hudCacheKey = "";

        // 相机缩放
        private float _camDistance = 8f;
        private int _lastScrollWheelValue = 0;

        // M键回退去抖
        private bool _mWasPressed;

        // 返回回调
        public Action OnBack;

        // 经济数据（由 Game1 注入，用于行星界面造舰 UI；null 则跳过经济 UI 渲染）
        private PoliticalEntity _politicalEntity;
        private EconomySystem _economySystem;

        /// <summary>
        /// 设置经济数据引用（行星界面造舰 UI 的数据来源）
        /// </summary>
        /// <param name="entity">政治实体（国名/人口/国库/舰队归属对象）</param>
        /// <param name="economy">经济系统（造舰扣费接口）</param>
        public void SetEconomy(PoliticalEntity entity, EconomySystem economy)
        {
            _politicalEntity = entity;
            _economySystem = economy;
        }

        // ==== 造舰 UI 状态（仅当注入经济数据后启用） ====
        private readonly Warship[] _buildableShips = { Warship.Corvette(), Warship.Destroyer(), Warship.Cruiser() };
        private Rectangle[] _buildButtonRects;   // 三个造舰按钮矩形（在 Draw 时按屏幕尺寸计算）
        private bool[] _buildButtonHovered = new bool[3]; // 造舰按钮悬停状态
        private bool _buildClickedHandled;       // 造舰点击去抖
        private string _buildMessage = "";       // 造舰结果提示（如"资金不足"）
        private float _buildMessageTimer = 0f;   // 提示显示计时

        public GameWorld(GraphicsDeviceManager graphics, Game game)
        {
            _graphics = graphics;
        }

        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixelTexture = new Texture2D(device, 1, 1);
            _pixelTexture.SetData(new Color[] { Color.White });

            Console.WriteLine($"Generating Goldberg polyhedron, Frequency = {_frequency}, T = {_frequency * _frequency}...");
            _polyhedron = GoldbergPolyhedron.Generate(_frequency);
            Console.WriteLine($"Generated: {_polyhedron.Vertices.Count} vertices, {_polyhedron.Faces.Count} faces");

            _effect = new BasicEffect(device)
            {
                VertexColorEnabled = true,
                LightingEnabled = false
            };
            _rasterState = new RasterizerState() { CullMode = CullMode.None };
            _wireRasterState = new RasterizerState() { CullMode = CullMode.None };

            BuildMesh(device);
            _alignmentRotation = ComputePoleAlignment();
            BuildEarthSphere(device);

        }

        public void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            var ms = Mouse.GetState();
            var ks = Keyboard.GetState();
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
            if (ks.IsKeyDown(Keys.R))
            {
                _rotX = 0.3f;
                _rotY = 0f;
            }
            // 频率调整：[ 降低, ] 升高
            if (ks.IsKeyDown(Keys.OemOpenBrackets) && !_keyStates[0])
            {
                if (_frequency > 1) { _frequency--; RebuildPolyhedron(_graphics.GraphicsDevice); }
                _keyStates[0] = true;
            }
            else if (!ks.IsKeyDown(Keys.OemOpenBrackets)) { _keyStates[0] = false; }

            if (ks.IsKeyDown(Keys.OemCloseBrackets) && !_keyStates[1])
            {
                if (_frequency < 60) { _frequency++; RebuildPolyhedron(_graphics.GraphicsDevice); }
                _keyStates[1] = true;
            }
            else if (!ks.IsKeyDown(Keys.OemCloseBrackets)) { _keyStates[1] = false; }

            // 鼠标滚轮缩放
            int scrollDelta = ms.ScrollWheelValue - _lastScrollWheelValue;
            if (scrollDelta != 0)
            {
                _camDistance -= scrollDelta * 0.01f;
                _camDistance = MathHelper.Clamp(_camDistance, 3f, 50f);
            }
            _lastScrollWheelValue = ms.ScrollWheelValue;

            // M键返回星系地图
            if (ks.IsKeyDown(Keys.M) && !_mWasPressed)
            {
                OnBack?.Invoke();
            }
            _mWasPressed = ks.IsKeyDown(Keys.M);

            // 造舰按钮点击检测（仅当注入经济数据后启用）
            if (_politicalEntity != null && _economySystem != null && _buildButtonRects != null)
            {
                if (ms.LeftButton == ButtonState.Released)
                    _buildClickedHandled = false;

                if (ms.LeftButton == ButtonState.Pressed && !_buildClickedHandled)
                {
                    for (int i = 0; i < _buildableShips.Length && i < _buildButtonRects.Length; i++)
                    {
                        if (_buildButtonRects[i].Contains(ms.X, ms.Y))
                        {
                            _buildClickedHandled = true;
                            _buildButtonHovered[i] = true;
                            // 调用经济系统造舰（扣费并加入舰队）
                            Warship built = _economySystem.Build(_buildableShips[i]);
                            if (built != null)
                            {
                                _buildMessage = $"建造成功: {built.Name}";
                                _buildMessageTimer = 3f;
                            }
                            else
                            {
                                _buildMessage = "资金不足，无法建造该舰种";
                                _buildMessageTimer = 3f;
                            }
                            break;
                        }
                    }
                }
            }

            // 造舰提示消息计时
            if (_buildMessageTimer > 0f)
            {
                _buildMessageTimer -= dt;
                if (_buildMessageTimer <= 0f)
                    _buildMessage = "";
            }
        }

        /// <summary>
        /// 计算第 index 个造舰按钮的矩形区域（在屏幕右侧纵向排列）
        /// </summary>
        /// <param name="index">按钮序号（0=轻型护卫舰,1=驱逐舰,2=巡洋舰）</param>
        /// <param name="topY">第一个按钮的顶部 Y 坐标</param>
        /// <returns>按钮矩形区域（点击检测用）</returns>
        private Rectangle BuildButtonRect(int index, int topY)
        {
            int btnW = 200;
            int btnH = 40;
            int btnX = 12;
            int offset = index * (btnH + 6);
            return new Rectangle(btnX, topY + offset, btnW, btnH);
        }

        private void RebuildPolyhedron(GraphicsDevice device)
        {
            if (_pentagonVertexBuffer != null) { _pentagonVertexBuffer.Dispose(); _pentagonVertexBuffer = null; }
            if (_hexagonVertexBuffer != null) { _hexagonVertexBuffer.Dispose(); _hexagonVertexBuffer = null; }
            if (_pentagonIndexBuffer != null) { _pentagonIndexBuffer.Dispose(); _pentagonIndexBuffer = null; }
            if (_hexagonIndexBuffer != null) { _hexagonIndexBuffer.Dispose(); _hexagonIndexBuffer = null; }
            if (_pentagonLineVertexBuffer != null) { _pentagonLineVertexBuffer.Dispose(); _pentagonLineVertexBuffer = null; }
            if (_hexagonLineVertexBuffer != null) { _hexagonLineVertexBuffer.Dispose(); _hexagonLineVertexBuffer = null; }
            _hudTexture?.Dispose();
            _hudTexture = null;
            _hudCacheKey = "";

            Console.WriteLine($"Rebuilding Goldberg polyhedron, Frequency = {_frequency}, T = {_frequency * _frequency}...");
            _polyhedron = GoldbergPolyhedron.Generate(_frequency);
            Console.WriteLine($"Generated: {_polyhedron.Vertices.Count} vertices, {_polyhedron.Faces.Count} faces");

            BuildMesh(device);
            _alignmentRotation = ComputePoleAlignment();
        }

        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            device.Clear(Color.Black);

            float radius = 3f;
            float sphereRadius = radius * 0.99f;
            float camDistance = _camDistance;
            float longitude = _rotY;
            float latitude = _rotX;
            Vector3 camPos = new Vector3(
                camDistance * MathF.Cos(latitude) * MathF.Sin(longitude),
                camDistance * MathF.Sin(latitude),
                camDistance * MathF.Cos(latitude) * MathF.Cos(longitude)
            );
            Matrix view = Matrix.CreateLookAt(camPos, Vector3.Zero, Vector3.UnitY);
            float aspectRatio = (float)device.PresentationParameters.BackBufferWidth /
                                (float)device.PresentationParameters.BackBufferHeight;
            // 透视投影（取代正交投影，使缩放可见）
            float fov = MathF.PI / 4f;
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(fov, aspectRatio, 0.1f, 200f);

            device.DepthStencilState = DepthStencilState.Default;

            DetectHoveredFace(camPos, view, projection, radius, device);
            Matrix world = _alignmentRotation * Matrix.CreateScale(radius);
            Matrix sphereWorld = Matrix.CreateScale(sphereRadius);

            device.RasterizerState = _rasterState;
            device.DepthStencilState = DepthStencilState.Default;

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

            if (_hoveredFaceIndex >= 0 && _hoveredFaceIndex < _faceCentroids.Length)
                DrawHoveredFace(_hoveredFaceIndex, view, projection, world, device);

            device.RasterizerState = _wireRasterState;
            device.DepthStencilState = DepthStencilState.DepthRead;
            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.RasterizerState = _wireRasterState;
                _effect.World = world;
                _effect.View = view;
                _effect.Projection = projection;
                _effect.VertexColorEnabled = true;
                if (_pentagonLineVertexBuffer != null)
                {
                    device.SetVertexBuffer(_pentagonLineVertexBuffer);
                    device.DrawPrimitives(PrimitiveType.LineList, 0, _pentagonLineVerts.Length / 2);
                }
                if (_hexagonLineVertexBuffer != null)
                {
                    device.SetVertexBuffer(_hexagonLineVertexBuffer);
                    device.DrawPrimitives(PrimitiveType.LineList, 0, _hexagonLineVerts.Length / 2);
                }
            }

            // HUD: 显示当前频率信息
            DrawHUD(device);
        }

        private void DrawHUD(GraphicsDevice device)
        {
            string hudText = $"T = {_frequency}²  |  面数: {_polyhedron.Faces.Count}  |  顶点: {_polyhedron.Vertices.Count}\n[← 降低频率  ]→ 升高频率  R 重置视角";
            if (_hudTexture == null || _hudCacheKey != hudText)
            {
                _hudTexture = CreateTextTextureSimple(device, hudText, 20, Microsoft.Xna.Framework.Color.White);
                _hudCacheKey = hudText;
            }
            _spriteBatch.Begin();
            _spriteBatch.Draw(_hudTexture, new Vector2(10, 10), Microsoft.Xna.Framework.Color.White);

            // 经济面板：显示国名/人口/国库/年产 + 造舰按钮 + 舰队列表
            if (_politicalEntity != null)
            {
                int panelX = 10;
                int panelY = 320;
                int panelWidth = 320;
                int lineHeight = 22;

                string nationText = $"国名: {_politicalEntity.Name}";
                string popText = $"人口: {_politicalEntity.Population}";
                string treasText = $"国库: {_politicalEntity.Treasury}";
                string incomeText = $"年产: {_politicalEntity.GetYearlyFundIncome()}";

                Texture2D texNation = CreateTextTextureSimple(device, nationText, 20, Microsoft.Xna.Framework.Color.White);
                Texture2D texPop = CreateTextTextureSimple(device, popText, 18, Microsoft.Xna.Framework.Color.LightGreen);
                Texture2D texTreas = CreateTextTextureSimple(device, treasText, 18, Microsoft.Xna.Framework.Color.Gold);
                Texture2D texIncome = CreateTextTextureSimple(device, incomeText, 16, Microsoft.Xna.Framework.Color.Cyan);

                _spriteBatch.Draw(texNation, new Vector2(panelX, panelY), Color.White);
                _spriteBatch.Draw(texPop, new Vector2(panelX, panelY + lineHeight), Color.White);
                _spriteBatch.Draw(texTreas, new Vector2(panelX, panelY + lineHeight * 2), Color.White);
                _spriteBatch.Draw(texIncome, new Vector2(panelX, panelY + lineHeight * 3), Color.White);

                // 造舰按钮（右侧）
                var preset = Warship.GetPresetFleet();
                int btnY = panelY + lineHeight * 4;
                if (_buildButtonRects == null || _buildButtonRects.Length != preset.Count)
                    _buildButtonRects = new Rectangle[preset.Count];
                for (int i = 0; i < preset.Count; i++)
                {
                    Rectangle bRect = BuildButtonRect(i, btnY);
                    _buildButtonRects[i] = bRect;
                    Color bColor = _buildButtonHovered[i] ? new Color(60, 60, 140, 220) : new Color(40, 40, 100, 180);
                    _spriteBatch.Draw(_pixelTexture, bRect, bColor);
                    int t = 1;
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(bRect.X, bRect.Y, bRect.Width, t), new Color(120, 160, 255));
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(bRect.X, bRect.Y + bRect.Height - t, bRect.Width, t), new Color(120, 160, 255));
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(bRect.X, bRect.Y, t, bRect.Height), new Color(120, 160, 255));
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(bRect.X + bRect.Width - t, bRect.Y, t, bRect.Height), new Color(120, 160, 255));
                    string btnLabel = $"{preset[i].Name} {preset[i].Cost}金";
                    Texture2D texBtn = CreateTextTextureSimple(device, btnLabel, 16, Color.White);
                    _spriteBatch.Draw(texBtn, new Vector2(bRect.X + 5, bRect.Y + 5), Color.White);
                }

                // 舰队列表
                int fleetY = btnY + preset.Count * 46 + 8;
                Texture2D texFleetTitle = CreateTextTextureSimple(device, "已建舰队:", 18, Color.LightCoral);
                _spriteBatch.Draw(texFleetTitle, new Vector2(panelX, fleetY), Color.White);
                var grouped = _politicalEntity.Fleet.GroupBy(w => w.Name);
                int fy = fleetY + lineHeight;
                foreach (var g in grouped)
                {
                    Texture2D texFleet = CreateTextTextureSimple(device, $"{g.Key} x{g.Count()}", 16, Color.WhiteSmoke);
                    _spriteBatch.Draw(texFleet, new Vector2(panelX, fy), Color.White);
                    fy += lineHeight;
                }
            }

            _spriteBatch.End();
        }

        private Texture2D CreateTextTextureSimple(GraphicsDevice device, string text, int fontSize, Microsoft.Xna.Framework.Color color)
        {
            // 使用微软雅黑字体以支持中文渲染（国名/舰种/舰队名称均为中文）
            using (var font = new System.Drawing.Font("Microsoft YaHei", fontSize, System.Drawing.FontStyle.Regular))
            {
                using (var tempBmp = new System.Drawing.Bitmap(1, 1))
                using (var g = System.Drawing.Graphics.FromImage(tempBmp))
                {
                    var size = g.MeasureString(text, font);
                    int width = (int)(size.Width + 10);
                    int height = (int)(size.Height + 10);

                    using (var bitmap = new System.Drawing.Bitmap(width, height))
                    using (var g2 = System.Drawing.Graphics.FromImage(bitmap))
                    {
                        g2.Clear(System.Drawing.Color.Transparent);
                        g2.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B)))
                            g2.DrawString(text, font, brush, 5, 5);

                        var texture = new Texture2D(device, width, height);
                        var data = new Microsoft.Xna.Framework.Color[width * height];
                        for (int y = 0; y < height; y++)
                            for (int x = 0; x < width; x++)
                            {
                                var c = bitmap.GetPixel(x, y);
                                data[y * width + x] = new Microsoft.Xna.Framework.Color(c.R, c.G, c.B, c.A);
                            }
                        texture.SetData(data);
                        return texture;
                    }
                }
            }
        }

        private Matrix ComputePoleAlignment()
        {
            Vector3 pentCentroid = Vector3.Zero;
            foreach (var face in _polyhedron.Faces)
            {
                if (face.Length == 5)
                {
                    foreach (int vi in face)
                        pentCentroid += _polyhedron.Vertices[vi];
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

            // Load earth texture
            string[] texturePaths = new string[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content", "earth.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Content", "earth.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content", "earth.png.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Content", "earth.png.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content", "earth.jpg"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Content", "earth.jpg"),
            };
            bool textureLoaded = false;
            foreach (var path in texturePaths)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        _earthTexture = Texture2D.FromFile(device, path);
                        textureLoaded = true;
                        break;
                    }
                }
                catch { }
            }
            if (!textureLoaded)
            {
                _earthTexture = new Texture2D(device, 5400, 2700);
                var colorData = new Color[5400 * 2700];
                for (int i = 0; i < colorData.Length; i++)
                    colorData[i] = Color.SteelBlue;
                _earthTexture.SetData(colorData);
            }
        }

        private void BuildMesh(GraphicsDevice device)
        {
            var verts = _polyhedron.Vertices;
            var faces = _polyhedron.Faces;
            var pentVerts = new List<VertexPositionColor>();
            var pentIndices = new List<short>();
            var hexVerts = new List<VertexPositionColor>();
            var hexIndices = new List<short>();
            var pentLineVerts = new List<VertexPositionColor>();
            var hexLineVerts = new List<VertexPositionColor>();

            foreach (var face in faces)
            {
                List<VertexPositionColor> faceVerts, lineVerts;
                List<short> faceIndices;
                if (face.Length == 5)
                { faceVerts = pentVerts; faceIndices = pentIndices; lineVerts = pentLineVerts; }
                else
                { faceVerts = hexVerts; faceIndices = hexIndices; lineVerts = hexLineVerts; }

                short baseIdx = (short)faceVerts.Count;
                for (int i = 0; i < face.Length; i++)
                    faceVerts.Add(new VertexPositionColor(verts[face[i]], Color.White));
                for (int i = 1; i < face.Length - 1; i++)
                { faceIndices.Add(baseIdx); faceIndices.Add((short)(baseIdx + i)); faceIndices.Add((short)(baseIdx + i + 1)); }
                for (int i = 0; i < face.Length; i++)
                { int next = (i + 1) % face.Length; lineVerts.Add(new VertexPositionColor(verts[face[i]], Color.White)); lineVerts.Add(new VertexPositionColor(verts[face[next]], Color.White)); }
            }

            _pentagonVertices = pentVerts.ToArray();
            _pentagonIndexCount = pentIndices.Count;
            _hexagonVertices = hexVerts.ToArray();
            _hexagonIndexCount = hexIndices.Count;
            _pentagonLineVerts = pentLineVerts.ToArray();
            _hexagonLineVerts = hexLineVerts.ToArray();

            if (_pentagonIndexCount > 0)
            {
                _pentagonIndexBuffer = new IndexBuffer(device, typeof(short), _pentagonIndexCount, BufferUsage.None);
                _pentagonIndexBuffer.SetData(pentIndices.ToArray());
                for (int i = 0; i < _pentagonVertices.Length; i++) _pentagonVertices[i].Color = Color.Orange;
                _pentagonVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _pentagonVertices.Length, BufferUsage.None);
                _pentagonVertexBuffer.SetData(_pentagonVertices);
            }
            if (_hexagonIndexCount > 0)
            {
                _hexagonIndexBuffer = new IndexBuffer(device, typeof(short), _hexagonIndexCount, BufferUsage.None);
                _hexagonIndexBuffer.SetData(hexIndices.ToArray());
                for (int i = 0; i < _hexagonVertices.Length; i++) _hexagonVertices[i].Color = Color.LawnGreen;
                _hexagonVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _hexagonVertices.Length, BufferUsage.None);
                _hexagonVertexBuffer.SetData(_hexagonVertices);
            }
            for (int i = 0; i < _pentagonLineVerts.Length; i++) _pentagonLineVerts[i].Color = Color.DarkRed;
            for (int i = 0; i < _hexagonLineVerts.Length; i++) _hexagonLineVerts[i].Color = Color.DarkGreen;
            if (_pentagonLineVerts.Length > 0)
            { _pentagonLineVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _pentagonLineVerts.Length, BufferUsage.None); _pentagonLineVertexBuffer.SetData(_pentagonLineVerts); }
            if (_hexagonLineVerts.Length > 0)
            { _hexagonLineVertexBuffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _hexagonLineVerts.Length, BufferUsage.None); _hexagonLineVertexBuffer.SetData(_hexagonLineVerts); }

            _faceCentroids = new Vector3[faces.Count];
            _faceTypes = new int[faces.Count];
            for (int i = 0; i < faces.Count; i++)
            {
                Vector3 centroid = Vector3.Zero;
                foreach (int vi in faces[i]) centroid += verts[vi];
                _faceCentroids[i] = Vector3.Normalize(centroid);
                _faceTypes[i] = faces[i].Length == 5 ? 1 : 0;
            }
        }

        private void DetectHoveredFace(Vector3 camPos, Matrix view, Matrix projection, float radius, GraphicsDevice device)
        {
            var ms = Mouse.GetState();
            _hoveredFaceIndex = -1;
            if (_faceCentroids == null || _faceCentroids.Length == 0) return;
            float ndcX = (2f * ms.X / (float)device.PresentationParameters.BackBufferWidth - 1f);
            float ndcY = -(2f * ms.Y / (float)device.PresentationParameters.BackBufferHeight - 1f);
            Vector3 forward = new Vector3(view.M13, view.M23, view.M33);
            Vector3 right = new Vector3(view.M11, view.M21, view.M31);
            Vector3 up = new Vector3(view.M12, view.M22, view.M32);
            Vector3 rayDir = Vector3.Normalize(forward + ndcX * right - ndcY * up);
            float b = Vector3.Dot(rayDir, camPos);
            float c = Vector3.Dot(camPos, camPos) - radius * radius;
            float discriminant = b * b - c;
            if (discriminant < 0) return;
            float t = -b - MathF.Sqrt(discriminant);
            if (t < 0) t = -b + MathF.Sqrt(discriminant);
            if (t < 0) return;
            Vector3 hitPoint = camPos + t * rayDir;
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
                foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply(); device.RasterizerState = _rasterState;
                    _effect.World = world; _effect.View = view; _effect.Projection = projection; _effect.VertexColorEnabled = true;
                    device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, faceVertCount, 0, faceVertCount - 2);
                }
            }
        }

        public void UnloadContent()
        {
            _effect?.Dispose(); _sphereEffect?.Dispose(); _rasterState?.Dispose(); _wireRasterState?.Dispose();
            _spriteBatch?.Dispose(); _pixelTexture?.Dispose(); _hudTexture?.Dispose();
            if (_pentagonVertexBuffer != null) _pentagonVertexBuffer.Dispose();
            if (_hexagonVertexBuffer != null) _hexagonVertexBuffer.Dispose();
            if (_pentagonIndexBuffer != null) _pentagonIndexBuffer.Dispose();
            if (_hexagonIndexBuffer != null) _hexagonIndexBuffer.Dispose();
            if (_pentagonLineVertexBuffer != null) _pentagonLineVertexBuffer.Dispose();
            if (_hexagonLineVertexBuffer != null) _hexagonLineVertexBuffer.Dispose();
            if (_sphereVertexBuffer != null) _sphereVertexBuffer.Dispose();
            if (_sphereIndexBuffer != null) _sphereIndexBuffer.Dispose();
            if (_earthTexture != null) _earthTexture.Dispose();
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
            Console.WriteLine($"T-number: {T} (Frequency={Frequency})");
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
            Console.WriteLine($"Grid points: {totalGridPoints}");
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
            Console.WriteLine($"Triangles: {totalTriangles}");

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
            Console.WriteLine($"Goldberg faces: {faces.Count} (pentagons: {pentCount}, hexagons: {hexCount})");
            var faceCountMap = new Dictionary<int, int>();
            foreach (var face in faces) { if (!faceCountMap.ContainsKey(face.Length)) faceCountMap[face.Length] = 0; faceCountMap[face.Length]++; }
            Console.WriteLine("Face distribution:");
            foreach (var kvp in faceCountMap) Console.WriteLine($"  {kvp.Key}-gon: {kvp.Value}");
            Console.WriteLine($"Goldberg vertices: {goldbergVerts.Length}");

            return new GoldbergPolyhedron { Vertices = goldbergVerts.ToList(), Faces = faces, PentagonCount = pentCount, HexagonCount = hexCount };
        }

        private static int Gcd(int a, int b) { while (b != 0) { int t = b; b = a % b; a = t; } return a; }
    }
}