<p align="center"><img src="assets/Guard.png" width="90" alt="Verge Wi-Fi Guard"></p>
<h1 align="center">Verge Wi-Fi Guard</h1>
<p align="center">让选定的 Windows 应用跟随你的 Wi-Fi 规则。</p>
<p align="center">
<a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases"><img alt="2.0.0 beta 1" src="https://img.shields.io/badge/2.0.0-beta.1-175FC3"></a>
<img alt="Windows x64" src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-1764CD">
<a href="LICENSE"><img alt="MIT" src="https://img.shields.io/badge/license-MIT-098567"></a>
<a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/actions/workflows/windows.yml"><img alt="Build" src="https://github.com/rnverthlu-rgb/VergeWiFiGuard/actions/workflows/windows.yml/badge.svg"></a>
</p>
<p align="center"><a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.1/VergeWiFiGuard-Setup-x64.exe"><strong>下载 Windows x64 安装程序</strong></a>　·　<a href="https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases">全部版本</a>　·　<a href="README_EN.md">English</a></p>

[便携版 ZIP](https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.1/VergeWiFiGuard-Win64.zip)  ·  [校验值](https://github.com/rnverthlu-rgb/VergeWiFiGuard/releases/download/v2.0.0-beta.1/SHA256SUMS.txt)  ·  [查看构建和隔离测试](https://github.com/rnverthlu-rgb/VergeWiFiGuard/actions/runs/50966001908)

> **未签名测试版。** Windows 可能阻止运行，请保持安全机制开启。启用前阅读[中文指南](docs/UserGuide.md)和[安全说明](SECURITY.md)。不适用于必须保证零流量的场合。

![正在运行的中文 WPF 概览，使用虚构数据](docs/screens/overview.png)

## 三步开始

1. 在 Windows 10 / 11 x64 上安装，或解压便携包。需要 .NET Framework 4.8。旧版用户先备份并卸载旧版。安装不会开启防火墙规则。
2. 添加 Wi-Fi 名称，选择主程序 EXE，并按需关联后台核心。可按路径添加 Clash Verge、Verge Rev、Clash for Windows、Mihomo、v2rayN 等，尚未逐个完成兼容性验证。
3. 复核名单，再确认管理员权限和规则范围。普通界面不长期持有管理员权限。请用同一管理员账户完成提权。规则对整台电脑上这些路径生效。

| 模式 | 名单内 | 名单外 | 断开或未知 |
|---|---|---|---|
| 黑名单 | 限制 | 允许 | 限制 |
| 严格白名单 | 允许 | 限制 | 限制 |

名称区分大小写，每张已连接的 Wi-Fi 网卡都要满足条件。默认只限制通信，也可选择请求正常退出或必要时强制结束。支持本地配置备份、活动记录、托盘通知、中文和英文、浅色与深色主题。

![深色 Wi-Fi 规则页面，使用虚构数据](docs/screens/networks.png)

## 常见问题

**如何判断已限制？** 原生 WLAN 事件与周期核对驱动独立的 Windows 防火墙组件。界面报告规则回读结果，未验证实际数据包。切网、已建立连接、休眠和组件故障都可能造成空窗。代理被阻断也可能影响依赖它的其他应用。

**无法读取 Wi-Fi？** 检查 Windows 位置权限和无线连接。仅使用网线会保持限制。软件不会修改系统代理或 DNS。

**如何解除和卸载？** 从托盘停用并退出。异常残留时在确认网络安全后使用“设置 → 紧急停用”。恢复可能使目标立即联网。安装版可从 Windows 设置卸载。便携版管理防火墙同样需要提权。详见[使用与恢复说明](docs/UserGuide.md)及[隐私说明](PRIVACY.md)。

## 本地开发

在装有 .NET Framework 4.8 编译器与 PowerShell 7 的 Windows 上运行 `./Build.ps1 -Test`，然后运行 `./tools/Verify.ps1`。截图来自实际 WPF 控件和离线虚构数据。此项目独立开发，与任何代理软件官方无隶属关系。

[变更记录](CHANGELOG.md) · [参与贡献](CONTRIBUTING.md) · [MIT 许可证](LICENSE)
