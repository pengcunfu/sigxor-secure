# AGENTS.md

给在本仓库工作的 AI 编码助手（Claude Code / Cursor / Codex 等）的说明，人类贡献者同样适用。
写代码前先读本页；与 `Makefile`、`scripts/verify-version.ps1` 冲突时以脚本实际校验为准。

## 项目

**SigxorSecure**（显示名「燧岚安全」）：从燧岚工具箱（DevEnv）独立出来的 Windows ARP 防护工具，纯 .NET 桌面应用：WinForms 宿主 + 内嵌 WebView2 界面（`net10.0-windows`），不使用 WPF。解决方案是 `SigxorSecure.slnx`。

- `SigxorSecure/`：WinForms + WebView2 宿主
  - `Core/Models/`：ARP 防护数据模型（设置、绑定、网关基线、威胁、事件、设备行、界面快照）与 `OperationResult`
  - `Core/Native/`：IP Helper API 封装（`GetIpNetTable`、`CreateIpNetEntry` / `SetIpNetEntry` / `DeleteIpNetEntry`、`SendARP`）
  - `Core/Services/`：`ArpGuardService`（后台监控循环、提权写入、自动修复、局域网扫描）、`ArpTableAnalyzer`（纯逻辑分析）、`ArpTableReader`、`ArpGuardStore`（本地存储）
  - `Views/`：主窗口 `MainWindow` 与更新下载进度框 `UpdateProgressDialog`（WinForms 窗体承载 WebView2）
  - `Web/`：内嵌前端页面（`index.html` / `styles.css` / `app.js` 与更新进度页 `progress.*`），以 `EmbeddedResource` 打包
  - `Services/`：自研更新服务 `UpdateService` 与更新器 `Updater`
  - `Infrastructure/`：数据目录 `AppPaths`、托盘 `TrayIconHost`、单实例、崩溃日志、启动参数解析、WebView2 资源服务 `WebHost`
- `SigxorSecure.Tests/`：xunit 单元测试，引用宿主工程，只测纯函数 / 序列化 / 文件路径
- `scripts/`：版本、发布、安装包与图标生成脚本
- `installer/`：NSIS 安装脚本（须 UTF-8 with BOM）
- `design/`：应用图标设计源文件

## 常用命令

```bash
make run           # Debug 编译并启动
make build         # Release 全量构建
make test          # 单元测试
make verify        # 校验 VERSION / csproj / CHANGELOG 一致
make publish       # 单文件发布 -> publish/win-x64/
make installer     # 发布并用 NSIS 打安装包 -> publish/SigxorSecure-<ver>-win-x64-setup.exe
make bump-version  # 递增补丁版本并同步 VERSION / csproj / CHANGELOG
make clean         # 清理构建产物
```

## 硬性约定

1. **提交信息用中文**：`类型: 标题` 加详细正文，类型用 `功能:` `修复:` `重构:` `性能:` `文档:` `样式:` `测试:` `杂项:`；**绝不添加 AI 署名**（`Co-Authored-By:`、`Generated with ...`、`Signed-off-by:`）。
2. **`Makefile` 保持纯 ASCII**：`LC_ALL=C grep -c '[^ -~\t]' Makefile` 必须为 `0`，中文写进脚本或文档。
3. **版本号三处同改**：`VERSION`、`SigxorSecure/SigxorSecure.csproj`（`Version` / `AssemblyVersion` / `FileVersion` / `InformationalVersion`）、`CHANGELOG.md`；改完跑 `make verify`。
4. **数据目录**：用户数据在 `文档\FNSoftware\SigxorSecure\`（`settings.json` / `events.json` / `crash.log`）；不要写到 `%LOCALAPPDATA%`。首次启动由 `ArpGuardStore.MigrateLegacyFiles` 从改名前的 `文档\FNSoftware\SigARP\` 与更早的 `文档\FNSoftware\DevEnv\ArpGuard\` 只读导入设置与事件（按此顺序取第一个存在的来源，幂等、不改不删旧目录、失败不阻断启动）。
5. **品牌**：产品 / 程序集 / 进程 / 产物名为 `SigxorSecure`；命名空间根 `SigxorSecure`。界面显示名（窗口标题、托盘、关于与安装包快捷方式）为「燧岚安全」；开始菜单目录统一为无空格的 `SigxorSecure`，目录内只放「燧岚安全.lnk」一个启动快捷方式（不创建英文搜索别名与卸载快捷方式），桌面快捷方式为可选组件且默认不勾选；安装与卸载清理旧显示名、旧英文别名 `Sigxor Secure` 与旧标识 `SigARP` 的快捷方式与目录（BRAND-01 至 BRAND-08）。
6. **界面结构**：WinForms 宿主承载内嵌 WebView2 页面（状态与操作、摘要、设置、ARP 设备 / 绑定 / 事件三个页签），不使用 WPF；工程只开启 `UseWindowsForms`，`Microsoft.Web.WebView2` 包附带的 WPF 控件引用由 `Directory.Build.props` 在构建时移除。前端资源在 `SigxorSecure/Web/`，以 `EmbeddedResource` 打包，由 `Infrastructure/WebHost.cs` 拦截虚拟域名 `https://sigxorsecure.local/*` 直接返回；宿主与页面通过 `window.chrome.webview.postMessage` / `WebMessageReceived` 传 JSON 消息（`ready` / `init` / `status` / `statusResult` / `action` / `actionResult` / `event` / `about` / `checkUpdate` / `exit`）。关闭主窗口只隐藏到托盘（`AllowClose` 控制真正退出），托盘提供显示主窗口 / 退出与气泡提醒。
7. **WebView2 细则**：颜色只使用 `Web/styles.css` 里的 CSS 变量（对齐 Windows 11 Fluent 浅色配色）；窗口图标由 `Infrastructure/AppIcon.cs` 读取内嵌 `Resources/icon.ico`；WebView2 初始化与页面异常不弹原生错误框，排查看 `文档\FNSoftware\SigxorSecure\crash.log`；WebView2 用户数据在 `文档\FNSoftware\SigxorSecure\WebView2`。
8. **ARP 防护逻辑**：`ArpTableAnalyzer` 是纯逻辑（不碰系统 API），比对网关基线（`settings.json` 的 `Gateways`）与静态绑定；监控由 `ArpGuardService` 的后台循环执行（随程序启动按 `AutoStart` 开启，只读不写）；写静态条目在普通权限下走 `SigxorSecure.exe --arp-guard-apply <请求文件>` 提权子进程，不做整程序提权。只做轮询 ARP 表与静态绑定，不抓包、不装驱动，IPv4 专用。改动分析规则要补 `ArpGuardAnalyzerTests`。
9. **服务层逻辑改动配测试**：格式化断言锁 `InvariantCulture`；一个被测类型一个文件。
10. **自动更新**：`Services/UpdateService.cs` 读取 `https://github.com/pengcunfu/sigxor-secure/releases/latest/download/latest.json`（静态地址，不调用 GitHub API；`SIGXORSECURE_UPDATE_MANIFEST` 可覆盖用于联调）；`Services/Updater.cs` 以 `--updater apply|rollback` 第二进程运行（`Program.Main` 最先分发，不抢单实例锁），备份为 `exe.bak`，新版本启动后调用 `Updater.NotifyStartupReady()` 写 `.update_ok`，30 秒看门狗未就绪自动回滚。`.github/workflows/release.yml` 在 `v*` 标签时校验版本、跑测试并发布单文件 exe、安装包与 `latest.json`。
11. **安装包**：`installer/SigxorSecure.nsi` 含中文，必须保存为 UTF-8 with BOM；每用户安装到 `%LOCALAPPDATA%\Programs\SigxorSecure`，开始菜单目录 `SigxorSecure` 只放「燧岚安全.lnk」一个启动快捷方式（不创建英文搜索别名与卸载快捷方式），桌面快捷方式为可选组件且默认不勾选；安装与卸载清理旧标识 `SigARP` 与旧显示名、旧英文别名 `Sigxor Secure` 的开始菜单目录、快捷方式、卸载快捷方式、桌面快捷方式、安装目录、自启值与卸载项，卸载保留数据目录（BRAND-05、BRAND-08）。
12. **图标**：源文件在 `design/sigxorsecure-icon/`，`scripts/generate-icon.ps1` 生成各尺寸 PNG / ICO 并同步到 `SigxorSecure/Resources/`；改图标要同时改 SVG、脚本与 `design/sigxorsecure-icon/README.md`。
