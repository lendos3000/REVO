# Building REVO 1.2

## Build the installer

Use a Windows x64 machine with the .NET 8 SDK, PowerShell and [NSIS 3](https://nsis.sourceforge.io/Download). The release build used NSIS 3.13. Put makensis.exe on PATH or pass its location.

```powershell
.\Build-Release.ps1 -Makensis 'C:\Program Files (x86)\NSIS\makensis.exe'
```

The script restores NuGet packages, verifies the pinned FFmpeg archive, publishes a self-contained win-x64 app and creates `.build\REVO-1.2-Setup.exe`. To reuse a downloaded FFmpeg 9.1 Essentials distribution, add `-FFmpegFolder` pointing to the extracted folder containing `bin`, `LICENSE` and `README.txt`. The app uses NVIDIA NVENC when available and can fall back to software H.264. Performance depends on resolution and hardware.

## Test the filter

```powershell
dotnet run --project checks/Checks.csproj -c Release
```

This offline test uses generated signals. It checks noise reduction, bypass, stereo isolation, reset after mute and device changes, and steady-state allocations. To use a reference speech sample, append `-- path-to-mono-float32-48000.raw`. No physical microphone or screen is needed for these checks.

## Dependencies

[NAudio](https://github.com/naudio/NAudio) 2.2.1 is covered by the [NAudio license](../NAudio-LICENSE.txt). The installer includes runtime notices and the separate [FFmpeg Essentials build](https://www.gyan.dev/ffmpeg/builds/) with its GPL v3 text, build notes and [upstream source revision](https://github.com/FFmpeg/FFmpeg/commit/74e4393595cf2b5857f0da925c4e0dd74ea306e5). See the installed `licenses` folder. This repository contains the REVO source and build scripts. Generated binaries and user recordings are excluded.

If you distribute the installer online, provide access to the complete corresponding source for the bundled FFmpeg build alongside the download, as described in [GPLv3 section 6](https://opensource.org/license/gpl-3.0). The REVO source archive does not contain FFmpeg.

- [Download FFmpeg source at the bundled revision](https://github.com/FFmpeg/FFmpeg/archive/74e4393595cf2b5857f0da925c4e0dd74ea306e5.tar.gz)
- [FFmpeg 9.1 Essentials build notes and configuration](FFmpeg-build.txt)
- [REVO license](../LICENSE)
