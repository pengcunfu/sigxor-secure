# Changelog

本文件记录各版本变更。发布新版本时请在此补充条目，并打 Git 标签（如 `v0.1.0`）触发 Release 工作流。

格式基于 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)。

## [Unreleased]

### Changed
- 产品标识按 `BRAND-01`、`BRAND-07` 由 `SigARP` 改为 `SigxorSecure`（工程、解决方案、命名空间、程序集、exe、安装目录、注册表卸载项与自启值、单实例名、更新清单地址与 `SIGXORSECURE_UPDATE_MANIFEST` 环境变量同步）；数据目录改为 `文档\FNSoftware\SigxorSecure\`，首次启动只读导入旧目录 `文档\FNSoftware\SigARP\` 与更早的 `文档\FNSoftware\DevEnv\ArpGuard\` 的设置与事件（幂等、不改不删旧目录）；安装与卸载按 `BRAND-08` 清理旧标识 `SigARP` 与旧显示名遗留的开始菜单目录、快捷方式、安装目录、自启值与卸载项
- 开始菜单目录统一为无空格的 `SigxorSecure`，目录内同时创建「燧岚 ARP 防护」与「Sigxor Secure」两个启动快捷方式，开始菜单搜索任一名称都能找到（`BRAND-04`、`BRAND-05`）；安装与卸载同步清理旧版中文开始菜单目录与快捷方式
- 安装程序不再在开始菜单创建卸载快捷方式，卸载改走 Windows「设置 > 应用」；桌面快捷方式改为可选组件且默认不勾选；升级与卸载时清理历史桌面快捷方式
- 中文显示名按 `BRAND-03` 由「燧岚 ARP 防护」改为「燧岚安全」（窗口标题、托盘提示、关于与更新提示、WebView2 页面、安装程序、卸载项、快捷方式、NOTICE 与文档同步）；开始菜单目录 `SigxorSecure` 内按 `BRAND-05` 只创建「燧岚安全.lnk」一个启动快捷方式，移除英文别名 `Sigxor Secure.lnk`；安装与卸载按 `BRAND-08` 清理旧显示名「燧岚 ARP 防护」与旧英文别名 `Sigxor Secure` 的开始菜单目录、快捷方式、卸载快捷方式与桌面快捷方式

## [0.1.0] - 2026-12-29

### Added
- 从燧岚工具箱（DevEnv）独立出来的 ARP 防护工具，纯 .NET（WinForms）宿主 + 内嵌 WebView2 界面（`net10.0-windows`）桌面应用，显示名「燧岚 ARP 防护」
- ARP 欺骗检测：按网关基线与静态绑定比对 IPv4 ARP 表，识别网关 MAC 变化、绑定 MAC 变化、静态绑定退回动态、网关记录丢失、同一 MAC 多 IP、组播 / 空 MAC 等异常，分为提示 / 警告 / 高危三级
- 静态绑定：把网关或任意受信地址写成静态 ARP 条目；普通权限下经 `SigARP.exe --arp-guard-apply` 提权子进程执行，主程序保持普通权限
- 网关基线：首次监控自动记录，支持「学习网关基线」重新记录；路由器更换后可更新
- 自动修复：检测到可修复威胁时自动重新写回静态绑定（需要管理员权限）
- 局域网 /24 扫描：主动 ARP 探测发现局域网在线设备，界面显示扫描进度
- 事件记录：持久化保存高危 / 警告事件（最多 300 条），支持清空；高危事件触发托盘气泡提醒
- 托盘常驻：关闭主窗口隐藏到托盘，防护继续运行；单击托盘图标或再次启动恢复窗口，托盘菜单可退出
- 界面资源（HTML / CSS / JS）以程序集内嵌资源提供，宿主与页面通过 WebView2 消息桥通信；不使用 WPF
- 首次启动自动从旧 `文档\FNSoftware\DevEnv\ArpGuard\` 导入设置与事件
- 自动更新：启动后静默检查 GitHub Releases 的 `latest.json` 清单，确认后下载 exe、校验 SHA256 并由内嵌更新器替换重启；30 秒看门狗未就绪自动回滚
- NSIS 安装包、GitHub Actions 发布流水线与 xunit 单元测试
