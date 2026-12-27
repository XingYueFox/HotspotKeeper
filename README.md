# HotspotKeeper

[![License: Apache-2.0](https://img.shields.io/badge/License-Apache--2.0-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0080FF.svg)](#)
[![Size](https://img.shields.io/badge/Size-~39%20KB-brightgreen.svg)](#)

一个极简的 Windows **移动热点保活**托盘小工具：定期检查热点状态，发现被系统自动关闭就重新打开；想退就彻底退，零后台残留。

A tiny, lightweight Windows **Mobile Hotspot keeper** that lives in the system tray. It periodically checks the tethering state and turns the hotspot back on when Windows turns it off. Exit anytime with zero background leftovers.

- **极致轻量 / Tiny footprint**：单文件约 **39 KB**，内存占用约 15–20 MB，空闲 CPU 为 0，无需安装 .NET SDK 或任何第三方依赖。
- **干净可控 / Clean exit**：默认不写开机自启、不建计划任务、不装服务。托盘右键「退出」即彻底结束进程；热点开关本身与守护逻辑解耦。
- **现代体验 / Modern UI**：PerMonitorV2 高分屏 DPI 感知（图标与菜单不糊），Material Symbols `wifi-tethering-rounded` 矢量图标（运行色 `#0080FF`），原生 `TaskDialog` 现代弹窗。
- **五种内置语言 / 5 built-in languages**：简体中文、繁體中文、English、Русский、日本語。默认跟随系统语言，可在托盘菜单中即时切换并记忆。

---

## 简体中文

### 下载与使用

1. 前往 [Releases](../../releases) 下载最新版压缩包（如 `HotspotKeeper-v1.0.0-win-x64.zip`）并解压；或直接下载 `HotspotKeeper.exe`。
2. 双击 `HotspotKeeper.exe` 即可运行。它会立刻检查并开启移动热点，然后驻留在系统托盘。
   - 无需管理员权限（`asInvoker`），也不需要单独打开窗口。
3. **托盘图标颜色含义**：
   - 🟦 蓝色 `#0080FF`：热点已开启，正在保活
   - 🟧 橙色：热点未开启 / 正在拉起或重试
   - ⬜ 灰色：已暂停自动保活
4. **双击托盘图标**：立即打开一次热点。
5. 可选：右键以 PowerShell 运行 `create-shortcut.ps1` 在桌面生成快捷方式。

### 右键菜单说明

| 菜单项 | 说明 |
| --- | --- |
| 状态 | 显示当前热点状态与已连接设备数（不可点击） |
| 自动保活 | 勾选状态开关。取消勾选只暂停自动重开，不改变当前热点状态 |
| 立即打开热点 | 手动开启一次热点 |
| 关闭热点并暂停保活 | 关闭热点并同时暂停自动重开（不会刚关又被打开） |
| 开机自动启动 | 默认关闭。勾选后写入当前用户 `HKCU\...\Run`，取消勾选即删除 |
| 语言 | 简体中文 / 繁體中文 / Русский / English / 日本語，点击立即生效 |
| 打开日志文件夹 | 打开日志目录（`%LOCALAPPDATA%\HotspotKeeper\log.txt`） |
| 退出 | 移除托盘图标并结束进程。不勾选自启的情况下**零后台残留** |

> 已经运行时再双击一次 exe，会弹出原生现代对话框（TaskDialog），可以直接点「立即打开热点」通知后台实例开热点，或点「关闭」。

### 配置文件 `config.ini`

与 exe 放在同一目录（`build.ps1` 首次编译会自动生成，Release 压缩包内已附带）：

```ini
# Check interval in seconds (10-3600). Restart the app after editing.
interval=60
# Uncomment to override UI language: zh-CN / zh-TW / ru / en / ja
# lang=zh-CN
```

- `interval`：检查间隔秒数，范围 10～3600，默认 60。修改后重启程序生效。
- `lang`：不填时自动跟随系统界面语言；在托盘菜单切换语言时会自动写回此项。

### 工作原理与限制

- 通过 WinRT `NetworkOperatorTetheringManager`（运行时反射调用）读取 `TetheringOperationalState` 并调用 `StartTetheringAsync()`。
- 只在状态为 `Off` 时发起开启，`InTransition` 时跳过，避免反复开关导致热点卡死。
- 监听系统睡眠唤醒事件（`PowerModeChanged`），唤醒后立即补一次检查。
- **只管移动热点本身**，不保证已连接的客户端永不掉线；若 Windows 因物理开关/飞行模式或网卡被禁用导致无法开启，热点本身仍无法强行拉起。
- 默认不改注册表节能超时等系统设置，不改系统代理或网络配置。

### 从源码构建

无需 Visual Studio 或 .NET SDK，Windows 10/11 自带的 .NET Framework 4.x 编译器即可：

```powershell
# 在仓库根目录运行
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

编译完成后会在当前目录生成 `HotspotKeeper.exe` 和默认 `config.ini`。

### 文件结构

- `HotspotKeeper.cs`：全部 C# 源码（含单实例、托盘、5 语言字典、WinRT 反射调用、TaskDialog 封装）
- `HotspotKeeper.exe.manifest`：应用程序清单（PerMonitorV2 DPI 感知 + Common Controls v6 现代控件样式 + asInvoker）
- `build.ps1`：一键编译脚本
- `create-shortcut.ps1`：可选的桌面快捷方式创建脚本

---

## English

### Quick Start

1. Download and extract the latest zip from [Releases](../../releases) (or grab `HotspotKeeper.exe` directly).
2. Double-click `HotspotKeeper.exe`. It turns on your Mobile Hotspot right away and minimizes to the system tray. No admin rights required.
3. Right-click the tray icon to toggle keep-alive, open/close the hotspot once, enable autostart, switch UI language, or **Exit**.

### Tray Colors

- Blue (`#0080FF`): Hotspot is on and protected
- Orange: Hotspot is off / starting up
- Gray: Keep-alive is paused

### Configuration (`config.ini`)

Place `config.ini` next to `HotspotKeeper.exe`:

```ini
interval=60
# Optional language override: zh-CN / zh-TW / ru / en / ja
# lang=en
```

- `interval`: Check interval in seconds (10–3600, default `60`). Restart the app after editing.
- `lang`: Overrides the UI language. When omitted, follows the Windows display language. Automatically updated when you switch language from the tray menu.

### Build from Source

Run `build.ps1` with Windows PowerShell. It uses the built-in `csc.exe` from .NET Framework 4.x — no Visual Studio or .NET SDK needed:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## License

Licensed under the [Apache License 2.0](LICENSE).

Icon based on [Material Symbols](https://fonts.google.com/icons) (`wifi-tethering-rounded`, Apache License 2.0).
