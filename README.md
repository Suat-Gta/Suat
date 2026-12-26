# Suat

An engine and launcher for playing your own Xbox Series copy of GTA VI on Windows, with its own in-game menu, performance counter and save editor.

**Suat is based on [VODKA](https://git.gtahub.st/skuza/vodka) by skuza**, which is a fork of larp by eryk. The engine is VODKA 0.9.1 with a redesigned F9 counter, F10 menu and notices. Suat is a separate project: please don't report its problems to VODKA. It contains no game files and is not made or approved by the game's developer or publisher.

![The launcher](preview/new-launcher.jpg)

![The settings and the FPS sign in the game](preview/new-ingame.png)

## What it has

- Every engine setting in one searchable place, with profiles
- A save editor for money, stats, items, cars, missions and collectibles, with a backup before every change
- Balanced and Fastest setups in one click, which keep your own settings and put them back
- Key bindings, mod switches and health checks
- A look made of road signs: lanes for how the game runs, a route for your story, and a traffic light to start
- F9 for a speed sign with your FPS, and F10 for settings beside the picture while you play

## Download

Get `Suat-2.0.0-public.zip` from [Releases](https://github.com/Suat-Gta/Suat/releases). You need Windows 11, a graphics card with hardware ray tracing, your own copy of the game and an installed VODKA 0.9.1.

1. Unpack it to a drive with at least 20 GB free, not into Program Files, and open `Suat.exe`. Windows may warn you, because Suat is not signed.
2. Press **Choose VODKA folder**. Suat checks those files and copies about 1 GB. VODKA is not changed.
3. Press **Choose game folder**, then **Play**. The first start takes longer, because the shaders are prepared.

The download leaves out the files of NVIDIA, AMD, Intel and DirectX, which is why it needs VODKA. The save editor and the chapter jumps are not in it either, because they carry data taken from the game. So far it has only been tested on one PC, with an RTX 5070 Ti.

## Building

You need Windows 11, the .NET 8 SDK, Rust 1.98.1 and Microsoft's C++ Build Tools.

1. Get the engine source, tag `v0.9.1` of [vodka-continued](https://git.gtahub.st/ClemEsBot1/vodka-continued), into `engine-src` and apply `licenses/engine-changes.patch`.
2. Run `build-engine.ps1`. The engine appears in `engine-build\x86_64-pc-windows-msvc\release\vodka.exe`.
3. Unpack Microsoft's `Microsoft.Web.WebView2` NuGet package, and an official VODKA 0.9.1 release for the runtime files.
4. Run `build.ps1 -WebView <package> -Engine <VODKA folder> -EngineExe <built vodka.exe>`, then `build-setup.ps1`. `build.ps1 -Public` makes the version that may be shared.

The save editor page (`ui/editor/index.html`) and the chapter list (`ui/story.js`) are not in the repository because they carry data taken from the game. The editor is made from [gta6-save-editor](https://github.com/0x000NULL/gta6-save-editor).

## Licence and credits

GPL-3.0-or-later, see `licenses/`. Thanks to skuza and everyone behind VODKA, eryk (larp), ClemEsBot1 (Vodka Continued) and Ethan Aldrich (gta6-save-editor, MIT).
