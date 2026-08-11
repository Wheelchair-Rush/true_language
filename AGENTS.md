# TrueLanguage 真实语言 - 项目说明

## 概述
基于 MonoGame 的 4X 宇宙政治模拟游戏，采用数据层/效果层分离架构。

## 技术栈
- MonoGame (C#) + SkiaSharp 字体渲染
- 3D 渲染 (Effect/VertexBuffer) + 2D UI (SpriteBatch)

## 架构
- 数据层 (`1_xingxi/`, `2_tiantixiton/`)：数据结构与生成逻辑
- 效果层 (`1_xingxi_effect/`, `2_tiantixiton_effect/`)：3D 渲染器
- 场景层 (`Z_map_scene.cs`, `Z_tiantixiton_jingxiang.cs`)：输入、相机、UI
- HUD控制 (`Z_hudon/`)：相机控制等独立控制器

## 场景流转
启动器 → 主菜单 → 创建界面 → 星系地图 → 天体系统

## 命名规范
文件 `Z_前缀.cs`，命名空间按目录 `TrueLanguage.Map.*`

## 重要文件
- `MainMenu.cs`：场景管理器 (SceneState枚举)
- `Z_map_scene.cs`：星系地图场景
- `Z_xingxi_hudon.cs`：星系相机控制器
- `Z_tiantixiton_jingxiang.cs`：天体系统场景
- `Z_tiantixiton_renderer.cs`：天体系统渲染器
- `Z_hex_grid_manager.cs`：六边形网格数据
- `Z_celestial_colors.cs`：天体类型与颜色





