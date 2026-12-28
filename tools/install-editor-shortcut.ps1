# Builds the Domain Source editor window and puts a "Domain Source" shortcut on your desktop.
# Needs the .NET 10 SDK. Run it from anywhere:
#   powershell -ExecutionPolicy Bypass -File tools\install-editor-shortcut.ps1
# The shortcut opens the book beside this repository (..\domain-core-codex); give another with
#   -Book "F:\path\to\book"
# Run it again after pulling changes to rebuild the window.
# The editor runs it too, for Rebuild and restart after File > Pull and push brings in a new editor:
#   -Restart -WaitFor <the editor's process ID> -Open <the project it had open>
# waits for the editor to close, builds it, and opens it again on that project, leaving the
# shortcut as it is.
param([string]$Book, [switch]$Restart, [int]$WaitFor = 0, [string]$Open)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'out\editor'
$exe = Join-Path $out 'DomainSource.exe'
if ($Restart) {
    if ($WaitFor -gt 0) {
        Write-Host 'Waiting for the Domain Source editor to close...'
        $old = Get-Process -Id $WaitFor -ErrorAction SilentlyContinue
        if ($old -and -not $old.WaitForExit(30000)) { Stop-Process -Id $WaitFor -Force }
    }
    if ($Open) { $Book = $Open }
}
if (-not $Book) { $Book = Join-Path (Split-Path -Parent $root) 'domain-core-codex' }
if (-not (Test-Path (Join-Path $Book 'text\publication.yaml'))) {
    throw "There's no book at $Book (it would hold text\publication.yaml). Clone domain-core-codex beside content-architect, or give its folder with -Book."
}
$Book = (Resolve-Path $Book).Path

# A running editor holds its files, and the build can't replace them. Offer to close it first.
$running = @(Get-Process -Name 'DomainSource' -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    Write-Host 'The Domain Source editor is still open, and the build needs to replace its files.'
    $answer = Read-Host 'Close it now and carry on? Anything you were typing in a paragraph that you haven''t clicked out of is lost. (Y/n)'
    if ($answer -and $answer -notmatch '^[Yy]') { Write-Host 'Nothing was changed. Close the editor and run this again.'; exit 1 }
    foreach ($p in $running) { [void]$p.CloseMainWindow() }
    foreach ($p in $running) { if (-not $p.WaitForExit(5000)) { Stop-Process -Id $p.Id -Force } }
}

dotnet publish (Join-Path $root 'src\Domain.Source.App\Domain.Source.App.csproj') -c Release -r win-x64 --self-contained false -o $out
if ($LASTEXITCODE -ne 0) {
    if ($Restart) {
        # The build stops before it copies anything, so the editor as it was still opens.
        Write-Host ''
        Write-Host 'The build failed (the messages above say why), so the editor opens again as it was.'
        if (Test-Path $exe) { Start-Process -FilePath $exe -ArgumentList "--root `"$Book`"" -WorkingDirectory $Book }
        Read-Host 'Press Enter to close this window'
        exit 1
    }
    throw 'The build failed, so nothing was changed on the desktop. If it says a file is in use, is the editor (or a copy of it started another way) still open? Close it and run this again.'
}

if ($Restart) {
    Start-Process -FilePath $exe -ArgumentList "--root `"$Book`"" -WorkingDirectory $Book
    exit 0
}

$desktop = [Environment]::GetFolderPath('Desktop')
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut((Join-Path $desktop 'Domain Source.lnk'))
$link.TargetPath = $exe
$link.Arguments = "--root `"$Book`""
$link.WorkingDirectory = $Book
$link.Description = 'Domain Source editor'
$link.Save()
Write-Host "Made the 'Domain Source' shortcut on your desktop. It opens $Book."
