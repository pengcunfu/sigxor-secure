using System.IO;
using System.Text;
using SigxorSecure.Services;

namespace SigxorSecure.Tests;

/// <summary>自研更新服务：latest.json 解析、版本比较与 SHA256 校验。</summary>
public sealed class UpdateServiceTests
{
    [Fact]
    public void ParseManifestReturnsUpdateInfoWhenNewerVersionAvailable()
    {
        const string json = """
            {
              "version": "1.2.0",
              "url": "https://github.com/pengcunfu/sigxor-secure/releases/download/v1.2.0/SigxorSecure-1.2.0-win-x64.exe",
              "sha256": "ABCDEF0123"
            }
            """;

        UpdateInfo? info = UpdateService.ParseManifest(json, "0.1.0");

        Assert.NotNull(info);
        Assert.Equal("1.2.0", info.Version);
        Assert.Equal("https://github.com/pengcunfu/sigxor-secure/releases/download/v1.2.0/SigxorSecure-1.2.0-win-x64.exe", info.DownloadUrl);
        Assert.Equal("ABCDEF0123", info.Sha256);
    }

    [Fact]
    public void ParseManifestReturnsNullWhenAlreadyUpToDateOrOlder()
    {
        const string json = """{ "version": "0.1.0", "url": "https://example.com/app.exe" }""";

        Assert.Null(UpdateService.ParseManifest(json, "0.1.0"));
        Assert.Null(UpdateService.ParseManifest(json, "0.2.0"));
    }

    [Fact]
    public void ParseManifestThrowsFriendlyErrorWhenVersionMissing()
    {
        const string json = """{ "url": "https://example.com/app.exe" }""";

        var ex = Assert.Throws<InvalidOperationException>(() => UpdateService.ParseManifest(json, "0.1.0"));
        Assert.Equal("更新清单缺少版本号", ex.Message);
    }

    [Fact]
    public void ParseManifestThrowsFriendlyErrorWhenVersionUnparsable()
    {
        const string json = """{ "version": "abc", "url": "https://example.com/app.exe" }""";

        var ex = Assert.Throws<InvalidOperationException>(() => UpdateService.ParseManifest(json, "0.1.0"));
        Assert.Equal("版本号无法比较：abc vs 0.1.0", ex.Message);
    }

    [Fact]
    public void ParseManifestThrowsFriendlyErrorWhenUrlMissing()
    {
        const string json = """{ "version": "2.0.0" }""";

        var ex = Assert.Throws<InvalidOperationException>(() => UpdateService.ParseManifest(json, "0.1.0"));
        Assert.Equal("更新清单缺少下载地址", ex.Message);
    }

    [Fact]
    public void ParseManifestThrowsFriendlyErrorWhenJsonInvalid()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => UpdateService.ParseManifest("Not Found", "0.1.0"));
        Assert.StartsWith("无法解析更新清单", ex.Message);
    }

    [Fact]
    public async Task ComputeSha256HexAsyncMatchesKnownDigest()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SigxorSecureTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string file = Path.Combine(dir, "payload.bin");
            await File.WriteAllTextAsync(file, "hello", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            string hash = await UpdateService.ComputeSha256HexAsync(file);

            Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", hash);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
