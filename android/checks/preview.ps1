param([string]$JavaHome=$env:JAVA_HOME)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$base=('build/preview-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $base | Out-Null
Copy-Item build.ps1 -Destination $base
Copy-Item src,res -Destination $base -Recurse -Force
(Get-Content AndroidManifest.xml -Raw).Replace('package="com.douyinswitch.app"','package="com.douyinswitch.app.preview"').Replace('android:name=".','android:name="com.douyinswitch.app.') | Set-Content "$base/AndroidManifest.xml"
$j="$base/src/com/douyinswitch/app"
Copy-Item checks/Fixture.java "$j/Fixture.java"
(Get-Content "$j/MainActivity.java" -Raw).Replace('super.onCreate(state);','super.onCreate(state);Fixture.run(this);') | Set-Content "$j/MainActivity.java"
& ./$base/build.ps1 -SdkRoot ../.tools/android -JavaHome $JavaHome
(Resolve-Path "$base/dist/douyinswitch.apk").Path
