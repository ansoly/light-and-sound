namespace PerAppTuner.UI;

/// <summary>
/// DI 容器根对象。所有顶级服务通过此类获取，避免在 ViewModel 中直接依赖 IServiceProvider。
/// AD-07: 通过 Host.Services 解析。
/// </summary>
public class CompositionRoot : IDisposable
{
    private readonly CancellationTokenSource _cts = new();

    /// <summary>
    /// 获取应用级别的 CancellationToken，用于管道监听、WMI 等后台操作的取消信号。
    /// </summary>
    public CancellationToken GetApplicationCancellationToken() => _cts.Token;

    /// <summary>
    /// 将主窗口提到前台。供单实例管道回调使用。
    /// 在 App.OnStartup 中由外部设置具体实现。
    /// </summary>
    public Action? ShowMainWindowAction { get; set; }

    public void ShowMainWindow()
    {
        ShowMainWindowAction?.Invoke();
    }

    /// <summary>
    /// 应用关闭时调用，取消所有后台操作。
    /// </summary>
    public void Shutdown()
    {
        _cts.Cancel();
    }

    public void Dispose()
    {
        _cts.Dispose();
    }
}
