# Builds the Domain Source editor window and puts a "Domain Source" shortcut on your desktop.
# Needs the .NET 10 SDK. Run it from anywhere:
#   powershell -ExecutionPolicy Bypass -File tools\install-editor-shortcut.ps1
# Run it again after pulling changes to rebuild the window.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'out\editor'

dotnet publish (Join-Path $root 'src\Domain.Source.App\Domain.Source.App.csproj') -c Release -r win-x64 --self-contained false -o $out
if ($LASTEXITCODE -ne 0) { throw 'The build failed; nothing was changed on the desktop.' }

$exe = Join-Path $out 'DomainSource.exe'
$desktop = [Environment]::GetFolderPath('Desktop')
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut((Join-Path $desktop 'Domain Source.lnk'))
$link.TargetPath = $exe
$link.Arguments = "--root `"$root`""
$link.WorkingDirectory = $root
$link.Description = 'Domain Source editor'
$link.Save()
Write-Host "Made the 'Domain Source' shortcut on your desktop. It opens $root."
