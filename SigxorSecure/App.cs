using SigxorSecure.Core.Services;
using SigxorSecure.Infrastructure;
using SigxorSecure.Services;
using SigxorSecure.Views;
using Forms = System.Windows.Forms;

namespace SigxorSecure;

/// <summary>
/// 应用上下文：ARP 防护服务、托盘与主窗口装配都在这里完成。
/// 关闭主窗口只隐藏到托盘，防护继续运行；只有显式退出或自更新才真正结束进程。
/// </summary>
internal sealed class App : ApplicationContext
{
    private SynchronizationContext _uiContext;
    private readonly ArpGuardService _service;
    private MainWindow? _mainWindow;
    private TrayIconHost? _tray;
    private bool _exiting;

    /// <summary>当前应用实例，供更新服务请求干净退出。</summary>
    public static App? Current { get; private set; }

    public App()
    {
        Current = this;
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        _service = new ArpGuardService();
        _service.DangerAlert += item => PostToUi(() =>
            _tray?.ShowBalloon($"ARP 防护：{item.Message}", Forms.ToolTipIcon.Warning));

        _tray = new TrayIconHost(AppPaths.DisplayName, AppIcon.LoadFormIcon());
        _tray.MainWindowRequested += () => PostToUi(ShowMainWindow);
        _tray.ExitRequested += () => PostToUi(ExitApp);

        ShowMainWindow();

        // 创建窗口后 WinForms 已安装 WindowsFormsSynchronizationContext，用它把跨线程回调切回 UI 线程。
        _uiContext = SynchronizationContext.Current ?? _uiContext;
        SingleInstance.StartActivateListener(_uiContext, ShowMainWindow);

        // 按设置开启后台监控（只读 ARP 表；写静态条目需要提权）
        _service.StartIfAutoStart();

        NotifyStartupHooks();
        _ = RunAutoUpdateCheckAsync();
    }

    #region 更新

    /// <summary>更新/回滚重启后提示结果。</summary>
    private void NotifyStartupHooks()
    {
        if (!string.IsNullOrEmpty(StartupHooks.UpdatedTo))
            ShowInfo("已更新", $"{AppPaths.DisplayName}已更新到 v{StartupHooks.UpdatedTo}。");
        else if (!string.IsNullOrEmpty(StartupHooks.RolledBackFrom))
            ShowInfo(
                "更新已回滚",
                $"新版本 v{StartupHooks.RolledBackFrom} 启动失败，已回滚到 v{StartupHooks.RolledBackTo}。",
                MessageBoxIcon.Warning);
        else if (StartupHooks.ManualRollback)
            ShowInfo("已回滚", "已恢复到上一版本。", MessageBoxIcon.Warning);
    }

    /// <summary>启动后延迟静默检查更新：有新版本才提示，已是最新或检查失败都不打扰。</summary>
    private async Task RunAutoUpdateCheckAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            if (_exiting)
                return;
            Form? owner = _mainWindow is { Visible: true } ? _mainWindow : null;
            await UpdateService.CheckAndApplyAsync(silent: true, owner);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "AutoUpdateCheck");
        }
    }

    #endregion

    public void ShowMainWindow()
    {
        if (_exiting)
            return;

        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow(_service);
            _mainWindow.ExitRequested += ExitApp;
            _mainWindow.FormClosed += (_, _) => ExitApp();
        }

        try
        {
            _mainWindow.ShowAndActivate();
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "ShowMainWindow");
        }
    }

    private void ShowInfo(string title, string message, MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        if (_exiting)
            return;
        try
        {
            Form? owner = _mainWindow is { Visible: true } ? _mainWindow : null;
            if (owner is not null)
                MessageBox.Show(owner, message, title, MessageBoxButtons.OK, icon);
            else
                MessageBox.Show(message, title, MessageBoxButtons.OK, icon);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "ShowInfo");
        }
    }

    /// <summary>请求主进程干净退出（供更新器替换 exe 前调用）。</summary>
    public void RequestExit()
    {
        if (_exiting)
            return;
        try
        {
            _uiContext.Post(_ => ExitApp(), null);
        }
        catch
        {
            ExitApp();
        }
    }

    private void PostToUi(Action action)
    {
        if (_exiting)
            return;
        try
        {
            _uiContext.Post(_ =>
            {
                try { action(); }
                catch (Exception ex) { CrashLog.Write(ex, "UiDispatch"); }
            }, null);
        }
        catch
        {
            // 上下文已释放时忽略
        }
    }

    private void ExitApp()
    {
        if (_exiting)
            return;
        _exiting = true;

        SingleInstance.Dispose();

        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            try { _mainWindow.Close(); } catch { }
            try { _mainWindow.Dispose(); } catch { }
            _mainWindow = null;
        }

        try { _service.Dispose(); } catch { }
        try { _tray?.Dispose(); } catch { }
        _tray = null;

        ExitThread();
    }
}
