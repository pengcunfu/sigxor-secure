using System.IO;

namespace SigARP.Infrastructure;

/// <summary>应用数据目录：文档\FNSoftware\SigARP（与 DevEnv / SigXor 同一提供商根目录）。</summary>
public static class AppPaths
{
    public const string VendorName = "FNSoftware";
    public const string ProductName = "SigARP";
    public const string DisplayName = "燧岚 ARP 防护";
    public const string AssemblyFileName = ProductName + ".dll";

    private static readonly string DocumentsDirectory =
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public static string DataDirectory { get; } = Path.Combine(DocumentsDirectory, VendorName, ProductName);

    /// <summary>旧 DevEnv 内置 ARP 防护的数据目录，首次启动时导入其中的设置与事件。</summary>
    public static string LegacyDataDirectory { get; } =
        Path.Combine(DocumentsDirectory, VendorName, "DevEnv", "ArpGuard");

    public static string CrashLogPath => Path.Combine(DataDirectory, "crash.log");

    private static readonly object Sync = new();
    private static bool _ensured;

    public static void EnsureCreated()
    {
        lock (Sync)
        {
            if (_ensured)
                return;
            Directory.CreateDirectory(DataDirectory);
            _ensured = true;
        }
    }
}
