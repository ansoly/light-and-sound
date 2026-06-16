# PerAppTuner

> 按应用进程自动切换音频设备和显示器亮度 — Windows 系统托盘桌面应用

[![CI](https://github.com/PerAppTuner/PerAppTuner/actions/workflows/ci.yml/badge.svg)](https://github.com/PerAppTuner/PerAppTuner/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)
![Platform](https://img.shields.io/badge/Windows-10%2021H2%2B%20%7C%2011-blue?logo=windows)

PerAppTuner 融合了 **EarTrumpet**（音频设备管理）和 **Twinkle Tray**（外接显示器亮度调节）的核心功能，并提供**按应用进程自动切换**的自动化能力。

## 功能

| 功能 | 说明 |
|------|------|
| 🎧 **音频设备管理** | 枚举所有输出/输入设备，一键切换默认设备，独立音量调节 |
| 🖥️ **显示器亮度调节** | DDC/CI 硬件调光 + GDI Gamma 软件兜底，支持多显示器 |
| ⚡ **自动化规则** | 按进程名匹配，启动应用时自动切换音频+亮度，退出时按需还原 |
| ⌨️ **全局快捷键** | 5 个出厂快捷键，支持自定义绑定 |
| 🔄 **Latest-Wins 策略** | 多规则同时激活时，保持最后启动应用的配置不变 |
| 🛡️ **DPAPI 加密** | 敏感配置字段自动加密，仅当前 Windows 用户可解密 |
| 📦 **诊断导出** | 一键打包日志+脱敏配置为 ZIP，方便问题反馈 |
| 🌍 **国际化** | 中文/英文界面，跟随系统语言自动切换 |

## 系统要求

- Windows 10 21H2+ / Windows 11
- 无需安装 .NET Runtime（自包含单文件发布）
- DDC 亮度调节需显示器支持 DDC/CI（绝大多数外接显示器支持）

## 快速开始

### 下载安装

从 [Releases](https://github.com/PerAppTuner/PerAppTuner/releases) 页面下载最新版：

- **安装版**：`PerAppTuner-Setup-x.x.x.exe`（推荐，含开机自启和卸载）
- **便携版**：`PerAppTuner.UI.exe`（单文件，双击即用）

### Windows SmartScreen 提示

由于 v1.0 未进行代码签名，首次运行时 Windows SmartScreen 可能弹出警告：

1. 点击「更多信息」
2. 点击「仍要运行」
3. 或：右键 exe → 属性 → 勾选「解除锁定」→ 确定

SHA256 checksum 见 [Release Notes](RELEASE_NOTES.md)。

### 开发构建

```bash
# 需要 .NET 9 SDK
dotnet restore
dotnet build
dotnet test

# 发布单文件
dotnet publish src/PerAppTuner.UI -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## 架构概览

```
PerAppTuner.sln
├── src/PerAppTuner.Core/          # 接口 + 模型 + 规则引擎（零 UI 依赖）
├── src/PerAppTuner.Infrastructure/ # Windows 实现（NAudio/CsWin32/WMI/DDC）
├── src/PerAppTuner.UI/            # WPF 托盘应用（MVVM + DI Host）
└── tests/PerAppTuner.Tests/       # xUnit + Moq + FluentAssertions
```

**分层依赖**：UI → Infrastructure → Core（不可反向）

详细架构决策见 [架构决策文档](https://github.com/PerAppTuner/PerAppTuner/blob/main/docs/architecture.json)。

## 技术栈

| 用途 | 选型 |
|------|------|
| UI 框架 | WPF + System.Windows.Forms 托盘互操作 |
| MVVM / DI | CommunityToolkit.Mvvm + Microsoft.Extensions.Hosting |
| 音频 | NAudio 2.2 + CsWin32 IPolicyConfig |
| 亮度 | Dxva2 DDC/CI + GDI Gamma Ramp |
| 进程监测 | WMI（主）+ 轮询（降级） |
| 配置加密 | System.Text.Json + DPAPI ProtectedData |
| 日志 | Serilog（按天滚动，保留 7 天） |
| 测试 | xUnit + Moq + FluentAssertions |

## 快捷键

| 快捷键 | 功能 |
|--------|------|
| `Ctrl+Alt+A` | 切换音频面板 |
| `Ctrl+Alt+B` | 切换亮度面板 |
| `Ctrl+Alt+Shift+A` | 还原音频默认 |
| `Ctrl+Alt+Shift+B` | 还原亮度默认 |
| `Ctrl+Alt+P` | 暂停/恢复所有规则 |

## 配置与日志

- 配置文件：`%AppData%/PerAppTuner/config.json`
- 日志文件：`%AppData%/PerAppTuner/logs/app-YYYYMMDD.log`（保留 7 天）

## 许可

MIT License

---

🤖 部分代码由 Claude Code 辅助生成
