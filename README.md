# douyinswitch · 抖音多账号工作台

[项目主页 · Project homepage](https://n4tsume233.github.io/douyinswitch/) · [所有版本 · Releases](https://github.com/N4tsume233/douyinswitch/releases) · [GPL-3.0](LICENSE)

在 Windows 和 Android 上管理抖音账号、整理好友与群聊、准备问候文案，查看今天还有哪些火花需要核实。也可以从分享链接保存作品，或把本地视频交给抖音发布。

douyinswitch is an independent Windows and Android companion for Douyin. Manage account profiles, prepare personalized messages, track daily streaks and hand videos off to Douyin for publishing. Each device keeps its own data.

## 下载与安装 · Downloads

| 平台 | 安装包 | 使用方式 |
| --- | --- | --- |
| Windows | [v0.6.18 ZIP](https://github.com/N4tsume233/douyinswitch/releases/download/v0.6.18/douyinswitch-windows.zip) | 完整解压到新目录，运行 `douyinswitch.exe`。[使用说明](docs/windows-usage.txt) |
| Android 8.0+ | [v0.4.1 APK](https://github.com/N4tsume233/douyinswitch/releases/download/android-v0.4.1/douyinswitch.apk) | 配合官方抖音 App 使用。升级时用同签名 APK 覆盖安装，保留旧配置。[使用说明](android/README.md) |

## 功能与界面

- **多账号管理**　Windows 支持 Edge 网页和官方桌面客户端，使用 Windows DPAPI 在本机保护登录存档。安卓版从抖音 App 内已登录的账号中切换。
- **续火花**　导入可识别的会话，按今日状态筛选，给不同好友设置专属文案。发送前可检查会话并确认名单，当天待核实和已核实的会话会跳过。
- **模板与提醒**　每个账号拥有独立模板，支持随机选取和近 14 天核实记录。每日提醒可关闭，不会自动发送消息。
- **作品管理**　支持单条作品保存和视频发布辅助。安卓端仅使用抖音开放的保存入口，最终发布由用户在抖音确认。

<img src="docs/images/windows.png" width="72%" alt="Windows 续火花页面"> <img src="docs/images/android.png" width="23%" alt="Android 续火花页面">

截图使用模拟数据。Windows 已通过本地模拟窗口测试，Android 已在 MuMu Android 15 验证安装与模拟数据逻辑。真实账号、会话和火花天数的识别取决于抖音界面，发送结果请在抖音内核实。安卓端按需开启无障碍服务，双端数据不会自动互相同步。

## 本地构建 · Build locally

Windows 版使用系统自带的 .NET Framework C# 编译器。在仓库根目录使用 PowerShell 运行以下命令。

```powershell
./windows/build.ps1
./windows/checks/run.ps1
```

构建脚本会在存在 `.tools/yt-dlp.exe` 时将它复制到输出目录。下载组件的版本与许可见 [Windows 说明](docs/windows-usage.txt)。

Android 版使用 JDK 18、Android API 35 和 Build Tools 35。将包含 android.jar 的平台目录和构建工具目录分别放到 `.tools/android/android-35` 和 `.tools/android/android-15`，设置 JAVA_HOME 后运行 `./android/build.ps1`。独立模拟数据测试包见 [Android 构建说明](android/README.md)。

## 声明 · Notice

本项目独立开发，与抖音及字节跳动无隶属关系。请仅操作本人有权使用的账号和作品，并遵守平台规则。项目源码按 GPL-3.0 授权，第三方组件遵循各自的许可。

This project is not affiliated with Douyin or ByteDance. Use only accounts and content you are authorized to manage. Android automation requires the accessibility service. Review recipients before sending and verify results in Douyin.
