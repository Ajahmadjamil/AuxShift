# Rebuilds auxshift-helper.jar. Only needed after changing AuxHelper.java.
# Needs the Android SDK (platform 36, build-tools 36.0.0) and a JDK 11 or later (pass its folder with -Jdk).
param([string]$Sdk = "$env:LOCALAPPDATA\Android\Sdk", [string]$Jdk = "$env:ProgramFiles\Android\Android Studio\jbr")
$ErrorActionPreference = 'Stop'
$lib = "$Sdk\platforms\android-36\android.jar"
$out = Join-Path $env:TEMP ('auxhelper-' + [guid]::NewGuid())
New-Item -ItemType Directory $out | Out-Null
try {
    & "$Jdk\bin\javac.exe" -source 8 -target 8 -nowarn -Xlint:-options -cp $lib -d $out "$PSScriptRoot\AuxHelper.java"
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed.' }
    & "$Jdk\bin\java.exe" -cp "$Sdk\build-tools\36.0.0\lib\d8.jar" com.android.tools.r8.D8 --min-api 31 --lib $lib --output "$PSScriptRoot\auxshift-helper.jar" (Get-ChildItem $out -Filter *.class | ForEach-Object FullName)
    if ($LASTEXITCODE -ne 0) { throw 'Conversion failed.' }
} finally { Remove-Item $out -Recurse -Force }
