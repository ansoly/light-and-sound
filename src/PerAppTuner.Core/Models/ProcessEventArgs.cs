namespace PerAppTuner.Core.Models;

/// <summary>
/// 进程事件参数。
/// </summary>
public sealed class ProcessEventArgs : EventArgs
{
    /// <summary>可执行文件名（如 "chrome.exe"），不含路径。</summary>
    public string ProcessName { get; init; } = string.Empty;

    /// <summary>进程 ID。</summary>
    public int ProcessId { get; init; }

    /// <summary>事件发生时间（UTC）。</summary>
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    public override string ToString() => $"{ProcessName} (PID: {ProcessId})";
}
