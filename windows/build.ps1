$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '找不到 Windows .NET Framework 编译器。' }
$out = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$exe = Join-Path $out 'douyinswitch.exe'
& $compiler /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu "/out:$exe" `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Management.dll /reference:System.Web.Extensions.dll `
    "/reference:$framework\WPF\UIAutomationClient.dll" "/reference:$framework\WPF\UIAutomationTypes.dll" "/reference:$framework\WPF\WindowsBase.dll" `
    (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Select-Object -ExpandProperty FullName)
if ($LASTEXITCODE -ne 0) { throw 'douyinswitch 编译失败。' }
$downloader = Join-Path $PSScriptRoot '..\.tools\yt-dlp.exe'
if (Test-Path -LiteralPath $downloader) { Copy-Item -LiteralPath $downloader -Destination $out -Force }
Get-Item -LiteralPath $exe
