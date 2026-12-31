<p align="center"><b>English</b> &nbsp; · &nbsp; <a href="docs/README.ru.md">Русский</a> &nbsp; · &nbsp; <a href="docs/README.pl.md">Polski</a></p>

![REVO 1.7 by Lendos](docs/revo-header.svg)

<p align="center"><b><a href="https://github.com/lendos3000/REVO/releases">Download REVO for Windows x64</a> &nbsp; · &nbsp; <a href="CHANGELOG.md#english">Changes in 1.7</a></b></p>

**Press Alt + F10 to save the last five minutes of your screen.** REVO records one monitor on Windows 10 and 11. You can save a replay during a longer recording, even if you only decided to keep the moment after it happened.

**New in 1.7** REVO can now record with Intel Quick Sync or AMD AMF on compatible integrated and dedicated graphics. NVIDIA NVENC is still supported. Press **Alt + Z → ⓘ** during capture to check the encoder and target FPS.

<p align="center"><img src="docs/REVO.png" width="540" alt="REVO with instant replay enabled and a running recording timer"></p>

## Save your first clip

1. Download the installer for the version you want from Releases. The installer is unsigned and includes .NET and FFmpeg. For an update, save your replay, finish recording and choose **Exit** in the tray.
2. Run setup. Choose an empty folder on a local drive or keep `%LOCALAPPDATA%\Programs\REVO`. For updates, keep the existing location. Select **Install**. REVO starts automatically. You can delete the setup file afterwards.
3. Press **Alt + Z** and choose a display. Open [Settings](docs/settings.png) and use the globe to switch between English, Русский and Polski. English is the default.
4. After a few seconds, press **Alt + F10**. Open the gallery and scroll through your clips with the mouse wheel. By default REVO saves files under `Videos\REVO`, grouped by game or desktop.

> On first launch, **instant replay, system audio and startup with Windows are on**. The microphone is muted. Everything visible on the selected display, including the REVO panel, can appear in the video. Turn off instant replay before opening private content.

## Shortcuts

| Keys | Action |
| --- | --- |
| **Alt + Z** | Show or hide the panel |
| **Alt + F10** | Save up to five minutes of replay |
| **Alt + F9** | Start or stop a manual recording |
| **Alt + F1** | Save a PNG screenshot with the panel hidden |

If another app has claimed a shortcut, open **ⓘ** to see the active bindings. Some games require windowed or borderless mode.

## Reading the status overlay

From top to bottom, the icons show **microphone input**, **instant replay** and **manual recording**. Only active icons appear. The microphone stays visible during pauses in speech as long as REVO receives audio data. When everything stops, the overlay disappears.

<p align="center"><img src="docs/overlay.png" width="588" alt="Seven combinations of microphone, instant replay and recording icons, enlarged for clarity"></p>

Open the palette in the top-left corner to choose one of 18 colors. REVO remembers your choice. When a fullscreen game is active on the selected monitor, the status icons move closer to the bottom edge. Switch back to the desktop and they return above the taskbar.

The overlay lets clicks through and may appear in your clips. If a game hides it in exclusive fullscreen, try borderless mode.

## Picture and sound

- **Display** — Choose 30 or 60 FPS and adjust the bitrate in Settings. Portrait and landscape monitors keep their aspect ratio. If hardware H.264 is unavailable, REVO uses the CPU at up to 30 FPS. Under sustained load, it can reduce the target to 30, 20 or 15 FPS for that session. A two-second audio queue helps with brief stalls.
- **Audio** — Open **Headphones** to capture one playback device or keep **All playback devices** selected to include apps on different outputs. The default MP4 has one stereo AAC track with system and microphone audio together. Turn on **Separate audio tracks** for two extra editing tracks. If a selected device goes offline, REVO waits for it and keeps recording video and the enabled microphone.
- **Microphone** — Select an input and click the red microphone to unmute. Local noise suppression reduces steady hiss. It only affects REVO recordings and cannot reliably separate speakers. Switch it off for unprocessed voice.
- **Storage** — Change the gallery folder in Settings. Temporary segments use `%LOCALAPPDATA%\REVO\Buffer`. Allow room for those files and the final MP4. **Save your replay before changing the display, frame rate or bitrate**, as these changes restart the buffer.

## Remove REVO

Finish recording and exporting, then save any replay you want to keep. In **Settings → Apps**, open **Installed apps** on Windows 11 or **Apps & features** on Windows 10. Select **REVO 1.7 → Uninstall**. Recordings, screenshots and preferences stay on disk. To move the app to another drive, uninstall it first and run setup again.

## Build and license

[Build the installer and run checks](docs/Building.md) · [FFmpeg build details](docs/FFmpeg-build.txt) · [NAudio license](NAudio-LICENSE.txt)

REVO is [source-available](LICENSE). You can use it at home or at work, modify the code and share copies for free with the license and copyright notices. **Selling REVO, modified builds, access to the software or products that substantially copy its protected design is prohibited.** You can monetize your own recordings, screenshots and streams. Third-party components retain their own licenses.
