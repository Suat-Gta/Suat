# Builds Suat into dist\Suat. -Dev adds the test hooks (into dist-dev). -Engine copies the engine's files from that Vodka folder.
# -EngineExe then replaces the program itself with Suat's own build (see README.md).
param([switch]$Dev, [string]$Engine, [string]$EngineExe, [string]$WebView)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot; $out = Join-Path $root $(if ($Dev) { 'dist-dev' } else { 'dist\Suat' })
New-Item -ItemType Directory -Force $out, "$root\lib" | Out-Null
if ($WebView) { Copy-Item "$WebView\lib\net462\Microsoft.Web.WebView2.Core.dll", "$WebView\lib\net462\Microsoft.Web.WebView2.WinForms.dll", "$WebView\runtimes\win-x64\native\WebView2Loader.dll" "$root\lib" -Force }
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName | Select-Object -Last 1
$refs = 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions', 'System.Management' | ForEach-Object { "/r:$fw\$_.dll" }
$opts = '/nologo', '/noconfig', '/nostdlib', '/target:winexe', '/platform:x64', '/optimize', '/langversion:12', '/codepage:65001', "/out:$out\Suat.exe", "/win32icon:$root\src\Suat.ico", "/win32manifest:$root\src\app.manifest"
if ($Dev) { $opts += '/define:DEV' }
& dotnet exec $csc.FullName $opts $refs "/r:$root\lib\Microsoft.Web.WebView2.Core.dll" "/r:$root\lib\Microsoft.Web.WebView2.WinForms.dll" (Get-ChildItem "$root\src\*.cs").FullName
if ($LASTEXITCODE) { throw 'Suat did not build.' }
Copy-Item "$root\lib\*.dll" $out -Force
foreach ($d in 'ui', 'licenses') { if (Test-Path "$out\$d") { Remove-Item "$out\$d" -Recurse -Force }; Copy-Item "$root\$d" "$out\$d" -Recurse }
if ($Engine) {
    New-Item -ItemType Directory -Force "$out\engine" | Out-Null
    foreach ($d in 'D3D12', 'dlss', 'dlss-int8', 'dlss-nr-compat', 'fsr', 'licenses', 'mfg', 'shader-replace', 'streamline', 'xess') { Copy-Item "$Engine\$d" "$out\engine\$d" -Recurse -Force }
    foreach ($f in 'vodka.exe', 'SDL3.dll', 'LICENSE', 'README.md', 'CHANGELOG.md', 'sdl3-license.txt') { Copy-Item "$Engine\$f" "$out\engine" -Force }
}
if ($EngineExe) { Copy-Item $EngineExe "$out\engine\vodka.exe" -Force }
"Built $out"
