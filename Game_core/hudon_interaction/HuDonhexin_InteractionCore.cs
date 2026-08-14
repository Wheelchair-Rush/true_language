// hudonhexin 互动核心
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TrueLanguage.Map.Hudon
{
    /// <summary>
    /// 互动核心：统一控制/调度所有互动组件
    /// 负责管理时间 UI、相机互动、文本输入等组件的生命周期与更新
    /// 通过注册列表按序调用各组件，与具体组件类型解耦
    /// </summary>
    public class InteractionCore : IDisposable
    {
        // ===== 组件实例列表（按注册顺序调度） =====
        private readonly List<object> _components = new List<object>();

        // ===== 可选注入的核心引用 =====
        private GraphicsDeviceManager _graphics;

        // ===== 生命周期状态 =====
        private bool _disposed;
        private bool _initialized;

        /// <summary>
        /// 构造函数：可注入图形设备管理器（供各组件使用）
        /// </summary>
        /// <param name="graphics">图形设备管理器（可为 null）</param>
        public InteractionCore(GraphicsDeviceManager graphics = null)
        {
            _graphics = graphics;
        }

        // ==================== 组件注册 / 获取 ====================

        /// <summary>
        /// 注册一个互动组件，使其参与统一调度
        /// </summary>
        /// <param name="component">要注册的组件实例</param>
        public void RegisterComponent(object component)
        {
            if (component == null) return;
            _components.Add(component);
        }

        /// <summary>
        /// 按类型查找已注册的组件
        /// </summary>
        /// <typeparam name="T">要查找的组件类型</typeparam>
        /// <returns>找到的组件实例，未找到返回 null</returns>
        public T GetComponent<T>() where T : class
        {
            foreach (var component in _components)
            {
                if (component is T typed)
                    return typed;
            }
            return null;
        }

        /// <summary>
        /// 移除已注册的组件
        /// </summary>
        /// <param name="component">要移除的组件实例</param>
        public void UnregisterComponent(object component)
        {
            _components.Remove(component);
        }

        /// <summary>
        /// 已注册的组件数量
        /// </summary>
        public int ComponentCount => _components.Count;

        // ==================== 生命周期管理 ====================

        /// <summary>
        /// 初始化所有组件（调用各组件支持的 Initialize 方法）
        /// </summary>
        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            foreach (var component in _components)
            {
                TryInvoke(component, "Initialize");
            }
        }

        /// <summary>
        /// 加载所有组件的资源（调用各组件支持的 LoadContent 方法）
        /// </summary>
        /// <param name="device">图形设备</param>
        public void LoadContent(GraphicsDevice device)
        {
            foreach (var component in _components)
            {
                // 优先调用 LoadContent(GraphicsDevice)
                if (TryInvoke(component, "LoadContent", device)) continue;
            }
        }

        /// <summary>
        /// 按注册顺序更新所有组件
        /// </summary>
        /// <param name="gameTime">游戏时间</param>
        public void Update(GameTime gameTime)
        {
            if (_disposed) return;

            foreach (var component in _components)
            {
                TryInvoke(component, "Update", gameTime);
            }
        }

        /// <summary>
        /// 按注册顺序绘制所有组件
        /// </summary>
        /// <param name="device">图形设备</param>
        public void Draw(GraphicsDevice device)
        {
            if (_disposed) return;

            foreach (var component in _components)
            {
                // 优先调用 Draw(GraphicsDevice)
                if (TryInvoke(component, "Draw", device)) continue;
            }
        }

        /// <summary>
        /// 释放所有组件的资源（调用各组件支持的 Dispose 方法）
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            foreach (var component in _components)
            {
                TryInvoke(component, "Dispose");
            }
            _components.Clear();
        }

        // ==================== 反射调用辅助 ====================

        /// <summary>
        /// 通过反射调用组件的指定无参方法（方法不存在时静默忽略）
        /// </summary>
        /// <param name="target">目标组件</param>
        /// <param name="methodName">方法名</param>
        /// <returns>是否成功调用</returns>
        private static bool TryInvoke(object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, Type.EmptyTypes);
            if (method == null) return false;
            try
            {
                method.Invoke(target, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 通过反射调用组件的单参数方法（方法不存在或签名不符时静默忽略）
        /// </summary>
        /// <param name="target">目标组件</param>
        /// <param name="methodName">方法名</param>
        /// <param name="arg">方法参数</param>
        /// <returns>是否成功调用</returns>
        private static bool TryInvoke(object target, string methodName, object arg)
        {
            var method = target.GetType().GetMethod(methodName, new[] { arg.GetType() });
            if (method == null) return false;
            try
            {
                method.Invoke(target, new[] { arg });
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
