# douyinswitch Windows EXE

把已验证的 Windows 切号原型打包为 WinForms EXE。面板提供官方桌面客户端和 Edge 网页版两个入口，分别打开 A、B 配置。桌面复用当前项目里的测试配置，其他启动位置使用 LocalAppData。网页登录配置与桌面端分开。

1. `windows/build.ps1` 使用 Windows 自带的 .NET Framework 编译器构建并输出 `windows/dist/douyinswitch.exe`。
2. `windows/src/Program.cs` 负责 WinForms、进程匹配和打开窗口。使用客户端路径和完整 `--user-data-dir` 参数匹配现有进程，查看前台句柄判断切换结果。
3. 在本机实际运行 EXE，核对官方客户端 A、B、A 各次窗口/PID，并做同样的网页验证。登录态续存仍由用户在官方窗口扫码后验收。
