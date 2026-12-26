# Builds Suat's engine from engine-src with the flags of the official VODKA releases.
# -Cpu builds for one processor family (znver4: Ryzen 7000), for testing; the setup uses the default.
# -Instrumented makes a build that records a speed profile; -Profile uses a merged one.
param([switch]$Instrumented, [string]$Profile, [string]$Cpu = 'x86-64-v3')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot; $src = Join-Path $root 'engine-src'
# No folder or user names of this PC in the program.
$flags = @('-C', "target-cpu=$Cpu", "--remap-path-prefix=$src=suat", "--remap-path-prefix=$(if ($env:CARGO_HOME) { $env:CARGO_HOME } else { "$env:USERPROFILE\.cargo" })=cargo", '-C', 'link-arg=/PDBALTPATH:%_PDB%')
if ($Instrumented) { $flags += @('-C', "profile-generate=$root\profile") }
if ($Profile) { $flags += @('-C', "profile-use=$Profile") }
$env:RUSTFLAGS = $null; $env:CARGO_ENCODED_RUSTFLAGS = $flags -join [char]31
$env:CARGO_TARGET_DIR = Join-Path $root $(if ($Instrumented) { 'engine-build-profile' } elseif ($Cpu -ne 'x86-64-v3') { "engine-build-$Cpu" } else { 'engine-build' })
$env:VODKA_BUILD_ID = 'b97d1a94dc5a-' + (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss')
$extra = @(); if ($Instrumented) { $extra = '--features', 'pgo-flush' }
Push-Location $src
# Cargo reports progress on stderr, which Windows PowerShell would otherwise treat as a failure.
$ErrorActionPreference = 'Continue'
try { & cargo +1.98.1 build --release --locked -p larp --target x86_64-pc-windows-msvc @extra; if ($LASTEXITCODE) { throw 'The engine did not build.' } } finally { Pop-Location }
Get-Item "$env:CARGO_TARGET_DIR\x86_64-pc-windows-msvc\release\vodka.exe" | Select-Object Length, LastWriteTime, FullName | Format-List
