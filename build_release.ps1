$ErrorActionPreference = "Stop"
$dotnet = "C:\Users\agame\Documents\Codex\2026-12-09\new-chat\work\verified-dotnet\dotnet.exe"
$root = "C:\projects\win-ui"
$portableDir = Join-Path $root "bin\portable"
$installerOut = Join-Path $root "bin\installer"
$payloadZip = Join-Path $installerOut "payload.zip"
$portableZip = Join-Path $installerOut "Nasseq-Portable-win-x64.zip"

Stop-Process -Name WinUI,Nasseq,NasseqSetup -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

Write-Output "[1/4] Publishing self-contained Nasseq portable build..."
if (Test-Path $portableDir) { Remove-Item $portableDir -Recurse -Force }
& $dotnet publish (Join-Path $root "WinUI.csproj") -c Release -p:Platform=x64 -o $portableDir
if ($LASTEXITCODE -ne 0) { throw "WinUI publish failed" }

Write-Output "[2/4] Packaging portable & installer payload zips..."
New-Item -ItemType Directory -Path $installerOut -Force | Out-Null
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($portableDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Copy-Item $payloadZip $portableZip -Force

Write-Output "[3/4] Publishing single-file NasseqSetup.exe installer..."
& $dotnet publish (Join-Path $root "Installer\NasseqSetup.csproj") -c Release -p:Platform=x64 -o $installerOut
if ($LASTEXITCODE -ne 0) { throw "NasseqSetup publish failed" }

# Clean intermediate payload.zip (now embedded inside NasseqSetup.exe!)
Remove-Item $payloadZip -Force -ErrorAction SilentlyContinue

Write-Output "[4/4] Done!"
Get-ChildItem $installerOut | Select-Object Name, Length
