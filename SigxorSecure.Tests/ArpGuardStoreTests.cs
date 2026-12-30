using System.IO;
using SigxorSecure.Core.Services;

namespace SigxorSecure.Tests;

/// <summary>旧数据目录只读导入：优先原 SigARP 目录、回退 DevEnv\ArpGuard，幂等且不覆盖已有数据。</summary>
public sealed class ArpGuardStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "SigxorSecureTests", Guid.NewGuid().ToString("N"));

    public ArpGuardStoreTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void MigrateLegacyFilesPrefersNewerLegacyDirectoryAndFallsBackToOlder()
    {
        string target = Path.Combine(_root, "SigxorSecure");
        string oldProduct = Path.Combine(_root, "SigARP");
        string devEnv = Path.Combine(_root, "DevEnv", "ArpGuard");
        Directory.CreateDirectory(oldProduct);
        Directory.CreateDirectory(devEnv);
        File.WriteAllText(Path.Combine(oldProduct, "settings.json"), "sigarp-settings");
        File.WriteAllText(Path.Combine(oldProduct, "events.json"), "sigarp-events");
        File.WriteAllText(Path.Combine(devEnv, "settings.json"), "devenv-settings");
        File.WriteAllText(Path.Combine(devEnv, "events.json"), "devenv-events");

        ArpGuardStore.MigrateLegacyFiles(target, [oldProduct, devEnv]);

        Assert.Equal("sigarp-settings", File.ReadAllText(Path.Combine(target, "settings.json")));
        Assert.Equal("sigarp-events", File.ReadAllText(Path.Combine(target, "events.json")));
        // 旧目录只读：内容保持不变
        Assert.Equal("devenv-settings", File.ReadAllText(Path.Combine(devEnv, "settings.json")));
        Assert.Equal("sigarp-settings", File.ReadAllText(Path.Combine(oldProduct, "settings.json")));
    }

    [Fact]
    public void MigrateLegacyFilesFallsBackToDevEnvWhenProductDirectoryMissing()
    {
        string target = Path.Combine(_root, "SigxorSecure");
        string oldProduct = Path.Combine(_root, "SigARP");
        string devEnv = Path.Combine(_root, "DevEnv", "ArpGuard");
        Directory.CreateDirectory(devEnv);
        File.WriteAllText(Path.Combine(devEnv, "settings.json"), "devenv-settings");

        ArpGuardStore.MigrateLegacyFiles(target, [oldProduct, devEnv]);

        Assert.Equal("devenv-settings", File.ReadAllText(Path.Combine(target, "settings.json")));
        Assert.False(File.Exists(Path.Combine(target, "events.json")));
    }

    [Fact]
    public void MigrateLegacyFilesIsIdempotentAndDoesNotOverwriteExistingData()
    {
        string target = Path.Combine(_root, "SigxorSecure");
        string oldProduct = Path.Combine(_root, "SigARP");
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(oldProduct);
        File.WriteAllText(Path.Combine(target, "settings.json"), "current");
        File.WriteAllText(Path.Combine(oldProduct, "settings.json"), "legacy");

        ArpGuardStore.MigrateLegacyFiles(target, [oldProduct]);

        Assert.Equal("current", File.ReadAllText(Path.Combine(target, "settings.json")));
        Assert.Equal("legacy", File.ReadAllText(Path.Combine(oldProduct, "settings.json")));
    }
}
