# Local data / 本地数据

The app stores Wi-Fi names, program paths, file hashes and preferences under the current user's LocalAppData in VergeWiFiGuard/Profile. A previous copy may be kept next to settings.json. Startup errors are logged by exception type and code without paths or raw messages. The local event file keeps up to 500 entries, trimmed by age when writing. Network names and process lists are not sent to a server. Windows firewall rules and an ownership ledger in HKLM store paths and a session state. Optional sign-in launch and per-user installation use HKCU.

No analytics, background update service or remote account. Opening project links uses your browser. An exported backup contains personal information. Do not upload it to an issue.

应用仅在本地存储 Wi-Fi 名称、程序路径、文件哈希和偏好。配置及上一份备份位于当前用户 LocalAppData 的 VergeWiFiGuard/Profile。启动错误只记录异常类型与错误码。事件文件写入时按时间清理，最多 500 条。防火墙及机器注册表记录应用路径和规则归属，当前账户注册表保存可选启动项和安装信息。不读取订阅、凭据或浏览记录。主动打开链接时浏览器会访问 GitHub。请勿在反馈中上传配置或未经处理的日志。
