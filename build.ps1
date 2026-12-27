# Build HotspotKeeper with the built-in .NET Framework C# compiler (no SDK required).
# 使用 Windows 自带的 .NET Framework C# 编译器一键编译，无需安装任何 SDK。
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "csc.exe not found. Please run on Windows 10/11 with .NET Framework 4.x enabled."
}

$manifest = Join-Path $here "HotspotKeeper.exe.manifest"

& $csc /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ `
    "/out:$here\HotspotKeeper.exe" `
    "/win32manifest:$manifest" `
    "$here\HotspotKeeper.cs" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll

if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }

# Create a default config.ini only if it does not exist (never overwrite user settings).
$ini = Join-Path $here "config.ini"
if (-not (Test-Path $ini)) {
    $lines = @(
        "# Check interval in seconds (10-3600). Restart the app after editing. / 自动检查间隔（秒，10~3600），保存后重启程序生效"
        "interval=60"
        "# Uncomment to override UI language: zh-CN / zh-TW / ru / en / ja (defaults to system language) / 取消注释可指定界面语言，默认跟随系统"
        "# lang=zh-CN"
    )
    [System.IO.File]::WriteAllLines($ini, $lines, (New-Object System.Text.UTF8Encoding $true))
}

Write-Host "Build succeeded: $here\HotspotKeeper.exe"
