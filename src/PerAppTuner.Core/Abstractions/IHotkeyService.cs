using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Abstractions;

/// <summary>
/// 全局快捷键服务抽象。注册系统级热键，前台应用切换后仍可触发。
/// AD-07: 通过 WeakReferenceMessenger 分发 HotkeyPressed 事件。
/// </summary>
public interface IHotkeyService
{
    /// <summary>
    /// 注册一个全局快捷键。冲突时返回 false。
    /// </summary>
    bool Register(HotkeyBinding binding);

    /// <summary>
    /// 注销一个全局快捷键。
    /// </summary>
    void Unregister(HotkeyBinding binding);

    /// <summary>
    /// 获取当前已注册的所有快捷键。
    /// </summary>
    IReadOnlyList<HotkeyBinding> GetRegisteredBindings();

    /// <summary>
    /// 注销所有已注册的快捷键（应用退出时）。
    /// </summary>
    void UnregisterAll();

    /// <summary>
    /// 快捷键按下事件。参数为 ActionId。
    /// </summary>
    event EventHandler<string>? HotkeyPressed;
}
