# Building REVO 1.7

## Build the installer

Use a Windows x64 machine with the .NET 8 SDK, PowerShell and [NSIS 3](https://nsis.sourceforge.io/Download). The release build used NSIS 3.13. Put makensis.exe on PATH or pass its location.

```powershell
.\Build-Release.ps1 -Makensis 'C:\Program Files (x86)\NSIS\makensis.exe'
```

The script restores NuGet packages, verifies the pinned FFmpeg archive, publishes a self-contained win-x64 app and creates `.build\REVO-1.7-Setup.exe`. To reuse a downloaded FFmpeg 9.1 Essentials distribution, add `-FFmpegFolder` pointing to the extracted folder containing `bin`, `LICENSE` and `README.txt`. The app selects Intel Quick Sync, AMD AMF or NVIDIA NVENC for H.264 on compatible drivers, with libx264 as a CPU fallback. Performance depends on resolution and hardware.

## Test the filter

```powershell
dotnet run --project checks/Checks.csproj -c Release
```

This offline test uses generated signals. It checks noise reduction, bypass, stereo isolation, reset after mute and device changes, and steady-state allocations. To use a reference speech sample, append `-- path-to-mono-float32-48000.raw`. No physical microphone or screen is needed for these checks.

## Test audio routing and recovery

Use a separate diagnostic build. These checks use synthetic video, two simulated playback signals and a simulated microphone. They do not open the display or physical audio devices. Replace the FFmpeg path with the pinned executable from the build.

```powershell
$ffmpeg = 'C:\ffmpeg\bin\ffmpeg.exe'
$here = Join-Path (Get-Location) ('.build\test-' + [Guid]::NewGuid().ToString('N'))
dotnet publish src\REVO.csproj -c Release -r win-x64 --self-contained true -p:SelfTest=true -o $here
New-Item -ItemType Directory -Path "$here\engine" | Out-Null
Copy-Item -LiteralPath $ffmpeg -Destination "$here\engine\ffmpeg.exe"
& "$here\REVO.exe" --render "$here\ui" | Out-Null
Get-Content "$here\ui\overlay.txt"
& "$here\REVO.exe" --check-routing "$here\fixtures" | Out-Null
Get-Content "$here\fixtures\routing.txt"
& "$here\REVO.exe" --check-reconnect "$here\fixtures" | Out-Null
Get-Content "$here\fixtures\reconnect.txt"
& "$here\REVO.exe" --check-encoders "$here\fixtures" | Out-Null
Get-Content "$here\fixtures\encoders.txt"
& "$here\REVO.exe" --check-outputs "$here\fixtures" | Out-Null
Get-Content "$here\fixtures\outputs.txt"
.\checks\InspectTracks.ps1 -FFmpeg $ffmpeg -TestFolder "$here\fixtures"
```

The UI check renders all seven visible combinations in `ui/overlay.png` at 4× scale. It checks click-through, the hidden state, panel shortcuts and focus changes. A transparent test window switches between windowed and fullscreen sizes on each display. Additional geometry checks cover a portrait screen at 150% scaling and negative coordinates. The palette test selects all 18 colors and saves and reads a temporary configuration. See `ui/overlay.txt` and `ui/palette.txt` for results. The test briefly shows a nearly transparent indicator. It does not record desktop frames or microphone input.

Look for PASS in each log. The encoder test checks adapter preference, rotation and fallback. It feeds a generated 1080p signal to the Intel and AMD paths, then forces a slow CPU writer to verify frame rate adaptation and replay retention. Check encoders.txt to see which encoder actually ran. A successful CPU fallback does not verify physical Intel or AMD hardware. The routing check covers channel layouts, sample conversion, concurrent playback devices, silence, failover and recovery. The reconnect check interrupts the writer and changes the test display resolution. The output check changes between headphones, speakers, an unavailable endpoint, all devices, system mute and microphone mute during one recording. The same test signals pass through mono and stereo device formats between 8 and 48 kHz. This exercises the PCM conversion path. Bluetooth pairing, radio behavior and real drivers still need hardware tests.

The final script decodes ten MP4 files and checks the signal content of the default mix and optional separate tracks. The fixture uses 440 Hz for headphones, 660 Hz for speakers and 880 Hz for voice. Only synthetic recordings belong in this test directory.

The separate `--probe-output` diagnostic accesses actual system playback for about five seconds. Use it only with permission. Play a quiet 650 Hz test tone from an independent application. The diagnostic writes numeric tone levels and device counts to `levels.txt` in the supplied directory and discards the PCM data. It does not open the microphone or screen. Diagnostic commands are excluded from the installer.

## Dependencies

[NAudio](https://github.com/naudio/NAudio) 2.2.1 is covered by the [NAudio license](../NAudio-LICENSE.txt). The installer includes runtime notices and the separate [FFmpeg Essentials build](https://www.gyan.dev/ffmpeg/builds/) with its GPL v3 text, build notes and [upstream source revision](https://github.com/FFmpeg/FFmpeg/commit/74e4393595cf2b5857f0da925c4e0dd74ea306e5). See the installed `licenses` folder. This repository contains the REVO source and build scripts. Generated binaries and user recordings are excluded.

If you distribute the installer online, provide access to the complete corresponding source for the bundled FFmpeg build alongside the download, as described in [GPLv3 section 6](https://opensource.org/license/gpl-3.0). The REVO source archive does not contain FFmpeg.

- [Download FFmpeg source at the bundled revision](https://github.com/FFmpeg/FFmpeg/archive/74e4393595cf2b5857f0da925c4e0dd74ea306e5.tar.gz)
- [FFmpeg 9.1 Essentials build notes and configuration](FFmpeg-build.txt)
- [REVO license](../LICENSE)
