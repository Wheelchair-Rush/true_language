// perlin 柏林噪声（用于程序生成恒星表面纹理，无需图片/美术资源）
// 经典 2D Perlin 噪声：晶格梯度插值 + 分形叠加（FBM），可平铺（seamless）。
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TrueLanguage.General
{
    /// <summary>
    /// 柏林噪声生成器（2D，可平铺，分形叠加）。
    /// 用于运行时程序生成恒星表面纹理（红黄 / 黄白配色），
    /// 不依赖任何图片资源，每次生成确定性（固定种子）。
    /// </summary>
    public static class PerlinNoise
    {
        private static readonly Random _rng = new Random(20260821);
        private static readonly int[] _perm = BuildPermutation();

        private static int[] BuildPermutation()
        {
            var p = new int[512];
            var baseP = new int[256];
            for (int i = 0; i < 256; i++) baseP[i] = i;
            // Fisher-Yates 洗牌（固定种子 → 每次生成相同纹理）
            for (int i = 255; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (baseP[i], baseP[j]) = (baseP[j], baseP[i]);
            }
            for (int i = 0; i < 512; i++) p[i] = baseP[i & 255];
            return p;
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        private static float Lerp(float a, float b, float t) => a + t * (b - a);

        private static float Grad(int hash, float x, float y)
        {
            int h = hash & 7;
            float u = h < 4 ? x : y;
            float v = h < 4 ? y : x;
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }

        /// <summary>单层柏林噪声（值域约 -1..1）</summary>
        public static float Noise2D(float x, float y)
        {
            int xi = (int)MathF.Floor(x) & 255;
            int yi = (int)MathF.Floor(y) & 255;
            float xf = x - MathF.Floor(x);
            float yf = y - MathF.Floor(y);
            float u = Fade(xf), v = Fade(yf);

            int aa = _perm[_perm[xi] + yi];
            int ab = _perm[_perm[xi] + yi + 1];
            int ba = _perm[_perm[xi + 1] + yi];
            int bb = _perm[_perm[xi + 1] + yi + 1];

            float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            return Lerp(x1, x2, v);
        }

        /// <summary>分形叠加噪声（FBM）：多倍频叠加，值域约 0..1，更丰富的细节</summary>
        public static float Fbm(float x, float y, int octaves = 5, float lacunarity = 2f, float gain = 0.5f)
        {
            float total = 0f, amplitude = 1f, frequency = 1f, maxValue = 0f;
            for (int i = 0; i < octaves; i++)
            {
                total += Noise2D(x * frequency, y * frequency) * amplitude;
                maxValue += amplitude;
                amplitude *= gain;
                frequency *= lacunarity;
            }
            return (total / maxValue + 1f) * 0.5f;   // 归一化到 0..1
        }

        /// <summary>
        /// 生成恒星表面纹理（程序生成，可平铺）。
        /// </summary>
        /// <param name="device">图形设备</param>
        /// <param name="size">纹理尺寸（如 256）</param>
        /// <param name="palette">配色：0=红黄（橙红/橙黄），1=黄白（亮黄/白）</param>
        /// <param name="seed">随机种子（固定 → 确定性生成）</param>
        public static Texture2D GenerateStarTexture(GraphicsDevice device, int size, int palette, int seed = 20260821)
        {
            var data = new Color[size * size];
            // 可平铺坐标：把纹理映射到 [0, 1]² 的环形域（x 用 cos/sin 保证水平平铺）
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;

                    // 水平平铺坐标（cos/sin 环形）：恒星表面卷绕
                    float ang = u * MathHelper.TwoPi;
                    float nx = MathF.Cos(ang) * 1.5f;
                    float ny = MathF.Sin(ang) * 1.5f + (v - 0.5f) * 2.5f;

                    // 分形噪声（细节 + 大尺度斑纹）
                    float n = PerlinNoise.Fbm(nx + seed * 0.01f, ny + seed * 0.013f, 5);
                    // 额外一层细噪声增强表面颗粒
                    float detail = PerlinNoise.Noise2D(nx * 8f, ny * 8f);
                    n = n * 0.75f + detail * 0.08f;

                    data[y * size + x] = PaletteColor(n, palette);
                }
            }

            var tex = new Texture2D(device, size, size);
            tex.SetData(data);
            return tex;
        }

        /// <summary>噪声值 → 恒星表面颜色（两种配色）</summary>
        private static Color PaletteColor(float n, int palette)
        {
            n = MathHelper.Clamp(n, 0f, 1f);
            if (palette == 0)
            {
                // 红黄：暗红 → 橙红 → 亮橙 → 金黄（太阳色）
                return n < 0.35f
                    ? Color.Lerp(new Color(120, 30, 10), new Color(210, 70, 20), n / 0.35f)
                    : n < 0.7f
                        ? Color.Lerp(new Color(210, 70, 20), new Color(255, 160, 50), (n - 0.35f) / 0.35f)
                        : Color.Lerp(new Color(255, 160, 50), new Color(255, 235, 120), (n - 0.7f) / 0.3f);
            }
            else
            {
                // 黄白：暗黄 → 亮黄 → 白（高温恒星）
                return n < 0.4f
                    ? Color.Lerp(new Color(140, 130, 80), new Color(235, 220, 140), n / 0.4f)
                    : n < 0.75f
                        ? Color.Lerp(new Color(235, 220, 140), new Color(255, 250, 220), (n - 0.4f) / 0.35f)
                        : Color.Lerp(new Color(255, 250, 220), new Color(255, 255, 255), (n - 0.75f) / 0.25f);
            }
        }
    }
}
