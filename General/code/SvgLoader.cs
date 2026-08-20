using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Svg;

namespace TrueLanguage.General
{
    /// <summary>
    /// SVG 纹理加载器 - 使用 Svg 库将 SVG 渲染为 MonoGame Texture2D
    /// 用法: SvgLoader.Load(device, "CN.svg") 返回 Texture2D
    /// 默认搜索路径: General/svg/otl_flag/
    /// </summary>
    public static class SvgLoader
    {
        private static readonly Dictionary<string, Texture2D> _cache = new();
        private static string _baseDir = "General/svg/otl_flag/";

        /// <summary>
        /// 设置 SVG 基础目录 (可选)
        /// </summary>
        public static void SetBaseDir(string dir)
        {
            _baseDir = dir;
        }

        /// <summary>        /// 加载 SVG 文件并转换为 Texture2D (带缓存)
        /// </summary>
        public static Texture2D Load(GraphicsDevice device, string fileName)
        {
            if (_cache.ContainsKey(fileName))
                return _cache[fileName];

            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _baseDir, fileName);
            if (!File.Exists(path))
                return null;

            var texture = LoadFromPath(device, path);
            if (texture != null)
                _cache[fileName] = texture;
            return texture;
        }

        /// <summary>
        /// 从完整路径加载 SVG
        /// </summary>
        public static Texture2D LoadFromPath(GraphicsDevice device, string path)
        {
            if (!File.Exists(path))
                return null;

            var svg = SvgDocument.Open(path);
            
            if (svg == null)
                return null;

            // 有些 SVG 只有 viewBox 没有 width/height（如 us.svg），此时 svg.Width/Height 可能为 0，
            // 需要回退到 viewBox 的尺寸，否则会因 width<=0 直接返回 null 导致加载失败。
            var width = (int)svg.Width;
            var height = (int)svg.Height;
            // 防御：NaN/Infinity 转 int 会得到未定义值，先归一化
            if (float.IsNaN(svg.Width) || float.IsInfinity(svg.Width)) width = 0;
            if (float.IsNaN(svg.Height) || float.IsInfinity(svg.Height)) height = 0;
            if (width <= 0 || height <= 0)
            {
                var vb = svg.ViewBox;
                if (vb.Width > 0 && vb.Height > 0)
                {
                    width = (int)vb.Width;
                    height = (int)vb.Height;
                }
            }
            if (width <= 0 || height <= 0)
                return null;

            // 渲染尺寸钳制：SVG 源尺寸可能巨大（us.svg viewBox 7410x3900），
            // 直接 ×2 会创建 14820x7800 的位图 → GDI+ 分配失败抛"参数无效"。
            // 按原始宽高比缩放到最大边不超过 512，国旗清晰度足够。
            const float maxEdge = 512f;
            float scaleF = Math.Min(maxEdge / width, maxEdge / height);
            scaleF = Math.Min(scaleF, 1f);   // 只缩小不放大
            // 2x 超采样：目标位图尺寸 = 钳制后尺寸 ×2，仍远小于 GDI+ 限制
            int bmpW = Math.Max(1, (int)Math.Round(width * scaleF * 2f));
            int bmpH = Math.Max(1, (int)Math.Round(height * scaleF * 2f));

            using var bitmap = new Bitmap(bmpW, bmpH);
            bitmap.SetResolution(96, 96);
            using var g = Graphics.FromImage(bitmap);
            g.Clear(System.Drawing.Color.Transparent);
            
            var drawSize = new System.Drawing.SizeF(bmpW, bmpH);
            svg.Draw(g, drawSize);

            return BitmapToTexture2D(device, bitmap);
        }

        /// <summary>
        /// 将 System.Drawing.Bitmap 转换为 MonoGame Texture2D
        /// </summary>
        private static Texture2D BitmapToTexture2D(GraphicsDevice device, Bitmap bitmap)
        {
            var texture = new Texture2D(device, bitmap.Width, bitmap.Height);
            var data = bitmap.LockBits(
                new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);

            var length = bitmap.Width * bitmap.Height;
            var pixels = new Microsoft.Xna.Framework.Color[length];
            var ptr = data.Scan0;
            
            for (int i = 0; i < length; i++)
            {
                var b = System.Runtime.InteropServices.Marshal.ReadByte(ptr, i * 4);
                var g = System.Runtime.InteropServices.Marshal.ReadByte(ptr, i * 4 + 1);
                var r = System.Runtime.InteropServices.Marshal.ReadByte(ptr, i * 4 + 2);
                var a = System.Runtime.InteropServices.Marshal.ReadByte(ptr, i * 4 + 3);
                pixels[i] = new Microsoft.Xna.Framework.Color(r, g, b, a);
            }

            bitmap.UnlockBits(data);
            texture.SetData(pixels);
            return texture;
        }

        /// <summary>
        /// 清空缓存
        /// </summary>
        public static void ClearCache()
        {
            foreach (var tex in _cache.Values)
                tex?.Dispose();
            _cache.Clear();
        }
    }
}