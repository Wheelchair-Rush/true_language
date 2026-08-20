# TrueLanguage 真实语言 - 项目说明

## 概述
基于 MonoGame 的 4X 宇宙政治模拟游戏，采用数据层/效果层/互动层分离架构。
玩家扮演政治人物，可全自动化运行国家，或通过影响力干预他国政策。

## 技术栈
- MonoGame (C#) + SkiaSharp 字体渲染
- 3D 渲染 (Effect/VertexBuffer) + 2D UI (SpriteBatch)
- LLM 接入（OpenAI 兼容接口，配置于 `llm_config.json`）

## 项目结构
解决方案含两个独立程序：
- **TrueLanguage_Launcher**（启动器，`Launcher_Core/`）：窗口控制（新游戏/全屏/最小化）、负责拉起游戏本体
- **TrueLanguage_Game**（游戏本体，`Game_core/`）：主菜单 → 创建 → 星系地图 → 天体系统完整流程

## 架构（Game_core/）
- **核心层 `hexin_core/`**：场景管理（GameCore）、时间数据（TimeSystem / TimeSpeed）
- **地图层 `ditu_map/`**：
  - `xingxi_galaxy/`：星系数据（0_xingxi_core）+ 星系效果（E_xingxi_effect）
  - `tianti_celestial/`：天体系统数据（0_tianti_core）+ 天体效果（E_tianti_effect）+ 天体系统场景（CelestialSystemScene）+ 战斗/舰船（warship、CombatSystem、EnemyShip、WeaponData）+ 特殊渲染（BlackHoleRenderer、GoldbergPlanetRenderer）
  - `ditu_map_scene.cs`：星系地图场景（GalaxyMapScene）
- **互动层 `hudon_interaction/`**：相机控制、悬停检测、输入处理（H_xingxi_interaction、H_tiantixiton_interaction、TimeSystemUI、InteractionCore）
  - `QQ_Discord/`：聊天面板（LLMChatPanel）
- **科技层 `keji_Technology/`**：科技树数据（TechTreeData）+ 渲染（TechTreeRenderer）——命名空间 `TrueLanguage.Map.Tech`
- **军事层 `junshi_military/`**：军事设计笔记（真空象限/重力象限/陆军注释）——代码待建
- **文本层 `game_text/`**：多语言词库（zh/en，国家名称词库等）
- **通用层 `General/`**：字体渲染（SkiaFontRenderer）、SVG 加载（SvgLoader）、文本输入（InputHook）、LLM（llm/：LLMClient、LLMConfig）——不依赖游戏逻辑，可复用
- **预留目录**：`zhengzhi_politics/`（政治）、`shijian_time/`（时间）

## 场景流转
启动器 → 主菜单（`zhucaidan_mainmenu.cs`）→ 创建界面（`chuangjian_submenu.cs`，滚轮调星系大小 + 输入国名）→ 星系地图（`ditu_map_scene.cs`）→ 天体系统（`0_tianti_core.cs` 内 CelestialSystemScene）

## 文件前缀规范（重要）
每个文件按职责用前缀区分，前缀含义固定：
- **`0_` 开头：数据/代码本体**（0/1 二进制 = 代码根源）。纯 C# 逻辑、数据结构、生成器，**不含渲染**。
  例：`0_xingxi_core.cs`（星系数据）、`0_tianti_core.cs`（天体系统数据+场景）
- **`E_` 开头：效果/渲染**（Effect）。3D 渲染器、绘制逻辑。
  例：`E_xingxi_effect.cs`（星系渲染）、`E_tianti_effect.cs`（天体渲染）
- **`H_` 开头：交互/输入**（HUMAN = 人类操作）。相机控制、鼠标键盘输入、悬停检测。
  例：`H_camera.cs`（相机控制器）、`H_input.cs`（输入处理）
- 无前缀：场景管理、UI 面板等上层装配（如 `ditu_map_scene.cs`、`zhucaidan_mainmenu.cs`）

## 命名规范
- 目录与文件统一「小写拼音_英文」蛇形命名（如 `hudon_interaction`、`zhucaidan_mainmenu.cs`），不使用 Z_ 前缀
- 每个 .cs 文件第一行必须写 `// 拼音 中文词句` 注释（如 `// ditu_map 地图`）
- 命名空间按目录 `TrueLanguage.Map.*` / `TrueLanguage.Core` / `TrueLanguage.General`，类名保持英文

## 重要文件
- `zhucaidan_mainmenu.cs`：主菜单场景管理器（MainMenuGame，SceneState 枚举）
- `chuangjian_submenu.cs`：国家创建界面（SubMenuScene，滚轮星系大小 + 国名输入）
- `hexin_core/game_core.cs`：游戏核心（GameCore）
- `hexin_core/shijian_data.cs`：时间数据（TimeSystem）
- `hexin_core/shijian_speed.cs`：时间流速枚举（TimeSpeed）
- `ditu_map/ditu_map_scene.cs`：星系地图场景（GalaxyMapScene）
- `ditu_map/xingxi_galaxy/0_xingxi_core.cs`：六边形网格/星系数据（HexGridManager、CelestialColors）
- `ditu_map/xingxi_galaxy/E_xingxi_effect.cs`：星系渲染器（HexRenderer、CelestialRenderer）
- `ditu_map/tianti_celestial/0_tianti_core.cs`：天体系统数据+场景（CelestialSystemScene、CelestialGenerator）
- `ditu_map/tianti_celestial/E_tianti_effect.cs`：天体系统渲染器（CelestialRenderer）
- `hudon_interaction/H_xingxi_interaction.cs`：星系相机控制器（GalaxyCameraController）
- `hudon_interaction/H_tiantixiton_interaction.cs`：天体系统互动（TiantixitonInteraction）
- `hudon_interaction/shijian_ui.cs`：时间 UI（TimeSystemUI）
- `hudon_interaction/QQ_Discord/LLMChatPanel.cs`：LLM 聊天测试面板
- `keji_Technology/TechTreeData.cs`：科技树数据（TechTreeData）
- `keji_Technology/TechTreeRenderer.cs`：科技树渲染器（TechTreeRenderer）
- `General/llm/LLMClient.cs`：LLM 客户端（聊天/指令解析）
- `General/llm/LLMConfig.cs`：LLM 配置（多服务商，读 llm_config.json）
- `General/code/shuru_input_hook.cs`：通用文本输入（IME 中文）
- `General/code/SvgLoader.cs`：SVG → 纹理加载器
- `General/code/SkiaFontRenderer.cs`：字体渲染

## 数据文件
- `tech_tree.json`：科技树数据（由 tool/tech_tree_editor.html 网页编辑器生成）
- `llm_config.json`：LLM 服务商配置（ApiKey 用户自填，不硬编码）
- `tool/tech_tree_editor.html`：科技树可视化编辑器（浏览器打开即用）
