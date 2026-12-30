using System.Drawing;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SigxorSecure.Infrastructure;

namespace SigxorSecure.Views;

/// <summary>更新下载进度对话框（WebView2 页面）：下载期间不允许用户关闭，完成后由调用方关闭。</summary>
public sealed class UpdateProgressDialog : Form
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly string _version;
    private readonly WebView2 _webView = new();
    private bool _canClose;
    private bool _webReady;
    private int _percent;

    public UpdateProgressDialog(string version)
    {
        _version = version;
        Text = "正在更新";
        ClientSize = new Size(380, 140);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        Icon = AppIcon.LoadFormIcon();

        _webView.Dock = DockStyle.Fill;
        _webView.DefaultBackgroundColor = Color.White;
        Controls.Add(_webView);
    }

    public void Report(int percent)
    {
        _percent = Math.Clamp(percent, 0, 100);
        PostProgress();
    }

    /// <summary>标记下载完成，允许对话框关闭。</summary>
    public void Complete()
    {
        _canClose = true;
        _percent = 100;
        PostProgress();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_canClose)
            e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            CoreWebView2Environment environment = await WebHost.EnsureEnvironmentAsync();
            await _webView.EnsureCoreWebView2Async(environment);
            CoreWebView2 core = _webView.CoreWebView2;

            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;

            WebHost.RegisterResourceHandler(core, environment);
            core.WebMessageReceived += OnWebMessageReceived;
            core.NavigationStarting += (_, args) =>
            {
                if (!WebHost.IsAppUri(args.Uri))
                    args.Cancel = true;
            };
            core.NewWindowRequested += (_, args) => args.Handled = true;

            core.Navigate(WebHost.ProgressUrl);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "UpdateProgressDialog.WebView");
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(e.WebMessageAsJson);
            if (doc.RootElement.TryGetProperty("type", out JsonElement type)
                && string.Equals(type.GetString(), "ready", StringComparison.Ordinal))
            {
                _webReady = true;
                PostProgress();
            }
        }
        catch (JsonException ex)
        {
            CrashLog.Write(ex, "UpdateProgressDialog.WebMessage");
        }
    }

    private void PostProgress()
    {
        if (!_webReady || IsDisposed)
            return;
        try
        {
            _webView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new
            {
                type = "progress",
                title = $"正在下载 v{_version}…",
                percent = _percent,
            }, JsonOpts));
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "UpdateProgressDialog.PostProgress");
        }
    }
}
