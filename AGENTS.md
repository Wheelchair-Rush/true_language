# TrueLanguage 真实语言 - 项目说明

## 概述
基于 MonoGame 的 4X 宇宙政治模拟游戏，采用数据层/效果层/互动层分离架构。

## 技术栈
- MonoGame (C#) + SkiaSharp 字体渲染
- 3D 渲染 (Effect/VertexBuffer) + 2D UI (SpriteBatch)

## 项目结构
解决方案含两个独立程序：
- **TrueLanguage_Launcher**（启动器，`Launcher_Core/`）：窗口控制（新游戏/全屏/最小化）、负责拉起游戏本体
- **TrueLanguage_Game**（游戏本体，`game_core/`）：主菜单 → 创建 → 星系地图 → 天体系统完整流程

## 架构（game_core/）
- **核心层 `hexin_core/`**：场景管理（GameCore）、时间数据（TimeSystem / TimeSpeed）
- **数据层 `ditu_map/1_xingxi/`**（星系数据）、**`ditu_map/2_tiantixiton/`**（天体系统数据）：数据结构与生成逻辑
- **效果层 `ditu_map/1_xingxi_effect/`**、**`ditu_map/2_tiantixiton_effect/`**：3D 渲染器
- **互动层 `hudon_interaction/`**：相机控制、悬停检测、输入处理（GalaxyCameraController、TiantixitonInteraction、TimeSystemUI）
- **场景层 `ditu_map/ditu_map_scene.cs`**、**`ditu_map/2_tiantixiton/tiantixiton_jingxiang.cs`**：场景调度、渲染与 UI
- 预留目录：`junshi_military/`（军事）、`zhengzhi_politics/`（政治）

## 场景流转
启动器 → 主菜单（`zhucaidan_mainmenu.cs`）→ 创建界面（`chuangjian_submenu.cs`，滚轮调星系大小 + 输入国名）→ 星系地图（`ditu_map_scene.cs`）→ 天体系统（`tiantixiton_jingxiang.cs`）

## 命名规范
- 目录与文件统一「小写拼音_英文」蛇形命名（如 `hudon_interaction`、`zhucaidan_mainmenu.cs`），不使用 Z_ 前缀
- 每个 .cs 文件第一行必须写 `// 拼音 中文词句` 注释（如 `// ditu_map 地图`）
- 命名空间按目录 `TrueLanguage.Map.*` / `TrueLanguage.Core`，类名保持英文

## 重要文件
- `zhucaidan_mainmenu.cs`：主菜单场景管理器（MainMenuGame，SceneState 枚举）
- `chuangjian_submenu.cs`：国家创建界面（SubMenuScene，滚轮星系大小 + 国名输入）
- `hexin_core/game_core.cs`：游戏核心（GameCore）
- `hexin_core/shijian_data.cs`：时间数据（TimeSystem）
- `hexin_core/shijian_speed.cs`：时间流速枚举（TimeSpeed）
- `ditu_map/ditu_map_scene.cs`：星系地图场景（GalaxyMapScene）
- `ditu_map/1_xingxi/liu_bian_hex_grid_manager.cs`：六边形网格数据（HexGridManager）
- `ditu_map/1_xingxi/tian_ti_celestial_colors.cs`：天体类型与颜色（CelestialColors）
- `ditu_map/2_tiantixiton/tiantixiton_jingxiang.cs`：天体系统场景（CelestialSystemScene）
- `ditu_map/2_tiantixiton_effect/tiantixiton_renderer.cs`：天体系统渲染器（CelestialRenderer）
- `hudon_interaction/xingxi_interaction.cs`：星系相机控制器（GalaxyCameraController）
- `hudon_interaction/tiantixiton_interaction.cs`：天体系统互动（TiantixitonInteraction）
- `hudon_interaction/shijian_ui.cs`：时间 UI（TimeSystemUI）
