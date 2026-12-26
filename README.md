# douyinswitch
Windows v0.6.16 · 工作台、账号资料识别、私信会话导入、设置中心、版本检查与校验下载。

运行 windows/checks/run.ps1 可使用本地模拟窗口测试。

## Windows

使用 Windows 自带的 .NET Framework C# 编译器。运行 `powershell -ExecutionPolicy Bypass -File windows/build.ps1` 后，程序生成在 `windows/dist/douyinswitch.exe`。如果已有 `.tools/yt-dlp.exe`，构建脚本会将它复制到发行目录供作品下载功能使用。

[Windows 使用说明](docs/windows-usage.txt) · [Windows v0.6.16](https://github.com/N4tsume233/douyinswitch/releases/tag/v0.6.16)

## Android

Android 版源码和构建说明见 [android/README.md](android/README.md)。
