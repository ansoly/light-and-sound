using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PerAppTuner.Core.Abstractions;

namespace PerAppTuner.Infrastructure.Windows.Persistence;

/// <summary>
/// IConfigStore 的 DPAPI 加密代理。
/// AD-05: 对 JSON 中以 '_encrypted' 结尾的字段做 Base64(DPAPI.Protect)，
/// 对内透明——IConfigStore 调用者无需感知加密。
/// </summary>
public sealed class DpapiProtectedStore : IConfigStore
{
    private readonly IConfigStore _inner;
    private static readonly byte[] Entropy = "PerAppTuner_v1"u8.ToArray();

    public DpapiProtectedStore(IConfigStore inner)
    {
        _inner = inner;
    }

    public async Task<T?> LoadAsync<T>(string key, CancellationToken ct = default)
    {
        var value = await _inner.LoadAsync<T>(key, ct);
        if (value == null)
            return default;

        // 值类型无敏感字段，直接返回
        if (value is not string && value.GetType().IsValueType)
            return value;

        DecryptSensitiveFields(value);
        return value;
    }

    public async Task SaveAsync<T>(string key, T value, CancellationToken ct = default)
    {
        // 值类型直接透传（无敏感字段需要加密）
        if (value is not string && value is not System.Collections.IList && value.GetType().IsValueType)
        {
            await _inner.SaveAsync(key, value, ct);
            return;
        }

        var clone = CloneForEncryption(value);
        EncryptSensitiveFields(clone);
        await _inner.SaveAsync(key, clone, ct);
    }

    public string GetAppDataPath() => _inner.GetAppDataPath();

    /// <summary>
    /// 递归遍历对象，对后缀为 '_encrypted' 的 string 属性执行 DPAPI 加密。
    /// </summary>
    private void EncryptSensitiveFields(object obj)
    {
        if (obj == null) return;

        var type = obj.GetType();

        // 处理列表
        if (obj is System.Collections.IList list)
        {
            foreach (var item in list)
                EncryptSensitiveFields(item);
            return;
        }

        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite) continue;

            // 敏感 string 字段（属性名以 _encrypted 结尾）
            if (prop.Name.EndsWith("_encrypted", StringComparison.OrdinalIgnoreCase)
                && prop.PropertyType == typeof(string))
            {
                var plain = prop.GetValue(obj) as string;
                if (!string.IsNullOrEmpty(plain))
                {
                    var encrypted = Protect(plain);
                    prop.SetValue(obj, encrypted);
                }
                continue;
            }

            // 递归处理引用类型属性
            var value = prop.GetValue(obj);
            if (value != null && !value.GetType().IsValueType && value is not string)
            {
                EncryptSensitiveFields(value);
            }
        }
    }

    /// <summary>
    /// 递归遍历对象，对后缀为 '_encrypted' 的 string 属性执行 DPAPI 解密。
    /// </summary>
    private void DecryptSensitiveFields(object obj)
    {
        if (obj == null) return;

        var type = obj.GetType();

        if (obj is System.Collections.IList list)
        {
            foreach (var item in list)
                DecryptSensitiveFields(item);
            return;
        }

        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite) continue;

            if (prop.Name.EndsWith("_encrypted", StringComparison.OrdinalIgnoreCase)
                && prop.PropertyType == typeof(string))
            {
                var encrypted = prop.GetValue(obj) as string;
                if (!string.IsNullOrEmpty(encrypted))
                {
                    var plain = Unprotect(encrypted);
                    if (plain != null)
                    {
                        prop.SetValue(obj, plain);
                    }
                    // 解密失败（其他用户）→ 保持 null，让调用者用默认值
                }
                continue;
            }

            var value = prop.GetValue(obj);
            if (value != null && !value.GetType().IsValueType && value is not string)
            {
                DecryptSensitiveFields(value);
            }
        }
    }

    /// <summary>
    /// DPAPI 加密：明文 → Base64(DPAPI blob)。
    /// </summary>
    private static string Protect(string plainText)
    {
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(cipherBytes);
    }

    /// <summary>
    /// DPAPI 解密：Base64(DPAPI blob) → 明文。失败返回 null。
    /// </summary>
    private static string? Unprotect(string cipherBase64)
    {
        try
        {
            var cipherBytes = Convert.FromBase64String(cipherBase64);
            var plainBytes = ProtectedData.Unprotect(cipherBytes, Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (CryptographicException)
        {
            // 其他用户无法解密，返回 null
            return null;
        }
        catch (FormatException)
        {
            // 非 Base64 字符串（可能仍是明文），原样返回
            return cipherBase64;
        }
    }

    /// <summary>
    /// 浅克隆对象（用于加密前不修改原始引用）。
    /// </summary>
    private static T CloneForEncryption<T>(T obj)
    {
        var json = JsonSerializer.Serialize(obj);
        return JsonSerializer.Deserialize<T>(json) ?? obj;
    }
}
