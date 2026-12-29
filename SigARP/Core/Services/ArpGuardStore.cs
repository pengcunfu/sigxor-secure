using System.Text.Json;
using System.Text.Json.Serialization;
using SigARP.Core.Models;
using SigARP.Infrastructure;

namespace SigARP.Core.Services;

/// <summary>
/// ARP 防护的本地存储：设置、网关基线与事件日志放在
/// 文档\FNSoftware\SigARP\。首次启动时若发现旧 DevEnv 的 ArpGuard 数据则复制一份过来。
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

    /// <summary>从旧 DevEnv 数据目录导入设置与事件（只在目标文件不存在时复制一次）。</summary>
    private static void MigrateLegacyData()
    {
        try
        {
            foreach (var fileName in new[] { "settings.json", "events.json" })
            {
                var target = Path.Combine(DataDirectory, fileName);
                var source = Path.Combine(AppPaths.LegacyDataDirectory, fileName);
                if (!File.Exists(target) && File.Exists(source))
                    File.Copy(source, target);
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
