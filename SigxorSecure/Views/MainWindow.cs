using System.Drawing;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SigxorSecure.Core.Models;
using SigxorSecure.Core.Services;
using SigxorSecure.Infrastructure;
using SigxorSecure.Services;

namespace SigxorSecure.Views;

/// <summary>燧岚安全主窗口：WinForms 宿主 + 内嵌 WebView2 界面，关闭按钮隐藏到托盘。</summary>
public sealed class MainWindow : Form
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly ArpGuardService _service;
    private readonly WebView2 _webView = new();
    private bool _webInitialized;
    private bool _webReady;

    public MainWindow(ArpGuardService service)
    {
        _service = service;
        Text = $"{AppPaths.DisplayName} v{VersionInfo.Version}";
        Width = 1120;
        Height = 760;
        MinimumSize = new Size(900, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0xF3, 0xF3, 0xF3);
        Icon = AppIcon.LoadFormIcon();

        _webView.Dock = DockStyle.Fill;
        _webView.DefaultBackgroundColor = Color.FromArgb(0xF3, 0xF3, 0xF3);
        Controls.Add(_webView);
    }

    /// <summary>菜单「退出」触发，由宿主执行干净退出。</summary>
    public event Action? ExitRequested;

    /// <summary>由宿主在真正退出时置为 true，允许窗口关闭；平时关闭只隐藏到托盘。</summary>
    internal bool AllowClose;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_webInitialized)
            return;
        _webInitialized = true;
        await InitializeWebViewAsync();
    }

    public void ShowAndActivate()
    {
        if (!Visible)
            Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
        TopMost = true;
        TopMost = false;
        BringToFront();
        Focus();
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            CoreWebView2Environment environment = await WebHost.EnsureEnvironmentAsync();
            await _webView.EnsureCoreWebView2Async(environment);
            CoreWebView2 core = _webView.CoreWebView2;

            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;

            WebHost.RegisterResourceHandler(core, environment);
            core.WebMessageReceived += OnWebMessageReceived;
            core.NavigationStarting += (_, args) =>
            {
                if (!WebHost.IsAppUri(args.Uri))
                    args.Cancel = true;
            };
            core.NewWindowRequested += (_, args) => args.Handled = true;

            core.Navigate(WebHost.IndexUrl);
        }
        catch (Exception ex)
        {
            _webInitialized = false;
            CrashLog.Write(ex, "MainWindow.WebView");
            MessageBox.Show(
                this,
                "无法初始化 WebView2 界面。\n\n请确认已安装 Microsoft Edge WebView2 Runtime（Windows 11 与新版 Edge 已自带）。",
                "界面初始化失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        WebMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<WebMessage>(e.WebMessageAsJson, JsonOpts);
        }
        catch (JsonException ex)
        {
            CrashLog.Write(ex, "WebMessage");
            return;
        }

        if (message?.Type is null)
            return;

        switch (message.Type)
        {
            case "ready":
                _webReady = true;
                PostToWeb(new { type = "init", version = VersionInfo.Version });
                break;
            case "status":
                PostToWeb(new
                {
                    type = "statusResult",
                    requestId = message.RequestId,
                    snapshot = _service.GetSnapshot(),
                });
                break;
            case "action":
                _ = HandleActionAsync(message);
                break;
            case "about":
                PostToUi(ShowAbout);
                break;
            case "checkUpdate":
                PostToUi(() => _ = UpdateService.CheckAndApplyAsync(silent: false, this));
                break;
            case "exit":
                PostToUi(() => ExitRequested?.Invoke());
                break;
        }
    }

    /// <summary>把会弹模态框或关闭窗口的动作延后到当前 WebView2 事件回调之外执行。</summary>
    private void PostToUi(Action action)
    {
        try
        {
            BeginInvoke(action);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "PostToUi");
        }
    }

    private async Task HandleActionAsync(WebMessage message)
    {
        int requestId = message.RequestId;
        string action = message.ActionName ?? string.Empty;
        bool cancelled = false;
        bool ok = false;
        string text = string.Empty;

        try
        {
            switch (action)
            {
                case "start":
                    _service.StartMonitoring();
                    ok = true;
                    text = "ARP 防护已开启";
                    break;
                case "stop":
                    _service.StopMonitoring();
                    ok = true;
                    text = "ARP 防护已停止";
                    break;
                case "refresh":
                    _service.RefreshNow();
                    ok = true;
                    text = "已刷新";
                    break;
                case "bindGateways":
                    if (!Confirm("把当前网关绑定为静态 ARP 条目？需要管理员权限。", "绑定网关"))
                    {
                        cancelled = true;
                        break;
                    }
                    {
                        OperationResult result = await Task.Run(() => _service.BindGateways());
                        ok = result.Ok;
                        text = result.DisplayMessage;
                    }
                    break;
                case "learnBaselines":
                    {
                        OperationResult result = await Task.Run(() => _service.LearnBaselines());
                        ok = result.Ok;
                        text = result.DisplayMessage;
                    }
                    break;
                case "repairAll":
                    if (!Confirm("重新写回全部受信任的静态 ARP 绑定？需要管理员权限。", "ARP 修复"))
                    {
                        cancelled = true;
                        break;
                    }
                    {
                        OperationResult result = await Task.Run(() => _service.RepairAll());
                        ok = result.Ok;
                        text = result.DisplayMessage;
                    }
                    break;
                case "scanLan":
                    if (!Confirm("扫描局域网 ARP 设备？扫描期间会占用网络。", "ARP 扫描"))
                    {
                        cancelled = true;
                        break;
                    }
                    _ = ScanLanAsync();
                    ok = true;
                    text = "开始扫描局域网";
                    break;
                case "clearEvents":
                    {
                        OperationResult result = _service.ClearEvents();
                        ok = result.Ok;
                        text = result.DisplayMessage;
                    }
                    break;
                case "settings":
                    if (message.AutoStart is bool autoStart)
                        _service.SetAutoStart(autoStart);
                    if (message.AutoRepair is bool autoRepair)
                        _service.SetAutoRepair(autoRepair);
                    if (message.Notify is bool notify)
                        _service.SetNotify(notify);
                    if (message.IntervalSeconds is int seconds)
                        _service.SetIntervalSeconds(seconds);
                    ok = true;
                    text = "设置已保存";
                    break;
                default:
                    ok = false;
                    text = "未知操作";
                    break;
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "Action." + action);
            ok = false;
            text = ex.Message;
        }

        if (IsDisposed)
            return;
        PostToWeb(new { type = "actionResult", requestId, ok, cancelled, message = text });
    }

    private async Task ScanLanAsync()
    {
        try
        {
            OperationResult result = await _service.ScanLanAsync();
            PostToWeb(new
            {
                type = "event",
                name = "scan.done",
                ok = result.Ok,
                message = result.DisplayMessage,
            });
        }
        catch (Exception ex)
        {
            PostToWeb(new
            {
                type = "event",
                name = "scan.done",
                ok = false,
                message = ex.Message,
            });
        }
    }

    private bool Confirm(string text, string title)
    {
        return MessageBox.Show(this, text, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question)
               == DialogResult.OK;
    }

    private void ShowAbout()
    {
        MessageBox.Show(
            this,
            $"{AppPaths.DisplayName} v{VersionInfo.Version}\n\n"
            + "轮询 IPv4 ARP 表，识别网关 MAC 变化、绑定被改写、同一 MAC 多 IP 等欺骗特征；\n"
            + "支持静态绑定、网关基线学习、自动修复与局域网扫描。\n"
            + "监控在本机完成，不上传任何数据。\n\n"
            + "Apache-2.0 许可，项目地址 https://github.com/pengcunfu/sigxor-secure",
            $"关于 {AppPaths.DisplayName}",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void PostToWeb(object message)
    {
        if (!_webReady || IsDisposed)
            return;
        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(() => PostToWeb(message)));
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "PostToWeb");
            }
            return;
        }
        try
        {
            _webView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message, JsonOpts));
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "PostToWeb");
        }
    }

    private sealed class WebMessage
    {
        public string? Type { get; set; }
        public int RequestId { get; set; }

        [JsonPropertyName("action")]
        public string? ActionName { get; set; }

        public bool? AutoStart { get; set; }
        public bool? AutoRepair { get; set; }
        public bool? Notify { get; set; }
        public int? IntervalSeconds { get; set; }
    }
}
