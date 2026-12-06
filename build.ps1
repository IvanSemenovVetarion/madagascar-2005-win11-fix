# Build MadagascarFix.exe with the DSOAL payload embedded as .NET resources.
# Needs only the C# compiler that ships with .NET Framework 4.x (no Visual Studio / NuGet).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }

$payload = Join-Path $root 'payload'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$out = Join-Path $dist 'MadagascarFix.exe'

& $csc /nologo /platform:x86 /optimize+ /out:$out `
    "/resource:$payload\dsound.dll,DSOUND_DLL" `
    "/resource:$payload\dsoal-aldrv.dll,DSOAL_ALDRV_DLL" `
    "/resource:$payload\alsoft.ini,ALSOFT_INI" `
    (Join-Path $root 'src\MadagascarFix.cs')

if ($LASTEXITCODE -ne 0) { throw "compilation failed with exit code $LASTEXITCODE" }
Write-Host ("OK: {0} ({1} bytes)" -f $out, (Get-Item $out).Length)
