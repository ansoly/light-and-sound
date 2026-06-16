# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目概述

**PerAppTuner** — Windows 系统托盘桌面应用，融合 EarTrumpet（音频设备管理）和 Twinkle Tray（外接显示器亮度调节）功能，并提供按应用进程自动切换音频设备和亮度的自动化能力。

- 平台：Windows 10 21H2+ / Windows 11
- 语言/框架：C# 13 / .NET 9 + WPF（含 System.Windows.Forms 托盘互操作）
- 版本：0.2.0（规划阶段，代码尚未开始编写）

## 构建与开发命令

```bash
# 还原依赖
dotnet restore

# 编译整个解决方案
dotnet build

# 运行应用（开发中）
dotnet run --project src/PerAppTuner.UI

# 运行所有测试
dotnet test

# 运行单个测试
dotnet test --filter "FullyQualifiedName=PerAppTuner.Tests.Services.RuleEngineTests.GivenX_WhenY_ThenZ"

# 发布单文件 exe（生产产物）
dotnet publish src/PerAppTuner.UI -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

# 查看已安装的 NuGet 包
dotnet list package
```

## 解决方案结构

```
PerAppTuner.sln
├── src/PerAppTuner.Core/          # 类库 — 所有非 UI 逻辑，零 UI 依赖
│   ├── Abstractions/              # IProcessMonitor, IRuleEngine, IAudioController, IDisplayController, IConfigStore, IHotkeyService, IAutoStartProvider
│   ├── Models/                    # Rule, AudioConfig, BrightnessConfig, HotkeyBinding, ProcessEventArgs
│   ├── Services/                  # RuleEngine, DefaultConfigStore
│   └── Events/                    # RuleActivatedEvent, RuleDeactivatedEvent
├── src/PerAppTuner.Infrastructure/ # 类库 — Core 接口的 Windows 实现
│   └── Windows/
│       ├── Process/               # WmiProcessMonitor, PollingProcessMonitor
│       ├── Audio/                 # PolicyConfigAudioController, NaudioDeviceEnumerator
│       ├── Display/               # DdcDisplayController, GammaDisplayController, CompositeDisplayController
│       ├── Hotkey/                # User32HotkeyService
│       ├── AutoStart/             # TaskSchedulerAutoStart
│       └── Persistence/           # DpapiProtectedStore
├── src/PerAppTuner.UI/            # WPF 应用 — 托盘、Flyout、窗口
│   ├── App.xaml / Program.cs      # 启动入口（Serilog 初始化、DI Host、单实例 Mutex）
│   ├── Tray/                      # TrayIcon, QuickFlyout（音频+亮度合并面板）
│   ├── Views/                     # MainWindow, RuleEditorWindow, HotkeySettingsWindow, FirstRunGuideWindow
│   └── ViewModels/                # 对应 ViewModel（CommunityToolkit.Mvvm 源生成）
└── tests/PerAppTuner.Tests/       # xUnit 测试项目（Moq + FluentAssertions）
```

**分层依赖**：UI → Infrastructure → Core（仅此方向，不可反向）

## 核心技术栈

| 用途 | 选型 | 版本 |
|------|------|------|
| MVVM/DI | CommunityToolkit.Mvvm + Microsoft.Extensions.DependencyInjection + Hosting | 8.x / 9.x |
| 音频枚举/音量 | NAudio | 2.2.x |
| COM/P/Invoke 绑定 | Microsoft.Windows.CsWin32（源生成，禁止手写 [ComImport]） | 0.3.x |
| 进程监测 | WMI ManagementEventWatcher（主），Process.GetProcessesByName 轮询（降级） | 内置 |
| 亮度调节 | Dxva2 P/Invoke（DDC/CI HighLevel→LowLevel）→ GDI Gamma Ramp（兜底） | 内置 |
| 配置加密 | System.Text.Json（源生成）+ DPAPI ProtectedData | 内置 |
| 日志 | Serilog + Serilog.Sinks.File（按天滚动，保留 7 天） | 4.x |
| 测试 | xUnit + Moq + FluentAssertions | 最新 |
| 开机自启 | Task Scheduler（主），HKCU Run（降级） | — |
| 发布 | dotnet publish Single-file self-contained win-x64 | — |

## 关键架构决策（AD-01 ~ AD-12，已锁定不可更改）

1. **AD-01**：WPF + WinForms 托盘互操作。Flyout 用 WPF Popup，NotifyIcon 用 System.Windows.Forms.NotifyIcon
2. **AD-02**：音频切换 = NAudio 枚举/音量 + CsWin32 源生成 IPolicyConfig COM（禁止手写 COM interop）
3. **AD-03**：亮度 = Dxva2 DDC/CI 双路径 → GDI Gamma 三级降级，每次调光前 sleep 50ms
4. **AD-04**：进程监测 = WMI 事件（主）→ 1500ms 轮询（降级），回调须 Marshal 回主线程
5. **AD-05**：配置 = JSON 明文 + DPAPI 加密敏感字段（`_encrypted` 后缀标记），scope = CurrentUser
6. **AD-06**：开机自启 = Task Scheduler（延迟 30s，仅 AC 电源）→ HKCU Run 降级
7. **AD-07**：MVVM = CommunityToolkit.Mvvm 源生成 + WeakReferenceMessenger 事件总线
8. **AD-08**：日志 = Serilog，Main 第一行初始化，%AppData%/PerAppTuner/logs/app-YYYYMMDD.log
9. **AD-09**：单实例 = Global Mutex + NamedPipe 转发（版本号后缀防多版本冲突）
10. **AD-10**：进程优先级 = BelowNormal（仅后台线程，UI 线程保持 Normal）
11. **AD-11**：.NET 9 + Self-contained 发布，不许回退 .NET 8
12. **AD-12**：v1 不签名，VirusTotal 白名单 + SHA256 checksum 替代

## 核心设计规则

- **latest-wins 还原策略**：A 启动→B 启动→A 退出时，保持 B 的配置不变（不还原到 A 之前的状态）。仅当最后一个规则退出且无新规则激活时才还原到初始状态。
- **激活去重**：同一进程名（.exe）大小写不敏感匹配。同一规则已激活状态下，重复启动实例不重复触发。
- **后台不还原**：应用最小化/失去焦点时，音频和亮度保持当前值，不自动还原。由用户通过快捷键或一键还原按钮主动控制。
- **DDC 降级链**：HighLevel → LowLevel → Gamma。失败 3 次后降级，下次冷启动优先重试 HighLevel。滑动滑块过程中不发 DDC 指令，松手后发最终值。
- **WMI 降级**：启动时探测 WMI 可用性（2s 超时），失败即切换 1500ms 轮询。WMI 失联时自动降级。
- **配置数据路径**：%AppData%/PerAppTuner/config.json
- **日志路径**：%AppData%/PerAppTuner/logs/app-YYYYMMDD.log（保留 7 天）
- **性能目标**：内存 < 60MB，CPU idle < 1%，Flyout 弹出 < 100ms，规则触发延迟 < 500ms，DDC 成功率 ≥ 95%

## 开发阶段（当前：未开始）

| 阶段 | 任务范围 | 时长 |
|------|----------|------|
| M1.0 基础设施 | Solution 骨架、DI/Hosting、Serilog、单实例、托盘 | 2 天 |
| M1.1 手动音频面板 | IAudioController、NAudio 枚举、CsWin32 切换、Flyout 音频区块 | 3 天 |
| M1.2 手动亮度面板 | IDisplayController、DDC 三级降级、Gamma 兜底、Flyout 亮度区块 | 3 天 |
| M1.3 一键还原+进程监测 | IProcessMonitor、IRuleEngine 骨架、一键还原、Flyout 整合 | 3 天 |
| M2.1 自动化规则 | 完整 RuleEngine（激活栈/latest-wins）、RuleEditorWindow、规则 CRUD | 4 天 |
| M2.2 全局快捷键 | IHotkeyService、5 个默认快捷键、快捷键设置窗口 | 2 天 |
| M3.1 完善 | 开机自启、首次引导、日志导出、设置窗口 | 3 天 |
| M4.1 发布 | 热插拔、休眠恢复、性能优化、单文件发布、CI、安装包 | 5 天 |

M1.1 和 M1.2 可并行开发。

## 验收标准（AC1-AC12）

全部 12 条验收标准见 PRD.json `acceptance_criteria` 字段。关键几条：
- AC1: 规则触发 1s 内完成音频+亮度切换
- AC2: 同进程多实例只触发一次
- AC4: latest-wins 策略正确
- AC6: DDC 连续失败 3 次自动降级 Gamma
- AC9: 托盘左键 100ms 弹出 Flyout
- AC10: 全局快捷键在所有前台应用下触发

## 编码约定

- 所有 ViewModel 继承 `ObservableObject`，属性用 `[ObservableProperty]` 源生成
- 事件总线使用 `WeakReferenceMessenger`，不直接耦合 ViewModel
- 外部接口（IAudioController 等）以 Singleton 生命周期在 DI 中注册
- P/Invoke 和 COM interop 全部通过 CsWin32 源生成，项目中禁止出现手写 `[ComImport]`/`[Guid]`
- WMI 事件回调必须通过 `SynchronizationContext.Post` Marshal 回主线程
- 测试命名遵循 `Given_When_Then` 模式
- DDC 资源（PhysicalMonitor handles）在 finally 块中保证释放
- 禁止在 Core 项目中引用任何 UI 框架（WPF/WinForms）
- 国际化：所有用户可见字符串通过 Resources.resx（zh-CN）/ Resources.en-US.resx 引用，禁止硬编码
