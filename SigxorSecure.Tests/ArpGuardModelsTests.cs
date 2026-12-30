using System.Text.Json;
using SigxorSecure.Core.Models;

namespace SigxorSecure.Tests;

/// <summary>界面快照的 JSON 字段：Vue 以外的内嵌页面同样依赖计算属性。</summary>
public sealed class ArpGuardModelsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void SnapshotSerializationIncludesComputedDisplayFields()
    {
        var snapshot = new ArpGuardSnapshot
        {
            ProtectionKind = "active",
            Devices =
            [
                new ArpDeviceRow
                {
                    InterfaceIndex = 12,
                    InterfaceName = "以太网",
                    IpAddress = "192.168.1.1",
                    MacAddress = "AA-BB-CC-DD-EE-01",
                    IsStatic = true,
                    IsGateway = true,
                    IsTrusted = true,
                    StatusKind = "trusted",
                    StatusText = "已绑定",
                },
            ],
            Events =
            [
                new ArpEventItem
                {
                    Time = new DateTime(2026, 12, 29, 14, 30, 0),
                    Level = ArpThreatLevel.Danger,
                    Kind = "网关 MAC 变化",
                    OldMac = "AA-BB-CC-DD-EE-01",
                    NewMac = "22-33-44-55-66-77",
                    Message = "疑似 ARP 欺骗",
                },
            ],
        };

        string json = JsonSerializer.Serialize(snapshot, JsonOptions);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        JsonElement device = root.GetProperty("devices")[0];
        Assert.Equal("静态", device.GetProperty("typeText").GetString());
        Assert.True(device.GetProperty("isGateway").GetBoolean());

        JsonElement evt = root.GetProperty("events")[0];
        Assert.Equal("12-29 14:30:00", evt.GetProperty("timeText").GetString());
        Assert.Equal("高危", evt.GetProperty("levelText").GetString());
        Assert.Equal("danger", evt.GetProperty("levelKind").GetString());
        Assert.Equal("AA-BB-CC-DD-EE-01 → 22-33-44-55-66-77", evt.GetProperty("macChangeText").GetString());
    }
}
