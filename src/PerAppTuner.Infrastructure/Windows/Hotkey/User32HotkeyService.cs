using System.Runtime.InteropServices;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Hotkey;

/// <summary>
/// 基于 User32 RegisterHotKey/UnregisterHotKey 的全局快捷键实现。
/// CsWin32 源生成 P/Invoke 签名（nativeMethods.txt 已配置）。
/// </summary>
public sealed class User32HotkeyService : IHotkeyService, IDisposable
{
    private const int WmHotkey = 0x0312;

    private readonly Dictionary<int, HotkeyBinding> _bindings = new();
    private int _nextId = 1;
    private IntPtr _hwnd;
    private bool _isListening;

    public event EventHandler<string>? HotkeyPressed;

    /// <summary>
    /// 初始化并关联到 WPF 主窗口以接收 WM_HOTKEY 消息。
    /// </summary>
    public void Initialize(IntPtr hwnd)
    {
        _hwnd = hwnd;
        if (!_isListening)
        {
            // HwndSource 会在 WPF 窗口创建后自动添加 Hook
            var source = System.Windows.Interop.HwndSource.FromHwnd(hwnd);
            source?.AddHook(WndProc);
            _isListening = true;
        }
    }

    public bool Register(HotkeyBinding binding)
    {
        if (_hwnd == IntPtr.Zero)
            return false;

        var id = _nextId++;
        var modifiers = MapModifiers(binding.Modifiers);
        var key = (uint)binding.Key;

        var result = global::Windows.Win32.PInvoke.RegisterHotKey(
            new global::Windows.Win32.Foundation.HWND(_hwnd),
            id,
            (global::Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS)modifiers,
            key);

        if (result)
        {
            _bindings[id] = binding;
            return true;
        }

        return false;
    }

    public void Unregister(HotkeyBinding binding)
    {
        var id = _bindings.FirstOrDefault(kv => kv.Value.ActionId == binding.ActionId).Key;
        if (id != 0)
        {
            global::Windows.Win32.PInvoke.UnregisterHotKey(
                new global::Windows.Win32.Foundation.HWND(_hwnd), id);
            _bindings.Remove(id);
        }
    }

    public IReadOnlyList<HotkeyBinding> GetRegisteredBindings() => _bindings.Values.ToList();

    public void UnregisterAll()
    {
        foreach (var id in _bindings.Keys.ToList())
        {
            global::Windows.Win32.PInvoke.UnregisterHotKey(
                new global::Windows.Win32.Foundation.HWND(_hwnd), id);
        }
        _bindings.Clear();
    }

    /// <summary>
    /// WndProc 钩子：捕获 WM_HOTKEY 并路由到对应 ActionId。
    /// </summary>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            var id = wParam.ToInt32();
            if (_bindings.TryGetValue(id, out var binding))
            {
                HotkeyPressed?.Invoke(this, binding.ActionId);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private static uint MapModifiers(KeyModifiers m)
    {
        uint result = 0;
        if (m.HasFlag(KeyModifiers.Ctrl)) result |= 0x0002;  // MOD_CONTROL
        if (m.HasFlag(KeyModifiers.Alt)) result |= 0x0001;   // MOD_ALT
        if (m.HasFlag(KeyModifiers.Shift)) result |= 0x0004; // MOD_SHIFT
        if (m.HasFlag(KeyModifiers.Win)) result |= 0x0008;   // MOD_WIN
        return result;
    }

    public void Dispose()
    {
        UnregisterAll();
    }
}
