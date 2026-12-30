using SigxorSecure.Core.Services;
using SigxorSecure.Infrastructure;
using SigxorSecure.Services;

namespace SigxorSecure;

/// <summary>应用入口：先分发提权助手与更新器模式，再初始化 WinForms 并运行主上下文。</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // ARP 防护提权子进程：写 / 删静态 ARP 条目后退出（不抢单实例锁，不初始化界面）。
        int elevatedIndex = Array.FindIndex(
            args, a => string.Equals(a, ArpGuardService.ElevatedArgument, StringComparison.OrdinalIgnoreCase));
        if (elevatedIndex >= 0 && elevatedIndex + 1 < args.Length)
        {
            Environment.Exit(ArpGuardService.ExecuteElevatedRequest(args[elevatedIndex + 1]));
            return;
        }

        // 更新/回滚助手模式：作为独立进程运行（旧 exe 的第二个实例），
        // 不初始化界面与窗口，也不抢单实例锁。
        if (args.Length > 0 && string.Equals(args[0], "--updater", StringComparison.OrdinalIgnoreCase))
        {
            Environment.Exit(Updater.Run(args.Skip(1).ToArray()));
            return;
        }

        StartupHooks.ParseArgs(args);

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => CrashLog.Write(e.Exception, "UI");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => CrashLog.Write(e.ExceptionObject as Exception, "AppDomain");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            CrashLog.Write(e.Exception, "Task");
            e.SetObserved();
        };

        if (!SingleInstance.TryStartAsPrimary())
            return;

        AppPaths.EnsureCreated();

        // 通知更新器看门狗：本次启动已成功完成初始化（标记出现才不会被自动回滚）
        Updater.NotifyStartupReady();

        using var app = new App();
        Application.Run(app);
    }
}
