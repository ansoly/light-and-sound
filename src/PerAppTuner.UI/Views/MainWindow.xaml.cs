using System.ComponentModel;
using System.Windows;

namespace PerAppTuner.UI.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 关闭窗口时隐藏到托盘，不退出进程。
    /// 仅当 Application.Shutdown() 调用时才会触发 Exit 退出。
    /// </summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        // 阻止默认关闭行为，改为隐藏
        e.Cancel = true;
        Hide();
    }

    /// <summary>
    /// 托盘或管道调用此方法将窗口提到前台。
    /// </summary>
    public void BringToFront()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
