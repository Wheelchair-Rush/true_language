// BrowserLink 浏览器联动（启动器 + 预设国 + 时间控制 + 前端心跳）
// 实验性功能：游戏内置本地 HTTP 服务器，浏览器访问即可：
//   /              → 控制台页面（从 Game_core/hudon_interaction/html/index.html 读取，可直接编辑）
//   /api/presets   → 预设国列表（从 hudon_interaction/html/presets.json 读取）
//   /flags/<路径>  → 静态旗帜 SVG（General/svg/<路径>）
//   /api/start     → 提交启动参数（浏览器 → 游戏，进入星系地图）
//   /api/state     → 游戏状态（是否已进入游戏 / 国名 / 场景）
//   /api/time      → GET 读取当前时间状态 / POST 设置速度与暂停
//   /api/ping      → 前端心跳（浏览器存活检测；超时 → 游戏提示"前端窗口缺失"）
// 使用 System.Text.Json（.NET 内置），不新增依赖。
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using TrueLanguage.Core;

namespace TrueLanguage.General
{
    /// <summary>浏览器提交的启动参数（与创建界面回调签名一致）</summary>
    public class BrowserStartRequest
    {
        public int Rings = 3;          // 星系大小（圈数）
        public string Nation = "";     // 国名
        public int Year = 2000;        // 历法初始年份
    }

    /// <summary>
    /// 浏览器联动服务器：单线程轮询 HttpListener，请求处理尽量轻量。
    /// 线程安全：与主线程之间通过 ConcurrentQueue 传递启动请求；
    /// 时间读写由主线程调用（PublishTimeSnapshot/ConsumeTimeCommands），HTTP 线程只转发。
    /// </summary>
    public class BrowserLink : IDisposable
    {
        private HttpListener _listener;
        private Thread _thread;
        private volatile bool _running;

        // 浏览器 → 游戏：启动请求队列（主线程每帧消费）
        private readonly ConcurrentQueue<BrowserStartRequest> _startQueue = new ConcurrentQueue<BrowserStartRequest>();

        // 游戏 → 浏览器：状态快照（主线程写，HTTP 线程读）
        private string _timeSnapshotJson = "{}";
        private readonly object _snapshotLock = new object();

        // 浏览器 → 游戏：时间控制指令（主线程消费）
        private readonly ConcurrentQueue<Action<TimeSystem>> _timeCommands = new ConcurrentQueue<Action<TimeSystem>>();

        // 心跳：最近一次前端 ping 时间（主线程读取判断前端是否存活）
        // 初始为 0：从未收到心跳 → IsFrontendAlive=false（避免启动瞬间误判前端已存活，
        // 导致 OpenBrowserLink 的"前端存活则不再新开标签页"检查把首次打开也跳过了）
        private long _lastPingTicks = 0L;
        public const double FrontendTimeoutSeconds = 5.0;   // 5 秒无心跳视为前端缺失

        // 游戏状态（主线程写入，浏览器读取）：是否已进入游戏 / 国名 / 场景
        private string _gameStateJson = "{\"inGame\":false}";
        private readonly object _gameStateLock = new object();

        public BrowserLink()
        {
            _listener = new HttpListener();
            _listener.Prefixes.Add("http://127.0.0.1:8765/");
        }

        public void Start()
        {
            try
            {
                _listener.Start();
                _running = true;
                _thread = new Thread(ListenLoop) { IsBackground = true, Name = "BrowserLink" };
                _thread.Start();
            }
            catch (Exception ex)
            {
                // 端口被占等：不崩溃，记录状态（无前端也能玩，只是少了浏览器功能）
                Console.WriteLine($"[BrowserLink] 启动失败: {ex.Message}");
                _running = false;
            }
        }

        public string Url => "http://127.0.0.1:8765/";

        /// <summary>浏览器是否最近存活（主线程调用）</summary>
        public bool IsFrontendAlive
        {
            get
            {
                double secs = (DateTime.UtcNow.Ticks - _lastPingTicks) / (double)TimeSpan.TicksPerSecond;
                return secs < FrontendTimeoutSeconds;
            }
        }

        /// <summary>消费一条浏览器启动请求（主线程每帧调用；无则返回 null）</summary>
        public BrowserStartRequest ConsumeStartRequest()
        {
            return _startQueue.TryDequeue(out var req) ? req : null;
        }

        /// <summary>把当前时间状态写成 JSON 快照（主线程每帧调用）</summary>
        public void PublishTimeSnapshot(TimeSystem timeSystem)
        {
            var obj = new
            {
                calendar = timeSystem.GetCalendarDisplay(),
                speedLabel = timeSystem.GetCurrentSpeedLabel(),
                speed = timeSystem.Speed.ToString(),
                paused = timeSystem.IsPaused,
                totalMs = timeSystem.TotalMilliseconds,
            };
            lock (_snapshotLock)
                _timeSnapshotJson = JsonSerializer.Serialize(obj);
        }

        /// <summary>
        /// 发布游戏状态（主线程调用）：是否已进入游戏、国名、当前场景。
        /// 浏览器据此在"启动器/预设国"和"游戏界面（时间面板）"之间切换。
        /// </summary>
        public void PublishGameState(bool inGame, string nation = "", string scene = "")
        {
            var obj = new
            {
                inGame = inGame,
                nation = nation ?? "",
                scene = scene ?? "",
            };
            lock (_gameStateLock)
                _gameStateJson = JsonSerializer.Serialize(obj);
        }

        /// <summary>消费一条时间控制指令（主线程每帧调用，作用于时间系统）</summary>
        public void ConsumeTimeCommands(TimeSystem timeSystem)
        {
            while (_timeCommands.TryDequeue(out var cmd))
            {
                try { cmd(timeSystem); }
                catch (Exception ex) { Console.WriteLine($"[BrowserLink] 时间指令失败: {ex.Message}"); }
            }
        }

        // ==================== HTTP 处理 ====================

        private void ListenLoop()
        {
            while (_running)
            {
                try
                {
                    var ctx = _listener.GetContext();   // 阻塞等待请求
                    ThreadPool.QueueUserWorkItem(_ => HandleRequest(ctx));
                }
                catch (Exception)
                {
                    if (!_running) break;   // 主动停止时静默退出
                }
            }
        }

        private void HandleRequest(HttpListenerContext ctx)
        {
            try
            {
                string path = ctx.Request.Url.AbsolutePath;
                if (path == "/" || path == "/index.html")
                {
                    ServeLauncherPage(ctx);
                }
                else if ((path.EndsWith(".html") || path.EndsWith(".js") || path.EndsWith(".css")) && path.IndexOf('/', 1) < 0)
                {
                    // 通用独立前端文件：/xxx.html|.js|.css → Game_core/hudon_interaction/html/xxx
                    // （预设国 presets.html、自定义场景 custom.html、剧本战役 campaign.html、
                    //   载入场景 load.html、游戏面板 game.html、单例脚本 single.js 等；改文件保存即生效）
                    string name = path.TrimStart('/');
                    string f = FindWebFile(name);
                    if (f != null)
                    {
                        string contentType = name.EndsWith(".html") ? "text/html; charset=utf-8"
                            : name.EndsWith(".js") ? "application/javascript; charset=utf-8"
                            : "text/css; charset=utf-8";
                        WriteText(ctx, System.IO.File.ReadAllText(f), contentType);
                    }
                    else
                    {
                        ctx.Response.StatusCode = 404;
                        WriteText(ctx, name + " Not Found");
                    }
                }
                else if (path == "/api/start")
                {
                    HandleStart(ctx);
                }
                else if (path == "/api/state")
                {
                    lock (_gameStateLock)
                        WriteText(ctx, _gameStateJson, "application/json");
                }
                else if (path == "/api/presets")
                {
                    ServePresets(ctx);
                }
                else if (path == "/api/ideologies")
                {
                    // 意识形态数据库（主义主义）：Game_core/hudon_interaction/html/ideologies.json
                    try
                    {
                        string file = FindWebFile("ideologies.json");
                        if (file != null)
                            WriteText(ctx, System.IO.File.ReadAllText(file), "application/json; charset=utf-8");
                        else
                            WriteJson(ctx, "[]");
                    }
                    catch
                    {
                        WriteJson(ctx, "[]");
                    }
                }
                else if (path == "/api/time")
                {
                    if (ctx.Request.HttpMethod == "POST") HandleTimePost(ctx);
                    else HandleTimeGet(ctx);
                }
                else if (path == "/api/ping")
                {
                    _lastPingTicks = DateTime.UtcNow.Ticks;
                    WriteJson(ctx, "{\"ok\":true}");
                }
                else if (path.StartsWith("/flags/"))
                {
                    // 静态旗帜 SVG：/flags/<相对路径> → General/svg/<相对路径>（Debug 优先源目录）
                    string rel = path.Substring("/flags/".Length);
                    string file = FindSvgFile(rel);
                    if (file != null)
                    {
                        var bytes = System.IO.File.ReadAllBytes(file);
                        ctx.Response.ContentType = "image/svg+xml; charset=utf-8";
                        ctx.Response.ContentLength64 = bytes.Length;
                        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    }
                    else
                    {
                        ctx.Response.StatusCode = 404;
                        WriteText(ctx, "Flag Not Found: " + rel);
                    }
                }
                else if (path.StartsWith("/music/"))
                {
                    // 音乐文件：/music/<相对路径> → General/music/<相对路径>（Debug 优先源目录）
                    string rel = path.Substring("/music/".Length);
                    string file = FindMusicFile(rel);
                    if (file != null)
                    {
                        var bytes = System.IO.File.ReadAllBytes(file);
                        ctx.Response.ContentType = "audio/ogg";
                        ctx.Response.ContentLength64 = bytes.Length;
                        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    }
                    else
                    {
                        ctx.Response.StatusCode = 404;
                        WriteText(ctx, "Music Not Found: " + rel);
                    }
                }
                else if (path == "/api/fs")
                {
                    // 前端文件时间戳：?file=xxx → {"ok":true,"mtime":ticks}，用于"改文件自动刷新"
                    string qfile = ctx.Request.QueryString["file"];
                    if (string.IsNullOrEmpty(qfile) || qfile.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
                    {
                        WriteJson(ctx, "{\"ok\":false,\"msg\":\"bad file\"}");
                        return;
                    }
                    string f = FindWebFile(qfile);
                    if (f != null && System.IO.File.Exists(f))
                        WriteJson(ctx, "{\"ok\":true,\"mtime\":" + new FileInfo(f).LastWriteTimeUtc.Ticks + "}");
                    else
                        WriteJson(ctx, "{\"ok\":false}");
                }
                else
                {
                    ctx.Response.StatusCode = 404;
                    WriteText(ctx, "Not Found");
                }
            }
            catch (Exception ex)
            {
                try
                {
                    ctx.Response.StatusCode = 500;
                    WriteText(ctx, ex.Message);
                }
                catch { /* 连接已断则忽略 */ }
            }
            finally
            {
                try { ctx.Response.Close(); } catch { }
            }
        }

        private void HandleStart(HttpListenerContext ctx)
        {
            var req = new BrowserStartRequest();
            var q = ctx.Request.QueryString;
            if (int.TryParse(q["rings"], out int rings)) req.Rings = Math.Clamp(rings, 1, 182);
            req.Nation = q["nation"] ?? "";
            if (int.TryParse(q["year"], out int year)) req.Year = year;
            _startQueue.Enqueue(req);
            WriteJson(ctx, "{\"ok\":true,\"msg\":\"已收到启动请求\"}");
        }

        private void HandleTimeGet(HttpListenerContext ctx)
        {
            lock (_snapshotLock)
                WriteText(ctx, _timeSnapshotJson, "application/json");
        }

        private void HandleTimePost(HttpListenerContext ctx)
        {
            using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
            string body = reader.ReadToEnd();
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            // 支持：{"speed":"Pause"} 或 {"speed":"OneDay"}；{"paused":true/false}
            if (root.TryGetProperty("paused", out var pausedEl) && pausedEl.ValueKind == JsonValueKind.True)
            {
                _timeCommands.Enqueue(ts => ts.SetSpeed(TimeSpeed.Pause));
            }
            else if (root.TryGetProperty("speed", out var speedEl))
            {
                string name = speedEl.GetString();
                foreach (var s in TimeSystem.GetAllSpeeds())
                {
                    if (s.ToString() == name)
                    {
                        var captured = s;
                        _timeCommands.Enqueue(ts => ts.SetSpeed(captured));
                        break;
                    }
                }
            }
            WriteJson(ctx, "{\"ok\":true}");
        }

        // ==================== 页面与静态资源 ====================

        // HTML 前端文件查找：
        //   Debug（开发）：优先源目录（改 html/json 保存后浏览器刷新即生效，无需重启游戏）
        //   Release（发布）：优先输出目录（随游戏发布的文件）
        private static string FindWebFile(string name)
        {
            string[] bases;
#if DEBUG
            bases = new[]
            {
                // 源目录：从 bin\Debug\Game\net9.0\ 上溯 4 级 = 工程根
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "Game_core", "hudon_interaction", "html"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Game_core", "hudon_interaction", "html"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hudon_interaction", "html"),
            };
#else
            bases = new[]
            {
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Game_core", "hudon_interaction", "html"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hudon_interaction", "html"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "Game_core", "hudon_interaction", "html"),
            };
#endif
            foreach (var b in bases)
            {
                string f = System.IO.Path.Combine(b, name);
                if (System.IO.File.Exists(f)) return f;
            }
            return null;
        }

        // 旗帜 SVG 查找：Debug 优先源目录（改 svg 保存后浏览器刷新即生效）
        private static string FindSvgFile(string rel)
        {
            string[] bases;
#if DEBUG
            bases = new[]
            {
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "General", "svg"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "General", "svg"),
            };
#else
            bases = new[]
            {
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "General", "svg"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "General", "svg"),
            };
#endif
            foreach (var b in bases)
            {
                string f = System.IO.Path.Combine(b, rel);
                if (System.IO.File.Exists(f)) return f;
            }
            return null;
        }

        // 音乐文件查找：Debug 优先源目录（改音乐保存后浏览器刷新即生效）
        private static string FindMusicFile(string rel)
        {
            string[] bases;
#if DEBUG
            bases = new[]
            {
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "General", "music"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "General", "music"),
            };
#else
            bases = new[]
            {
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "General", "music"),
                System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "General", "music"),
            };
#endif
            foreach (var b in bases)
            {
                string f = System.IO.Path.Combine(b, rel);
                if (System.IO.File.Exists(f)) return f;
            }
            return null;
        }

        private void ServeLauncherPage(HttpListenerContext ctx)
        {
            // 从独立文件读取页面（可编辑；改后刷新浏览器即可）
            WriteText(ctx, LoadPageHtml(), "text/html; charset=utf-8");
        }

        // 启动器页面：每次读文件（不缓存 → 改 index.html 保存后刷新浏览器即生效）
        private static string LoadPageHtml()
        {
            try
            {
                string file = FindWebFile("index.html");
                if (file != null)
                    return System.IO.File.ReadAllText(file);
                return "<html><body><h1>TrueLanguage 控制台</h1><p>页面文件缺失：index.html（应位于 Game_core/hudon_interaction/html/）</p></body></html>";
            }
            catch
            {
                return "<html><body><h1>TrueLanguage 控制台</h1><p>页面加载失败</p></body></html>";
            }
        }

        private void ServePresets(HttpListenerContext ctx)
        {
            try
            {
                string file = FindWebFile("presets.json");
                if (file != null)
                    WriteText(ctx, System.IO.File.ReadAllText(file), "application/json; charset=utf-8");
                else
                    WriteJson(ctx, "[]");
            }
            catch
            {
                WriteJson(ctx, "[]");
            }
        }

        private static void WriteText(HttpListenerContext ctx, string text, string contentType = "text/plain; charset=utf-8")
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            ctx.Response.ContentType = contentType;
            ctx.Response.ContentLength64 = bytes.Length;
            // 不缓存：改 html/json 保存后浏览器刷新即可拿到新内容
            ctx.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        }

        private static void WriteJson(HttpListenerContext ctx, string json)
        {
            WriteText(ctx, json, "application/json; charset=utf-8");
        }

        public void Dispose()
        {
            _running = false;
            try { _listener?.Stop(); } catch { }
            try { _listener?.Close(); } catch { }
            _thread?.Join(1000);
        }
    }
}
