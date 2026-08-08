using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TrueLanguage.Launcher_Core;

namespace TrueLanguage
{
    public class Game1 : Game
    {
        private GraphicsDeviceManager _graphics;
        private LauncherScene _launcherScene;

        public Game1()
        {
            _graphics = new GraphicsDeviceManager(this);
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.Title = "TrueLanguage 真实语言";

            // 无边框窗口设置
            Window.IsBorderless = true;
            Window.AllowUserResizing = false;

            // 初始窗口大小
            _graphics.PreferredBackBufferWidth = 800;
            _graphics.PreferredBackBufferHeight = 600;
            _graphics.ApplyChanges();
        }

        protected override void Initialize()
        {
            base.Initialize();

            // 窗口居中于主显示器（参考主流游戏启动器）
            var displayMode = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            Window.Position = new Point(
                (displayMode.Width - Window.ClientBounds.Width) / 2,
                (displayMode.Height - Window.ClientBounds.Height) / 2);

            // 窗口尺寸变化时更新布局
            Window.ClientSizeChanged += (s, e) => _launcherScene?.UpdateLayout();
        }

        protected override void LoadContent()
        {
            // 直接传入 _graphics，避免服务查找
            _launcherScene = new LauncherScene(this, _graphics);
            _launcherScene.LoadContent(Content);
        }

        protected override void Update(GameTime gameTime)
        {
            // ESC 退出
            if (Keyboard.GetState().IsKeyDown(Keys.Escape))
                Exit();

            _launcherScene.Update(gameTime);
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            _launcherScene.Draw(gameTime);
            base.Draw(gameTime);
        }
    }
}