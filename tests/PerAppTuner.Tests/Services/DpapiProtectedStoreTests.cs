using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Moq;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Infrastructure.Windows.Persistence;

namespace PerAppTuner.Tests.Services;

/// <summary>
/// DpapiProtectedStore 单元测试。
/// 覆盖 DPAPI 加密/解密往返、跨用户解密失败、明文字段透传。
/// </summary>
public class DpapiProtectedStoreTests
{
    private readonly Mock<IConfigStore> _innerMock = new();

    private DpapiProtectedStore CreateStore()
        => new(_innerMock.Object);

    /// <summary>
    /// 测试模型：包含 _encrypted 后缀的敏感字段和普通字段。
    /// </summary>
    private sealed class TestCredential
    {
        public string ApiKey_encrypted { get; set; } = string.Empty;
        public string Token_encrypted { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;      // 非 _encrypted，应明文保留
        public int Port { get; set; }                              // 非 string，应跳过
    }

    // ────────── 加密 → 保存 ──────────

    [Fact]
    public async Task Given_ObjectWithEncryptedFields_When_SaveAsync_Then_InnerStoreReceivesEncryptedData()
    {
        TestCredential? capturedCredential = null;
        _innerMock
            .Setup(s => s.SaveAsync("Test", It.IsAny<TestCredential>(), It.IsAny<CancellationToken>()))
            .Callback<string, object, CancellationToken>((_, obj, _) =>
                capturedCredential = (obj as TestCredential)!)
            .Returns(Task.CompletedTask);

        var store = CreateStore();
        var credential = new TestCredential
        {
            ApiKey_encrypted = "sk-abc123-secret-key",
            Token_encrypted = "eyJhbGciOiJIUzI1NiJ9.token-payload",
            Username = "admin",
            Port = 8080
        };

        await store.SaveAsync("Test", credential);

        capturedCredential.Should().NotBeNull();
        capturedCredential!.Username.Should().Be("admin", "非 _encrypted 字段应明文保留");
        capturedCredential.Port.Should().Be(8080);

        // 加密后的值应该是 Base64 字符串，不是原始明文
        capturedCredential.ApiKey_encrypted.Should().NotBe("sk-abc123-secret-key",
            "_encrypted 字段应被加密");
        capturedCredential.ApiKey_encrypted.Should().NotBeNullOrEmpty();
        capturedCredential.Token_encrypted.Should().NotBe("eyJhbGciOiJIUzI1NiJ9.token-payload");

        // 两次加密应产生不同的密文（DPAPI 使用随机 IV）
        capturedCredential.ApiKey_encrypted.Should().NotBe(capturedCredential.Token_encrypted);
    }

    // ────────── 解密 → 加载 ──────────

    [Fact]
    public async Task Given_EncryptedDataInStore_When_LoadAsync_Then_DecryptsFields()
    {
        // 先加密一个对象
        TestCredential? savedObject = null;
        _innerMock
            .Setup(s => s.SaveAsync("Test", It.IsAny<TestCredential>(), It.IsAny<CancellationToken>()))
            .Callback<string, object, CancellationToken>((_, obj, _) =>
                savedObject = (obj as TestCredential)!)
            .Returns(Task.CompletedTask);

        _innerMock
            .Setup(s => s.LoadAsync<TestCredential>("Test", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => savedObject);

        var store = CreateStore();

        // 保存（加密）
        var original = new TestCredential
        {
            ApiKey_encrypted = "my-secret-api-key",
            Token_encrypted = "my-jwt-token",
            Username = "user1"
        };
        await store.SaveAsync("Test", original);

        // 加载（解密）
        var loaded = await store.LoadAsync<TestCredential>("Test");

        loaded.Should().NotBeNull();
        loaded!.ApiKey_encrypted.Should().Be("my-secret-api-key", "解密后应还原原始值");
        loaded.Token_encrypted.Should().Be("my-jwt-token");
        loaded.Username.Should().Be("user1");
    }

    // ────────── 全往返 ──────────

    [Fact]
    public async Task Given_Object_When_SaveThenLoad_Then_AllFieldsMatch()
    {
        TestCredential? persisted = null;
        _innerMock
            .Setup(s => s.SaveAsync("Roundtrip", It.IsAny<TestCredential>(), It.IsAny<CancellationToken>()))
            .Callback<string, object, CancellationToken>((_, obj, _) =>
                persisted = (obj as TestCredential)!)
            .Returns(Task.CompletedTask);
        _innerMock
            .Setup(s => s.LoadAsync<TestCredential>("Roundtrip", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => persisted);

        var store = CreateStore();
        var input = new TestCredential
        {
            ApiKey_encrypted = "secret-abc-123",
            Token_encrypted = "bearer-token-xyz",
            Username = "testuser",
            Port = 443
        };

        await store.SaveAsync("Roundtrip", input);
        var result = await store.LoadAsync<TestCredential>("Roundtrip");

        result.Should().BeEquivalentTo(input,
            "往返后所有字段应完全一致（加密/解密对调用者透明）");
    }

    // ────────── 空/空字符串 _encrypted 字段 ──────────

    [Fact]
    public async Task Given_EmptyEncryptedField_When_SaveThenLoad_Then_StaysEmpty()
    {
        TestCredential? persisted = null;
        _innerMock
            .Setup(s => s.SaveAsync("Empty", It.IsAny<TestCredential>(), It.IsAny<CancellationToken>()))
            .Callback<string, object, CancellationToken>((_, obj, _) => persisted = (obj as TestCredential)!)
            .Returns(Task.CompletedTask);
        _innerMock
            .Setup(s => s.LoadAsync<TestCredential>("Empty", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => persisted);

        var store = CreateStore();
        var input = new TestCredential
        {
            ApiKey_encrypted = "",    // 空字符串不加密
            Username = "guest"
        };

        await store.SaveAsync("Empty", input);
        var result = await store.LoadAsync<TestCredential>("Empty");

        result.Should().NotBeNull();
        result!.ApiKey_encrypted.Should().BeEmpty("空字符串应保持不变");
    }

    // ────────── 无 _encrypted 字段的对象 ──────────

    [Fact]
    public async Task Given_ObjectWithNoEncryptedFields_When_SaveThenLoad_Then_PassThrough()
    {
        var rule = new TestCredential { Username = "plain", Port = 1234 }; // no _encrypted fields set

        TestCredential? persisted = null;
        _innerMock
            .Setup(s => s.SaveAsync("Plain", It.IsAny<TestCredential>(), It.IsAny<CancellationToken>()))
            .Callback<string, object, CancellationToken>((_, obj, _) => persisted = (obj as TestCredential)!)
            .Returns(Task.CompletedTask);
        _innerMock
            .Setup(s => s.LoadAsync<TestCredential>("Plain", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => persisted);

        var store = CreateStore();

        await store.SaveAsync("Plain", rule);
        var result = await store.LoadAsync<TestCredential>("Plain");

        result.Should().NotBeNull();
        result!.Username.Should().Be("plain");
        result.Port.Should().Be(1234);
    }

    // ────────── 跨用户解密失败 ──────────

    [Fact]
    public async Task Given_DataEncryptedByOtherUser_When_Load_Then_EncryptedFieldsReturnNull()
    {
        // 模拟其他用户加密的数据：用不同 entropy 加密
        var otherEntropy = "OtherApp_DifferentKey"u8.ToArray();
        var plainBytes = Encoding.UTF8.GetBytes("stolen-secret");
        var foreignCipher = ProtectedData.Protect(plainBytes, otherEntropy,
            DataProtectionScope.CurrentUser);
        var foreignBase64 = Convert.ToBase64String(foreignCipher);

        var foreignData = new TestCredential
        {
            ApiKey_encrypted = foreignBase64,  // 无法被我们解密
            Token_encrypted = foreignBase64,
            Username = "test"
        };

        _innerMock
            .Setup(s => s.LoadAsync<TestCredential>("Foreign", It.IsAny<CancellationToken>()))
            .ReturnsAsync(foreignData);

        var store = CreateStore();
        var result = await store.LoadAsync<TestCredential>("Foreign");

        result.Should().NotBeNull();
        result!.Username.Should().Be("test", "非加密字段应正常");
        result.ApiKey_encrypted.Should().BeNull(
            "无法解密的 _encrypted 字段应返回 null (AD-05: 跨用户安全)");
        result.Token_encrypted.Should().BeNull();
    }

    // ────────── 非 Base64 密文（兼容明文回退） ──────────

    [Fact]
    public async Task Given_PlaintextInEncryptedField_When_Load_Then_ReturnsAsIs()
    {
        // 模拟配置从非 DPAPI 版本升级——字段可能仍是明文
        var legacyData = new TestCredential
        {
            ApiKey_encrypted = "old-plaintext-key",  // 非 Base64，应原样返回
            Username = "admin"
        };

        _innerMock
            .Setup(s => s.LoadAsync<TestCredential>("Legacy", It.IsAny<CancellationToken>()))
            .ReturnsAsync(legacyData);

        var store = CreateStore();
        var result = await store.LoadAsync<TestCredential>("Legacy");

        result.Should().NotBeNull();
        result!.ApiKey_encrypted.Should().Be("old-plaintext-key",
            "非 Base64 密文应原样返回（兼容旧版本明文配置）");
    }

    // ────────── GetAppDataPath 委托 ──────────

    [Fact]
    public void Given_Store_When_GetAppDataPath_Then_DelegatesToInner()
    {
        _innerMock.Setup(s => s.GetAppDataPath()).Returns(@"C:\Test\AppData\PerAppTuner");

        var store = CreateStore();
        var path = store.GetAppDataPath();

        path.Should().Be(@"C:\Test\AppData\PerAppTuner");
        _innerMock.Verify(s => s.GetAppDataPath(), Times.Once);
    }

    // ────────── 嵌套对象中的 _encrypted 字段 ──────────

    private sealed class WrapperWithNested
    {
        public string Name { get; set; } = string.Empty;
        public TestCredential Inner { get; set; } = new();
    }

    [Fact]
    public async Task Given_NestedObjectWithEncryptedFields_When_SaveAsync_Then_InnerFieldsEncrypted()
    {
        WrapperWithNested? captured = null;
        _innerMock
            .Setup(s => s.SaveAsync("Nested", It.IsAny<WrapperWithNested>(), It.IsAny<CancellationToken>()))
            .Callback<string, object, CancellationToken>((_, obj, _) =>
                captured = (obj as WrapperWithNested)!)
            .Returns(Task.CompletedTask);

        var store = CreateStore();
        var wrapper = new WrapperWithNested
        {
            Name = "Outer",
            Inner = new TestCredential
            {
                ApiKey_encrypted = "nested-secret",
                Username = "inner-user"
            }
        };

        await store.SaveAsync("Nested", wrapper);

        captured.Should().NotBeNull();
        captured!.Name.Should().Be("Outer");
        captured.Inner.ApiKey_encrypted.Should().NotBe("nested-secret",
            "嵌套对象的 _encrypted 字段也应被加密");
        captured.Inner.Username.Should().Be("inner-user");
    }

    // ────────── null 对象不崩溃 ──────────

    [Fact]
    public async Task Given_NullValue_When_Load_Then_ReturnsNull()
    {
        _innerMock
            .Setup(s => s.LoadAsync<TestCredential>("Null", It.IsAny<CancellationToken>()))
            .ReturnsAsync((TestCredential?)null);

        var store = CreateStore();
        var result = await store.LoadAsync<TestCredential>("Null");

        result.Should().BeNull();
    }
}
