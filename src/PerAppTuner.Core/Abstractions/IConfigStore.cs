namespace PerAppTuner.Core.Abstractions;

/// <summary>
/// 配置存储抽象。AD-05: JSON 明文 + DPAPI 加密敏感字段。
/// DpapiProtectedStore 作为代理层对内透明。
/// </summary>
public interface IConfigStore
{
    /// <summary>
    /// 加载配置对象。键不存在时返回 default(T)。
    /// </summary>
    Task<T?> LoadAsync<T>(string key, CancellationToken ct = default);

    /// <summary>
    /// 保存配置对象。敏感字段（_encrypted 后缀）自动由 DPAPI 代理加密。
    /// </summary>
    Task SaveAsync<T>(string key, T value, CancellationToken ct = default);

    /// <summary>
    /// 获取应用数据目录（%AppData%/PerAppTuner）。
    /// </summary>
    string GetAppDataPath();
}
