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
            _camera.MaxRadius = 25000f;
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
        /// 是否正在拖拽（旋转/平移）
        /// </summary>
        public bool IsDragging => _camera.IsDragging;

        /// <summary>
        /// 更新输入（滚轮缩放、拖拽旋转/平移），并同步更新相机矩阵
        /// </summary>
        public void UpdateInput(GameTime gameTime)
        {
            _camera.UpdateInput(gameTime, out _, out _);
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
        /// 检查ESC键（是否按下）
        /// </summary>
        public static bool IsEscapePressed()
        {
            return Keyboard.GetState().IsKeyDown(Keys.Escape);
        }
    }
}
