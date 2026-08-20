// keji_shu_renderer 科技树渲染器（2D UI：节点方块 + 前置连线 + 研究状态）
// 数据来源：网页编辑器保存的 tech_tree.json（tool/tech_tree_editor.html）
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace TrueLanguage.Map.Tech
{
    /// <summary>
    /// 科技树界面：渲染科技节点/连线，支持拖动画布、点击查看详情。
    /// 数据用 TechTreeData.FromJson 加载（与网页编辑器共用同一 JSON 格式）。
    /// </summary>
    public class TechTreeRenderer
    {
        private readonly GraphicsDeviceManager _graphics;
        private TechTreeData _data;
        private HashSet<int> _unlocked = new HashSet<int>();   // 已解锁科技（测试用：初始解锁 tier0）
        private SpriteBatch _spriteBatch;
        private Texture2D _whiteTexture;
        private readonly Dictionary<string, Texture2D> _textCache = new Dictionary<string, Texture2D>();

        // 视图平移（拖动画布）
        private Vector2 _viewOffset = Vector2.Zero;
        private bool _dragging;
        private Vector2 _dragStart;
        private Vector2 _viewStart;

        // 选中节点（详情查看）
        private int _selectedId = -1;
        private bool _clickHandled;

        // 玩家指令：优先研发的科技（研发速度由 AI/国力决定，玩家只能指定方向）
        private int _priorityTech = -1;

        public bool IsOpen { get; set; }   // 界面是否打开

        public TechTreeRenderer(GraphicsDeviceManager graphics)
        {
            _graphics = graphics;
        }

        /// <summary>加载数据（可重复调用以刷新）</summary>
        public void LoadData(TechTreeData data)
        {
            _data = data;
            _unlocked.Clear();
            // 初始解锁所有"无前置"的科技（根科技）
            if (_data != null)
            {
                foreach (var t in _data.Techs)
                    if (_data.PrereqsMet(t.Id, _unlocked)) _unlocked.Add(t.Id);
            }
        }

        public void LoadContent(GraphicsDevice device)
        {
            _spriteBatch = new SpriteBatch(device);
            _whiteTexture = new Texture2D(device, 1, 1);
            _whiteTexture.SetData(new[] { Color.White });
        }

        /// <summary>更新（拖动画布、点击节点）</summary>
        public void Update(GameTime gameTime)
        {
            if (_data == null) return;
            var ms = Mouse.GetState();

            // 拖动画布
            if (ms.LeftButton == ButtonState.Pressed && !_dragging)
            {
                _dragging = true;
                _dragStart = new Vector2(ms.X, ms.Y);
                _viewStart = _viewOffset;
            }
            else if (_dragging)
            {
                Vector2 cur = new Vector2(ms.X, ms.Y);
                // 只有移动超过阈值才认为是拖动画布（避免点击误判）
                if (Vector2.Distance(cur, _dragStart) > 5f)
                    _viewOffset = _viewStart + (cur - _dragStart);
            }
            if (ms.LeftButton == ButtonState.Released)
            {
                if (_dragging)
                {
                    _dragging = false;
                    // 若位移很小 → 视为点击节点
                    Vector2 cur = new Vector2(ms.X, ms.Y);
                    if (Vector2.Distance(cur, _dragStart) <= 5f)
                        SelectNodeAt((int)cur.X, (int)cur.Y);
                }
                _clickHandled = false;
            }

            // 关闭
            if (Keyboard.GetState().IsKeyDown(Keys.Escape) && !_clickHandled)
            {
                _clickHandled = true;
                IsOpen = false;
            }
        }

        /// <summary>点击选择节点：设为/取消"优先研发"指令并选中查看详情</summary>
        private void SelectNodeAt(int sx, int sy)
        {
            _selectedId = -1;
            if (_data == null) return;
            foreach (var t in _data.Techs)
            {
                Vector2 pos = new Vector2(t.X, t.Y) + _viewOffset;
                if (sx >= pos.X - 70 && sx <= pos.X + 70 && sy >= pos.Y - 18 && sy <= pos.Y + 42)
                {
                    _selectedId = t.Id;
                    // 点击 = 切换"优先研发"指令（再点一次取消）
                    _priorityTech = (_priorityTech == t.Id) ? -1 : t.Id;
                    return;
                }
            }
        }

        /// <summary>绘制科技树</summary>
        public void Draw(GraphicsDevice device)
        {
            if (_data == null || _spriteBatch == null) return;
            var viewport = device.Viewport;

            _spriteBatch.Begin();

            // 半透明背景
            _spriteBatch.Draw(_whiteTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), new Color(6, 10, 24, 235));

            // 标题
            DrawText("科学技术事务 - 科技树", 20, 20, Color.Orange, 24);
            DrawText("左键拖拽: 平移画布 | 点击科技: 设为/取消优先研发 | ESC: 关闭", 20, viewport.Height - 30, new Color(150, 160, 180), 14);

            // 连线（先画，在节点下面）
            foreach (var p in _data.Prereqs)
            {
                var from = _data.Techs.Find(t => t.Id == p.Requires);
                var to = _data.Techs.Find(t => t.Id == p.Tech);
                if (from == null || to == null) continue;
                Vector2 a = new Vector2(from.X, from.Y + 40) + _viewOffset;
                Vector2 b = new Vector2(to.X, to.Y) + _viewOffset;
                DrawLink(a, b);
            }

            // 节点
            foreach (var t in _data.Techs)
            {
                Vector2 pos = new Vector2(t.X, t.Y) + _viewOffset;
                bool unlocked = _unlocked.Contains(t.Id);
                bool selected = t.Id == _selectedId;
                bool priority = t.Id == _priorityTech;
                DrawNode(t, pos, unlocked, selected, priority);
            }

            // 详情面板（选中节点）
            if (_selectedId >= 0)
            {
                var t = _data.Techs.Find(x => x.Id == _selectedId);
                if (t != null) DrawDetailPanel(t, viewport);
            }

            _spriteBatch.End();
        }

        private void DrawNode(TechNode t, Vector2 pos, bool unlocked, bool selected, bool priority)
        {
            int w = 140, h = 44;
            Rectangle rect = new Rectangle((int)pos.X - w / 2, (int)pos.Y, w, h);

            // 状态颜色：已解锁=绿，优先研发指令=橙，未解锁=灰
            Color bg;
            if (unlocked) bg = new Color(30, 90, 50);
            else if (priority) bg = new Color(160, 95, 20);
            else bg = new Color(50, 50, 60);

            _spriteBatch.Draw(_whiteTexture, rect, bg);
            // 边框
            Color border = selected ? Color.Gold : (priority ? Color.Orange : new Color(90, 90, 110));
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, rect.Width, 2), border);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y + rect.Height - 2, rect.Width, 2), border);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X, rect.Y, 2, rect.Height), border);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(rect.X + rect.Width - 2, rect.Y, 2, rect.Height), border);

            DrawText(t.Name, rect.X + w / 2f - 40, rect.Y + 4, Color.White, 14);
            string sub = priority ? "· 优先研发中" : "";
            DrawText(sub, rect.X + w / 2f - 45, rect.Y + 24, priority ? Color.Orange : new Color(200, 200, 200), 11);
        }

        private void DrawLink(Vector2 a, Vector2 b)
        {
            // 简单折线：从父节点底部到子节点顶部
            int steps = 16;
            for (int i = 0; i < steps; i++)
            {
                float t1 = i / (float)steps, t2 = (i + 1) / (float)steps;
                Vector2 p1 = Vector2.Lerp(a, b, t1);
                Vector2 p2 = Vector2.Lerp(a, b, t2);
                var c = new Color(90, 110, 160, 180);
                _spriteBatch.Draw(_whiteTexture,
                    new Rectangle((int)p1.X, (int)p1.Y, Math.Max(1, (int)(p2.X - p1.X)), 2), c);
            }
        }

        private void DrawDetailPanel(TechNode t, Viewport viewport)
        {
            int w = 340, h = 150;
            int x = viewport.Width - w - 20, y = 80;
            _spriteBatch.Draw(_whiteTexture, new Rectangle(x, y, w, h), new Color(20, 26, 44, 245));
            _spriteBatch.Draw(_whiteTexture, new Rectangle(x, y, w, 2), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(x, y + h - 2, w, 2), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(x, y, 2, h), Color.Orange);
            _spriteBatch.Draw(_whiteTexture, new Rectangle(x + w - 2, y, 2, h), Color.Orange);

            DrawText(t.Name, x + 12, y + 10, Color.Orange, 18);
            string pre = _data.GetPrereqNames(t.Id).Count > 0 ? string.Join(", ", _data.GetPrereqNames(t.Id)) : "无";
            DrawText($"前置: {pre}", x + 12, y + 38, new Color(200, 200, 200), 13);
            DrawText($"描述: {t.Desc}", x + 12, y + 60, new Color(180, 190, 210), 12);
            bool unlocked = _unlocked.Contains(t.Id);
            bool priority = t.Id == _priorityTech;
            string state = unlocked ? "已解锁" : (priority ? "优先研发中 (AI 执行)" : "未解锁");
            Color stateColor = unlocked ? Color.LightGreen : (priority ? Color.Orange : Color.Gray);
            DrawText($"状态: {state}", x + 12, y + 96, stateColor, 14);
            DrawText("点击科技 = 设为/取消优先研发指令", x + 12, y + 122, new Color(140, 160, 190), 12);
        }

        // ===== 文字渲染（System.Drawing，与场景一致） =====
        private void DrawText(string text, float x, float y, Color color, int fontSize)
        {
            var tex = GetOrCreateTextTexture(text, color, fontSize);
            if (tex != null)
                // 纹理 2x 超采样，绘制缩回一半
                _spriteBatch.Draw(tex, new Rectangle((int)x, (int)y, tex.Width / 2, tex.Height / 2), Color.White);
        }

        private Texture2D GetOrCreateTextTexture(string text, Color color, int fontSize)
        {
            string key = text + "_" + fontSize + "_" + color.R + "_" + color.G + "_" + color.B;
            if (_textCache.TryGetValue(key, out Texture2D cached)) return cached;

            // 防泄漏：科技树界面文字缓存设上限（超 300 删一半）
            if (_textCache.Count > 300)
            {
                int removeCount = _textCache.Count / 2;
                var keys = new List<string>(_textCache.Keys);
                for (int i = 0; i < keys.Count && i < removeCount; i++)
                {
                    _textCache[keys[i]]?.Dispose();
                    _textCache.Remove(keys[i]);
                }
            }

            var texture = CreateTextTexture(text, color, fontSize);
            _textCache[key] = texture;
            return texture;
        }

        private Texture2D CreateTextTexture(string text, Color color, int fontSize)
        {
            var device = _graphics.GraphicsDevice;
            // 防御：空/空白文本直接返回 1x1 纹理，避免 MeasureString 返回 0 宽高 → Bitmap 构造崩
            if (string.IsNullOrWhiteSpace(text)) text = " ";
            // 2x 超采样：字号×2 生成，绘制时缩回一半 → 文字抗锯齿
            const int scale = 2;
            using (var font = new System.Drawing.Font("Microsoft YaHei", fontSize * scale, System.Drawing.FontStyle.Regular))
            using (var bitmap = new System.Drawing.Bitmap(1, 1))
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            {
                var size = graphics.MeasureString(text, font);
                // 防御：宽高最小 1（Math.Max），杜绝 Bitmap(width,height) 参数非法
                int width = Math.Max(1, (int)Math.Ceiling(size.Width) + 6 * scale);
                int height = Math.Max(1, (int)Math.Ceiling(size.Height) + 6 * scale);

                using (var bmp = new System.Drawing.Bitmap(width, height))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Transparent);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font2 = new System.Drawing.Font("Microsoft YaHei", fontSize * scale))
                    using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B)))
                        g.DrawString(text, font2, brush, 3 * scale, 3 * scale);

                    var texture = new Texture2D(device, width, height);
                    var colorData = new Color[width * height];
                    for (int yy = 0; yy < height; yy++)
                        for (int xx = 0; xx < width; xx++)
                        {
                            var c = bmp.GetPixel(xx, yy);
                            colorData[yy * width + xx] = new Color(c.R, c.G, c.B, c.A);
                        }
                    texture.SetData(colorData);
                    return texture;
                }
            }
        }

        public void Dispose()
        {
            _spriteBatch?.Dispose();
            _whiteTexture?.Dispose();
            foreach (var tex in _textCache.Values) tex?.Dispose();
            _textCache.Clear();
        }
    }
}
