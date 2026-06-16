using System.Windows;
using System.Windows.Input;
using PerAppTuner.Core.Models;
using PerAppTuner.UI.ViewModels;

namespace PerAppTuner.UI.Views;

public partial class HotkeySettingsWindow : Window
{
    private readonly HotkeySettingsViewModel _viewModel;

    public HotkeySettingsWindow(HotkeySettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        Loaded += async (_, _) => await _viewModel.LoadAsync();
        KeyDown += OnKeyDown;
    }

    private void OnCaptureClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is HotkeyItemViewModel item)
        {
            _viewModel.StartCapture(item);
        }
    }

    private async void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // 查找正在录制的项
        var capturing = _viewModel.Bindings.FirstOrDefault(b => b.IsCapturing);
        if (capturing == null) return;

        e.Handled = true;

        // Escape 取消录制
        if (e.Key == Key.Escape)
        {
            capturing.IsCapturing = false;
            return;
        }

        // 忽略纯修饰键
        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;

        var modifiers = ParseModifiers();
        await _viewModel.ApplyCaptureAsync(capturing, modifiers, KeyInterop.VirtualKeyFromKey(e.Key));
    }

    private static KeyModifiers ParseModifiers()
    {
        var m = KeyModifiers.None;
        if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl)) m |= KeyModifiers.Ctrl;
        if (Keyboard.IsKeyDown(Key.LeftAlt) || Keyboard.IsKeyDown(Key.RightAlt)) m |= KeyModifiers.Alt;
        if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift)) m |= KeyModifiers.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) m |= KeyModifiers.Win;
        return m;
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
