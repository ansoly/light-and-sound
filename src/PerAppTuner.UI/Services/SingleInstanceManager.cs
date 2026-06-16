using System.IO;
using System.IO.Pipes;

namespace PerAppTuner.UI.Services;

/// <summary>
/// 通过 Global Mutex + NamedPipe 确保单实例运行。
/// 第二个实例启动时，通过管道发送 SHOW_MAIN_WINDOW 命令给已有实例后退出。
/// AD-09 决策：Mutex 名称包含版本号后缀。
/// </summary>
public sealed class SingleInstanceManager : IDisposable
{
    private const string PipeName = "PerAppTuner_Pipe";
    private const string ShowMainWindowCommand = "SHOW_MAIN_WINDOW";

    private readonly string _mutexName;
    private Mutex? _mutex;
    private bool _isFirstInstance;

    public bool IsFirstInstance => _isFirstInstance;

    public SingleInstanceManager(string version)
    {
        _mutexName = $"Global\\PerAppTuner_{version}";
    }

    /// <summary>
    /// 尝试成为第一个实例。成功返回 true，失败则向已有实例发送命令并返回 false。
    /// </summary>
    public bool TryStart()
    {
        _mutex = new Mutex(initiallyOwned: true, _mutexName, out _isFirstInstance);

        if (_isFirstInstance)
        {
            return true;
        }

        // 不是第一个实例，通知已有实例后退出
        _mutex.Dispose();
        _mutex = null;
        NotifyExistingInstance();
        return false;
    }

    /// <summary>
    /// 后台监听管道，收到命令后在主线程执行 action。
    /// </summary>
    public void StartListening(Action onShowMainWindow, CancellationToken cancellationToken)
    {
        if (!_isFirstInstance)
            return;

        var thread = new Thread(() => PipeListenLoop(onShowMainWindow, cancellationToken))
        {
            IsBackground = true,
            Name = "NamedPipeListener"
        };
        thread.Start();
    }

    private void PipeListenLoop(Action onShowMainWindow, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                // WaitForConnectionAsync 配合 CancellationToken
                var connectTask = server.WaitForConnectionAsync(ct);
                connectTask.Wait(ct);

                if (server.IsConnected)
                {
                    using var reader = new StreamReader(server);
                    var command = reader.ReadLine();
                    if (command == ShowMainWindowCommand)
                    {
                        // 回到主线程执行
                        if (System.Windows.Application.Current?.Dispatcher != null)
                        {
                            System.Windows.Application.Current.Dispatcher.Invoke(onShowMainWindow);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (IOException)
            {
                // 管道断开，等待下次连接
            }
        }
    }

    private static void NotifyExistingInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(timeout: 2000);
            using var writer = new StreamWriter(client) { AutoFlush = true };
            writer.WriteLine(ShowMainWindowCommand);
        }
        catch (TimeoutException)
        {
            // 已有实例可能已退出，忽略
        }
        catch (IOException)
        {
            // 管道不可用，忽略
        }
    }

    public void Dispose()
    {
        _mutex?.Dispose();
        _mutex = null;
    }
}
