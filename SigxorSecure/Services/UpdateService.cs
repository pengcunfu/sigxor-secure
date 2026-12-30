using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using SigxorSecure.Views;

namespace SigxorSecure.Services;

/// <summary>
/// 自研版本自更新服务：读取 GitHub Releases 的 latest.json 清单 → 下载 exe（SHA256 校验）
/// → 交给内嵌更新器替换并重启。
/// 更新源走 github.com 的 /releases/latest/download/ 静态地址，**不调用 api.github.com**，
/// 避免未认证 API 的 60 次/小时限流。可用环境变量 SIGXORSECURE_UPDATE_MANIFEST 覆盖清单地址（本地联调用）。
/// </summary>
public sealed class UpdateService
{
    private const string LatestManifestUrl = "https://github.com/pengcunfu/sigxor-secure/releases/latest/download/latest.json";
    private const string ManifestEnvVar = "SIGXORSECURE_UPDATE_MANIFEST";
    private const string AppId = "SigxorSecure";
    private const string Runtime = "win-x64";
    private static readonly HttpClient Http = CreateHttpClient();
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// 解析 latest.json 清单并与当前版本比较（纯函数，供单元测试）。
    /// 有新版本返回 UpdateInfo；已是最新或更低返回 null；清单无效抛中文 InvalidOperationException。
    /// </summary>
    public static UpdateInfo? ParseManifest(string json, string currentVersion)
    {
        UpdateManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<UpdateManifest>(json, JsonOpts);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("无法解析更新清单：内容不是有效的 JSON", ex);
        }

        if (manifest is null)
            throw new InvalidOperationException("无法解析更新清单：内容为空");

        string newVer = manifest.Version?.Trim() ?? "";
        if (newVer.Length == 0)
            throw new InvalidOperationException("更新清单缺少版本号");

        if (!Version.TryParse(newVer, out Version? nv) || !Version.TryParse(currentVersion, out Version? cv))
            throw new InvalidOperationException($"版本号无法比较：{newVer} vs {currentVersion}");
        if (nv <= cv)
            return null;

        if (string.IsNullOrWhiteSpace(manifest.Url))
            throw new InvalidOperationException("更新清单缺少下载地址");

        return new UpdateInfo(newVer, manifest.Url.Trim(), manifest.Sha256?.Trim());
    }

    /// <summary>检查更新；已是最新返回 null。异常向上抛，由 UI 转友好提示。</summary>
    public static async Task<UpdateInfo?> CheckForUpdatesAsync(string? currentVersion = null)
    {
        string url = Environment.GetEnvironmentVariable(ManifestEnvVar) ?? "";
        if (string.IsNullOrWhiteSpace(url))
            url = LatestManifestUrl;

        // 网络/HTTP 错误（HttpRequestException）或 JSON 解析失败统一转为友好中文提示，
        // 避免把原始英文异常（如“Response status code does not indicate success: 404”）抛给 UI。
        string json;
        try
        {
            json = await Http.GetStringAsync(url);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new InvalidOperationException($"无法解析更新清单：{url}", ex);
        }

        return ParseManifest(json, currentVersion ?? VersionInfo.Version);
    }

    /// <summary>下载新版本 exe 到临时目录，SHA256 校验通过后返回本地路径；progress 为 0..100。</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<int>? progress, CancellationToken ct = default)
    {
        string dir = Path.Combine(Path.GetTempPath(), "SigxorSecure-update");
        Directory.CreateDirectory(dir);
        string dest = Path.Combine(dir, $"{AppId}-{info.Version}-{Runtime}.exe");

        using (HttpResponseMessage resp = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long? total = resp.Content.Headers.ContentLength;
            await using Stream stream = await resp.Content.ReadAsStreamAsync(ct);
            await using FileStream fs = File.Create(dest);
            byte[] buffer = new byte[81920];
            long read = 0;
            int n;
            while ((n = await stream.ReadAsync(buffer, ct)) > 0)
            {
                await fs.WriteAsync(buffer.AsMemory(0, n), ct);
                read += n;
                if (total is > 0)
                    progress?.Report((int)(read * 100 / total.Value));
            }
        }

        // 校验完整性
        if (!string.IsNullOrWhiteSpace(info.Sha256))
        {
            string actual = await ComputeSha256HexAsync(dest);
            string expected = info.Sha256.Trim().ToLowerInvariant();
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                TryDelete(dest);
                throw new InvalidOperationException($"SHA256 校验失败：期望 {expected}，实际 {actual}");
            }
        }

        return dest;
    }

    /// <summary>计算文件 SHA256（小写十六进制）。</summary>
    public static async Task<string> ComputeSha256HexAsync(string path)
    {
        await using FileStream fs = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(fs)).ToLowerInvariant();
    }

    /// <summary>启动内嵌更新器（旧 exe 的第二个进程）执行替换，随后请求本进程干净退出。</summary>
    public static void ApplyAndRestart(string stagedPath, string newVer)
    {
        string exe = Environment.ProcessPath!;
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
        psi.ArgumentList.Add("--updater");
        psi.ArgumentList.Add("apply");
        psi.ArgumentList.Add("--newExe");
        psi.ArgumentList.Add(stagedPath);
        psi.ArgumentList.Add("--pid");
        psi.ArgumentList.Add(Environment.ProcessId.ToString());
        psi.ArgumentList.Add("--to");
        psi.ArgumentList.Add(newVer);
        psi.ArgumentList.Add("--from");
        psi.ArgumentList.Add(VersionInfo.Version);
        Process.Start(psi);
        RequestAppExit();
    }

    /// <summary>启动内嵌更新器恢复上一版本备份，随后请求本进程干净退出；无备份时提示并返回 false。</summary>
    public static bool RollbackAndRestart()
    {
        if (!Updater.HasBackup)
        {
            MessageBox.Show("没有可回滚的上一版本备份。", "回滚", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        string exe = Environment.ProcessPath!;
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
        psi.ArgumentList.Add("--updater");
        psi.ArgumentList.Add("rollback");
        psi.ArgumentList.Add("--pid");
        psi.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(psi);
        RequestAppExit();
        return true;
    }

    /// <summary>
    /// 共享的「检查 → 确认 → 下载 → 替换重启」流程，帮助菜单 / 启动自动检查复用。
    /// silent=true 时（启动自动检查）对「已最新 / 检查出错」静默，只在新版本时弹确认框。
    /// WinForms SynchronizationContext 保证 await 后续回到 UI 线程。
    /// </summary>
    public static async Task CheckAndApplyAsync(bool silent, Form? owner = null)
    {
        try
        {
            UpdateInfo? info = await CheckForUpdatesAsync();
            if (info is null)
            {
                if (!silent)
                    ShowMessage(owner, $"当前已是最新版本（v{VersionInfo.Version}）。", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult ask = ShowMessage(
                owner,
                $"发现新版本 v{info.Version}（当前 v{VersionInfo.Version}），是否立即下载并安装？\n\n安装完成后程序会自动重启。",
                "发现新版本",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (ask != DialogResult.Yes)
                return;

            UpdateProgressDialog? progressDlg = null;
            try
            {
                progressDlg = CreateProgressDialog(owner, info.Version);
                var progress = new Progress<int>(p => progressDlg.Report(p));
                progressDlg.Show();
                string staged = await DownloadAsync(info, progress);
                progressDlg.Complete();
                progressDlg.Close();
                ApplyAndRestart(staged, info.Version);
            }
            catch (Exception ex)
            {
                CloseDialog(progressDlg);
                ShowMessage(owner, $"下载更新失败：{ex.Message}", "更新失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            if (!silent)
                ShowMessage(owner, $"检查更新失败：{ex.Message}", "更新失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ---------- 内部 ----------

    private static UpdateProgressDialog CreateProgressDialog(Form? owner, string version)
    {
        var dialog = new UpdateProgressDialog(version);
        if (owner is { Visible: true })
        {
            dialog.Owner = owner;
            dialog.StartPosition = FormStartPosition.CenterParent;
        }
        else
        {
            dialog.StartPosition = FormStartPosition.CenterScreen;
        }
        return dialog;
    }

    private static void CloseDialog(UpdateProgressDialog? dialog)
    {
        try
        {
            if (dialog is null) return;
            dialog.Complete();
            dialog.Close();
        }
        catch
        {
            // 对话框已关闭时忽略
        }
    }

    private static void RequestAppExit()
    {
        App.Current?.RequestExit();
    }

    private static DialogResult ShowMessage(
        Form? owner,
        string message,
        string title,
        MessageBoxButtons buttons,
        MessageBoxIcon image)
    {
        return owner is { Visible: true }
            ? MessageBox.Show(owner, message, title, buttons, image)
            : MessageBox.Show(message, title, buttons, image);
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SigxorSecure-Update/1.0");
        return client;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }

    private sealed class UpdateManifest
    {
        [JsonPropertyName("version")] public string? Version { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
    }
}

/// <summary>一次可用的更新：新版本号 + exe 下载地址 + 期望 SHA256（来自 latest.json 清单）。</summary>
public sealed record UpdateInfo(string Version, string DownloadUrl, string? Sha256);
