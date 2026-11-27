# Build AttackSharkTray.exe with the C# compiler shipped with .NET Framework 4.8.
# Usage: powershell -ExecutionPolicy Bypass -File .\build.ps1

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc (requires .NET Framework 4.x)"
}

$dist = Join-Path $root 'dist'
if (-not (Test-Path $dist)) {
    New-Item -ItemType Directory -Path $dist | Out-Null
}

$out = Join-Path $dist 'AttackSharkTray.exe'

$cscArgs = @(
    '/nologo'
    '/target:winexe'
    '/platform:anycpu'
    '/optimize+'
    '/debug-'
    '/warn:4'
    '/codepage:65001'
    "/out:$out"
    '/r:System.dll'
    '/r:System.Core.dll'
    '/r:System.Drawing.dll'
    '/r:System.Windows.Forms.dll'
    "/resource:$(Join-Path $root 'assets\fin.png'),AttackSharkTray.fin.png"
    (Join-Path $root 'src\Program.cs')
)

& $csc $cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Build failed (exit code $LASTEXITCODE)"
}

Get-Item $out | Select-Object FullName, Length, LastWriteTime | Format-List
