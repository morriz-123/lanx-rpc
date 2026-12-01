param([string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path "$fw\csc.exe")) { $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path $csc)) { throw ".NET Framework 4 compiler not found at $csc" }

$out = if ($OutDir) { $OutDir } else { Join-Path $root 'dist' }
New-Item -ItemType Directory -Force $out | Out-Null
$exe = Join-Path $out 'Lanx RPC.exe'

$res = @()
foreach ($f in Get-ChildItem (Join-Path $root 'assets\fonts') -Filter *.ttf) { $res += "/resource:$($f.FullName),$($f.Name)" }
foreach ($n in 'lanx.ico', 'lanx-idle.ico', 'lanx-app.ico') { $res += "/resource:$(Join-Path $root "assets\$n"),$n" }
foreach ($n in 'TERMS.md', 'PRIVACY.md') { $res += "/resource:$(Join-Path $root $n),$n" }

$args = @(
    '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu', '/utf8output',
    "/win32icon:$(Join-Path $root 'assets\lanx-app.ico')",
    "/out:$exe",
    '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll', "/reference:$fw\System.Web.Extensions.dll"
) + $res + (Get-ChildItem (Join-Path $root 'src') -Filter *.cs -Recurse | ForEach-Object { $_.FullName })

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path (Join-Path $out "SHA256.txt") -Value "$hash  Lanx RPC.exe" -Encoding ASCII
Write-Host "Built $exe ($([int]((Get-Item $exe).Length / 1KB)) KB)"
Write-Host "SHA-256: $hash"
