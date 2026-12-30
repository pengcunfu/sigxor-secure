# SigxorSecure

Windows 上的 ARP 防护工具（显示名「燧岚安全」）：轮询 IPv4 ARP 表，识别网关 MAC 变化、静态绑定被改写、同一 MAC 对应多个 IP 等 ARP 欺骗特征；支持把网关或任意受信地址写成静态 ARP 条目，并提供自动修复、网关基线学习与局域网 /24 扫描。从燧岚工具箱（DevEnv）中独立出来的纯 .NET 桌面应用：WinForms 宿主 + 内嵌 WebView2 界面，不使用 WPF。

## 特性

- **ARP 欺骗检测**：按网关基线、静态绑定与当前 ARP 表比对，识别网关 MAC 变化、绑定 MAC 变化、静态绑定被系统改回动态、网关记录丢失、同一 MAC 多 IP、组播 / 空 MAC 等异常，分为提示 / 警告 / 高危三级。
- **静态绑定**：把网关或任意受信地址写成静态 ARP 条目；普通权限下通过 `SigxorSecure.exe --arp-guard-apply <请求文件>` 提权子进程完成，主程序保持普通权限、不做整程序提权。
- **网关基线**：首次监控时自动记录网关 MAC 基线，路由器更换后可用「学习网关基线」重新记录。
- **自动修复**：开启后检测到可修复威胁（绑定 / 网关 MAC 变化、绑定退回动态）时自动重新写回静态绑定（需要管理员权限）。
- **局域网扫描**：对当前适配器所在 /24 网段发起 ARP 探测，发现局域网在线设备。
- **事件记录**：高危 / 警告事件持久化保存（最多 300 条），支持清空；高危事件触发托盘气泡提醒。
- **托盘常驻**：关闭主窗口只隐藏到托盘，监控继续运行；单击托盘图标或再次启动恢复窗口，托盘菜单可退出。
- **自动更新**：启动后静默检查 GitHub Releases 的 `latest.json` 清单，发现新版本提示确认后下载 exe、校验 SHA256 并由内嵌更新器替换重启；看门狗 30 秒内未就绪自动回滚到上一版本。「帮助 → 检查更新」可手动触发检查。
- **纯 .NET + WebView2 界面**：WinForms 宿主承载内嵌 WebView2 页面，界面资源（HTML / CSS / JS）以程序集内嵌资源提供，单文件发布不落地额外文件；不使用 WPF。

## 目录

| 目录 | 说明 |
|------|------|
| `SigxorSecure/` | WinForms + WebView2 宿主：主窗口、托盘、单实例、ARP 服务、自动更新 |
| `SigxorSecure/Core/` | ARP 防护模型、IP Helper 原生调用、分析器、服务与存储 |
| `SigxorSecure/Web/` | 内嵌前端页面（HTML / CSS / JS） |
| `SigxorSecure.Tests/` | xunit 单元测试（ARP 表分析规则、更新清单解析） |
| `installer/` | NSIS 安装包脚本 |
| `scripts/` | 版本校验、递增、发布、NSIS 打包、停止进程与图标生成脚本 |
| `design/` | 应用图标与设计说明 |

数据目录：`文档\FNSoftware\SigxorSecure\`（`settings.json`、`events.json`、`crash.log`）。首次启动时会从改名前的 `文档\FNSoftware\SigARP\` 与更早的 DevEnv 数据目录 `文档\FNSoftware\DevEnv\ArpGuard\` 只读导入设置与事件，不改动也不删除旧目录。

## 安装

从 [Releases](https://github.com/pengcunfu/sigxor-secure/releases) 下载：

- **NSIS 安装包** `SigxorSecure-<版本>-win-x64-setup.exe`：双击安装，每用户安装无需管理员权限，开始菜单目录 `SigxorSecure` 内创建「燧岚安全」一个启动快捷方式（不创建英文搜索别名与卸载快捷方式，卸载走 Windows「设置 > 应用」），桌面快捷方式为可选且默认不勾选。卸载不会删除 `文档\FNSoftware\SigxorSecure\` 中的用户数据。
- **单文件版** `SigxorSecure-<版本>-win-x64.exe`：框架依赖单文件，下载后直接运行即可。

两种方式都需要目标机器已安装 .NET 10 Desktop Runtime（x64）与 Microsoft Edge WebView2 Runtime（Windows 11 与新版 Edge 已自带）。

## 常用命令

```bash
make run          # Debug 编译并启动
make build        # Release 编译整个解决方案
make test         # 单元测试
make verify       # 校验 VERSION / csproj / CHANGELOG 一致
make publish      # 单文件发布 -> publish/win-x64/
make installer    # 发布并用 NSIS 打安装包 -> publish/SigxorSecure-<版本>-win-x64-setup.exe
make bump-version # 递增补丁版本并同步 VERSION / csproj / CHANGELOG
make clean        # 清理构建产物
```

本地构建安装包需要安装 NSIS 3.x（`makensis.exe` 在 PATH 中或位于默认安装目录），也可用 `-Makensis` 指定路径或设置 `MAKENSIS` 环境变量。

## 系统要求

- Windows 10 / 11 x64
- .NET 10 Desktop Runtime（框架依赖发布）
- Microsoft Edge WebView2 Runtime（Windows 11 与新版 Edge 已自带；Windows 10 缺失时可安装 Evergreen Runtime）

## 许可

Apache-2.0，见 [LICENSE](LICENSE) 与 [NOTICE](NOTICE)。
