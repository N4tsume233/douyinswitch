param([string]$SdkRoot = (Join-Path $PSScriptRoot '..\.tools\android'), [string]$JavaHome = $env:JAVA_HOME)
$ErrorActionPreference = 'Stop'
$SdkRoot = (Resolve-Path -LiteralPath $SdkRoot).Path
$platform = Join-Path $SdkRoot 'android-35\android.jar'
$tools = Join-Path $SdkRoot 'android-15'
$build = Join-Path $PSScriptRoot 'build'
$dist = Join-Path $PSScriptRoot 'dist'
$classes = Join-Path $build 'classes'
$dex = Join-Path $build 'dex'
$javac = if ($JavaHome) { Join-Path $JavaHome 'bin\javac.exe' } else { 'javac.exe' }
$java = if ($JavaHome) { Join-Path $JavaHome 'bin\java.exe' } else { 'java.exe' }
$keytool = if ($JavaHome) { Join-Path $JavaHome 'bin\keytool.exe' } else { 'keytool.exe' }
New-Item -ItemType Directory -Force -Path $build,$classes,$dex,$dist | Out-Null
function Run($Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Android build step failed: $Command" }
}
$compiled = Join-Path $build 'resources.zip'
$unsigned = Join-Path $build 'unsigned.apk'
$aligned = Join-Path $build 'aligned.apk'
$apk = Join-Path $dist 'douyinswitch.apk'
Run "$tools\aapt2.exe" @('compile','--dir',(Join-Path $PSScriptRoot 'res'),'-o',$compiled)
Run "$tools\aapt2.exe" @('link','-o',$unsigned,'-I',$platform,'--manifest',(Join-Path $PSScriptRoot 'AndroidManifest.xml'),$compiled)
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Recurse -Filter '*.java')
Run $javac (@('-encoding','UTF-8','--release','8','-classpath',$platform,'-d',$classes) + $sources.FullName)
$classFiles = @(Get-ChildItem -LiteralPath $classes -Recurse -Filter '*.class')
Run $java (@('-cp',(Join-Path $tools 'lib\d8.jar'),'com.android.tools.r8.D8','--min-api','26','--lib',$platform,'--output',$dex) + $classFiles.FullName)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::Open($unsigned,[IO.Compression.ZipArchiveMode]::Update)
try { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $dex 'classes.dex'),'classes.dex') }
finally { $zip.Dispose() }
Run "$tools\zipalign.exe" @('-f','4',$unsigned,$aligned)
$keyDirectory = Join-Path $env:LOCALAPPDATA 'douyinswitch\android-build'
New-Item -ItemType Directory -Force -Path $keyDirectory | Out-Null
$key = Join-Path $keyDirectory 'test-signing.jks'
if (!(Test-Path -LiteralPath $key)) {
    Run $keytool @('-genkeypair','-storetype','PKCS12','-keystore',$key,'-storepass','android','-keypass','android','-alias','douyinswitch-test','-keyalg','RSA','-keysize','2048','-validity','10000','-dname','CN=douyinswitch test')
}
$signer = Join-Path $tools 'lib\apksigner.jar'
Run $java @('-jar',$signer,'sign','--ks',$key,'--ks-key-alias','douyinswitch-test','--ks-pass','pass:android','--key-pass','pass:android','--out',$apk,$aligned)
Run $java @('-jar',$signer,'verify','--verbose',$apk)
Get-Item -LiteralPath $apk
