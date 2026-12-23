# Downloads scrcpy if needed, builds AuxShift and starts it.
# Run: powershell -ExecutionPolicy Bypass -File install.ps1
# -BuildOnly builds AuxShift.exe without starting it.
# -Package <file.exe> only makes the single file for the download page, with scrcpy inside.
param([switch]$BuildOnly, [string]$Package)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = $PSScriptRoot
$exe = "$root\AuxShift.exe"
$version = '5.2'
$sha256 = 'f5f70ed1f7fa09577f1b6d79743623bfd52f325c5e4d3c37eec6771d8234e0fa'

if (-not (Test-Path "$root\scrcpy\scrcpy.exe")) {
    "Downloading scrcpy $version..."
    [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
    $tmp = Join-Path $env:TEMP ('auxshift-' + [guid]::NewGuid())
    New-Item -ItemType Directory $tmp | Out-Null
    try {
        Invoke-WebRequest "https://github.com/Genymobile/scrcpy/releases/download/v$version/scrcpy-win64-v$version.zip" -OutFile "$tmp\scrcpy.zip" -UseBasicParsing
        if ((Get-FileHash "$tmp\scrcpy.zip" -Algorithm SHA256).Hash -ne $sha256) { throw 'scrcpy download is damaged or was changed (checksum mismatch).' }
        Expand-Archive "$tmp\scrcpy.zip" "$tmp\files"
        Copy-Item (Get-ChildItem "$tmp\files" -Directory | Select-Object -First 1).FullName "$root\scrcpy" -Recurse
    } finally { Remove-Item $tmp -Recurse -Force }
}

if ($Package) {
    $Package = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Package)
    $tmp = Join-Path $env:TEMP ('auxshift-' + [guid]::NewGuid())
    New-Item -ItemType Directory "$tmp\files\phone", "$tmp\files\licenses" | Out-Null
    try {
        Copy-Item "$root\scrcpy" "$tmp\files" -Recurse
        Remove-Item "$tmp\files\scrcpy\unpacked.txt", "$tmp\files\scrcpy\*.old" -ErrorAction SilentlyContinue
        Copy-Item "$root\phone\auxshift-helper.jar" "$tmp\files\phone"
        Copy-Item "$root\LICENSE", "$root\THIRD-PARTY.md" "$tmp\files\licenses"
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::CreateFromDirectory("$tmp\files", "$tmp\files.zip")
        & "$root\src\build.cmd" $Package "$tmp\files.zip"
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    } finally { Remove-Item $tmp -Recurse -Force }
    "Built $Package"
    exit 0
}

"Building..."
$new = "$root\AuxShift.new.exe"
& "$root\src\build.cmd" $new
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

Get-Process AuxShift -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
Start-Sleep 1
Move-Item $new $exe -Force
if ($BuildOnly) { "Built $exe"; exit 0 }
explorer.exe $exe   # started by Windows itself, so closing this terminal does not close AuxShift
"AuxShift is running. Look for its icon near the clock."
