using System.IO;

namespace SigxorSecure.Infrastructure;

/// <summary>应用数据目录：文档\FNSoftware\SigxorSecure（统一位于文档\FNSoftware 提供商根目录下）。</summary>
public static class AppPaths
{
    public const string VendorName = "FNSoftware";
    public const string ProductName = "SigxorSecure";
    public const string DisplayName = "燧岚安全";
    public const string AssemblyFileName = ProductName + ".dll";

    private static readonly string DocumentsDirectory =
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public static string DataDirectory { get; } = Path.Combine(DocumentsDirectory, VendorName, ProductName);

    /// <summary>标识改名前的数据目录（原 SigARP）：首次启动只读导入设置与事件，不改动其中文件。</summary>
    public static string LegacyProductDataDirectory { get; } =
        Path.Combine(DocumentsDirectory, VendorName, "SigARP");

    /// <summary>旧 DevEnv 内置 ARP 防护的数据目录，首次启动时导入其中的设置与事件。</summary>
    public static string LegacyDataDirectory { get; } =
        Path.Combine(DocumentsDirectory, VendorName, "DevEnv", "ArpGuard");

    /// <summary>旧数据目录按优先级排列：先原 SigARP 目录，再更早的 DevEnv\ArpGuard 目录。</summary>
    public static IReadOnlyList<string> LegacyDataDirectories { get; } =
        [LegacyProductDataDirectory, LegacyDataDirectory];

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
