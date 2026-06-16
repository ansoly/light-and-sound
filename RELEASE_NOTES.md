# PerAppTuner v1.0.0 Release Notes

> 发布日期：2026-06-16

## 🎉 首个正式版本

PerAppTuner v1.0.0 是首个正式发布版本，包含完整的音频设备管理、显示器亮度调节和按应用自动切换功能。

## ✨ 主要功能

### 🎧 音频设备管理
- 枚举所有输出和输入音频设备
- 一键切换默认设备（通过 Windows PolicyConfig COM 接口）
- 独立音量调节（0-100%）
- 设备热插拔自动切换

### 🖥️ 显示器亮度调节
- DDC/CI 硬件调光（HighLevel → LowLevel 自动降级）
- GDI Gamma Ramp 软件兜底（兼容不支持 DDC 的显示器）
- 每显示器独立调光模式和降级状态
- 拖动滑块过程中不发 DDC 指令，松手后生效

### ⚡ 自动化规则
- 按进程名匹配（大小写不敏感）
- 进程启动时自动切换音频设备 + 亮度
- **Latest-Wins 还原策略**：多规则同时激活时保持最后一个值
- 激活去重：同进程名多实例只触发一次
- Cooldown 冷却时间防止频繁切换

### ⌨️ 全局快捷键
- 5 个出厂默认快捷键
- 自定义绑定和冲突检测
- 所有前台应用中均可触发

### 🛡️ 安全
- 敏感配置字段 DPAPI 加密（仅当前 Windows 用户可解密）
- 配置文件人类可读（非二进制 blob）
- 诊断导出自动脱敏

### 🌍 国际化
- 中文 / English 双语言
- 跟随 Windows 显示语言自动切换

## 📦 下载

| 文件 | 说明 |
|------|------|
| `PerAppTuner-Setup-1.0.0.exe` | Inno Setup 安装包（推荐） |
| `PerAppTuner.UI.exe` | 单文件便携版（约 70MB） |

### SHA256 Checksum

```
# 安装包
PerAppTuner-Setup-1.0.0.exe: <发布时填入>

# 便携版
PerAppTuner.UI.exe: <发布时填入>
```

验证方法：
```cmd
certutil -hashfile PerAppTuner.UI.exe SHA256
```

## 🔧 已知问题

### Windows SmartScreen 警告

v1.0 未进行 EV Code Signing，首次运行时会出现 SmartScreen 警告。**这是正常的，不是病毒。** 放行步骤：

1. 看到「Windows 已保护你的电脑」提示时，点击**「更多信息」**
2. 点击**「仍要运行」**
3. 或者：右键 exe → **属性** → 底部勾选**「解除锁定」** → 确定 → 双击运行

> v1.1 计划加入代码签名，届时此问题将消失。

### DDC/CI 兼容性

部分显示器（尤其是笔记本内屏、HDMI 转接头）不支持 DDC/CI 协议，将自动降级到 Gamma 软件调光。Gamma 模式下色彩可能略有偏差——Flyout 中会以橙色标签提示。

### VirusTotal 误报

自包含单文件 .NET 应用可能被少数杀毒引擎误报。我们已将二进制提交到 VirusTotal：

- [VirusTotal 扫描结果](https://www.virustotal.com)（链接将在发布时更新）

## 🔄 从旧版本升级

v1.0.0 是首个版本，无需升级。未来版本升级时：
- `config.json` 格式向后兼容（缺失字段自动填充默认值）
- 不支持自动更新检测（v1.1 加入）

## 🗺️ 路线图

| 版本 | 计划 |
|------|------|
| v1.0 | 首个正式版本（当前） |
| v1.1 | EV 代码签名、自动更新检测、更多匹配条件（窗口标题） |
| v1.2 | 蓝牙设备电池显示、EDID 显示器名称读取优化 |

## 📝 反馈

- [GitHub Issues](https://github.com/PerAppTuner/PerAppTuner/issues)
- 使用「诊断导出」功能打包日志后附在 issue 中

---

**全量验收标准覆盖**：AC1~AC12（详见 `tasks.json`）

🤖 由 Claude Code 辅助开发
