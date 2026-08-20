// xingxi 星系互动
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Map.Data;

namespace TrueLanguage.Map.Hudon
{
    /// <summary>
    /// 星系地图相机控制器
    /// 负责相机位置、旋转、缩放、平移以及鼠标/键盘交互
    /// 符合设计文档：始终注视地图中心，Shift+方向键旋转，滚轮/Page键缩放，左键平移，右键旋转
    /// </summary>
    public class GalaxyCameraController
    {
        // ===== 相机参数 =====
        public Vector3 CameraTarget { get; set; } = Vector3.Zero;
        public float CameraDistance { get; set; }
        public float OrbitAngle { get; set; } = 0f;
        public float TiltAngle { get; set; } = 0.45f;

        public Matrix ViewMatrix { get; private set; }
        public Matrix ProjectionMatrix { get; private set; }

        // ===== 边界限制 =====
        /// <summary>
        /// 焦点移动边界半径（地图/天体系统允许的最大范围，未设置时默认为 0 会锁死平移）
        /// </summary>
        public float MaxRadius { get; set; }

        // ===== 滚轮占用标志（供时间速率 UI 等组件声明占用滚轮，避免滚轮冲突） =====
        /// <summary>
        /// 标记滚轮当前是否被其他互动组件（如时间速率切换）占用。占用时相机不响应滚轮缩放。
        /// </summary>
        public static bool ScrollWheelBlocked { get; set; }

        // ===== 鼠标交互状态 =====
        private int _lastScrollWheelValue;
        private bool _leftDragging;
        private bool _rightDragging;
        private bool _middleDragging;
        private int _clickStartX;
        private int _clickStartY;
        private int _rightClickStartX;
        private int _rightClickStartY;
        private bool _pendingRightClick;
        private int _lastMouseX;
        private int _lastMouseY;

        // 本帧拖拽位移标记（按下并移动 >0px；点击无位移不算）
        // 平移拖拽（左/中键，移动相机焦点）与旋转拖拽（右键，调整视角角度）分开，
        // 用于"移动才脱离跟随、旋转角度不脱离"。
        private bool _draggedPanThisFrame;
        private bool _draggedRotateThisFrame;

        /// <summary>本帧是否发生了平移拖拽（左/中键按下并移动）—— 移动相机焦点</summary>
        public bool DraggedPanThisFrame => _draggedPanThisFrame;

        /// <summary>本帧是否发生了旋转拖拽（右键按下并移动）—— 调整视角角度</summary>
        public bool DraggedRotateThisFrame => _draggedRotateThisFrame;

        // ===== 键盘状态（用于连续移动） =====
        private KeyboardState _currentKeyboard;
        private KeyboardState _previousKeyboard;

        private readonly GraphicsDeviceManager _graphics;

        // ===== 缩放/移动速度系数（非线性） =====
        private const float ZoomSpeedBase = 0.0008f;
        private const float PanSpeedBase = 0.0022f;
        // 左键拖拽灵敏度系数（值越小越慢，0.35 约为原速度的 1/3）
        private const float LeftDragSensitivity = 0.35f;
        private const float MinDistance = 5f;
        private const float MaxDistance = 200000f;   // 放大到可俯瞰整个星系/天体系统（行星轨道间距 4500 SAU，最远轨道约 16 万世界单位）
        private const float MinTilt = 0.05f;
        private const float MaxTilt = 1.4f;

        /// <summary>
        /// 构造函数
        /// </summary>
        public GalaxyCameraController(GraphicsDeviceManager graphics)
        {
            _graphics = graphics;
            _lastScrollWheelValue = Mouse.GetState().ScrollWheelValue;
        }

        /// <summary>
        /// 初始化相机初始参数，并设置地图边界
        /// </summary>
        /// <param name="rings">地图环数（最大半径 = rings * hexSize * 2）</param>
        /// <param name="hexSize">六边形尺寸</param>
        public void Initialize(int rings, float hexSize)
        {
            CameraTarget = Vector3.Zero;
            MaxRadius = rings * hexSize * 2.2f;
            CameraDistance = MaxRadius + 20f;
            OrbitAngle = 0f;
            TiltAngle = 0.45f;
            _lastScrollWheelValue = Mouse.GetState().ScrollWheelValue;
        }

        /// <summary>
        /// 重置拖拽状态（场景切换时调用，防止按钮点击残留）
        /// </summary>
        public void ResetDragState()
        {
            _leftDragging = false;
            _rightDragging = false;
            _middleDragging = false;
            _lastMouseX = Mouse.GetState().X;
            _lastMouseY = Mouse.GetState().Y;
            _lastScrollWheelValue = Mouse.GetState().ScrollWheelValue;
        }

        /// <summary>
        /// 更新相机矩阵（View 和 Projection）
        /// </summary>
        public void UpdateCameraMatrices()
        {
            float camX = CameraTarget.X + CameraDistance * MathF.Cos(TiltAngle) * MathF.Sin(OrbitAngle);
            float camY = CameraTarget.Y + CameraDistance * MathF.Sin(TiltAngle);
            float camZ = CameraTarget.Z + CameraDistance * MathF.Cos(TiltAngle) * MathF.Cos(OrbitAngle);
            Vector3 eye = new Vector3(camX, camY, camZ);
            ViewMatrix = Matrix.CreateLookAt(eye, CameraTarget, Vector3.Up);

            var viewport = _graphics.GraphicsDevice.Viewport;
            float aspect = viewport.AspectRatio;
            // 远平面 400000：相机拉远（最高 200000）也能看到整个星系/天体系统，不被裁剪
            ProjectionMatrix = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, aspect, 0.1f, 400000f);
        }

        /// <summary>
        /// 屏幕位移 → 世界空间平移量（基础速度）
        /// </summary>
        public Vector3 GetScreenToWorldPan(float dx, float dy, float speedMultiplier = 1.0f)
        {
            float scale = CameraDistance * PanSpeedBase * speedMultiplier;
            Vector3 right = Vector3.Transform(Vector3.Right, Matrix.CreateRotationY(OrbitAngle));
            Vector3 forward = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(OrbitAngle));
            forward.Y = 0f; forward.Normalize();
            right.Y = 0f; right.Normalize();
            return (-right * dx * scale) + (forward * dy * scale);
        }

        /// <summary>
        /// 屏幕坐标 → 六边形（射线与 Y=0 平面求交）
        /// </summary>
        public HexData GetHexAtScreenPosition(int screenX, int screenY, HexGridManager hexGridManager)
        {
            var device = _graphics.GraphicsDevice;
            var viewport = device.Viewport;
            Vector3 near = viewport.Unproject(new Vector3(screenX, screenY, 0f), ProjectionMatrix, ViewMatrix, Matrix.Identity);
            Vector3 far = viewport.Unproject(new Vector3(screenX, screenY, 1f), ProjectionMatrix, ViewMatrix, Matrix.Identity);
            Vector3 dir = far - near;
            if (MathF.Abs(dir.Y) < 1e-6f) return null;

            float t = -near.Y / dir.Y;
            if (t < 0f) return null;

            Vector3 hit = near + dir * t;
            return hexGridManager.GetHexAtWorldPosition(hit);
        }

        /// <summary>
        /// 获取聚焦点在屏幕上的位置（用于绘制指引圆圈）
        /// </summary>
        public Vector2 GetFocusCircleScreenPosition(GraphicsDevice device)
        {
            var viewport = device.Viewport;
            Vector3 screenPos = viewport.Project(CameraTarget, ProjectionMatrix, ViewMatrix, Matrix.Identity);
            return new Vector2(screenPos.X, screenPos.Y);
        }

        /// <summary>
        /// 获取聚焦点距离（可用于动态光圈大小）
        /// </summary>
        public float GetFocusDistance() => CameraDistance;

        /// <summary>
        /// 更新鼠标和键盘输入
        /// 返回：是否发生了点击（拖拽距离<6像素）
        /// </summary>
        public bool UpdateInput(GameTime gameTime, out int clickX, out int clickY)
        {
            clickX = 0;
            clickY = 0;
            var mouse = Mouse.GetState();
            _previousKeyboard = _currentKeyboard;
            _currentKeyboard = Keyboard.GetState();
            _draggedPanThisFrame = false;      // 每帧重置
            _draggedRotateThisFrame = false;

            // ========== 滚轮缩放（非线性） ==========
            int scrollDelta = mouse.ScrollWheelValue - _lastScrollWheelValue;
            if (scrollDelta != 0)
            {
                // 滚轮被时间速率 UI 等组件占用时不缩放相机（避免滚轮同时改流速和视野）
                if (!ScrollWheelBlocked)
                {
                    float zoomFactor = ZoomSpeedBase * CameraDistance;
                    float delta = -scrollDelta * zoomFactor;
                    CameraDistance = MathHelper.Clamp(CameraDistance + delta, MinDistance, MaxDistance);
                }
                _lastScrollWheelValue = mouse.ScrollWheelValue;
            }

            // ========== PageUp / PageDown 长按连续缩放 ==========
            // 不再使用按下瞬间检测，改为按住时每帧移动
            float pageZoomStep = ZoomSpeedBase * CameraDistance * 40f;
            if (_currentKeyboard.IsKeyDown(Keys.PageUp))
            {
                CameraDistance = MathHelper.Clamp(CameraDistance - pageZoomStep, MinDistance, MaxDistance);
            }
            if (_currentKeyboard.IsKeyDown(Keys.PageDown))
            {
                CameraDistance = MathHelper.Clamp(CameraDistance + pageZoomStep, MinDistance, MaxDistance);
            }

            // ========== 键盘平移（无 Shift）速度提高三倍（原1.5 -> 4.5） ==========
            if (_currentKeyboard.IsKeyDown(Keys.LeftShift) || _currentKeyboard.IsKeyDown(Keys.RightShift))
            {
                float rotSpeed = 0.02f;
                float tiltSpeed = 0.015f;
                if (_currentKeyboard.IsKeyDown(Keys.Left) || _currentKeyboard.IsKeyDown(Keys.A))
                    OrbitAngle -= rotSpeed;
                if (_currentKeyboard.IsKeyDown(Keys.Right) || _currentKeyboard.IsKeyDown(Keys.D))
                    OrbitAngle += rotSpeed;
                if (_currentKeyboard.IsKeyDown(Keys.Up) || _currentKeyboard.IsKeyDown(Keys.W))
                    TiltAngle = MathHelper.Clamp(TiltAngle + tiltSpeed, MinTilt, MaxTilt);
                if (_currentKeyboard.IsKeyDown(Keys.Down) || _currentKeyboard.IsKeyDown(Keys.S))
                    TiltAngle = MathHelper.Clamp(TiltAngle - tiltSpeed, MinTilt, MaxTilt);
            }
            else
            {
                float panSpeed = CameraDistance * PanSpeedBase * 4.5f;
                Vector3 forward = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(OrbitAngle));
                forward.Y = 0f; forward.Normalize();
                Vector3 right = Vector3.Transform(Vector3.Right, Matrix.CreateRotationY(OrbitAngle));
                right.Y = 0f; right.Normalize();

                if (_currentKeyboard.IsKeyDown(Keys.Left) || _currentKeyboard.IsKeyDown(Keys.A))
                    CameraTarget -= right * panSpeed;
                if (_currentKeyboard.IsKeyDown(Keys.Right) || _currentKeyboard.IsKeyDown(Keys.D))
                    CameraTarget += right * panSpeed;
                if (_currentKeyboard.IsKeyDown(Keys.Up) || _currentKeyboard.IsKeyDown(Keys.W))
                    CameraTarget += forward * panSpeed;
                if (_currentKeyboard.IsKeyDown(Keys.Down) || _currentKeyboard.IsKeyDown(Keys.S))
                    CameraTarget -= forward * panSpeed;
            }

            // ========== 鼠标左键：平移（速度降低） ==========
            bool leftDown = mouse.LeftButton == ButtonState.Pressed;
            bool rightDown = mouse.RightButton == ButtonState.Pressed;
            bool middleDown = mouse.MiddleButton == ButtonState.Pressed;

            if (leftDown)
            {
                if (!_leftDragging)
                {
                    _leftDragging = true;
                    _clickStartX = mouse.X;
                    _clickStartY = mouse.Y;
                }
                else
                {
                    int dx = mouse.X - _lastMouseX;
                    int dy = mouse.Y - _lastMouseY;
                    if (dx != 0 || dy != 0) _draggedPanThisFrame = true;
                    // 使用专用的灵敏度系数（0.35 倍速）
                    CameraTarget += GetScreenToWorldPan(dx, dy, LeftDragSensitivity);
                }
            }
            else if (_leftDragging)
            {
                _leftDragging = false;
                int dragDist = Math.Abs(mouse.X - _clickStartX) + Math.Abs(mouse.Y - _clickStartY);
                if (dragDist < 10)   // 放宽点击判定，避免点选单位时被误判成平移
                {
                    clickX = mouse.X;
                    clickY = mouse.Y;
                }
            }

            // ========== 鼠标右键：旋转；右键短按(非拖拽)则登记为一次 RTS 指令点击 ==========
            if (rightDown)
            {
                if (!_rightDragging)
                {
                    _rightDragging = true;
                    _rightClickStartX = mouse.X;
                    _rightClickStartY = mouse.Y;
                }
                else
                {
                    int dx = mouse.X - _lastMouseX;
                    int dy = mouse.Y - _lastMouseY;
                    if (dx != 0 || dy != 0) _draggedRotateThisFrame = true;
                    OrbitAngle -= dx * 0.005f;
                    TiltAngle = MathHelper.Clamp(TiltAngle + dy * 0.003f, MinTilt, MaxTilt);
                }
            }
            else if (_rightDragging)
            {
                _rightDragging = false;
                int dragDist = Math.Abs(mouse.X - _rightClickStartX) + Math.Abs(mouse.Y - _rightClickStartY);
                if (dragDist < 10)
                    _pendingRightClick = true;
            }

            // ========== 鼠标中键：平移（保留原速度） ==========
            if (middleDown)
            {
                if (!_middleDragging)
                {
                    _middleDragging = true;
                }
                else
                {
                    int dx = mouse.X - _lastMouseX;
                    int dy = mouse.Y - _lastMouseY;
                    if (dx != 0 || dy != 0) _draggedPanThisFrame = true;
                    CameraTarget += GetScreenToWorldPan(dx, dy, 1.0f);
                }
            }
            else if (_middleDragging)
            {
                _middleDragging = false;
            }

            _lastMouseX = mouse.X;
            _lastMouseY = mouse.Y;

            // ========== 边界限制 ==========
            ClampTargetToBounds();

            // ========== 更新矩阵 ==========
            UpdateCameraMatrices();

            return clickX != 0 && clickY != 0;
        }

        /// <summary>
        /// 将焦点限制在地图半径内
        /// </summary>
        private void ClampTargetToBounds()
        {
            float dist = CameraTarget.Length();
            if (dist > MaxRadius)
                CameraTarget = Vector3.Normalize(CameraTarget) * MaxRadius;
        }

        /// <summary>
        /// 是否正在拖拽（旋转或平移）
        /// </summary>
        public bool IsDragging => _leftDragging || _rightDragging || _middleDragging;

        /// <summary>
        /// 消费一次「右键短按」事件（RTS 下达移动指令用）。
        /// 右键短按(移动<6像素)与右键拖拽(旋转相机)分开判定。
        /// 返回 true 表示本帧有一条待处理的右键指令，读取后自动清除。
        /// </summary>
        public bool ConsumeRightClick()
        {
            bool v = _pendingRightClick;
            _pendingRightClick = false;
            return v;
        }

        /// <summary>
        /// 执行悬停检测
        /// </summary>
        public void UpdateHover(int mouseX, int mouseY, HexGridManager hexGridManager, out HexData hoveredHex, out CelestialBodyType? hoveredBody, out PlanetData hoveredHexData)
        {
            hoveredHex = GetHexAtScreenPosition(mouseX, mouseY, hexGridManager);
            if (hoveredHex != null && hoveredHex.Bodies.Count > 0)
            {
                hoveredBody = hoveredHex.MainBody;
                hoveredHexData = hoveredHex.Planets.Count > 0 ? hoveredHex.Planets[0] : null;
            }
            else
            {
                hoveredBody = null;
                hoveredHexData = null;
            }
        }

        /// <summary>
        /// 检查ESC键
        /// </summary>
        public static bool IsEscapePressed()
        {
            return Keyboard.GetState().IsKeyDown(Keys.Escape);
        }
    }
}