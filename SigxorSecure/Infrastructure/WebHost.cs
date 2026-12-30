using System.IO;
using Microsoft.Web.WebView2.Core;

namespace SigxorSecure.Infrastructure;

/// <summary>
/// WebView2 宿主基础设施：共享用户数据目录、虚拟域名与内嵌页面资源服务。
/// 页面资源（HTML / CSS / JS）以 EmbeddedResource 打包在程序集内，
/// 通过拦截 https://sigxorsecure.local/* 请求直接返回，单文件发布无需落地文件。
/// </summary>
internal static class WebHost
{
    public const string HostName = "sigxorsecure.local";
    public const string ResourcePrefix = "SigxorSecure.Web.";

    public static string BaseUrl => $"https://{HostName}/";
    public static string IndexUrl => BaseUrl + "index.html";
    public static string ProgressUrl => BaseUrl + "progress.html";

    private static readonly object Sync = new();
    private static Task<CoreWebView2Environment>? _environmentTask;

    /// <summary>创建或复用共享的 WebView2 环境（用户数据放在应用数据目录的 WebView2 子目录）。</summary>
    public static Task<CoreWebView2Environment> EnsureEnvironmentAsync()
    {
        lock (Sync)
        {
            _environmentTask ??= CreateEnvironmentAsync();
            return _environmentTask;
        }
    }

    private static Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        string folder = Path.Combine(AppPaths.DataDirectory, "WebView2");
        Directory.CreateDirectory(folder);
        return CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: folder);
    }

    /// <summary>拦截应用虚拟域名的请求，从程序集内嵌资源返回页面文件。</summary>
    public static void RegisterResourceHandler(CoreWebView2 core, CoreWebView2Environment environment)
    {
        core.AddWebResourceRequestedFilter($"{BaseUrl}*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) =>
        {
            string path = ExtractAssetPath(e.Request.Uri);
            Stream? stream = OpenAsset(path);
            if (stream is null)
            {
                e.Response = environment.CreateWebResourceResponse(
                    new MemoryStream(), 404, "Not Found", "Content-Type: text/plain; charset=utf-8");
                return;
            }

            e.Response = environment.CreateWebResourceResponse(
                stream, 200, "OK", $"Content-Type: {ContentTypeFor(path)}; charset=utf-8");
        };
    }

    /// <summary>判断 URI 是否属于应用内嵌页面域名（用于阻止导航到外部地址）。</summary>
    public static bool IsAppUri(string? uriText)
    {
        return Uri.TryCreate(uriText, UriKind.Absolute, out Uri? uri)
            && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && string.Equals(uri.Host, HostName, StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractAssetPath(string uriText)
    {
        if (!Uri.TryCreate(uriText, UriKind.Absolute, out Uri? uri)
            || !string.Equals(uri.Host, HostName, StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        string path = Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/');
        if (path.Length == 0)
            return "index.html";
        if (path.IndexOfAny(['/', '\\', ':']) >= 0 || path.Contains("..", StringComparison.Ordinal))
            return "";
        return path;
    }

    private static Stream? OpenAsset(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        return typeof(WebHost).Assembly.GetManifestResourceStream(ResourcePrefix + path);
    }

    private static string ContentTypeFor(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".html" => "text/html",
            ".css" => "text/css",
            ".js" => "text/javascript",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".ico" => "image/x-icon",
            _ => "application/octet-stream",
        };
}
