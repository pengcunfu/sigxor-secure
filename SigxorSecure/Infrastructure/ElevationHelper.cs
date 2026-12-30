using System.Security.Principal;

namespace SigxorSecure.Infrastructure;

/// <summary>管理员权限判断：监控本身不需要管理员，只有写静态 ARP 条目需要。</summary>
public static class ElevationHelper
{
    public static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
