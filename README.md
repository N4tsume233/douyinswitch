# douyinswitch · 抖音多账号工作台

在 Windows 和 Android 上切换抖音账号，为不同好友准备问候，查看今天还有哪些火花需要核实。也可以从分享链接保存作品，或把本地视频交给抖音发布。

[项目主页](https://n4tsume233.github.io/douyinswitch/) · [历史版本](https://github.com/N4tsume233/douyinswitch/releases) · [反馈问题](https://github.com/N4tsume233/douyinswitch/issues) · [English](#english)

## 下载与安装

| 平台 | 下载 | 首次使用 |
| --- | --- | --- |
| Windows | [v0.6.18 完整 ZIP](https://github.com/N4tsume233/douyinswitch/releases/download/v0.6.18/douyinswitch-windows.zip) | 将整个 ZIP 解压到新目录，双击 `douyinswitch.exe`。支持 Edge 和官方抖音桌面客户端。 |
| Android 8.0 及以上 | [v0.4.1 测试 APK](https://github.com/N4tsume233/douyinswitch/releases/download/android-v0.4.1/douyinswitch.apk) | 先在官方抖音 App 登录。安装工具后，需要切号、同步、预检、发送或保存作品时再开启无障碍服务。 |

两个版本分别安装，账号、好友文案和每日记录保存在各自设备上。如果今天已在电脑上发过消息，换到手机后请先在抖音核对，再手动标记，避免重复发送。

<img src="docs/images/windows.png" width="72%" alt="Windows 版续火花与好友列表"> <img src="docs/images/android.png" width="23%" alt="Android 版续火花与今日状态">

以上截图使用模拟数据。两个版本均处于测试阶段。实际能读取的资料和会话取决于抖音页面及客户端版本。

## Windows 添加与切换账号

1. 打开「账号管理」→「添加账号」，填写容易区分的名称，选择「抖音网页」或「官方桌面客户端」。
2. 在工具打开的窗口扫码，进入自己的个人主页，确保能看到抖音号。保持账号管理页打开，自动识别后核对号码并确认绑定。超时可以点「核对抖音号」。
3. 继续添加其他账号。之后在底部「切换账号」下拉框选择目标账号，工具会核对当前窗口的抖音号。号码不一致时，先检查登录的是哪个账号。
4. 退出前先关闭工具打开的抖音和创作者中心窗口，再退出 douyinswitch，让工具完成本机登录存档。

「已绑定」表示之前核对过身份，不代表当前仍然在线。登录失效时用「重新扫码」，新窗口需要与原绑定号码一致。「忘记登录」会删除对应的本机登录存档和工作配置，同时保留绑定号码、备注及好友文案。

## Android 添加与切换账号

1. 在官方抖音 App 内登录要用的账号，回到抖音主界面。
2. 在工具「账号」页点击「识别抖音本人主页」，返回工具确认资料。读不到昵称时可以手动添加，名称要与抖音切号列表一致，抖音号填本人主页显示的完整号码。
3. 点「选用」可查看该配置的好友和模板。要实际切换抖音账号，请点「切换」，并在抖音检查最终身份。

安卓版不再限制两个配置，实际能切换的账号取决于抖音 App 已登录的账号。使用相同签名的 APK 覆盖安装可迁移旧版 A/B 配置。请勿先卸载。移除本机配置会删除对应好友、模板和核实记录，不会退出抖音 App。

## 第一次续火花

建议先用一个好友完成预检，熟悉确认流程后再多选。

1. **选账号。** 在「续火花」确认发送账号。如果同名好友较多，先在抖音里设置不同的备注。
2. **导入好友或群聊。** Windows 先打开目标账号的私信，点「同步好友」。在抖音滚动列表后再点「读取当前屏」，可以累积多屏结果。Android 核对账号后会进入消息列表，约有 8 秒可手动滚动，然后返回工具查看候选项。
3. **核对标题。** 同屏重名会跳过，跨屏同名按同一会话合并。只勾选确认无误的条目。导入会保留原有专属文案，不会发送消息。没有识别到的会话可按完整标题手动添加。
4. **准备文案。** 先填统一文案，再给需要单独问候的好友填写专属文案。专属文案优先，留空时使用统一文案。Windows 需要点「保存文案」保留改动。
5. **检查会话。** 勾选好友后点「检查会话」。预检不会发送，也不计入完成。遇到已有草稿时先回抖音处理。
6. **确认发送。** 点「一键续火花」，逐项核对账号、完整名单和文案。筛选列表不会清除之前的勾选。需要中止时，Windows 点「停止」，Android 返回工具点「停止当前任务」。
7. **核实结果。** 到抖音查看实际消息和火花状态，再在工具里标记今日已核实。停止任务不能撤回已经触发的发送。

### 如何看今日状态

| 状态 | 含义 | 建议操作 |
| --- | --- | --- |
| 待处理 | 当前设备今天还没有完成记录，或上次操作未完成 | 先查看会话，再决定是否发送 |
| 待核实 | 工具已触发发送，或无法确认结果 | 当天会跳过该会话，请到抖音核对 |
| 已核实 | 你已手动确认今天的火花状态 | 当天会跳过该会话 |

## 火花管理、模板和每日提醒

- **火花管理**　Windows 点「火花管理」，Android 点好友旁的「管理」。可置顶会话、关闭单个好友的提醒、修正火花天数，并查看近 14 天的手动核实记录。天数取自上次读取或填写的抖音数据，不按发送次数推算。
- **文案模板**　每个账号有独立模板库，可新建、编辑、删除或随机选取。Windows 左侧预览模板，右侧编辑正文。Android 点击模板内容即可填入。套用模板不会直接发送。
- **每日提醒**　在设置里开启，默认时间为 20:00。工具会汇总未静音的待处理和待核实会话，每天至多提醒一次。Windows 需保持运行或最小化，Android 需允许系统通知，省电模式可能延迟提醒。

## 保存和发布作品

| 操作 | Windows | Android |
| --- | --- | --- |
| 保存作品 | 在「作品下载」粘贴单条链接或分享文案，选择保存目录。可在设置里关闭每次询问。 | 在「作品」页粘贴链接，或从抖音分享文本到工具。通过抖音开放的保存入口存入相册。 |
| 发布视频 | 在「作品发布」选择视频和账号，点「打开上传页」，把浮窗按钮拖到上传区，也可复制视频路径。 | 选择手机里的视频，准备文案后点「交给抖音」。若抖音不接收外部视频或文案，可复制文案后手动选择视频。 |

Windows 的创作者中心使用 Edge 打开，桌面客户端账号可能需要另行扫码。两个平台都需要在抖音确认发布账号、封面、可见范围和最终发布。

## 本机数据、权限与升级

- **Windows**　登录存档使用 Windows DPAPI 保护，只能由本机同一 Windows 用户恢复。抖音窗口运行时会使用工作配置。昵称、头像缓存、好友文案等本机设置与登录存档分开保存。不要公开配置目录、Cookie 文件或未脱敏的操作记录。
- **Android**　登录由抖音 App 管理，工具不保存抖音登录令牌。无障碍服务用于读取可见控件和执行你发起的任务。不再使用时可从系统设置关闭。
- **版本更新**　设置里可手动检查 GitHub 正式版或切换启动检查。确认下载后工具会校验 SHA-256。Windows 退出旧版后解压到新目录，Android 选择保存位置后手动安装。两个平台分别发布，请按上方平台链接选择附件。

## 常见问题

| 遇到的情况 | 先检查这里 |
| --- | --- |
| 读不到抖音号 | 打开本人主页，确认号码和编辑资料入口可见。在 Windows 上保持对应窗口可见，再手动核对。 |
| 同步列表不全 | 确认打开的是当前账号的私信列表。部分控件不会向辅助功能提供标题，可以手动添加。 |
| 勾选了四个好友，确认页只有两个 | 查看另两个是否已触发、待核实或已核实，当天不会重复处理。 |
| Windows 下载提示 403 | 确认作品可访问。若抖音要求登录，可选择从本人会话导出的本地 Netscape Cookie 文件，切勿上传到反馈区。 |
| Windows 提示无法保存登录存档 | 关闭该工具打开的抖音和创作者中心窗口，等待保存完成后再退出。 |
| 安卓操作没有继续 | 查看「操作记录」，检查无障碍服务、当前账号和页面位置。出现验证提示时，先在官方 App 内处理。 |

## 开发与验证

Windows 使用 .NET Framework 自带的 C# 编译器。在仓库根目录用 PowerShell 运行以下命令。

```powershell
./windows/build.ps1
./windows/checks/run.ps1
```

如已提供 `.tools/yt-dlp.exe`，构建脚本会将其复制到输出目录。组件版本和第三方许可见 [Windows 使用说明](docs/windows-usage.txt)。

Android 使用 JDK 18、Android API 35 和 Build Tools 35。将包含 `android.jar` 的平台目录和构建工具目录分别放到 `.tools/android/android-35` 和 `.tools/android/android-15`。设置 `JAVA_HOME` 后运行以下命令。

```powershell
./android/build.ps1
./android/checks/preview.ps1
```

第二条命令生成独立的模拟数据测试包。请勿作为正式包分发。签名和测试细节见 [Android 使用说明](android/README.md)。

Windows 已通过本地模拟窗口测试。Android 已在 MuMu Android 15 验证安装、界面和模拟数据逻辑。真实账号自动化、实际发送和 Android 真机兼容性仍需验证。

## English

douyinswitch is an independent Windows and Android companion for Douyin. Switch account profiles, prepare personalized messages, review daily streaks and hand videos off to Douyin for publishing. Each device keeps its own data.

Extract the Windows ZIP and run `douyinswitch.exe`, or install the APK on Android 8.0 or later. Android uses the official Douyin app and requires accessibility access for automation. Review the full recipient list before sending and verify results in Douyin.

## 许可与声明

项目源码按 [GPL-3.0](LICENSE) 授权，第三方组件遵循各自许可。项目独立开发，与抖音及字节跳动无隶属关系。请仅操作本人有权使用的账号和作品，并遵守平台规则。
