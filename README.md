# Pomodoro Island

[简体中文](#简体中文) · [English](#english)

![Pomodoro Island](docs/screenshot.png?v=2)

---

## 简体中文

> **下载 / Download**：在 [Releases](https://github.com/luwin1127/pomodoro-island/releases) 下载 `PomodoroIsland.exe`，双击即用。

一个常驻屏幕顶部的小番茄钟，样式参考 [浮屿 Fuyu](https://github.com/TixXin/Fuyu) 的岛收起条：黑色圆角胶囊、状态圆点、实时倒计时。体积 23 KB，内存约 100 MB，不装任何运行时。

### 功能

- 顶部居中悬浮胶囊，永远置顶，不占任务栏
- 25 分钟专注 / 5 分钟短休息 / 每 4 轮 15 分钟长休息
- 单击开始/暂停，双击重置，拖动移动位置（自动记住）
- 右键菜单：开始、重置、跳过、设置、置顶、开机自启、退出
- 托盘图标常驻，双击显示/隐藏
- 专注结束响铃 + 托盘通知，可自动开始休息 / 下一轮
- 设置保存在 `%APPDATA%\PomodoroIsland\config.ini`

### 操作

| 操作 | 效果 |
|---|---|
| 左键单击 | 开始 / 暂停 |
| 双击 | 重置这一轮 |
| 按住拖动 | 移动位置 |
| 右键 | 菜单 |
| 托盘双击 | 显示 / 隐藏 |

### 系统要求

- Windows 10 / 11
- 系统自带的 .NET Framework 4.8（Windows 10 1903 起内置，无需安装）

### 构建

不需要 Visual Studio 或 .NET SDK，用 Windows 自带的 C# 编译器即可：

```bat
build.cmd
```

或手动：

```bat
set RA=C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /out:PomodoroIsland.exe ^
  /reference:"%RA%\PresentationFramework.dll" /reference:"%RA%\PresentationCore.dll" ^
  /reference:"%RA%\WindowsBase.dll" /reference:"%RA%\System.Xaml.dll" PomodoroIsland.cs
```

### 许可证

MIT

---

## English

> **Download**: grab `PomodoroIsland.exe` from [Releases](https://github.com/luwin1127/pomodoro-island/releases/latest).

A tiny always-on-top pomodoro timer for Windows, styled after the collapsed bar of [Fuyu](https://github.com/TixXin/Fuyu): a black rounded capsule with a status dot and a live countdown. 23 KB, about 100 MB of RAM, no runtime to install.

### Features

- A floating capsule centered at the top of the screen, always on top, no taskbar entry
- 25 min focus / 5 min short break / 15 min long break every 4 rounds
- Click to start or pause, double-click to reset, drag to move (position is remembered)
- Right-click menu: start, reset, skip, settings, always on top, auto-start, quit
- Tray icon; double-click to show or hide
- Sound and tray notification when focus ends; optional auto-start of breaks and rounds
- Settings are stored in `%APPDATA%\PomodoroIsland\config.ini`

### Usage

| Action | Effect |
|---|---|
| Left click | Start / pause |
| Double click | Reset this round |
| Drag | Move the capsule |
| Right click | Menu |
| Double-click tray | Show / hide |

### Requirements

- Windows 10 / 11
- .NET Framework 4.8 (built into Windows 10 1903+, nothing to install)

### Build

No Visual Studio or .NET SDK needed — the C# compiler shipped with Windows is enough:

```bat
build.cmd
```

Or manually:

```bat
set RA=C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /out:PomodoroIsland.exe ^
  /reference:"%RA%\PresentationFramework.dll" /reference:"%RA%\PresentationCore.dll" ^
  /reference:"%RA%\WindowsBase.dll" /reference:"%RA%\System.Xaml.dll" PomodoroIsland.cs
```

### License

MIT

---

## 说明 / Notes

视觉风格参考了浮屿 Fuyu（AGPL-3.0），但本项目没有使用它的任何代码或资源，全部由 C# / WPF 重新实现。

The visual style is inspired by Fuyu (AGPL-3.0). No code or assets from it are used; everything is reimplemented from scratch in C# / WPF.