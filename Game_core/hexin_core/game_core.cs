// hexin_core 核心
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TrueLanguage.Core
{
    /// <summary>
    /// 游戏场景枚举
    /// </summary>
    public enum CoreScene
    {
        MainMenu,
        GalaxyMap,
        CelestialSystem,
        PlanetSurface
    }

    /// <summary>
    /// 游戏核心
    /// 负责场景管理、模块注册、Update/Draw 分发
    /// </summary>
    public class GameCore : IDisposable
    {
        public CoreScene CurrentScene { get; private set; }
        public event Action<CoreScene> OnSceneChanged;

        // 模块占位（未来扩展）
        private object _mapModule;
        private object _militaryModule;
        private object _politicalModule;

        // 地图场景引用
        private IDisposable _galaxyMapScene;

        /// <summary>
        /// 构造函数
        /// </summary>
        public GameCore()
        {
            CurrentScene = CoreScene.MainMenu;
        }

        /// <summary>
        /// 设置地图模块
        /// </summary>
        public void SetMapModule(object module)
        {
            _mapModule = module;
        }

        /// <summary>
        /// 设置军事模块
        /// </summary>
        public void SetMilitaryModule(object module)
        {
            _militaryModule = module;
        }

        /// <summary>
        /// 设置政治模块
        /// </summary>
        public void SetPoliticalModule(object module)
        {
            _politicalModule = module;
        }

        /// <summary>
        /// 设置星系地图场景
        /// </summary>
        public void SetGalaxyMapScene(IDisposable scene)
        {
            _galaxyMapScene = scene;
        }

        /// <summary>
        /// 切换到星系地图场景
        /// </summary>
        public void SwitchToGalaxyMap()
        {
            if (CurrentScene != CoreScene.GalaxyMap)
            {
                CurrentScene = CoreScene.GalaxyMap;
                OnSceneChanged?.Invoke(CurrentScene);
            }
        }

        /// <summary>
        /// 切换回主菜单
        /// </summary>
        public void SwitchToMainMenu()
        {
            if (CurrentScene != CoreScene.MainMenu)
            {
                CurrentScene = CoreScene.MainMenu;
                OnSceneChanged?.Invoke(CurrentScene);
            }
        }

        /// <summary>
        /// 切换到天体系统场景
        /// </summary>
        public void SwitchToCelestialSystem()
        {
            if (CurrentScene != CoreScene.CelestialSystem)
            {
                CurrentScene = CoreScene.CelestialSystem;
                OnSceneChanged?.Invoke(CurrentScene);
            }
        }

        /// <summary>
        /// 更新当前场景
        /// </summary>
        public void Update(GameTime gameTime)
        {
            // 未来可扩展：分发到具体场景模块
        }

        /// <summary>
        /// 绘制当前场景
        /// </summary>
        public void Draw(GameTime gameTime, GraphicsDevice device)
        {
            // 未来可扩展：分发到具体场景模块
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            _galaxyMapScene?.Dispose();
        }
    }
}