# Packs dist\Suat into Suat-Setup.exe. Run build.ps1 with -Engine first.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot; $fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $tmp = "$root\obj"; New-Item -ItemType Directory -Force $tmp | Out-Null
$csc = Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName | Select-Object -Last 1
$refs = 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.IO.Compression' | ForEach-Object { "/r:$fw\$_.dll" }
& dotnet exec $csc.FullName /nologo /noconfig /nostdlib /target:winexe /platform:x64 /optimize /langversion:12 "/out:$tmp\stub.exe" "/win32icon:$root\src\Suat.ico" "/win32manifest:$root\src\app.manifest" $refs "$root\installer\Setup.cs"
if ($LASTEXITCODE) { throw 'The setup program did not build.' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if (Test-Path "$tmp\app.zip") { Remove-Item "$tmp\app.zip" }
[IO.Compression.ZipFile]::CreateFromDirectory("$root\dist\Suat", "$tmp\app.zip", 'Fastest', $false)
$o = [IO.File]::Create("$root\Suat-Setup.exe")
foreach ($p in "$tmp\stub.exe", "$tmp\app.zip") { $i = [IO.File]::OpenRead($p); $i.CopyTo($o, 1MB); $i.Dispose() }
$o.Write([BitConverter]::GetBytes([int64](Get-Item "$tmp\app.zip").Length), 0, 8); $o.Write([Text.Encoding]::ASCII.GetBytes('SUATZIP1'), 0, 8); $o.Dispose()
Remove-Item $tmp -Recurse
Get-Item "$root\Suat-Setup.exe" | Select-Object Length, FullName | Format-List
