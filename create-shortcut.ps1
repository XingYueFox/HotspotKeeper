# Optional: create a desktop shortcut for HotspotKeeper.
# 可选：在桌面创建 HotspotKeeper 快捷方式（也可以直接双击 exe 运行）。
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $here "HotspotKeeper.exe"
if (-not (Test-Path $exe)) {
    throw "HotspotKeeper.exe not found. Run build.ps1 first or download the release zip."
}

$desktop = [Environment]::GetFolderPath("Desktop")
$lnkPath = Join-Path $desktop "HotspotKeeper.lnk"

$ws = New-Object -ComObject WScript.Shell
$lnk = $ws.CreateShortcut($lnkPath)
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $here
$lnk.Description = "HotspotKeeper - Keep Windows Mobile Hotspot on"
$lnk.Save()
Write-Host "Desktop shortcut created: $lnkPath"
