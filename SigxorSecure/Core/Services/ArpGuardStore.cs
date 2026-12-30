using System.Text.Json;
using System.Text.Json.Serialization;
using SigxorSecure.Core.Models;
using SigxorSecure.Infrastructure;

namespace SigxorSecure.Core.Services;

/// <summary>
/// ARP 防护的本地存储：设置、网关基线与事件日志放在
/// 文档\FNSoftware\SigxorSecure\。首次启动时从改名前的 SigARP 目录与更早的 DevEnv\ArpGuard
/// 目录只读导入设置与事件（旧目录不改不删）。
/// </summary>
public sealed class ArpGuardStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public ArpGuardStore()
    {
        Directory.CreateDirectory(DataDirectory);
        MigrateLegacyData();
    }

    public static string DataDirectory { get; } = AppPaths.DataDirectory;

    public static string SettingsPath { get; } = Path.Combine(DataDirectory, "settings.json");

    public static string EventsPath { get; } = Path.Combine(DataDirectory, "events.json");

    /// <summary>从旧数据目录导入设置与事件（只在目标文件不存在时复制一次，按旧目录顺序取第一个存在的来源）。</summary>
    private static void MigrateLegacyData()
        => MigrateLegacyFiles(DataDirectory, AppPaths.LegacyDataDirectories);

    /// <summary>只读导入：从多个旧目录复制 settings.json / events.json 到目标目录。纯文件操作，供单元测试。</summary>
    public static void MigrateLegacyFiles(string targetDirectory, IEnumerable<string> legacyDirectories)
    {
        try
        {
            Directory.CreateDirectory(targetDirectory);
            foreach (var fileName in new[] { "settings.json", "events.json" })
            {
                var target = Path.Combine(targetDirectory, fileName);
                if (File.Exists(target))
                    continue;
                foreach (var legacyDirectory in legacyDirectories)
                {
                    var source = Path.Combine(legacyDirectory, fileName);
                    if (!File.Exists(source))
                        continue;
                    File.Copy(source, target);
                    break;
                }
            }
        }
        catch
        {
            // 导入失败不阻断防护：按默认值起步
        }
    }

    public ArpGuardSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new ArpGuardSettings();
            var settings = JsonSerializer.Deserialize<ArpGuardSettings>(
                File.ReadAllText(SettingsPath), SerializerOptions);
            settings ??= new ArpGuardSettings();
            settings.IntervalSeconds = Math.Clamp(settings.IntervalSeconds, 2, 60);
            settings.Bindings ??= [];
            settings.Gateways ??= [];
            return settings;
        }
        catch
        {
            // 配置损坏不阻断防护：按默认值起步，下次保存时覆盖回合法 JSON
            return new ArpGuardSettings();
        }
    }

    public void SaveSettings(ArpGuardSettings settings)
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, SerializerOptions));
        }
        catch
        {
            // 保存失败不影响本次运行；界面上还会有后续操作再触发保存
        }
    }

    public List<ArpEventItem> LoadEvents()
    {
        try
        {
            if (!File.Exists(EventsPath))
                return [];
            return JsonSerializer.Deserialize<List<ArpEventItem>>(
                       File.ReadAllText(EventsPath), SerializerOptions)
                   ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void SaveEvents(IReadOnlyList<ArpEventItem> events)
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            File.WriteAllText(EventsPath, JsonSerializer.Serialize(events, SerializerOptions));
        }
        catch
        {
            // 日志写失败不打断防护
        }
    }
}
