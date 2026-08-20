// tiantixiton 天体系统互动
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Map.Data;
using TrueLanguage.Map.Tiantixiton.Data;
using TrueLanguage.Map.Hudon;

namespace TrueLanguage.Map.Hudon
{
    /// <summary>
    /// 天体系统互动控制器
    /// 负责天体系统的相机控制、行星悬停检测、ESC检测
    /// 结构与星系互动层 GalaxyCameraController 完全一致（构造注入 GraphicsDeviceManager、UpdateInput 统一入口）
    /// </summary>
    public class TiantixitonInteraction
    {
        // 相机控制器（复用星系互动层的控制器，相机控制放在互动逻辑）
        private readonly GalaxyCameraController _camera;
        private readonly GraphicsDeviceManager _graphics;

        // 悬停结果（供场景层读取）
        public CelestialPlanet HoveredPlanet { get; private set; }
        public Vector2 HoveredPlanetScreen { get; private set; }

        // 左键点击（供场景层做“选中”判定），与右键指令点击分开
        private int _pendingClickX;
        private int _pendingClickY;
        private bool _pendingLeftClick;

        /// <summary>
        /// 消费一次左键点击事件（选取单位用）。读取后自动清除。
        /// </summary>
        public bool ConsumeLeftClick(out int x, out int y)
        {
            x = _pendingClickX;
            y = _pendingClickY;
            bool v = _pendingLeftClick;
            _pendingLeftClick = false;
            return v;
        }

        /// <summary>
        /// 消费一次「右键短按」事件（RTS 下达移动指令用）。
        /// 转发到底层相机的右键点击判定。
        /// </summary>
        public bool ConsumeRightClick()
        {
            return _camera.ConsumeRightClick();
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="graphics">图形设备管理器</param>
        public TiantixitonInteraction(GraphicsDeviceManager graphics)
        {
            _graphics = graphics;
            _camera = new GalaxyCameraController(graphics);
        }

        /// <summary>
        /// 初始化相机参数（天体系统默认较近距离）
        /// </summary>
        /// <param name="cameraDistance">相机距离</param>
        /// <param name="tiltAngle">倾斜角</param>
        public void Initialize(float cameraDistance = 300f, float tiltAngle = 0.3f)
        {
            _camera.CameraDistance = cameraDistance;
            _camera.TiltAngle = tiltAngle;
            // 设置焦点平移边界（覆盖整个行星轨道范围，与星系地图平移逻辑一致）
            _camera.MaxRadius = 200000f;   // 覆盖整个行星轨道范围（4500 SAU 间距，最远约 16 万世界单位）
            _camera.ResetDragState();
        }

        /// <summary>
        /// 相机视图矩阵（供渲染层使用）
        /// </summary>
        public Matrix ViewMatrix => _camera.ViewMatrix;

        /// <summary>
        /// 相机投影矩阵（供渲染层使用）
        /// </summary>
        public Matrix ProjectionMatrix => _camera.ProjectionMatrix;

        /// <summary>
        /// 当前相机距离（用于 LOD 缩放计算）
        /// </summary>
        public float CameraDistance => _camera.CameraDistance;

        /// <summary>
        /// 当前相机焦点（世界坐标）
        /// </summary>
        public Vector3 CameraTarget => _camera.CameraTarget;

        /// <summary>
        /// 直接设置相机焦点（过渡动画用，会覆盖用户输入）
        /// </summary>
        public void SetCameraTargetDirect(Vector3 target)
        {
            _camera.CameraTarget = target;
            _camera.UpdateCameraMatrices();
        }

        /// <summary>
        /// 直接设置相机距离（过渡动画用，会覆盖用户输入）
        /// </summary>
        public void SetCameraDistanceDirect(float distance)
        {
            _camera.CameraDistance = distance;
            _camera.UpdateCameraMatrices();
        }

        /// <summary>
        /// 凝视退出后复位相机：焦点回到行星位置，距离设为总览级（可继续操作）
        /// </summary>
        public void ResetCameraForGazeExit(Vector3 planetPos)
        {
            _camera.CameraTarget = planetPos;
            _camera.CameraDistance = MathHelper.Clamp(_camera.CameraDistance, 120f, 300f);
            _camera.ResetDragState();
            _camera.UpdateCameraMatrices();
        }

        /// <summary>
        /// 当前相机俯仰角（弧度，黑洞吸积盘弯曲角度用）
        /// </summary>
        public float CameraTiltAngle => _camera.TiltAngle;

        /// <summary>
        /// 是否正在拖拽（旋转/平移）
        /// </summary>
        public bool IsDragging => _camera.IsDragging;

        /// <summary>
        /// 本帧是否发生了平移拖拽（左/中键按下并移动）—— 移动相机焦点。
        /// 用于"移动才脱离跟随"判定。
        /// </summary>
        public bool DraggedPanThisFrame => _camera.DraggedPanThisFrame;

        /// <summary>
        /// 本帧是否发生了旋转拖拽（右键按下并移动）—— 调整视角角度。
        /// 旋转角度不脱离跟随。
        /// </summary>
        public bool DraggedRotateThisFrame => _camera.DraggedRotateThisFrame;

        /// <summary>
        /// 更新输入（滚轮缩放、拖拽旋转/平移），并同步更新相机矩阵
        /// </summary>
        public void UpdateInput(GameTime gameTime)
        {
            bool clicked = _camera.UpdateInput(gameTime, out int clickX, out int clickY);
            if (clicked)
            {
                _pendingLeftClick = true;
                _pendingClickX = clickX;
                _pendingClickY = clickY;
            }
            _camera.UpdateCameraMatrices();
        }

        /// <summary>
        /// 重置拖拽状态（场景切换时调用，防止按钮点击残留）
        /// </summary>
        public void ResetDragState()
        {
            _camera.ResetDragState();
        }

        /// <summary>
        /// 行星悬停检测（屏幕投影距离判定）
        /// </summary>
        /// <param name="planets">行星列表</param>
        /// <param name="currentScale">当前 LOD 缩放值</param>
        /// <param name="hoveredPlanet">悬停到的行星（无则 null）</param>
        /// <param name="hoveredPlanetScreen">悬停行星的屏幕坐标</param>
        /// <returns>是否悬停到某个行星</returns>
        public bool UpdateHoverPlanet(List<CelestialPlanet> planets, float currentScale, out CelestialPlanet hoveredPlanet, out Vector2 hoveredPlanetScreen)
        {
            hoveredPlanet = null;
            hoveredPlanetScreen = Vector2.Zero;
            if (planets == null || _camera.IsDragging) return false;

            var ms = Mouse.GetState();
            float hitRadius = 30f / currentScale;
            foreach (var planet in planets)
            {
                Vector3? screenPos = WorldToScreen(planet.Position);
                if (screenPos != null)
                {
                    Vector2 sp = new Vector2(screenPos.Value.X, screenPos.Value.Y);
                    float dist = Vector2.Distance(new Vector2(ms.X, ms.Y), sp);
                    if (dist < hitRadius)
                    {
                        hoveredPlanet = planet;
                        hoveredPlanetScreen = sp;
                        HoveredPlanet = planet;
                        HoveredPlanetScreen = sp;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 从鼠标位置向世界空间发一条拾取射线（近点 + 方向）。
        /// 用于射击命中检测（RTS 选中单位），不受镜头缩放影响。
        /// </summary>
        public bool PickRay(int screenX, int screenY, out Vector3 origin, out Vector3 dir)
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            Vector3 near = viewport.Unproject(new Vector3(screenX, screenY, 0f), _camera.ProjectionMatrix, _camera.ViewMatrix, Matrix.Identity);
            Vector3 far = viewport.Unproject(new Vector3(screenX, screenY, 1f), _camera.ProjectionMatrix, _camera.ViewMatrix, Matrix.Identity);
            dir = far - near;
            float len = dir.Length();
            if (len < 1e-6f) { origin = near; dir = Vector3.Zero; return false; }
            dir /= len;
            origin = near;
            return true;
        }

        /// <summary>
        /// 拾取射线与球（包围球）求交。命中返回 t(射线原点到交点的距离)。
        /// </summary>
        public static bool RaySphereHit(Vector3 origin, Vector3 dir, Vector3 center, float radius, out float t)
        {
            t = 0f;
            Vector3 oc = origin - center;
            float b = Vector3.Dot(oc, dir);
            float c = Vector3.Dot(oc, oc) - radius * radius;
            float disc = b * b - c;
            if (disc < 0f) return false;
            float sqrt = MathF.Sqrt(disc);
            float t0 = -b - sqrt;
            float t1 = -b + sqrt;
            t = t0 > 0f ? t0 : t1;
            return t >= 0f;
        }

        /// <summary>
        /// 世界坐标 → 屏幕坐标
        /// </summary>
        private Vector3? WorldToScreen(Vector3 worldPos)
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            Vector3 projected = viewport.Project(worldPos,
                _camera.ProjectionMatrix,
                _camera.ViewMatrix,
                Matrix.Identity);
            return projected;
        }

        /// <summary>
        /// 世界坐标 → 屏幕坐标（公开版，供场景层做“选中/悬停”判定用）
        /// </summary>
        public Vector3? ProjectToScreen(Vector3 worldPos)
        {
            return WorldToScreen(worldPos);
        }

        /// <summary>
        /// 屏幕坐标 × Y=0 平面 → 世界坐标（RTS 下达落点用）
        /// 返回 null 表示视线与水平面平行(几乎不可能)或点在地平线下方。
        /// </summary>
        public Vector3? ScreenToWorldY0(int screenX, int screenY)
        {
            var viewport = _graphics.GraphicsDevice.Viewport;
            Vector3 near = viewport.Unproject(new Vector3(screenX, screenY, 0f), _camera.ProjectionMatrix, _camera.ViewMatrix, Matrix.Identity);
            Vector3 far = viewport.Unproject(new Vector3(screenX, screenY, 1f), _camera.ProjectionMatrix, _camera.ViewMatrix, Matrix.Identity);
            Vector3 dir = far - near;
            if (MathF.Abs(dir.Y) < 1e-6f) return null;
            float t = -near.Y / dir.Y;
            if (t < 0f) return null;
            return near + dir * t;
        }

        /// <summary>
        /// 检查ESC键（是否按下）
        /// </summary>
        public static bool IsEscapePressed()
        {
            return Keyboard.GetState().IsKeyDown(Keys.Escape);
        }
    }
}
